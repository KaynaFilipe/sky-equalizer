#if TESTE
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SkyEqualizer
{
    /// <summary>Usa a tela fora da área visível, com uma cópia dos perfis (SKY_PASTA e SKY_APO), confere e fotografa.</summary>
    static class TesteDaTela
    {
        static readonly StringBuilder relato = new StringBuilder();

        public static async void Rodar(App app, string pasta)
        {
            Directory.CreateDirectory(pasta);
            var falhas = 0;
            void Conferir(string oQue, bool certo) { relato.AppendLine((certo ? "ok    " : "FALHA ") + oQue); if (!certo) falhas++; }
            try
            {
                if (Environment.GetEnvironmentVariable("SKY_PASTA") == null || Environment.GetEnvironmentVariable("SKY_APO") == null) throw new Exception("O teste só roda com SKY_PASTA e SKY_APO.");
                relato.AppendLine("Saída padrão lida do Windows: " + app.NomeDaSaida);
                app.FingirSaida("Caixas (High Definition Audio)");
                var janela = new Janela(app) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                janela.Show();
                var tela = (FrameworkElement)janela.Content;
                T Parte<T>(string nome) => (T)tela.FindName(nome);
                string Titulo() => Parte<TextBlock>("Titulo").Text;
                Perfil NoDisco(string id) => app.Cofre.Ler().Perfil(id);
                await Task.Delay(300);
                Conferir("abre no aparelho em uso", Titulo() == "Panasonic" && Parte<TextBlock>("Subtitulo").Text == "Saída atual do Windows");
                Conferir("mostra os três modos", Parte<StackPanel>("Modos").Children.Count == 3);
                Conferir("avisa da distorção", Parte<Button>("Corrigir").Visibility == Visibility.Visible);
                Foto(tela, pasta, "1-panasonic");

                Clicar(Parte<StackPanel>("Modos").Children[0]);
                Conferir("troca o modo e grava", app.Cofre.Ler().Aparelho("panasonic").PerfilAtivo == "panasonic-jogo");
                Clicar(Parte<Button>("Desfazer"));
                Conferir("desfaz o modo", app.Cofre.Ler().Aparelho("panasonic").PerfilAtivo == "panasonic-filmes");
                Clicar(Parte<Button>("Corrigir"));
                Conferir("corrige o pré-amp", NoDisco("panasonic-filmes").Preamp == -3.5 && Parte<Button>("Corrigir").Visibility == Visibility.Collapsed);
                Clicar(Parte<Button>("Desfazer"));

                app.FingirSaida("Headphones (Baseus Bass BC1)");
                Conferir("acompanha a saída do Windows", Titulo() == "Baseus BC1" && Parte<Border>("CaixaDosModos").Visibility == Visibility.Collapsed);
                await Task.Delay(100);
                Foto(tela, pasta, "2-bc1");

                var antes = Json.Escrever(app.Cofre.Ler());
                var primeira = ((Grid)Parte<UniformGrid>("Bandas").Children[0]).Children.OfType<Slider>().Single();
                primeira.Value = 5; primeira.Value = 6;
                Conferir("espera antes de gravar", Json.Escrever(app.Cofre.Ler()) == antes);
                await Task.Delay(800);
                var p = NoDisco("baseus-bc1");
                Conferir("grava a banda e protege o volume", p.Bandas[0] == 6 && p.Preamp < -7 && !Som.PodeDistorcer(p));
                Foto(tela, pasta, "3-editado");
                Clicar(Parte<Button>("Desfazer"));
                Conferir("um desfazer volta a edição inteira", Json.Escrever(app.Cofre.Ler()) == antes && primeira.Value == 2);

                new Cofre(app.Cofre.Pasta, app.Cofre.PastaApo).Mudar("Claude", "teste", e => e.Perfil("baseus-bc1").Graves = 4);
                await Task.Delay(800);
                Conferir("mostra a mudança feita por fora", Parte<Slider>("Graves").Value == 4);
                Clicar(Parte<Button>("Desfazer"));

                Clicar(Parte<ToggleButton>("Ligado"));
                Conferir("desliga", !app.Cofre.Ler().Ligado && Som.SoLinhasDeSom(File.ReadAllText(Path.Combine(app.Cofre.PastaApo, "config.txt"))).Count == 0);
                await Task.Delay(100);
                Foto(tela, pasta, "4-desligado");
                Clicar(Parte<ToggleButton>("Ligado"));
                Conferir("liga de novo", app.Cofre.Ler().Ligado);

                janela.Width = 830; janela.Height = 630;
                await Task.Delay(200);
                Foto(tela, pasta, "5-pequena");
                app.FingirSaida("LG ULTRAGEAR (NVIDIA High Definition Audio)");
                Conferir("saída sem perfil", Parte<TextBlock>("Subtitulo").Text.Contains("não tem perfil"));
                janela.Close();

                app.FingirSaida("Caixas (High Definition Audio)");
                var menu = app.BandejaDeTeste.MontarMenu(out var modos);
                menu.Measure(new Size(400, 1000)); menu.Arrange(new Rect(menu.DesiredSize));
                Conferir("menu com os modos", modos.Children.Count == 3);
                Foto(menu, pasta, "6-bandeja");
            }
            catch (Exception e) { falhas++; relato.AppendLine("ERRO " + e); }
            relato.AppendLine(falhas == 0 ? "TUDO CERTO" : $"{falhas} FALHA(S)");
            File.WriteAllText(Path.Combine(pasta, "relato.txt"), relato.ToString());
            app.Shutdown(falhas);
        }

        static void Clicar(UIElement e)
        {
            if (e is RadioButton r) r.IsChecked = true;
            e.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        static void Foto(FrameworkElement e, string pasta, string nome)
        {
            e.UpdateLayout();
            var foto = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth), (int)Math.Ceiling(e.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            foto.Render(e);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(foto));
            using var arquivo = File.Create(Path.Combine(pasta, nome + ".png"));
            png.Save(arquivo);
        }
    }
}
#endif
