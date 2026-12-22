using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace SkyEqualizer
{
    /// <summary>O ícone perto do relógio e o menu dele.</summary>
    sealed class Bandeja : IDisposable
    {
        readonly App app;
        readonly Forms.NotifyIcon icone;
        Window? menu;
        DateTime fechou;

        public Bandeja(App app)
        {
            this.app = app;
            using (var s = App.Recurso("icone.ico")) icone = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize) };
            // O clique que fecha o menu também chega aqui; sem a espera ele abriria de novo.
            icone.MouseUp += (s, e) => { if ((DateTime.Now - fechou).TotalMilliseconds > 250) AbrirMenu(); };
            app.Atualizou += Atualizar;
            Atualizar();
            icone.Visible = true; // Depois do texto, para o Windows já registrar o ícone com ele.
        }

        void Atualizar()
        {
            var aparelho = app.EmUso;
            var texto = !app.Estado.Ligado ? "Sky Equalizer: desligado" : aparelho == null ? app.Atual == null ? "Sky Equalizer" : $"{app.Atual.NomeCurto}: som original" : $"{aparelho.Nome}: {app.Estado.Perfil(aparelho.PerfilAtivo).Nome}";
            icone.Text = texto.Length > 63 ? texto.Substring(0, 63) : texto;
        }

        /// <summary>O conteúdo do menu, com o aparelho em uso e os modos dele.</summary>
        internal FrameworkElement MontarMenu(out StackPanel modos)
        {
            var tela = (FrameworkElement)App.Xaml("bandeja.xaml");
            T Parte<T>(string nome) => (T)tela.FindName(nome);
            void Ao(string nome, Action acao) => Parte<Button>(nome).Click += (s, e) => { Fechar(); acao(); };

            var aparelho = app.EmUso;
            Parte<TextBlock>("Titulo").Text = app.Atual == null ? "Nenhum aparelho de som" : app.NomeDe(app.Atual);
            Parte<TextBlock>("Subtitulo").Text = app.Atual == null ? "" : aparelho != null ? "Saída atual do Windows" : "Saída atual, sem perfil";
            modos = Parte<StackPanel>("Modos");
            var perfis = app.Estado.Perfis.Where(p => p.Aparelho == aparelho?.Id).ToList();
            if (perfis.Count > 1)
                foreach (var p in perfis)
                {
                    var b = new RadioButton { Content = p.Nome, IsChecked = p.Id == aparelho!.PerfilAtivo, Padding = new Thickness(12, 0, 12, 0), HorizontalContentAlignment = HorizontalAlignment.Left };
                    b.SetResourceReference(FrameworkElement.StyleProperty, "Opcao");
                    b.SetResourceReference(Control.ForegroundProperty, "Texto");
                    b.Click += (s, e) => { Fechar(); app.Usar(p); };
                    modos.Children.Add(b);
                }
            else Parte<UIElement>("Fio").Visibility = Visibility.Collapsed;
            foreach (var saida in app.Ativas.Where(s => s.Id != app.Atual?.Id))
            {
                var b = new Button { Content = app.NomeDe(saida), Padding = new Thickness(12, 0, 12, 0), HorizontalContentAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.Normal };
                b.SetResourceReference(FrameworkElement.StyleProperty, "Botao");
                b.Click += (s, e) => { Fechar(); app.Trocar(saida); };
                Parte<StackPanel>("Saidas").Children.Add(b);
            }
            if (Parte<StackPanel>("Saidas").Children.Count == 0) Parte<UIElement>("Outros").Visibility = Visibility.Collapsed;
            Parte<Button>("Iniciar").Content = app.IniciaComWindows ? "Não iniciar com o Windows" : "Iniciar com o Windows";
            Ao("Iniciar", () => app.IniciaComWindows = !app.IniciaComWindows);
            Parte<Button>("Ligar").Content = app.Estado.Ligado ? "Desligar equalizador" : "Ligar equalizador";
            Ao("Ligar", app.LigarOuDesligar);
            Ao("Abrir", app.AbrirJanela);
            Ao("Sair", app.Sair);
            return tela;
        }

        void Fechar()
        {
            var aberto = menu;
            if (aberto == null) return;
            menu = null; // Fechar a janela também a desativa, o que chamaria isto de novo.
            fechou = DateTime.Now;
            aberto.Close();
        }

        void AbrirMenu()
        {
            Fechar();
            var janela = menu = new Window
            {
                Content = MontarMenu(out _), Title = "Menu do Sky Equalizer", FontFamily = App.Fonte, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight, Left = -10000, Top = -10000,
            };
            janela.Deactivated += (s, e) => Fechar();
            janela.KeyDown += (s, e) => { if (e.Key == Key.Escape) Fechar(); };
            janela.Loaded += (s, e) =>
            {
                // O cursor vem em pixels da tela; a janela usa unidades próprias.
                var escala = PresentationSource.FromVisual(janela)!.CompositionTarget.TransformFromDevice;
                var cursor = Forms.Cursor.Position;
                var area = Forms.Screen.FromPoint(cursor).WorkingArea;
                var c = escala.Transform(new Point(cursor.X, cursor.Y));
                Point a = escala.Transform(new Point(area.Left, area.Top)), z = escala.Transform(new Point(area.Right, area.Bottom));
                janela.Left = Math.Max(a.X + 8, Math.Min(c.X - janela.ActualWidth / 2, z.X - janela.ActualWidth - 8));
                janela.Top = Math.Max(a.Y + 8, Math.Min(c.Y - janela.ActualHeight, z.Y - janela.ActualHeight - 8));
            };
            janela.Show();
            janela.Activate();
        }

        public void Dispose() { app.Atualizou -= Atualizar; icone.Visible = false; icone.Dispose(); }
    }
}
