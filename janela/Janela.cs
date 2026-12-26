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
using Microsoft.Win32;

namespace SkyEqualizer
{
    class Janela : Window
    {
        static readonly string[] rotulos = { "62", "115", "250", "450", "750", "1,25k", "2,7k", "5,3k", "7,5k", "13k" };
        // x, y e raio das estrelas pequenas, no desenho de 920 de largura.
        static readonly double[,] estrelas = { { 436, 12, 1.1 }, { 492, 84, .9 }, { 505, 10, 1.3 }, { 664, 100, 1 }, { 380, 132, 1 }, { 442, 150, 1.2 }, { 352, 88, .9 }, { 700, 12, .9 }, { 812, 196, 1 }, { 250, 190, .9 }, { 150, 206, 1 }, { 520, 196, .9 }, { 660, 188, 1.1 } };

        readonly App app;
        readonly FrameworkElement tela;
        readonly Curva curva = new Curva();
        readonly LinhasDoSom linhas = new LinhasDoSom();
        readonly Slider[] bandas = new Slider[Som.Frequencias.Length];
        readonly TextBlock[] valores = new TextBlock[Som.Frequencias.Length];
        readonly DispatcherTimer gravar;
        /// <summary>A saída que a tela mostra. Nula quando o aparelho escolhido está desconectado.</summary>
        Saida? saida;
        string aparelho = "";
        string? saidaVista;
        /// <summary>O que uma saída sem perfil toca.</summary>
        static readonly Perfil original = new Perfil { Nome = "Som original" };
        /// <summary>Edição ainda não gravada. Fica aqui enquanto a pessoa arrasta.</summary>
        Perfil? rascunho;
        /// <summary>Amplificação ainda não gravada, em dB.</summary>
        double? amplificar;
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
                VoltarAoLugar();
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
            Parte<Grid>("LugarDaCurva").Children.Add(linhas);
            Parte<Grid>("LugarDaCurva").Children.Add(curva);
            for (var i = 0; i < bandas.Length; i++) CriarBanda(i);

            gravar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            gravar.Tick += (s, e) => GravarRascunho();
            Parte<Slider>("Graves").ValueChanged += (s, e) => Editar(p => p.Graves = Arredondar(e.NewValue), true);
            Parte<Slider>("Preamp").ValueChanged += (s, e) => Editar(p => p.Preamp = Arredondar(e.NewValue), false);
            Parte<Slider>("Amplificar").ValueChanged += (s, e) =>
            {
                if (preenchendo) return;
                amplificar = Arredondar(e.NewValue);
                gravar.Stop(); gravar.Start();
                Preencher();
            };
            Parte<ToggleButton>("Ligado").Click += (s, e) => { GravarRascunho(); app.LigarOuDesligar(); };
            Parte<Button>("Desfazer").Click += (s, e) => { GravarRascunho(); app.Desfazer(); };
            Parte<Button>("Corrigir").Click += (s, e) =>
            {
                GravarRascunho();
                if (FaltaApo) { app.AbrirSeletorDoApo(); return; }
                var id = Atual.Id;
                app.Mudar($"Corrigiu o pré-amp de {id}", x => Som.Proteger(x.Perfil(id)));
            };

            Parte<Button>("Novo").Click += (s, e) => EscolherNovo();
            Parte<ToggleButton>("Latencia").Click += (s, e) =>
            {
                GravarRascunho();
                var id = aparelho;
                app.Mudar("Mudou a baixa latência", x => { var a = x.Aparelho(id); a.BaixaLatencia = !a.BaixaLatencia; });
            };
            if (app.Atual == null) aparelho = app.Estado.Aparelhos.FirstOrDefault()?.Id ?? "";
            app.Atualizou += Atualizar;
            IsVisibleChanged += (s, e) => AcompanharSom();
            StateChanged += (s, e) => AcompanharSom();
            Closing += (s, e) => { GravarRascunho(); GuardarLugar(); };
            Closed += (s, e) => { app.Atualizou -= Atualizar; gravar.Stop(); linhas.Acompanhar(null, false); };
            Atualizar();
        }

        void AcompanharSom() => linhas.Acompanhar(app.Atual?.Id, IsVisible && WindowState != WindowState.Minimized);

        Aparelho? Este => app.Estado.Aparelhos.FirstOrDefault(a => a.Id == aparelho);
        Perfil Atual => rascunho ?? (Este == null ? original : app.Estado.Perfil(Este.PerfilAtivo));
        double Amplificacao => amplificar ?? Este?.Amplificar ?? 0;
        bool FaltaApo => saida != null && !app.TemApo(saida);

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
            if (rascunho == null && amplificar == null) return;
            var r = rascunho;
            var volume = amplificar;
            rascunho = null; amplificar = null;
            var id = aparelho;
            var nova = Este == null ? saida : null;
            var oQue = nova != null ? $"Criou um perfil para {nova.NomeCurto}" : r != null ? $"Editou {r.Id}" : $"Amplificou {id} para {Som.Porcento(volume!.Value)}";
            app.Mudar(oQue, e =>
            {
                var a = nova != null ? e.NovoAparelho(nova) : e.Aparelho(id);
                if (volume != null) a.Amplificar = volume.Value;
                if (r == null) return;
                var p = e.Perfil(nova != null ? a.PerfilAtivo : r.Id);
                p.Bandas = r.Bandas; p.Graves = r.Graves; p.Preamp = r.Preamp;
            });
        }

        void Atualizar()
        {
            // Quando a saída do Windows muda, a janela mostra o aparelho novo.
            if (app.Atual != null && app.Atual.Id != saidaVista)
            {
                saidaVista = app.Atual.Id;
                // Gravar avisa a tela de novo; por isso a saída vista já foi anotada.
                GravarRascunho();
                saida = app.Atual;
            }
            if (saida != null) saida = app.Ativas.FirstOrDefault(s => s.Id == saida.Id);
            if (saida != null) aparelho = app.Estado.Da(saida)?.Id ?? "";
            else saida = app.Ativas.FirstOrDefault(s => aparelho != "" && app.Estado.Da(s)?.Id == aparelho);
            if (saida == null && Este == null) { rascunho = null; amplificar = null; saida = app.Atual; aparelho = app.EmUso?.Id ?? app.Estado.Aparelhos.FirstOrDefault()?.Id ?? ""; }
            var e = app.Estado;
            var este = Este;

            var abas = app.Ativas.Select(s => (app.NomeDe(s), s.Id == saida?.Id, (Action)(() => { GravarRascunho(); app.Trocar(s); }), true)).ToList();
            var desligados = e.Aparelhos.Where(a => app.Ativas.All(s => e.Da(s) != a));
            abas.AddRange(desligados.Select(a => (a.Nome, saida == null && a == este, (Action)(() => { GravarRascunho(); saida = null; aparelho = a.Id; Atualizar(); }), false)));
            Opcoes(Parte<Panel>("Aparelhos"), "aparelho", abas, 4);
            var perfis = e.Perfis.Where(p => p.Aparelho == este?.Id).Select(p => (p.Nome, p.Id == este!.PerfilAtivo, (Action)(() => { GravarRascunho(); app.Usar(p); }), true)).ToList();
            if (este == null) perfis.Add((original.Nome, true, () => { }, true));
            Opcoes(Parte<Panel>("Modos"), "modo", perfis, 2);

            Parte<TextBlock>("Titulo").Text = este?.Nome ?? saida?.NomeCurto ?? "Nenhum aparelho de som";
            var latencia = Parte<ToggleButton>("Latencia");
            latencia.Visibility = saida != null && este != null && FoneBaseus.E(saida) ? Visibility.Visible : Visibility.Collapsed;
            latencia.IsChecked = este?.BaixaLatencia;
            Parte<TextBlock>("Subtitulo").Text = (saida == null ? "Desconectado" : saida.Id != app.Atual?.Id ? "Fora de uso"
                : "Saída atual do Windows" + (saida.DeChamada ? ", no modo de chamada: som de telefone" : ""))
                + (latencia.Visibility != Visibility.Visible || !este!.BaixaLatencia ? "" : app.FoneConfirmou == null ? ". Ligando a baixa latência"
                : app.FoneConfirmou == true ? ". Baixa latência confirmada pelo fone" : ". O fone não confirmou a baixa latência");
            AcompanharSom();
            var ligado = Parte<ToggleButton>("Ligado");
            ligado.IsChecked = e.Ligado;
            ligado.Content = e.Ligado ? "Equalizador ligado" : "Equalizador desligado";
            var dica = e.Ligado ? 1 : 0.45;
            curva.Opacity = Parte<UIElement>("Bandas").Opacity = Parte<UIElement>("Volumes").Opacity = dica;
            Preencher();
        }

        /// <summary>Refaz os botões só quando a lista muda, para o foco do teclado não se perder.</summary>
        static void Opcoes(Panel painel, string grupo, List<(string nome, bool escolhido, Action acao, bool conectado)> lista, double espaco)
        {
            if (!painel.Children.Cast<RadioButton>().Select(b => (string)b.Content).SequenceEqual(lista.Select(i => i.nome)))
            {
                painel.Children.Clear();
                foreach (var item in lista)
                {
                    var b = new RadioButton { Content = item.nome, GroupName = grupo, MinWidth = 88, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, espaco, 0) };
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
                b.Opacity = lista[i].conectado ? 1 : 0.55;
                b.ToolTip = lista[i].conectado ? null : "Desconectado";
            }
        }

        /// <summary>O menu do "+": um perfil novo com o som original ou igual a um que já existe.</summary>
        internal ContextMenu MenuDoNovo()
        {
            var menu = new ContextMenu();
            menu.SetResourceReference(StyleProperty, "Menu");
            void Item(string texto, string nome, Perfil de)
            {
                var item = new MenuItem { Header = texto };
                item.SetResourceReference(StyleProperty, "ItemDoMenu");
                item.Click += (s, e) => CriarPerfil(nome, de);
                menu.Items.Add(item);
            }
            Item("Novo perfil com o som original", "Meu perfil", new Perfil());
            foreach (var a in app.Estado.Aparelhos)
                foreach (var p in app.Estado.Perfis.Where(p => p.Aparelho == a.Id))
                    Item(p.Nome == a.Nome ? $"Igual a {p.Nome}" : $"Igual a {a.Nome}: {p.Nome}", p.Nome, p);
            return menu;
        }

        void EscolherNovo()
        {
            GravarRascunho();
            var menu = MenuDoNovo();
            menu.PlacementTarget = Parte<Button>("Novo");
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        void CriarPerfil(string nome, Perfil de)
        {
            var onde = saida;
            var id = aparelho;
            app.Mudar($"Criou o perfil {nome} para {Este?.Nome ?? onde?.NomeCurto}", e =>
            {
                var a = id != "" ? e.Aparelho(id) : e.NovoAparelho(onde!);
                a.PerfilAtivo = e.NovoPerfil(a, nome, de).Id;
            });
        }

        static string Texto(double v) => (v > 0 ? "+" : v < 0 ? "−" : "") + Math.Abs(v).ToString(v == 0 ? "0" : "0.0", CultureInfo.GetCultureInfo("pt-BR"));

        void Preencher()
        {
            var p = Atual;
            preenchendo = true;
            for (var i = 0; i < bandas.Length; i++) { bandas[i].Value = p.Bandas[i]; valores[i].Text = Texto(p.Bandas[i]); }
            Parte<Slider>("Graves").Value = p.Graves; Parte<TextBlock>("TextoGraves").Text = Texto(p.Graves) + " dB";
            Parte<Slider>("Preamp").Value = p.Preamp; Parte<TextBlock>("TextoPreamp").Text = Texto(p.Preamp) + " dB";
            Parte<Slider>("Amplificar").Value = Amplificacao; Parte<TextBlock>("TextoAmplificar").Text = Som.Porcento(Amplificacao);
            preenchendo = false;
            curva.Mostrar(app.Estado.Ligado ? p : null);

            var falta = app.Estado.Ligado && FaltaApo;
            var alerta = app.Estado.Ligado && !falta && Som.PodeDistorcer(p);
            var alto = app.Estado.Ligado && !falta && Amplificacao > 0 && Som.PodeDistorcer(p, Amplificacao);
            var recado = Parte<TextBlock>("Recado");
            recado.Text = app.Erro ?? (!app.Estado.Ligado ? "Som original, sem equalização"
                : falta ? "O Equalizer APO não está ligado neste aparelho, então o perfil não muda o som"
                : alto ? $"Amplificado para {Som.Porcento(Amplificacao)}. Se o som distorcer, baixe um pouco"
                : alerta ? $"Pico {Texto(Arredondar(Som.Pico(p) + p.Preamp))} dB acima do limite, pode distorcer" : "Sem risco relevante de distorção");
            recado.SetResourceReference(TextBlock.ForegroundProperty, app.Erro != null || alerta || alto || falta ? "Alerta" : "Suave");
            var corrigir = Parte<Button>("Corrigir");
            corrigir.Visibility = (alerta || falta) && app.Erro == null ? Visibility.Visible : Visibility.Collapsed;
            corrigir.Content = falta ? "Ligar neste aparelho" : $"Baixar pré-amp para {Texto(Som.PreampSeguro(p))} dB";
            Parte<Button>("Novo").IsEnabled = Este != null || saida != null;
            Parte<Button>("Desfazer").IsEnabled = rascunho != null || amplificar != null || app.Cofre.TemHistorico;
        }

#if TESTE
        const string ChaveDoLugar = @"Software\Sky Equalizer\Teste";
#else
        const string ChaveDoLugar = @"Software\Sky Equalizer";
#endif

        // Em pixels da tela: as medidas do WPF mudam de monitor para monitor quando a escala é diferente.
        void GuardarLugar()
        {
            if (WindowState != WindowState.Normal || !GetWindowRect(new WindowInteropHelper(this).Handle, out var r)) return;
            using var k = Registry.CurrentUser.CreateSubKey(ChaveDoLugar);
            k.SetValue("Janela", $"{r.Esquerda} {r.Topo} {r.Direita} {r.Base}");
        }

        /// <summary>Abre no monitor em que foi fechada, se ele ainda estiver ligado.</summary>
        void VoltarAoLugar()
        {
            using var k = Registry.CurrentUser.OpenSubKey(ChaveDoLugar);
            var v = (k?.GetValue("Janela") as string ?? "").Split(' ').Select(t => int.TryParse(t, out var n) ? n : int.MinValue).ToArray();
            if (v.Length != 4 || v.Contains(int.MinValue)) return;
            var barra = System.Drawing.Rectangle.FromLTRB(v[0], v[1], v[2], v[1] + 30);
            if (barra.Width < 200 || !System.Windows.Forms.Screen.AllScreens.Any(t => { var visivel = System.Drawing.Rectangle.Intersect(t.WorkingArea, barra); return visivel.Width >= 200 && visivel.Height >= 20; })) return;
            var alca = new WindowInteropHelper(this).Handle;
            // Primeiro muda de monitor, o que ajusta a escala; só então o tamanho vale.
            SetWindowPos(alca, IntPtr.Zero, v[0], v[1], 0, 0, SemTamanho | SemOrdem | SemFoco);
            SetWindowPos(alca, IntPtr.Zero, v[0], v[1], v[2] - v[0], v[3] - v[1], SemOrdem | SemFoco);
        }

        const int SemTamanho = 1, SemOrdem = 4, SemFoco = 0x10;
        [StructLayout(LayoutKind.Sequential)] struct Borda { public int Esquerda, Topo, Direita, Base; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr janela, out Borda borda);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr janela, IntPtr depoisDe, int x, int y, int largura, int altura, int opcoes);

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
