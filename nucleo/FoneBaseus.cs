using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using Microsoft.Win32;

namespace SkyEqualizer
{
    /// <summary>
    /// Liga e desliga a baixa latência do Baseus Bass BC1 pela porta serial Bluetooth dele.
    /// O fone volta desligado a cada conexão. Só estes três pedidos foram testados nele; não enviar outros.
    /// </summary>
    public static class FoneBaseus
    {
        const string NomeBluetooth = "Baseus Bass BC1";
        static readonly byte[] consultar = { 0xBA, 0x23 }, ligar = { 0xBA, 0x24, 0x01 }, desligar = { 0xBA, 0x24, 0x00 };

        public static bool E(Saida saida) => !saida.DeChamada && saida.Combina(NomeBluetooth);

        /// <summary>Verdadeiro só quando o próprio fone confirma o modo pedido.</summary>
        public static bool Ajustar(bool ligado)
        {
            var nome = Porta();
            if (nome == null) return false;
            try
            {
                using var porta = new SerialPort(nome) { ReadTimeout = 250, WriteTimeout = 2000 };
                porta.Open();
                return Conversar(porta.BaseStream, ligado, 3000);
            }
            // Porta ocupada por outro programa ou fone que acabou de sair.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is TimeoutException) { return false; }
        }

        public static bool Conversar(Stream porta, bool ligado, int espera)
        {
            porta.Write(consultar, 0, consultar.Length);
            var estado = LerEstado(porta, espera, null);
            // Sem a resposta esperada, não é o fone conhecido: nada mais é enviado.
            if (estado == null) return false;
            if (estado == ligado) return true;
            var pedido = ligado ? ligar : desligar;
            porta.Write(pedido, 0, pedido.Length);
            // A resposta imediata (AA 24 01) é igual para ligar e desligar. Quem confirma é o AA 23 seguinte.
            return LerEstado(porta, espera, ligado) == ligado;
        }

        /// <summary>Espera "AA 23 00" ou "AA 23 01" e ignora o resto, como o aviso de bateria.</summary>
        static bool? LerEstado(Stream porta, int espera, bool? esperado)
        {
            var lido = new List<byte>();
            var parte = new byte[64];
            for (var tempo = Stopwatch.StartNew(); tempo.ElapsedMilliseconds < espera;)
            {
                int n;
                try { n = porta.Read(parte, 0, parte.Length); } catch (TimeoutException) { continue; }
                lido.AddRange(parte.Take(n));
                for (var i = 0; i + 2 < lido.Count; i++)
                    if (lido[i] == 0xAA && lido[i + 1] == 0x23 && lido[i + 2] <= 1 && (esperado == null || esperado == (lido[i + 2] == 1))) return lido[i + 2] == 1;
            }
            return null;
        }

        /// <summary>A porta COM muda de número; o endereço Bluetooth liga a porta ao nome do fone.</summary>
        static string? Porta()
        {
            using var bluetooth = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
            if (bluetooth == null) return null;
            IEnumerable<string?> Valores(string pasta, string dentro, string valor, string filtro = "")
            {
                using var k = bluetooth.OpenSubKey(pasta);
                foreach (var nome in k!.GetSubKeyNames().Where(n => n.IndexOf(filtro, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    using var item = k.OpenSubKey(nome + dentro);
                    yield return item?.GetValue(valor) as string;
                }
            }
            var pastas = bluetooth.GetSubKeyNames();
            foreach (var fone in pastas.Where(p => p.StartsWith("Dev_", StringComparison.OrdinalIgnoreCase)))
            {
                if (!Valores(fone, "", "FriendlyName").Contains(NomeBluetooth)) continue;
                var endereco = fone.Substring(4);
                foreach (var serial in pastas.Where(p => p.StartsWith("{00001101-", StringComparison.OrdinalIgnoreCase)))
                {
                    var porta = Valores(serial, @"\Device Parameters", "PortName", endereco).FirstOrDefault(v => v != null);
                    if (porta != null) return porta;
                }
            }
            return null;
        }
    }
}
