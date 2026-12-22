using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SkyEqualizer
{
    /// <summary>Uma saída de som ligada ao Windows agora.</summary>
    public class Saida
    {
        public readonly string Id, Nome;
        public Saida(string id, string nome) { Id = id; Nome = nome; }

        static readonly string[] genericos = { "alto-falantes", "caixas", "fones de ouvido", "headphones", "headset", "speakers" };

        /// <summary>De "LG ULTRAGEAR (NVIDIA High Definition Audio)" fica "LG ULTRAGEAR"; de "Headphones (Baseus Bass BC1)", "Baseus Bass BC1".</summary>
        public string NomeCurto
        {
            get
            {
                var i = Nome.IndexOf(" (", StringComparison.Ordinal);
                if (i < 0 || !Nome.EndsWith(")")) return Nome;
                var antes = Nome.Substring(0, i).Trim();
                return genericos.Contains(antes.ToLowerInvariant()) ? Nome.Substring(i + 2, Nome.Length - i - 3) : antes;
            }
        }

        /// <summary>O modo de chamada de um fone Bluetooth, com som de telefone.</summary>
        public bool DeChamada => Nome.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// O nome no formato do "Device:" do APO, que separa por espaço e não usa os parênteses do Windows.
        /// O "3-" que o Windows põe antes de um aparelho repetido fica de fora: ele muda sozinho.
        /// </summary>
        public string Palavras => string.Join(" ", Nome.Split(" ();".ToCharArray(), StringSplitOptions.RemoveEmptyEntries).Where(p => !(p.EndsWith("-") && p.TrimEnd('-').All(char.IsDigit))));

        /// <summary>A mesma regra do "Device:" do Equalizer APO: todas as palavras aparecem no nome.</summary>
        public bool Combina(string palavras) => palavras.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(p => Nome.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public interface ISaidas : IDisposable
    {
        /// <summary>Um aparelho entrou, saiu ou virou o padrão. Chega em outra thread.</summary>
        event Action? Mudou;
        List<Saida> Ativas();
        /// <summary>O id da saída padrão, ou vazio.</summary>
        string Padrao();
        void Usar(Saida saida);
        /// <summary>Se o Equalizer APO foi ligado neste aparelho. Sem isso, o perfil não muda o som.</summary>
        bool TemApo(Saida saida);
    }

    /// <summary>As saídas de som do Windows. Só lê a lista e troca a padrão: não abre nem processa áudio.</summary>
    public sealed class SaidasDoWindows : ISaidas, IMMNotificationClient
    {
        const int Render = 0, Ativa = 1, Console = 0, Multimidia = 1;
        readonly IMMDeviceEnumerator lista = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        public event Action? Mudou;

        public SaidasDoWindows() => lista.RegisterEndpointNotificationCallback(this);
        public void Dispose() => lista.UnregisterEndpointNotificationCallback(this);

        public List<Saida> Ativas()
        {
            var saidas = new List<Saida>();
            if (lista.EnumAudioEndpoints(Render, Ativa, out var aparelhos) != 0) return saidas;
            aparelhos.GetCount(out var quantos);
            for (var i = 0; i < quantos; i++)
                try
                {
                    aparelhos.Item(i, out var aparelho);
                    aparelho.GetId(out var id);
                    saidas.Add(new Saida(id, Nome(aparelho)));
                }
                catch (COMException) { } // Saiu enquanto a lista era lida; o Windows avisa em seguida.
            return saidas;
        }

        static string Nome(IMMDevice aparelho)
        {
            aparelho.OpenPropertyStore(0, out var dados);
            var chave = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            dados.GetValue(ref chave, out var valor);
            try { return valor.Tipo == 31 ? Marshal.PtrToStringUni(valor.Ponteiro) ?? "" : ""; }
            finally { PropVariantClear(ref valor); }
        }

        public string Padrao()
        {
            if (lista.GetDefaultAudioEndpoint(Render, Multimidia, out var aparelho) != 0) return "";
            aparelho.GetId(out var id);
            return id;
        }

        /// <summary>Troca a saída de músicas, vídeos e jogos. A de chamadas fica como está.</summary>
        public void Usar(Saida saida)
        {
            var politica = (IPolicyConfig)new PolicyConfigClient();
            foreach (var papel in new[] { Console, Multimidia })
                if (politica.SetDefaultEndpoint(saida.Id, papel) != 0) throw new Aviso($"O Windows não deixou usar {saida.NomeCurto}.");
        }

        public bool TemApo(Saida saida)
        {
            // Os dois identificadores do Equalizer APO: antes e depois da mixagem.
            using var chave = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{saida.Id.Split('.').Last()}\FxProperties");
            return chave != null && chave.GetValueNames().Select(n => chave.GetValue(n)).SelectMany(v => v as string[] ?? new[] { v as string ?? "" })
                .Any(v => v.IndexOf("EACD2258-FCAC-4FF4-B36D-419E924A6D79", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("EC1CC9CE-FAED-4822-828A-82A81A6F018F", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void IMMNotificationClient.OnDefaultDeviceChanged(int fluxo, int papel, string? id) { if (fluxo == Render && papel == Multimidia) Mudou?.Invoke(); }
        void IMMNotificationClient.OnDeviceStateChanged(string id, int estado) => Mudou?.Invoke();
        void IMMNotificationClient.OnDeviceAdded(string id) => Mudou?.Invoke();
        void IMMNotificationClient.OnDeviceRemoved(string id) => Mudou?.Invoke();
        void IMMNotificationClient.OnPropertyValueChanged(string id, PropertyKey chave) { }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant valor);
    }

    [StructLayout(LayoutKind.Sequential)] public struct PropertyKey { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Tipo; readonly ushort r1, r2, r3; public IntPtr Ponteiro; readonly IntPtr resto; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int fluxo, int estados, out IMMDeviceCollection lista);
        [PreserveSig] int GetDefaultAudioEndpoint(int fluxo, int papel, out IMMDevice aparelho);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice aparelho);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient cliente);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient cliente);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int contexto, IntPtr parametros, out IntPtr objeto);
        void OpenPropertyStore(int acesso, out IPropertyStore dados);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out int quantos);
        void Item(int i, out IMMDevice aparelho);
    }

    // O Windows não tem um caminho oficial para trocar a saída padrão. Este é o que o próprio painel de som usa.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        // Só a posição importa: estes dez não são usados.
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod();
        void SetProcessingPeriod(); void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int papel);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int quantos);
        void GetAt(int i, out PropertyKey chave);
        void GetValue(ref PropertyKey chave, out PropVariant valor);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int estado);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int fluxo, int papel, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey chave);
    }
}
