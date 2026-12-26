using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SkyEqualizer
{
    /// <summary>Liga as partes: perfis, saída do Windows, janela e bandeja.</summary>
    class App : Application
    {
        public readonly Cofre Cofre = new Cofre(Environment.GetEnvironmentVariable("SKY_PASTA"), Environment.GetEnvironmentVariable("SKY_APO"));
        public Estado Estado = new Estado();
        /// <summary>As saídas ligadas ao Windows agora.</summary>
        public List<Saida> Ativas = new List<Saida>();
        /// <summary>A saída padrão do Windows.</summary>
        public Saida? Atual;
        /// <summary>Os perfis ou a saída mudaram, por aqui ou pelo Claude.</summary>
        public event Action? Atualizou;

#if TESTE
        const string NomeDoSinal = "SkyEqualizer.Teste";
        internal Bandeja BandejaDeTeste => bandeja!;
        internal void TrocarSaidas(ISaidas outras) { saidas?.Dispose(); saidas = outras; saidas.Mudou += Reler; Reler(); }
#else
        const string NomeDoSinal = "SkyEqualizer.Abrir";
#endif

        readonly DispatcherTimer espera;
        ISaidas? saidas;
        FileSystemWatcher? vigia;
        Bandeja? bandeja;
        Janela? janela;

        App()
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            espera.Tick += (s, e) => { espera.Stop(); Reler(); };
        }

        [STAThread]
        static void Main(string[] args)
        {
            using var sinal = new EventWaitHandle(false, EventResetMode.AutoReset, NomeDoSinal, out var primeiro);
            if (!primeiro) { sinal.Set(); return; }
            // Sem placa de vídeo: a tela é parada, e o app gasta menos memória e não disputa com o jogo.
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            var app = new App();
            app.Resources.MergedDictionaries.Add((ResourceDictionary)Xaml("estilo.xaml"));
            var registro = ThreadPool.RegisterWaitForSingleObject(sinal, (s, t) => app.Dispatcher.BeginInvoke(new Action(app.AbrirJanela)), null, -1, false);
#if TESTE
            app.Startup += (s, e) => { app.Comecar(false); TesteDaTela.Rodar(app, args[0]); };
#else
            app.Startup += (s, e) => app.Comecar(!args.Contains("--bandeja"));
#endif
            app.Run();
            registro.Unregister(null);
        }

        public static object Xaml(string nome)
        {
            using var s = Recurso(nome);
            return XamlReader.Load(s);
        }

        public static Stream Recurso(string nome) => Assembly.GetExecutingAssembly().GetManifestResourceStream(nome)!;

        void Comecar(bool abrir)
        {
            try
            {
                if (!Cofre.Existe)
                {
                    if (!PrimeiroUso()) { Shutdown(); return; }
                }
                Estado = Cofre.Ler();
            }
            catch (Exception e) when (e is Aviso || e is IOException || e is UnauthorizedAccessException)
            {
                MessageBox.Show(e.Message, "Sky Equalizer");
                Shutdown();
                return;
            }
            try
            {
                saidas = new SaidasDoWindows();
                saidas.Mudou += RelerEmBreve;
            }
            catch (System.Runtime.InteropServices.COMException) { saidas = null; }
            // O Claude muda os perfis pelo comando; a tela acompanha.
            vigia = new FileSystemWatcher(Cofre.Pasta, "perfis.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            vigia.Changed += (s, e) => RelerEmBreve();
            vigia.Created += (s, e) => RelerEmBreve();
            vigia.Renamed += (s, e) => RelerEmBreve();
            vigia.EnableRaisingEvents = true;
            Reler();
            bandeja = new Bandeja(this);
            if (abrir) AbrirJanela();
        }

        /// <summary>Prepara os perfis. Só pergunta quando algo do Equalizer APO seria trocado.</summary>
        bool PrimeiroUso()
        {
            if (!Cofre.TemApo)
            {
                var abrir = MessageBox.Show("O Sky Equalizer precisa do Equalizer APO, um programa gratuito que aplica o som no Windows.\n\nInstale, marque os seus aparelhos de som, reinicie o computador e abra o Sky Equalizer de novo.\n\nAbrir a página do Equalizer APO agora?", "Sky Equalizer", MessageBoxButton.YesNo);
                if (abrir == MessageBoxResult.Yes) Process.Start(new ProcessStartInfo(Cofre.SiteDoApo) { UseShellExecute = true });
                return false;
            }
            try { Cofre.Importar(); }
            catch (NaoImportavel n)
            {
                var trocar = MessageBox.Show(n.Message + "\n\nPosso começar com o som original? O ajuste atual do Equalizer APO deixa de valer, mas uma cópia fica em \"" + Path.Combine(Cofre.Pasta, "backup") + "\".", "Sky Equalizer", MessageBoxButton.OKCancel);
                if (trocar != MessageBoxResult.OK) return false;
                Cofre.Importar(doZero: true);
            }
            return true;
        }

        /// <summary>O aparelho em uso, ou nulo quando a saída não tem perfil.</summary>
        public Aparelho? EmUso => Estado.Da(Atual);

        /// <summary>O nome que a pessoa conhece.</summary>
        public string NomeDe(Saida s) => Estado.Da(s)?.Nome ?? s.NomeCurto;

        public bool TemApo(Saida s) => saidas?.TemApo(s) ?? true;

        public string? Erro { get; private set; }

        void Reler()
        {
            Tentar(() => Estado = Cofre.Ler());
            LerSaidas();
            Atualizou?.Invoke();
        }

        void LerSaidas()
        {
            if (saidas == null) return;
            // Os aparelhos que já têm perfil vêm primeiro, sempre na mesma ordem.
            Ativas = saidas.Ativas().OrderBy(s => { var i = Estado.Aparelhos.FindIndex(a => a == Estado.Da(s)); return i < 0 ? int.MaxValue : i; }).ThenBy(s => s.DeChamada).ThenBy(s => s.Nome).ToList();
            var padrao = saidas.Padrao();
            Atual = Ativas.FirstOrDefault(s => s.Id == padrao);
            CuidarDoFone();
        }

        /// <summary>O Windows e o Claude avisam várias vezes seguidas; basta ler uma.</summary>
        void RelerEmBreve() => Dispatcher.BeginInvoke(new Action(() => { espera.Stop(); espera.Start(); }));

        /// <summary>Faz o Windows tocar por esta saída.</summary>
        public void Trocar(Saida s)
        {
            Tentar(() => { if (s.Id != Atual?.Id) saidas?.Usar(s); });
            LerSaidas();
            Atualizou?.Invoke();
        }

        /// <summary>Envia o pedido ao fone e diz se ele confirmou.</summary>
        internal Func<bool, bool> AjustarFone = FoneBaseus.Ajustar;
        /// <summary>O que o fone confirmou: nulo enquanto espera, falso quando não respondeu.</summary>
        public bool? FoneConfirmou { get; private set; }
        readonly SemaphoreSlim vezDoFone = new SemaphoreSlim(1);
        bool? pedidoAoFone;
        int conexao;

        /// <summary>Pede o modo escolhido quando o fone conecta ou quando a escolha muda.</summary>
        async void CuidarDoFone()
        {
            var fone = Ativas.FirstOrDefault(FoneBaseus.E);
            var querLigado = fone == null ? null : Estado.Da(fone)?.BaixaLatencia;
            if (querLigado == pedidoAoFone) return;
            // Quem nunca ligou o modo aqui pode ter ligado pelo celular: nesse caso o app não mexe.
            var mexer = querLigado == true || querLigado == false && pedidoAoFone == true;
            pedidoAoFone = querLigado;
            FoneConfirmou = null;
            var esta = ++conexao;
            if (!mexer) return;
            // Logo depois de conectar, a porta do fone ainda pode não responder.
            for (var vez = 0; vez < 4 && esta == conexao; vez++)
            {
                if (vez > 0) await Task.Delay(3000);
                await vezDoFone.WaitAsync();
                var certo = false;
                try { if (esta == conexao) certo = await Task.Run(() => AjustarFone(querLigado!.Value)); }
                finally { vezDoFone.Release(); }
                if (esta != conexao) return;
                FoneConfirmou = certo;
                if (certo) break;
            }
            if (esta == conexao) Atualizou?.Invoke();
        }

        /// <summary>Abre o programa do Equalizer APO que liga o equalizador em cada aparelho. Quem confirma é a pessoa.</summary>
        public void AbrirSeletorDoApo()
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(Cofre.PastaApo)!, "DeviceSelector.exe")) { UseShellExecute = true }); Erro = null; }
            catch (System.ComponentModel.Win32Exception) { Erro = "O seletor de aparelhos do Equalizer APO não abriu"; }
            Atualizou?.Invoke();
        }

        const string ChaveDoInicio = @"Software\Microsoft\Windows\CurrentVersion\Run", NomeNoInicio = "Sky Equalizer";

        public bool IniciaComWindows
        {
            get { using var k = Registry.CurrentUser.OpenSubKey(ChaveDoInicio); return k?.GetValue(NomeNoInicio) != null; }
            set
            {
                using var k = Registry.CurrentUser.CreateSubKey(ChaveDoInicio);
                if (value) k.SetValue(NomeNoInicio, $"\"{Assembly.GetExecutingAssembly().Location}\" --bandeja"); else k.DeleteValue(NomeNoInicio, false);
            }
        }

        /// <summary>Faz uma mudança pedida na tela e mostra o erro, se houver.</summary>
        public void Mudar(string oQue, Action<Estado> mudanca)
        {
            Tentar(() => Estado = Cofre.Mudar("Você", oQue, mudanca));
            CuidarDoFone();
            Atualizou?.Invoke();
        }

        public void Usar(Perfil p) => Mudar($"Ativou {p.Id}", e => e.Aparelho(p.Aparelho).PerfilAtivo = p.Id);

        public void LigarOuDesligar() => Mudar(Estado.Ligado ? "Desligou o equalizador" : "Ligou o equalizador", e => e.Ligado = !e.Ligado);

        public void Desfazer() { Tentar(() => { Cofre.Desfazer(); Estado = Cofre.Ler(); }); CuidarDoFone(); Atualizou?.Invoke(); }

        void Tentar(Action acao)
        {
            try { acao(); Erro = null; }
            catch (Exception e) when (e is Aviso || e is IOException || e is UnauthorizedAccessException) { Erro = e.Message; }
        }

        public void AbrirJanela()
        {
            if (janela == null)
            {
                janela = new Janela(this);
                // Fechar libera a janela inteira; só a bandeja continua.
                janela.Closed += (s, e) => { janela = null; Dispatcher.BeginInvoke(new Action(() => GC.Collect()), DispatcherPriority.ApplicationIdle); };
                janela.Show();
            }
            if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
            janela.Activate();
        }

        public void Sair() { janela?.Close(); Shutdown(); }

        protected override void OnExit(ExitEventArgs e)
        {
            bandeja?.Dispose(); vigia?.Dispose(); saidas?.Dispose();
            base.OnExit(e);
        }

        public static readonly FontFamily Fonte = new FontFamily("Segoe UI Variable Text, Segoe UI");
    }
}
