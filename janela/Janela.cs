using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace SkyEqualizer
{
    class Janela : Window
    {
        static readonly string[] rotulos = { "62", "115", "250", "450", "750", "1,25k", "2,7k", "5,3k", "7,5k", "13k" };
        // x, y e raio das estrelas pequenas, no desenho de 920 de largura.
        static readonly double[,] estrelas = { { 436, 40, 1.1 }, { 478, 92, .9 }, { 505, 34, 1.3 }, { 664, 100, 1 }, { 380, 132, 1 }, { 442, 150, 1.2 }, { 352, 86, .9 }, { 700, 24, .9 }, { 812, 196, 1 }, { 250, 190, .9 }, { 150, 206, 1 }, { 520, 196, .9 }, { 660, 188, 1.1 } };

        readonly App app;
        readonly FrameworkElement tela;
        readonly Curva curva = new Curva();
        readonly Slider[] bandas = new Slider[Som.Frequencias.Length];
        readonly TextBlock[] valores = new TextBlock[Som.Frequencias.Length];
        readonly DispatcherTimer gravar;
        string aparelho;
        string saidaVista;
        /// <summary>Edição ainda não gravada. Fica aqui enquanto a pessoa arrasta.</summary>
        Perfil? rascunho;
        bool preenchendo;

        T Parte<T>(string nome) => (T)tela.FindName(nome);

        public Janela(App app)
        {
            this.app = app;
            tela = (FrameworkElement)App.Xaml("janela.xaml");
            Content = tela;
            Title = "Sky Equalizer";
            FontFamily = App.Fonte;
            Background = (Brush)app.Resources["Fundo"];
            // O tamanho é o do conteúdo; a moldura do Windows entra por fora.
            tela.Width = 920; tela.Height = 680;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            using (var s = App.Recurso("icone.ico")) Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Loaded += (s, e) =>
            {
                SizeToContent = SizeToContent.Manual;
                tela.Width = tela.Height = double.NaN;
                MinWidth = 820; MinHeight = 620;
            };
            SourceInitialized += (s, e) => PintarMoldura();

            var ceu = Parte<Canvas>("Ceu");
            for (var i = 0; i < estrelas.GetLength(0); i++)
            {
                var r = estrelas[i, 2];
                var ponto = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = Brushes.White, Opacity = 0.5 };
                Canvas.SetLeft(ponto, estrelas[i, 0] - r); Canvas.SetTop(ponto, estrelas[i, 1] - r);
                ceu.Children.Add(ponto);
            }
            Parte<Border>("LugarDaCurva").Child = curva;
            for (var i = 0; i < bandas.Length; i++) CriarBanda(i);

            gravar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            gravar.Tick += (s, e) => GravarRascunho();
            Parte<Slider>("Graves").ValueChanged += (s, e) => Editar(p => p.Graves = Arredondar(e.NewValue), true);
            Parte<Slider>("Preamp").ValueChanged += (s, e) => Editar(p => p.Preamp = Arredondar(e.NewValue), false);
            Parte<ToggleButton>("Ligado").Click += (s, e) => { GravarRascunho(); app.LigarOuDesligar(); };
            Parte<Button>("Desfazer").Click += (s, e) => { GravarRascunho(); app.Desfazer(); };
            Parte<Button>("Corrigir").Click += (s, e) =>
            {
                GravarRascunho();
                var id = Atual.Id;
                app.Mudar($"Corrigiu o pré-amp de {id}", x => Som.Proteger(x.Perfil(id)));
            };

            aparelho = (app.EmUso ?? app.Estado.Aparelhos[0]).Id;
            saidaVista = app.NomeDaSaida;
            app.Atualizou += Atualizar;
            Closing += (s, e) => GravarRascunho();
            Closed += (s, e) => { app.Atualizou -= Atualizar; gravar.Stop(); };
            Atualizar();
        }

        Perfil Atual => rascunho ?? app.Estado.Perfil(app.Estado.Aparelho(aparelho).PerfilAtivo);

        static double Arredondar(double v) => Math.Round(v, 1);

        void CriarBanda(int i)
        {
            var lugar = new Grid();
            lugar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lugar.RowDefinitions.Add(new RowDefinition());
            lugar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            valores[i] = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeights.SemiBold };
            bandas[i] = new Slider { Orientation = Orientation.Vertical, Minimum = -12, Maximum = 12, TickFrequency = 0.5, SmallChange = 0.5, LargeChange = 1, Width = 44, HorizontalAlignment = HorizontalAlignment.Center };
            AutomationProperties.SetName(bandas[i], $"{Som.Frequencias[i]:0.#} hertz");
            var rotulo = new TextBlock { Text = rotulos[i], FontSize = 12, Foreground = (Brush)app.Resources["Suave"], HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRow(bandas[i], 1); Grid.SetRow(rotulo, 2);
            lugar.Children.Add(valores[i]); lugar.Children.Add(bandas[i]); lugar.Children.Add(rotulo);
            Parte<UniformGrid>("Bandas").Children.Add(lugar);
            bandas[i].ValueChanged += (s, e) => Editar(p => p.Bandas[i] = Arredondar(e.NewValue), true);
        }

        void Editar(Action<Perfil> mudanca, bool proteger)
        {
            if (preenchendo) return;
            rascunho ??= Json.Copiar(Atual);
            mudanca(rascunho);
            if (proteger) Som.Proteger(rascunho);
            gravar.Stop(); gravar.Start();
            Preencher();
        }

        void GravarRascunho()
        {
            gravar.Stop();
            if (rascunho == null) return;
            var r = rascunho;
            rascunho = null;
            app.Mudar($"Editou {r.Id}", e =>
            {
                var p = e.Perfil(r.Id);
                p.Bandas = r.Bandas; p.Graves = r.Graves; p.Preamp = r.Preamp;
            });
        }

        void Atualizar()
        {
            // Quando a saída do Windows muda, a janela mostra o aparelho novo.
            if (app.NomeDaSaida != saidaVista)
            {
                saidaVista = app.NomeDaSaida;
                if (app.EmUso != null && app.EmUso.Id != aparelho) { GravarRascunho(); aparelho = app.EmUso.Id; }
            }
            if (app.Estado.Aparelhos.All(a => a.Id != aparelho)) { rascunho = null; aparelho = app.Estado.Aparelhos[0].Id; }
            var e = app.Estado;
            var este = e.Aparelho(aparelho);

            Opcoes(Parte<StackPanel>("Aparelhos"), "aparelho", e.Aparelhos.Select(a => (a.Nome, a.Id == aparelho, (Action)(() => { GravarRascunho(); aparelho = a.Id; Atualizar(); }))), 4);
            var perfis = e.Perfis.Where(p => p.Aparelho == aparelho).ToList();
            Parte<Border>("CaixaDosModos").Visibility = perfis.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            Opcoes(Parte<StackPanel>("Modos"), "modo", perfis.Select(p => (p.Nome, p.Id == este.PerfilAtivo, (Action)(() => { GravarRascunho(); app.Usar(p); }))), 2);

            Parte<TextBlock>("Titulo").Text = este.Nome;
            Parte<TextBlock>("Subtitulo").Text = app.EmUso == este ? "Saída atual do Windows"
                : app.EmUso != null ? $"Fora de uso. Tocando agora: {app.EmUso.Nome}"
                : app.NomeDaSaida != "" ? $"Fora de uso. A saída atual não tem perfil: {app.NomeDaSaida}" : "Fora de uso";
            var ligado = Parte<ToggleButton>("Ligado");
            ligado.IsChecked = e.Ligado;
            ligado.Content = e.Ligado ? "Equalizador ligado" : "Equalizador desligado";
            var dica = e.Ligado ? 1 : 0.45;
            curva.Opacity = Parte<UIElement>("Bandas").Opacity = Parte<UIElement>("Volumes").Opacity = dica;
            Preencher();
        }

        /// <summary>Refaz os botões só quando a lista muda, para o foco do teclado não se perder.</summary>
        static void Opcoes(StackPanel painel, string grupo, IEnumerable<(string nome, bool escolhido, Action acao)> itens, double espaco)
        {
            var lista = itens.ToList();
            if (!painel.Children.Cast<RadioButton>().Select(b => (string)b.Content).SequenceEqual(lista.Select(i => i.nome)))
            {
                painel.Children.Clear();
                foreach (var item in lista)
                {
                    var b = new RadioButton { Content = item.nome, GroupName = grupo, MinWidth = 88, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, item.Equals(lista.Last()) ? 0 : espaco, 0) };
                    b.SetResourceReference(StyleProperty, "Opcao");
                    b.Click += (s, e) => ((Action)b.Tag)();
                    painel.Children.Add(b);
                }
            }
            for (var i = 0; i < lista.Count; i++)
            {
                var b = (RadioButton)painel.Children[i];
                b.Tag = lista[i].acao;
                b.IsChecked = lista[i].escolhido;
            }
        }

        static string Texto(double v) => (v > 0 ? "+" : v < 0 ? "−" : "") + Math.Abs(v).ToString(v == 0 ? "0" : "0.0", CultureInfo.GetCultureInfo("pt-BR"));

        void Preencher()
        {
            var p = Atual;
            preenchendo = true;
            for (var i = 0; i < bandas.Length; i++) { bandas[i].Value = p.Bandas[i]; valores[i].Text = Texto(p.Bandas[i]); }
            Parte<Slider>("Graves").Value = p.Graves; Parte<TextBlock>("TextoGraves").Text = Texto(p.Graves) + " dB";
            Parte<Slider>("Preamp").Value = p.Preamp; Parte<TextBlock>("TextoPreamp").Text = Texto(p.Preamp) + " dB";
            preenchendo = false;
            curva.Mostrar(app.Estado.Ligado ? p : null);

            var alerta = app.Estado.Ligado && Som.PodeDistorcer(p);
            var recado = Parte<TextBlock>("Recado");
            recado.Text = app.Erro ?? (!app.Estado.Ligado ? "Som original, sem equalização"
                : alerta ? $"Pico {Texto(Arredondar(Som.Pico(p) + p.Preamp))} dB acima do limite, pode distorcer" : "Sem risco relevante de distorção");
            recado.SetResourceReference(TextBlock.ForegroundProperty, app.Erro != null || alerta ? "Alerta" : "Suave");
            var corrigir = Parte<Button>("Corrigir");
            corrigir.Visibility = alerta && app.Erro == null ? Visibility.Visible : Visibility.Collapsed;
            corrigir.Content = $"Baixar pré-amp para {Texto(Som.PreampSeguro(p))} dB";
            Parte<Button>("Desfazer").IsEnabled = rascunho != null || app.Cofre.TemHistorico;
        }

        void PintarMoldura()
        {
            var alca = new WindowInteropHelper(this).Handle;
            int escuro = 1, cor = 0x100D0B; // #0B0D10 em BGR
            DwmSetWindowAttribute(alca, 20, ref escuro, 4);
            DwmSetWindowAttribute(alca, 35, ref cor, 4);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr janela, int atributo, ref int valor, int tamanho);
    }
}
