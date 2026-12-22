using System;
using System.Windows;
using System.Windows.Media;

namespace SkyEqualizer
{
    /// <summary>A curva do perfil, alinhada com as bandas de baixo.</summary>
    class Curva : FrameworkElement
    {
        const double DbPorMetade = 13;
        static readonly Pen linha = Congelar(new Pen(new SolidColorBrush(Color.FromRgb(0x8C, 0xC0, 0xFF)), 2) { LineJoin = PenLineJoin.Round });
        static readonly Pen zero = Congelar(new Pen(new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x28)), 1));
        static Pen Congelar(Pen p) { p.Freeze(); return p; }

        Perfil? perfil;

        public Curva() => ClipToBounds = true;

        /// <summary>Sem perfil, a linha fica reta: som original.</summary>
        public void Mostrar(Perfil? p) { perfil = p; InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight, meio = h / 2;
            if (w < 10 || h < 10) return;
            dc.DrawLine(zero, new Point(0, meio), new Point(w, meio));
            var f = Som.Frequencias;
            var forma = new StreamGeometry();
            using (var g = forma.Open())
                for (double x = 0; x <= w; x += 4)
                {
                    var t = x / w * f.Length - 0.5;
                    var j = Math.Max(0, Math.Min(f.Length - 2, (int)Math.Floor(t)));
                    var ganho = perfil == null ? 0 : Som.Ganho(perfil, f[j] * Math.Pow(f[j + 1] / f[j], t - j));
                    var p = new Point(x, Math.Max(2, Math.Min(h - 2, meio - ganho / DbPorMetade * meio)));
                    if (x == 0) g.BeginFigure(p, false, false); else g.LineTo(p, true, true);
                }
            forma.Freeze();
            dc.DrawGeometry(null, linha, forma);
        }
    }
}
