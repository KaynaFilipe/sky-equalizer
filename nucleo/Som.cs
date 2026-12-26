using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace SkyEqualizer
{
    /// <summary>As bandas, a curva resultante e o texto que o Equalizer APO lê.</summary>
    public static class Som
    {
        public static readonly double[] Frequencias = { 62.5, 115, 250, 450, 750, 1250, 2700, 5300, 7500, 13000 };
        const double FreqGraves = 90, QGraves = 0.7, QBanda = 1, Amostragem = 48000;

        /// <summary>Acima disto o app avisa. Menos que isso não é audível na prática.</summary>
        public const double Tolerancia = 0.5;

        /// <summary>Em dB: quatro vezes a altura da onda, ou 400%.</summary>
        public const double AmplificarMaximo = 12;

        /// <summary>A amplificação como a pessoa vê: 0 dB é 100%, 6 dB é 200%.</summary>
        public static string Porcento(double dB) => Math.Round(Math.Pow(10, dB / 20) * 20) * 5 + "%";

        public static string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>As linhas de som do perfil, sem comentário. Banda zerada não gera filtro.</summary>
        public static List<string> Linhas(Perfil p, double amplificar = 0)
        {
            var linhas = new List<string> { $"Preamp: {Num(p.Preamp + amplificar)} dB" };
            if (p.Graves != 0) linhas.Add($"Filter: ON LSC Fc {Num(FreqGraves)} Hz Gain {Num(p.Graves)} dB Q {Num(QGraves)}");
            for (var i = 0; i < Frequencias.Length; i++)
                if (p.Bandas[i] != 0) linhas.Add($"Filter: ON PK Fc {Num(Frequencias[i])} Hz Gain {Num(p.Bandas[i])} dB Q {Num(QBanda)}");
            return linhas;
        }

        static readonly Regex linhaPreamp = new Regex(@"^Preamp:\s*(\S+)\s*dB$");
        static readonly Regex linhaFiltro = new Regex(@"^Filter:\s*ON\s+(PK|LSC)\s+Fc\s+(\S+)\s+Hz\s+Gain\s+(\S+)\s+dB\s+Q\s+(\S+)$");

        public static List<string> SoLinhasDeSom(string texto) => texto.Split('\n')
            .Select(l => l.Trim()).Where(l => l != "" && !l.StartsWith("#")).ToList();

        /// <summary>Lê um arquivo do APO. Recusa o que o app não sabe representar, em vez de mudar o som calado.</summary>
        public static void Ler(string texto, Perfil p)
        {
            foreach (var linha in SoLinhasDeSom(texto))
            {
                double N(Group g) => double.Parse(g.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                Match m;
                if ((m = linhaPreamp.Match(linha)).Success) { p.Preamp = N(m.Groups[1]); continue; }
                if ((m = linhaFiltro.Match(linha)).Success)
                {
                    double fc = N(m.Groups[2]), ganho = N(m.Groups[3]), q = N(m.Groups[4]);
                    if (m.Groups[1].Value == "LSC" && fc == FreqGraves && q == QGraves) { p.Graves = ganho; continue; }
                    var i = Array.IndexOf(Frequencias, fc);
                    if (m.Groups[1].Value == "PK" && i >= 0 && q == QBanda) { p.Bandas[i] = ganho; continue; }
                }
                throw new Aviso($"Não sei importar esta linha: {linha}");
            }
        }

        /// <summary>Ganho da curva em uma frequência, sem o pré-amp.</summary>
        public static double Ganho(Perfil p, double f)
        {
            var total = p.Graves == 0 ? 0 : Filtro(true, FreqGraves, p.Graves, QGraves, f);
            for (var i = 0; i < Frequencias.Length; i++)
                if (p.Bandas[i] != 0) total += Filtro(false, Frequencias[i], p.Bandas[i], QBanda, f);
            return total;
        }

        public static double Pico(Perfil p)
        {
            var maior = 0.0;
            for (var i = 0; i <= 600; i++) maior = Math.Max(maior, Ganho(p, 20 * Math.Pow(1000, i / 600.0)));
            return maior;
        }

        /// <summary>O pré-amp mais alto que não deixa a curva passar de 0 dB.</summary>
        public static double PreampSeguro(Perfil p) => -Math.Ceiling(Math.Round(Pico(p) * 10, 6)) / 10;

        /// <summary>Baixa o pré-amp se a curva pedir; nunca aumenta o volume.</summary>
        public static void Proteger(Perfil p) => p.Preamp = Math.Min(p.Preamp, PreampSeguro(p));

        public static bool PodeDistorcer(Perfil p, double amplificar = 0) => Pico(p) + p.Preamp + amplificar > Tolerancia;

        /// <summary>Resposta de um filtro biquad (fórmulas do Audio EQ Cookbook, as mesmas do APO).</summary>
        static double Filtro(bool graves, double fc, double ganho, double q, double f)
        {
            double A = Math.Pow(10, ganho / 40), w = 2 * Math.PI * fc / Amostragem, c = Math.Cos(w), alfa = Math.Sin(w) / (2 * q);
            double b0, b1, b2, a0, a1, a2;
            if (graves)
            {
                var s = 2 * Math.Sqrt(A) * alfa;
                b0 = A * (A + 1 - (A - 1) * c + s); b1 = 2 * A * (A - 1 - (A + 1) * c); b2 = A * (A + 1 - (A - 1) * c - s);
                a0 = A + 1 + (A - 1) * c + s; a1 = -2 * (A - 1 + (A + 1) * c); a2 = A + 1 + (A - 1) * c - s;
            }
            else
            {
                b0 = 1 + alfa * A; b1 = -2 * c; b2 = 1 - alfa * A;
                a0 = 1 + alfa / A; a1 = -2 * c; a2 = 1 - alfa / A;
            }
            var z = 2 * Math.PI * f / Amostragem;
            double Potencia(double x0, double x1, double x2)
            {
                double re = x0 + x1 * Math.Cos(z) + x2 * Math.Cos(2 * z), im = x1 * Math.Sin(z) + x2 * Math.Sin(2 * z);
                return re * re + im * im;
            }
            return 10 * Math.Log10(Potencia(b0, b1, b2) / Potencia(a0, a1, a2));
        }
    }
}
