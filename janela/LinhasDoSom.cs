using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SkyEqualizer
{
    /// <summary>
    /// As linhas que sobem e descem com o som, atrás da curva.
    /// Só escutam com a janela à vista e sem jogo em tela cheia.
    /// </summary>
    sealed class LinhasDoSom : FrameworkElement
    {
        static readonly Pen traco = Criar();
        static Pen Criar()
        {
            var p = new Pen(new SolidColorBrush(Color.FromArgb(0x59, 0x8C, 0xC0, 0xFF)), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }

        readonly DispatcherTimer quadro = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        readonly DispatcherTimer vigia = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly double[] alturas = new double[Espectro.Linhas];
        Espectro espectro = new Espectro();
        Escuta? escuta;
        string? saida;
        bool aVista;

        public LinhasDoSom()
        {
            quadro.Tick += (s, e) => Desenhar();
            vigia.Tick += (s, e) => Conferir();
        }

        /// <summary>Diz qual saída escutar e se a janela está à vista.</summary>
        public void Acompanhar(string? idDaSaida, bool janelaAVista)
        {
            if (idDaSaida != saida) Parar();
            saida = idDaSaida;
            aVista = janelaAVista;
            Conferir();
        }

        void Conferir()
        {
            vigia.IsEnabled = aVista && saida != null;
            if (!vigia.IsEnabled || JogoEmTelaCheia()) { Parar(); return; }
            if (escuta != null) return;
            try { escuta = new Escuta(saida!); espectro = new Espectro(); quadro.Start(); }
            catch (Exception e) when (e is COMException || e is ArgumentException || e is UnauthorizedAccessException) { escuta = null; } // Tenta de novo em 2 s.
        }

        void Parar()
        {
            quadro.Stop();
            escuta?.Dispose();
            escuta = null;
            if (alturas.Any(a => a > 0)) { Array.Clear(alturas, 0, alturas.Length); InvalidateVisual(); }
        }

        void Desenhar()
        {
            bool tocou;
            try { tocou = escuta!.Ler(espectro); }
            catch (COMException) { Parar(); return; } // O aparelho saiu; o vigia tenta de novo.
            Mover(tocou ? espectro.Medir(escuta.Taxa) : null);
        }

        /// <summary>Sobe rápido e desce devagar. Sem som, as linhas somem e nada é redesenhado.</summary>
        internal void Mover(double[]? alvo)
        {
            if (alvo == null && alturas.All(a => a == 0)) return;
            for (var i = 0; i < alturas.Length; i++)
            {
                var a = alvo?[i] ?? 0;
                alturas[i] += (a - alturas[i]) * (a > alturas[i] ? 0.6 : 0.18);
                if (alturas[i] < 0.01) alturas[i] = 0;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double passo = ActualWidth / alturas.Length, base_ = ActualHeight - 2;
            for (var i = 0; i < alturas.Length; i++)
            {
                if (alturas[i] == 0) continue;
                var x = (i + 0.5) * passo;
                dc.DrawLine(traco, new Point(x, base_), new Point(x, base_ - alturas[i] * (ActualHeight - 6)));
            }
        }

        static bool JogoEmTelaCheia() => SHQueryUserNotificationState(out var estado) == 0 && (estado == 2 || estado == 3);

        // 2: programa em tela cheia; 3: jogo com a placa de vídeo só para ele.
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int estado);
    }
}
