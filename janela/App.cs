using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace SkyEqualizer
{
    /// <summary>Liga as partes: perfis, saída do Windows, janela e bandeja.</summary>
    class App : Application
    {
        public readonly Cofre Cofre = new Cofre(Environment.GetEnvironmentVariable("SKY_PASTA"), Environment.GetEnvironmentVariable("SKY_APO"));
        public Estado Estado = new Estado();
        public string NomeDaSaida = "";
        /// <summary>Os perfis ou a saída mudaram, por aqui ou pelo Claude.</summary>
        public event Action? Atualizou;

#if TESTE
        const string NomeDoSinal = "SkyEqualizer.Teste";
        internal Bandeja BandejaDeTeste => bandeja!;
        internal void FingirSaida(string nome) { saidas?.Dispose(); saidas = null; NomeDaSaida = saidaFingida = nome; Atualizou?.Invoke(); }
        string saidaFingida = "";
#else
        const string NomeDoSinal = "SkyEqualizer.Abrir";
        const string saidaFingida = "";
#endif

        readonly DispatcherTimer espera;
        Saidas? saidas;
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
                    var r = MessageBox.Show("Posso importar os perfis que já estão no Equalizer APO? O som não muda, e um backup é feito antes.", "Sky Equalizer", MessageBoxButton.OKCancel);
                    if (r != MessageBoxResult.OK) { Shutdown(); return; }
                    Cofre.Importar();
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
                saidas = new Saidas();
                saidas.Mudou += () => Dispatcher.BeginInvoke(new Action(Reler));
            }
            catch (System.Runtime.InteropServices.COMException) { saidas = null; }
            // O Claude muda os perfis pelo comando; a tela acompanha.
            vigia = new FileSystemWatcher(Cofre.Pasta, "perfis.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            FileSystemEventHandler mudou = (s, e) => Dispatcher.BeginInvoke(new Action(() => { espera.Stop(); espera.Start(); }));
            vigia.Changed += mudou; vigia.Created += mudou;
            vigia.Renamed += (s, e) => mudou(s, e);
            vigia.EnableRaisingEvents = true;
            Reler();
            bandeja = new Bandeja(this);
            if (abrir) AbrirJanela();
        }

        /// <summary>O aparelho em uso, ou nulo quando a saída não tem perfil.</summary>
        public Aparelho? EmUso => Estado.Aparelhos.FirstOrDefault(a => Saidas.Combina(a.Saida, NomeDaSaida));

        public string? Erro { get; private set; }

        void Reler()
        {
            Tentar(() => Estado = Cofre.Ler());
            NomeDaSaida = saidas?.NomeAtual() ?? saidaFingida;
            Atualizou?.Invoke();
        }

        /// <summary>Faz uma mudança pedida na tela e mostra o erro, se houver.</summary>
        public void Mudar(string oQue, Action<Estado> mudanca)
        {
            Tentar(() => Estado = Cofre.Mudar("Você", oQue, mudanca));
            Atualizou?.Invoke();
        }

        public void Usar(Perfil p) => Mudar($"Ativou {p.Id}", e => e.Aparelho(p.Aparelho).PerfilAtivo = p.Id);

        public void LigarOuDesligar() => Mudar(Estado.Ligado ? "Desligou o equalizador" : "Ligou o equalizador", e => e.Ligado = !e.Ligado);

        public void Desfazer() { Tentar(() => { Cofre.Desfazer(); Estado = Cofre.Ler(); }); Atualizou?.Invoke(); }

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
