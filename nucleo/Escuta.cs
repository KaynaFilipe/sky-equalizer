using System;
using System.Runtime.InteropServices;

namespace SkyEqualizer
{
    /// <summary>
    /// Lê uma cópia do que o Windows está tocando em uma saída, só para desenhar.
    /// O som original não passa por aqui: segue direto para o aparelho.
    /// </summary>
    public sealed class Escuta : IDisposable
    {
        const int CompartilhadoSemExclusivo = 0, Copia = 0x20000, Silencio = 2;
        readonly IAudioClient cliente;
        readonly IAudioCaptureClient leitor;
        readonly int canais;
        readonly bool decimal32;
        public readonly int Taxa;

        public Escuta(string idDaSaida)
        {
            var lista = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            Marshal.ThrowExceptionForHR(lista.GetDevice(idDaSaida, out var aparelho));
            var iid = typeof(IAudioClient).GUID;
            aparelho.Activate(ref iid, 23, IntPtr.Zero, out var p);
            try { cliente = (IAudioClient)Marshal.GetObjectForIUnknown(p); } finally { Marshal.Release(p); }
            cliente.GetMixFormat(out var formato);
            try
            {
                canais = Marshal.ReadInt16(formato, 2);
                Taxa = Marshal.ReadInt32(formato, 4);
                decimal32 = Marshal.ReadInt16(formato, 14) == 32;
                cliente.Initialize(CompartilhadoSemExclusivo, Copia, 2000000, 0, formato, IntPtr.Zero);
            }
            finally { Marshal.FreeCoTaskMem(formato); }
            iid = typeof(IAudioCaptureClient).GUID;
            cliente.GetService(ref iid, out var s);
            try { leitor = (IAudioCaptureClient)Marshal.GetObjectForIUnknown(s); } finally { Marshal.Release(s); }
            cliente.Start();
        }

        float[] amostras = new float[0];

        /// <summary>Entrega ao espectro o que tocou desde a última leitura. Falso quando não tocou nada.</summary>
        public bool Ler(Espectro espectro)
        {
            var tocou = false;
            for (leitor.GetNextPacketSize(out var n); n > 0; leitor.GetNextPacketSize(out n))
            {
                leitor.GetBuffer(out var dados, out var quadros, out var avisos, out _, out _);
                // O Windows mistura em 32 bits com vírgula. Outro formato é raro e fica sem desenho.
                if ((avisos & Silencio) == 0 && decimal32 && quadros > 0)
                {
                    if (amostras.Length < quadros * canais) amostras = new float[quadros * canais];
                    Marshal.Copy(dados, amostras, 0, quadros * canais);
                    for (var i = 0; i < quadros; i++)
                    {
                        var soma = 0f;
                        for (var c = 0; c < canais; c++) soma += amostras[i * canais + c];
                        espectro.Somar(soma / canais);
                    }
                    tocou = true;
                }
                leitor.ReleaseBuffer(quadros);
            }
            return tocou;
        }

        public void Dispose()
        {
            try { cliente.Stop(); } catch (COMException) { } // O aparelho pode ter saído.
            Marshal.ReleaseComObject(leitor);
            Marshal.ReleaseComObject(cliente);
        }
    }

    /// <summary>Separa o som em alturas, de grave a agudo, na mesma posição das bandas da tela.</summary>
    public sealed class Espectro
    {
        const int N = 2048, PorBanda = 4;
        const double Piso = -72, Teto = -18;
        public static readonly int Linhas = Som.Frequencias.Length * PorBanda;
        readonly float[] fila = new float[N];
        readonly double[] re = new double[N], im = new double[N], janela = new double[N];
        int fim;

        public Espectro() { for (var i = 0; i < N; i++) janela[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N); }

        public void Somar(float amostra) { fila[fim] = amostra; fim = (fim + 1) % N; }

        /// <summary>A frequência em uma posição da tela, de 0 a 10 bandas.</summary>
        static double Frequencia(double banda)
        {
            var f = Som.Frequencias;
            var t = banda - 0.5;
            var j = Math.Max(0, Math.Min(f.Length - 2, (int)Math.Floor(t)));
            return f[j] * Math.Pow(f[j + 1] / f[j], t - j);
        }

        /// <summary>A altura de cada linha, de 0 a 1.</summary>
        public double[] Medir(int taxa)
        {
            for (var i = 0; i < N; i++) { re[i] = fila[(fim + i) % N] * janela[i]; im[i] = 0; }
            Transformar();
            var alturas = new double[Linhas];
            for (var l = 0; l < Linhas; l++)
            {
                double de = Frequencia((double)l / PorBanda) * N / taxa, ate = Frequencia((l + 1.0) / PorBanda) * N / taxa;
                var maior = Math.Max(Forca(de), Forca(ate));
                for (var k = (int)Math.Ceiling(de); k <= ate; k++) maior = Math.Max(maior, Forca(k));
                // Os agudos têm menos força na música; sem este ajuste só os graves apareceriam.
                var db = 20 * Math.Log10(maior + 1e-9) + 0.5 * l;
                alturas[l] = Math.Max(0, Math.Min(1, (db - Piso) / (Teto - Piso)));
            }
            return alturas;
        }

        /// <summary>A força em um ponto entre dois resultados, para as linhas graves não andarem em bloco.</summary>
        double Forca(double k)
        {
            var i = Math.Max(1, Math.Min(N / 2 - 2, (int)k));
            var t = Math.Max(0, Math.Min(1, k - i));
            double M(int j) => Math.Sqrt(re[j] * re[j] + im[j] * im[j]) * 4 / N;
            return M(i) * (1 - t) + M(i + 1) * t;
        }

        void Transformar()
        {
            for (int i = 1, j = 0; i < N; i++)
            {
                var bit = N >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { var t = re[i]; re[i] = re[j]; re[j] = t; }
            }
            for (var tamanho = 2; tamanho <= N; tamanho <<= 1)
            {
                double passoRe = Math.Cos(-2 * Math.PI / tamanho), passoIm = Math.Sin(-2 * Math.PI / tamanho);
                for (var i = 0; i < N; i += tamanho)
                {
                    double wr = 1, wi = 0;
                    for (int a = i, b = i + tamanho / 2; a < i + tamanho / 2; a++, b++)
                    {
                        double xr = re[b] * wr - im[b] * wi, xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                        var novo = wr * passoRe - wi * passoIm; wi = wr * passoIm + wi * passoRe; wr = novo;
                    }
                }
            }
        }
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int modo, int opcoes, long memoria, long periodo, IntPtr formato, IntPtr sessao);
        void GetBufferSize(out int quadros);
        void GetStreamLatency(out long atraso);
        void GetCurrentPadding(out int quadros);
        void IsFormatSupported(int modo, IntPtr formato, out IntPtr parecido);
        void GetMixFormat(out IntPtr formato);
        void GetDevicePeriod(out long padrao, out long minimo);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr evento);
        void GetService(ref Guid iid, out IntPtr servico);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        void GetBuffer(out IntPtr dados, out int quadros, out int avisos, out long posicao, out long hora);
        void ReleaseBuffer(int quadros);
        void GetNextPacketSize(out int quadros);
    }
}
