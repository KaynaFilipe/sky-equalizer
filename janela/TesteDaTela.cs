#if TESTE
using System;
using System.Collections.Generic;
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
    /// <summary>Saídas de mentira, com os nomes que o Windows daria.</summary>
    sealed class SaidasFalsas : ISaidas
    {
        public event Action? Mudou;
        public List<Saida> Lista = new[] { "LG ULTRAGEAR (NVIDIA High Definition Audio)", "Headset (Baseus Bass BC1 Hands-Free)", "Caixas  (High Definition Audio Device)", "24G50F (NVIDIA High Definition Audio)", "Headphones (Baseus Bass BC1)" }
            .Select(n => new Saida(n, n)).ToList();
        public string Atual = "Caixas  (High Definition Audio Device)";
        public List<Saida> Ativas() => Lista;
        public string Padrao() => Atual;
        public void Usar(Saida s) => Atual = s.Id;
        public bool TemApo(Saida s) => !s.Nome.StartsWith("LG");
        /// <summary>Como se a pessoa trocasse a saída no próprio Windows.</summary>
        public void TrocarPorFora(string nome) { Atual = nome; Mudou?.Invoke(); }
        public void Dispose() { }
    }

    /// <summary>Um fone de mentira na porta serial, com as respostas medidas no fone real.</summary>
    sealed class FoneFalso : MemoryStream
    {
        public bool Ligado, Mudo;
        public readonly List<string> Pedidos = new List<string>();
        readonly Queue<byte> resposta = new Queue<byte>(new byte[] { 0xAA, 0x02, 0x64, 0x00, 0x64, 0x01 });
        public override void Write(byte[] b, int i, int n)
        {
            Pedidos.Add(BitConverter.ToString(b, i, n));
            if (Mudo) return;
            if (n == 3) { Ligado = b[i + 2] == 1; foreach (var x in new byte[] { 0xAA, 0x24, 0x01 }) resposta.Enqueue(x); }
            foreach (var x in new byte[] { 0xAA, 0x23, (byte)(Ligado ? 1 : 0) }) resposta.Enqueue(x);
        }
        // Um byte por vez, para testar resposta partida.
        public override int Read(byte[] b, int i, int n) { if (resposta.Count == 0) throw new TimeoutException(); b[i] = resposta.Dequeue(); return 1; }
    }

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
                relato.AppendLine("Saídas lidas do Windows: " + string.Join(", ", app.Ativas.Select(x => x.Nome)));
                var fone = new FoneFalso();
                Conferir("fone: liga e confirma", FoneBaseus.Conversar(fone, true, 200) && fone.Ligado && fone.Pedidos.SequenceEqual(new[] { "BA-23", "BA-24-01" }));
                Conferir("fone: já ligado, só consulta", FoneBaseus.Conversar(fone, true, 200) && fone.Pedidos.Count == 3);
                Conferir("fone: desliga e confirma", FoneBaseus.Conversar(fone, false, 200) && !fone.Ligado && fone.Pedidos.Last() == "BA-24-00");
                var mudo = new FoneFalso { Mudo = true };
                Conferir("fone: sem resposta, não envia mais nada", !FoneBaseus.Conversar(mudo, true, 200) && mudo.Pedidos.SequenceEqual(new[] { "BA-23" }));
                Conferir("nome para o APO sem o número do Windows", new Saida("", "Caixas  (3- High Definition Audio Device)").Palavras == "Caixas High Definition Audio Device");
                var espectro = new Espectro();
                Conferir("linhas: silêncio não desenha", espectro.Medir(48000).All(a => a == 0));
                for (var i = 0; i < 4096; i++) espectro.Somar((float)(0.05 * Math.Sin(2 * Math.PI * 1250 * i / 48000)));
                var alturas = espectro.Medir(48000);
                var maior = Array.IndexOf(alturas, alturas.Max());
                Conferir("linhas: 1250 Hz sobe em cima da banda de 1250 Hz", maior >= 20 && maior <= 23 && alturas[0] < 0.1 && alturas[39] < 0.1);
                var pedidos = new List<bool>();
                app.AjustarFone = ligar => { pedidos.Add(ligar); return true; };
                var falsas = new SaidasFalsas();
                app.TrocarSaidas(falsas);
                var janela = new Janela(app) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                janela.Show();
                var tela = (FrameworkElement)janela.Content;
                T Parte<T>(string nome) => (T)tela.FindName(nome);
                RadioButton Aba(string nome) => Parte<Panel>("Aparelhos").Children.Cast<RadioButton>().Single(b => (string)b.Content == nome);
                string Titulo() => Parte<TextBlock>("Titulo").Text;
                Perfil NoDisco(string id) => app.Cofre.Ler().Perfil(id);
                await Task.Delay(300);
                Conferir("abre no aparelho em uso", Titulo() == "Panasonic" && Parte<TextBlock>("Subtitulo").Text == "Saída atual do Windows");
                Conferir("lista todas as saídas do Windows", Parte<Panel>("Aparelhos").Children.Cast<RadioButton>().Select(b => (string)b.Content).SequenceEqual(new[] { "Baseus BC1", "Caixinhas 24G50F", "Panasonic", "LG ULTRAGEAR", "Baseus Bass BC1 Hands-Free" }));
                Conferir("mostra os três modos", Parte<Panel>("Modos").Children.Count == 3);
                Conferir("avisa da distorção", Parte<Button>("Corrigir").Visibility == Visibility.Visible);
                Foto(tela, pasta, "1-panasonic");

                Clicar(Parte<Panel>("Modos").Children[0]);
                Conferir("troca o modo e grava", app.Cofre.Ler().Aparelho("panasonic").PerfilAtivo == "panasonic-jogo");
                Clicar(Parte<Button>("Desfazer"));
                Conferir("desfaz o modo", app.Cofre.Ler().Aparelho("panasonic").PerfilAtivo == "panasonic-filmes");
                Clicar(Parte<Button>("Corrigir"));
                Conferir("corrige o pré-amp", NoDisco("panasonic-filmes").Preamp == -3.5 && Parte<Button>("Corrigir").Visibility == Visibility.Collapsed);
                Clicar(Parte<Button>("Desfazer"));

                Clicar(Aba("Caixinhas 24G50F"));
                Conferir("escolher o aparelho troca a saída do Windows", falsas.Atual.StartsWith("24G50F") && Titulo() == "Caixinhas 24G50F" && Aba("Caixinhas 24G50F").IsChecked == true);
                falsas.TrocarPorFora("Headphones (Baseus Bass BC1)");
                Conferir("acompanha a troca feita no Windows", Titulo() == "Baseus BC1" && Aba("Baseus BC1").IsChecked == true);

                Conferir("não mexe no fone sem pedido", pedidos.Count == 0 && Parte<UIElement>("Latencia").Visibility == Visibility.Visible);
                Clicar(Parte<ToggleButton>("Latencia"));
                await Task.Delay(300);
                Conferir("liga a baixa latência", pedidos.SequenceEqual(new[] { true }) && Parte<TextBlock>("Subtitulo").Text.Contains("confirmada pelo fone"));
                var bc1 = falsas.Lista.Single(x => x.Nome.StartsWith("Headphones"));
                falsas.Lista.Remove(bc1); falsas.TrocarPorFora("24G50F (NVIDIA High Definition Audio)");
                falsas.Lista.Add(bc1); falsas.TrocarPorFora(bc1.Nome);
                await Task.Delay(300);
                Conferir("religa quando o fone reconecta", pedidos.SequenceEqual(new[] { true, true }));
                await Task.Delay(100);
                Foto(tela, pasta, "2-bc1");
                var linhas = Parte<Grid>("LugarDaCurva").Children.OfType<LinhasDoSom>().Single();
                for (var i = 0; i < 12; i++) linhas.Mover(Enumerable.Range(0, Espectro.Linhas).Select(l => 0.75 - l * 0.012 + 0.16 * Math.Sin(l * 1.9)).ToArray());
                Foto(tela, pasta, "2-bc1-tocando");
                for (var i = 0; i < 60; i++) linhas.Mover(null);
                Clicar(Parte<ToggleButton>("Latencia"));
                await Task.Delay(300);
                Conferir("desliga a baixa latência", pedidos.SequenceEqual(new[] { true, true, false }));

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

                string SomDoBc1() => File.ReadAllText(Path.Combine(app.Cofre.PastaApo, "sky-baseus-bc1.txt"));
                Conferir("amplificar começa em 100%", Parte<TextBlock>("TextoAmplificar").Text == "100%" && SomDoBc1().Contains("Preamp: -4.8 dB"));
                Parte<Slider>("Amplificar").Value = 6;
                await Task.Delay(800);
                Conferir("amplifica só este aparelho", app.Cofre.Ler().Aparelhos.Select(a => a.Amplificar).SequenceEqual(new[] { 6.0, 0, 0 }) && SomDoBc1().Contains("Preamp: 1.2 dB") && NoDisco("baseus-bc1").Preamp == -4.8);
                Conferir("mostra 200% e avisa que pode distorcer", Parte<TextBlock>("TextoAmplificar").Text == "200%" && Parte<TextBlock>("Recado").Text.StartsWith("Amplificado para 200%"));
                await Task.Delay(100);
                Foto(tela, pasta, "3-amplificado");
                Parte<Slider>("Amplificar").Value = 99;
                await Task.Delay(800);
                Conferir("amplifica até 1000%", Parte<TextBlock>("TextoAmplificar").Text == "1000%" && SomDoBc1().Contains("Preamp: 15.2 dB"));
                Foto(tela, pasta, "3-amplificado-1000");
                Parte<Slider>("Amplificar").Value = 9;
                Clicar(Aba("Panasonic"));
                Conferir("trocar de aparelho guarda a amplificação no certo", app.Cofre.Ler().Aparelhos.Select(a => a.Amplificar).SequenceEqual(new[] { 9.0, 0, 0 }) && Parte<TextBlock>("TextoAmplificar").Text == "100%");
                Clicar(Aba("Baseus BC1"));
                Clicar(Parte<Button>("Desfazer")); Clicar(Parte<Button>("Desfazer")); Clicar(Parte<Button>("Desfazer"));
                Conferir("desfaz a amplificação", Json.Escrever(app.Cofre.Ler()) == antes && Parte<Slider>("Amplificar").Value == 0);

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
                janela.Width = 936; janela.Height = 719;

                antes = Json.Escrever(app.Cofre.Ler());
                Clicar(Aba("LG ULTRAGEAR"));
                Conferir("saída nova começa com o som original", Titulo() == "LG ULTRAGEAR" && Json.Escrever(app.Cofre.Ler()) == antes && primeira.Value == 0);
                Conferir("avisa quando o APO não está no aparelho", Parte<TextBlock>("Recado").Text.Contains("não está ligado neste aparelho"));
                await Task.Delay(100);
                Foto(tela, pasta, "6-sem-perfil");
                primeira.Value = 3;
                await Task.Delay(800);
                var lg = app.Cofre.Ler().Aparelhos.Last();
                Conferir("mexer cria o perfil do aparelho", lg.Id == "lg-ultragear" && lg.Saida == "LG ULTRAGEAR NVIDIA High Definition Audio" && NoDisco(lg.PerfilAtivo).Bandas[0] == 3);
                Clicar(Parte<Button>("Desfazer"));
                Conferir("desfazer tira o aparelho criado", Json.Escrever(app.Cofre.Ler()) == antes && Titulo() == "LG ULTRAGEAR");
                Parte<Slider>("Amplificar").Value = 3;
                await Task.Delay(800);
                lg = app.Cofre.Ler().Aparelhos.Last();
                Conferir("amplificar uma saída nova cria o aparelho dela", lg.Id == "lg-ultragear" && lg.Amplificar == 3 && NoDisco(lg.PerfilAtivo).Bandas.All(b => b == 0));
                Clicar(Parte<Button>("Desfazer"));
                janela.MenuDoNovo().Items.Cast<MenuItem>().Single(x => (string)x.Header == "Igual a Panasonic: Jogo").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                lg = app.Cofre.Ler().Aparelhos.Last();
                Conferir("copia um perfil para o aparelho", lg.Id == "lg-ultragear" && NoDisco(lg.PerfilAtivo).Nome == "Jogo" && NoDisco(lg.PerfilAtivo).Bandas.SequenceEqual(NoDisco("panasonic-jogo").Bandas));
                Clicar(Parte<Button>("Desfazer"));

                falsas.Lista.Remove(bc1);
                falsas.TrocarPorFora("24G50F (NVIDIA High Definition Audio)");
                Clicar(Aba("Baseus BC1"));
                Conferir("aparelho desconectado só mostra o perfil", Parte<TextBlock>("Subtitulo").Text == "Desconectado" && falsas.Atual.StartsWith("24G50F"));
                await Task.Delay(100);
                Foto(tela, pasta, "7-desconectado");
                janela.Close();

                falsas.TrocarPorFora("Caixas  (High Definition Audio Device)");
                var menu = app.BandejaDeTeste.MontarMenu(out var modos);
                menu.Measure(new Size(400, 1000)); menu.Arrange(new Rect(menu.DesiredSize));
                Conferir("menu com os modos", modos.Children.Count == 3);
                Foto(menu, pasta, "8-bandeja");

                // Quem acabou de instalar: nenhum aparelho registrado.
                app.Mudar("teste", e => { e.Aparelhos.Clear(); e.Perfis.Clear(); });
                janela = new Janela(app) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                janela.Show();
                tela = (FrameworkElement)janela.Content;
                await Task.Delay(300);
                Conferir("primeiro uso: mostra a saída do Windows com o som original", Titulo() == "High Definition Audio Device" && Parte<Panel>("Aparelhos").Children.Count == falsas.Lista.Count && app.Erro == null);
                Foto(tela, pasta, "9-primeiro-uso");
                Clicar(Aba("24G50F"));
                ((Grid)Parte<UniformGrid>("Bandas").Children[0]).Children.OfType<Slider>().Single().Value = 2;
                await Task.Delay(800);
                Conferir("primeiro uso: mexer cria o primeiro aparelho", app.Cofre.Ler().Aparelhos.Single().Id == "24g50f" && app.Cofre.Ler().Perfis.Single().Bandas[0] == 2);
                janela.Close();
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
