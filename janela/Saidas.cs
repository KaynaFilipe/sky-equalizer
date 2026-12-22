using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace SkyEqualizer
{
    /// <summary>
    /// Descobre qual é a saída padrão do Windows e avisa quando ela muda.
    /// Só lê o nome do aparelho: não abre nem processa áudio.
    /// </summary>
    sealed class Saidas : IMMNotificationClient, IDisposable
    {
        readonly IMMDeviceEnumerator lista = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        public event Action? Mudou;

        public Saidas() => lista.RegisterEndpointNotificationCallback(this);
        public void Dispose() => lista.UnregisterEndpointNotificationCallback(this);

        public string NomeAtual()
        {
            if (lista.GetDefaultAudioEndpoint(Render, Multimidia, out var aparelho) != 0) return "";
            aparelho.OpenPropertyStore(0, out var dados);
            var chave = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            dados.GetValue(ref chave, out var valor);
            try { return valor.Tipo == 31 ? Marshal.PtrToStringUni(valor.Ponteiro) ?? "" : ""; }
            finally { PropVariantClear(ref valor); }
        }

        /// <summary>A mesma regra do "Device:" do Equalizer APO: todas as palavras aparecem no nome.</summary>
        public static bool Combina(string saida, string nome) => nome != "" &&
            saida.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(p => nome.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);

        void IMMNotificationClient.OnDefaultDeviceChanged(int fluxo, int papel, string? id) { if (fluxo == Render && papel == Multimidia) Mudou?.Invoke(); }
        void IMMNotificationClient.OnDeviceStateChanged(string id, int estado) { }
        void IMMNotificationClient.OnDeviceAdded(string id) { }
        void IMMNotificationClient.OnDeviceRemoved(string id) { }
        void IMMNotificationClient.OnPropertyValueChanged(string id, PropertyKey chave) { }

        const int Render = 0, Multimidia = 1;
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant valor);
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Tipo; readonly ushort r1, r2, r3; public IntPtr Ponteiro; readonly IntPtr resto; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int fluxo, int estados, out IntPtr lista);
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
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int quantos);
        void GetAt(int i, out PropertyKey chave);
        void GetValue(ref PropertyKey chave, out PropVariant valor);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int estado);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int fluxo, int papel, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey chave);
    }
}
