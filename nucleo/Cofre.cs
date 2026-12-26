using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace SkyEqualizer
{
    [DataContract]
    public class Mudanca
    {
        [DataMember(Name = "quando", Order = 0)] public string Quando = "";
        [DataMember(Name = "quem", Order = 1)] public string Quem = "";
        [DataMember(Name = "oQue", Order = 2)] public string OQue = "";
        /// <summary>Como estava antes, para poder voltar.</summary>
        [DataMember(Name = "antes", Order = 3)] public Estado Antes = new Estado();
    }

    /// <summary>
    /// Guarda os perfis em perfis.json e gera a partir deles os arquivos do Equalizer APO.
    /// Toda mudança deixa no histórico o estado anterior.
    /// </summary>
    public class Cofre
    {
        const string Cabecalho = "# Gerado pelo Sky Equalizer. Nao edite aqui: mude pelo app.";
        static readonly UTF8Encoding utf8 = new UTF8Encoding(false);

        public readonly string Pasta, PastaApo;
        string ArquivoDosPerfis => Path.Combine(Pasta, "perfis.json");
        string PastaHistorico => Path.Combine(Pasta, "historico");
        string PastaDesfeitos => Path.Combine(PastaHistorico, "desfeitos");
        string ConfigApo => Path.Combine(PastaApo, "config.txt");

        public Cofre(string? pasta = null, string? pastaApo = null)
        {
            Pasta = pasta ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Sky Equalizer");
            PastaApo = pastaApo ?? ConfigDoApo();
        }

        public const string SiteDoApo = "https://sourceforge.net/projects/equalizerapo/";

        /// <summary>A pasta "config" que o instalador do Equalizer APO anotou, ou a de costume.</summary>
        static string ConfigDoApo()
        {
            using var chave = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO");
            return chave?.GetValue("ConfigPath") as string is { Length: > 0 } pasta ? pasta
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "EqualizerAPO", "config");
        }

        public bool TemApo => Directory.Exists(PastaApo);

        public bool Existe => File.Exists(ArquivoDosPerfis);

        public Estado Ler()
        {
            if (!Existe) throw new Aviso("Ainda não há perfis. Use primeiro: sky importar");
            var estado = Json.Ler<Estado>(File.ReadAllText(ArquivoDosPerfis));
            estado.Conferir();
            return estado;
        }

        /// <summary>Muda os perfis, aplica no APO e guarda o estado anterior.</summary>
        public Estado Mudar(string quem, string oQue, Action<Estado> mudanca) => SemConcorrencia(() =>
        {
            var antes = Ler();
            var depois = Json.Copiar(antes);
            mudanca(depois);
            depois.Conferir();
            if (Json.Escrever(antes) == Json.Escrever(depois)) return antes;
            Aplicar(depois);
            var registro = NovoRegistro();
            Gravar(registro, Json.Escrever(new Mudanca { Quando = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Quem = quem, OQue = oQue, Antes = antes }));
            Gravar(ArquivoDosPerfis, Json.Escrever(depois));
            return depois;
        });

        public Mudanca Desfazer() => SemConcorrencia(() =>
        {
            var ultimo = Registros().LastOrDefault() ?? throw new Aviso("Não há nada para desfazer.");
            var m = Json.Ler<Mudanca>(File.ReadAllText(ultimo));
            m.Antes.Conferir();
            Aplicar(m.Antes);
            Gravar(ArquivoDosPerfis, Json.Escrever(m.Antes));
            Directory.CreateDirectory(PastaDesfeitos);
            File.Move(ultimo, Path.Combine(PastaDesfeitos, DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + "-" + Path.GetFileName(ultimo)));
            return m;
        });

        public bool TemHistorico => Registros().Count > 0;

        public List<Mudanca> Historico() => Registros().Select(r => Json.Ler<Mudanca>(File.ReadAllText(r))).ToList();

        /// <summary>Gera de novo os arquivos do APO a partir de perfis.json.</summary>
        public Estado Reaplicar() => SemConcorrencia(() => { var e = Ler(); Aplicar(e); return e; });

        List<string> Registros() => Directory.Exists(PastaHistorico)
            ? Directory.GetFiles(PastaHistorico, "*.json").OrderBy(r => r, StringComparer.Ordinal).ToList()
            : new List<string>();

        string NovoRegistro()
        {
            var ultimo = Registros().LastOrDefault();
            var n = ultimo == null ? 1 : int.Parse(Path.GetFileNameWithoutExtension(ultimo)) + 1;
            return Path.Combine(PastaHistorico, n.ToString("000000") + ".json");
        }

        static string ArquivoApo(Perfil p) => $"sky-{p.Id}.txt";

        static string TextoDoPerfil(Perfil p, double amplificar) => string.Join("\r\n", new[] { Cabecalho }.Concat(Som.Linhas(p, amplificar))) + "\r\n";

        static string TextoDoConfig(Estado e)
        {
            var linhas = new List<string> { Cabecalho };
            if (!e.Ligado) linhas.Add("# Equalizador desligado: som original.");
            else
                foreach (var a in e.Aparelhos)
                {
                    linhas.Add($"Device: {a.Saida}");
                    linhas.Add($"Include: {ArquivoApo(e.Perfil(a.PerfilAtivo))}");
                }
            return string.Join("\r\n", linhas) + "\r\n";
        }

        void Aplicar(Estado e, bool guardarConfig = true)
        {
            if (!TemApo) throw new Aviso($"Não encontrei a pasta do Equalizer APO: {PastaApo}");
            // Um config.txt que não foi gerado aqui é guardado antes de ser trocado.
            if (guardarConfig && File.Exists(ConfigApo) && !File.ReadAllText(ConfigApo).StartsWith(Cabecalho)) CopiarConfigDoApo();
            try
            {
                // O config.txt vai por último: ele só aponta para arquivos que já estão prontos.
                foreach (var a in e.Aparelhos) { var p = e.Perfil(a.PerfilAtivo); GravarSeMudou(Path.Combine(PastaApo, ArquivoApo(p)), TextoDoPerfil(p, a.Amplificar)); }
                GravarSeMudou(ConfigApo, TextoDoConfig(e));
            }
            catch (UnauthorizedAccessException)
            {
                throw new Aviso($"O Windows não deixou gravar em {PastaApo}. Nenhum perfil foi alterado.");
            }
        }

        public string CopiarConfigDoApo()
        {
            var destino = Path.Combine(Pasta, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(destino);
            foreach (var arquivo in Directory.GetFiles(PastaApo, "*.txt")) File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)));
            return destino;
        }

        /// <summary>
        /// Começa a usar o app: traz os ajustes que já estavam no APO ou, com <paramref name="doZero"/>, deixa o som original.
        /// Só importa se o som gerado for igual ao de antes. Os arquivos do APO são copiados primeiro.
        /// </summary>
        public string Importar(bool doZero = false) => SemConcorrencia(() =>
        {
            if (Existe) throw new Aviso($"Os perfis já foram importados: {ArquivoDosPerfis}");
            if (!TemApo) throw new Aviso($"Não encontrei o Equalizer APO em {PastaApo}. Instale primeiro: {SiteDoApo}");
            var e = doZero ? new Estado() : LerDoApo();
            var copia = CopiarConfigDoApo();
            Aplicar(e, guardarConfig: false);
            Gravar(ArquivoDosPerfis, Json.Escrever(e));
            return copia;
        });

        /// <summary>Entende só um config.txt com pares "Device:" e "Include:", um arquivo de som por aparelho.</summary>
        Estado LerDoApo()
        {
            var e = new Estado();
            var config = File.Exists(ConfigApo) ? Som.SoLinhasDeSom(File.ReadAllText(ConfigApo)) : new List<string>();
            for (var i = 0; i < config.Count; i += 2)
            {
                const string device = "Device: ", include = "Include: ";
                var saida = config[i].StartsWith(device) ? config[i].Substring(device.Length).Trim() : "";
                if (saida == "" || saida == "all" || i + 1 >= config.Count || !config[i + 1].StartsWith(include))
                    throw new NaoImportavel($"O config.txt do Equalizer APO tem uma parte que não sei importar: {config[i]}");
                var arquivo = config[i + 1].Substring(include.Length).Trim();
                var caminho = Path.Combine(PastaApo, arquivo);
                if (!File.Exists(caminho)) throw new NaoImportavel($"O config.txt do Equalizer APO usa um arquivo que não existe: {arquivo}");
                var texto = File.ReadAllText(caminho);
                try
                {
                    var p = new Perfil();
                    Som.Ler(texto, p);
                    if (!Som.Linhas(p).SequenceEqual(Som.SoLinhasDeSom(texto))) throw new Aviso($"O som de \"{arquivo}\" mudaria na importação.");
                    e.AparelhoImportado(saida, Path.GetFileNameWithoutExtension(arquivo), p);
                    e.Conferir();
                }
                catch (Aviso a) { throw new NaoImportavel(a.Message); }
            }
            return e;
        }

        static void GravarSeMudou(string arquivo, string texto)
        {
            // O APO recarrega a cada gravação, então só grava quando há diferença.
            if (!File.Exists(arquivo) || File.ReadAllText(arquivo) != texto) Gravar(arquivo, texto);
        }

        /// <summary>Grava ao lado e troca de uma vez, para nunca deixar um arquivo pela metade.</summary>
        static void Gravar(string arquivo, string texto)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
            var novo = arquivo + ".novo";
            File.WriteAllText(novo, texto, utf8);
            if (File.Exists(arquivo)) File.Replace(novo, arquivo, null);
            else File.Move(novo, arquivo);
        }

        /// <summary>O app e o Claude podem mudar ao mesmo tempo; um espera o outro.</summary>
        static T SemConcorrencia<T>(Func<T> acao)
        {
            using var trava = new Mutex(false, "SkyEqualizer.Perfis");
            var minha = false;
            try
            {
                try { minha = trava.WaitOne(5000); } catch (AbandonedMutexException) { minha = true; }
                if (!minha) throw new Aviso("Outra mudança está em andamento. Tente de novo.");
                return acao();
            }
            finally { if (minha) trava.ReleaseMutex(); }
        }
    }
}
