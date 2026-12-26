using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SkyEqualizer
{
    static class Programa
    {
        const string Ajuda = @"sky: controla os perfis do Sky Equalizer

  sky estado [--json]                 aparelhos, perfil ativo e avisos
  sky ver <perfil> [--json]           valores de um perfil
  sky importar [--do-zero]            primeiro uso: traz os ajustes atuais do Equalizer APO
                                      ou começa com o som original; faz backup nos dois casos
  sky usar <perfil>                   ativa o perfil no aparelho dele
  sky criar <id> --nome ""Nome"" --copiar <perfil> [--aparelho <aparelho>]
  sky excluir <perfil>                só um que não esteja em uso
  sky editar <perfil> [--nome ""Nome""] [--bandas ""2,2,-1,-1,0,0,2,2,1,2""]
             [--banda 62=3] [--graves 4] [--preamp -5]
  sky corrigir <perfil>               baixa o pré-amp até não distorcer
  sky amplificar <aparelho> <100 a 1000>   volume extra do aparelho, em %; 100 é o normal
  sky ligar | sky desligar
  sky saidas                          saídas de som ligadas ao Windows
  sky trocar <aparelho>               muda a saída do Windows
  sky latencia <aparelho> ligar|desligar   baixa latência do Baseus BC1, a cada conexão
  sky adicionar <nome da saída>       registra uma saída nova, com o som original
  sky historico | sky desfazer
  sky aplicar                         gera de novo os arquivos do APO

Bandas (Hz): 62 115 250 450 750 1250 2700 5300 7500 13000, de -12 a 12 dB.
Ao mudar bandas ou graves, o pré-amp desce sozinho se for preciso.
Opções: --por ""quem"" (padrão Claude), --pasta <perfis>, --apo <config do APO>";

        static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try { Rodar(new Argumentos(args)); return 0; }
            catch (Aviso a) { Console.Error.WriteLine(a.Message); return 1; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Console.Error.WriteLine("Erro de arquivo: " + e.Message); return 1; }
        }

        static void Rodar(Argumentos a)
        {
            var comando = a.Proximo() ?? "ajuda";
            var quem = a.Opcao("por") ?? "Claude";
            var cofre = new Cofre(a.Opcao("pasta"), a.Opcao("apo"));
            var json = a.Marca("json");
            switch (comando)
            {
                case "ajuda": Console.WriteLine(Ajuda); return;
                case "importar":
                {
                    var doZero = a.Marca("do-zero"); a.Fim();
                    string copia;
                    try { copia = cofre.Importar(doZero); }
                    catch (NaoImportavel n) { throw new Aviso(n.Message + "\nNada foi gravado. Para começar com o som original, com backup do que existe: sky importar --do-zero"); }
                    Console.WriteLine((doZero ? "Pronto para começar, com o som original. Backup: " : "Perfis importados com o mesmo som. Backup: ") + copia);
                    Mostrar(cofre.Ler());
                    return;
                }
                case "estado":
                    a.Fim();
                    if (json) Console.Write(Json.Escrever(cofre.Ler())); else Mostrar(cofre.Ler());
                    return;
                case "ver":
                {
                    var p = cofre.Ler().Perfil(a.Exigir("perfil")); a.Fim();
                    if (json) Console.Write(Json.Escrever(p)); else Mostrar(p);
                    return;
                }
                case "usar":
                {
                    var id = a.Exigir("perfil"); a.Fim();
                    cofre.Mudar(quem, $"Ativou {id}", e => e.Aparelho(e.Perfil(id).Aparelho).PerfilAtivo = id);
                    Console.WriteLine($"Ativo: {id}");
                    return;
                }
                case "criar":
                {
                    string id = a.Exigir("id"), nome = a.Opcao("nome") ?? throw new Aviso("Falta --nome."), de = a.Opcao("copiar") ?? throw new Aviso("Falta --copiar <perfil>."); var aparelho = a.Opcao("aparelho"); a.Fim();
                    var e = cofre.Mudar(quem, $"Criou {id} a partir de {de}", x =>
                    {
                        if (x.Perfis.Any(p => p.Id == id)) throw new Aviso($"Já existe o perfil \"{id}\".");
                        var novo = Json.Copiar(x.Perfil(de));
                        novo.Id = id; novo.Nome = nome; novo.Aparelho = aparelho ?? novo.Aparelho; Som.Proteger(novo);
                        x.Perfis.Add(novo);
                    });
                    Mostrar(e.Perfil(id));
                    return;
                }
                case "excluir":
                {
                    var id = a.Exigir("perfil"); a.Fim();
                    cofre.Mudar(quem, $"Excluiu {id}", e =>
                    {
                        var p = e.Perfil(id);
                        if (e.Aparelho(p.Aparelho).PerfilAtivo == id) throw new Aviso($"\"{id}\" está em uso. Ative outro antes.");
                        e.Perfis.Remove(p);
                    });
                    Console.WriteLine($"Excluído: {id}");
                    return;
                }
                case "latencia":
                {
                    var id = a.Exigir("aparelho"); var modo = a.Exigir("modo: ligar ou desligar"); a.Fim();
                    if (modo != "ligar" && modo != "desligar") throw new Aviso("Use ligar ou desligar.");
                    cofre.Mudar(quem, $"Baixa latência em {id}: {modo}", e => e.Aparelho(id).BaixaLatencia = modo == "ligar");
                    Console.WriteLine($"Guardado: {modo}. Quem envia ao fone é o app aberto.");
                    return;
                }
                case "amplificar":
                {
                    var id = a.Exigir("aparelho"); var porcento = Numero(a.Exigir("volume, de 100 a 1000").TrimEnd('%')); a.Fim();
                    if (!(porcento >= 100 && porcento <= 1000)) throw new Aviso("O volume vai de 100 a 1000.");
                    var dB = Math.Min(Som.AmplificarMaximo, Math.Round(20 * Math.Log10(porcento / 100), 1));
                    Mostrar(cofre.Mudar(quem, $"Amplificou {id} para {Som.Porcento(dB)}", e => e.Aparelho(id).Amplificar = dB));
                    return;
                }
                case "saidas":
                {
                    a.Fim();
                    using var saidas = new SaidasDoWindows();
                    var e = cofre.Ler();
                    var padrao = saidas.Padrao();
                    foreach (var s in saidas.Ativas())
                        Console.WriteLine($"{(s.Id == padrao ? "*" : " ")} {s.Nome}  [{e.Da(s)?.Id ?? "sem perfil"}]{(saidas.TemApo(s) ? "" : "  [o Equalizer APO não está ligado neste aparelho]")}");
                    return;
                }
                case "trocar":
                case "adicionar":
                {
                    var texto = a.Exigir("aparelho"); a.Fim();
                    using var saidas = new SaidasDoWindows();
                    var e = cofre.Ler();
                    var s = saidas.Ativas().FirstOrDefault(x => e.Da(x)?.Id == texto) ?? saidas.Ativas().FirstOrDefault(x => x.Combina(texto)) ?? throw new Aviso($"Nenhuma saída ligada combina com \"{texto}\". Veja: sky saidas");
                    if (comando == "trocar") { saidas.Usar(s); Console.WriteLine($"Saída atual: {s.Nome}"); return; }
                    if (e.Da(s) != null) throw new Aviso($"{s.Nome} já é o aparelho \"{e.Da(s)!.Id}\".");
                    Mostrar(cofre.Mudar(quem, $"Adicionou {s.NomeCurto}", x => x.NovoAparelho(s)));
                    return;
                }
                case "editar": Editar(cofre, quem, a); return;
                case "corrigir":
                {
                    var id = a.Exigir("perfil"); a.Fim();
                    Mostrar(cofre.Mudar(quem, $"Corrigiu o pré-amp de {id}", e => Som.Proteger(e.Perfil(id))).Perfil(id));
                    return;
                }
                case "ligar":
                case "desligar":
                    a.Fim();
                    cofre.Mudar(quem, comando == "ligar" ? "Ligou o equalizador" : "Desligou o equalizador", e => e.Ligado = comando == "ligar");
                    Console.WriteLine(comando == "ligar" ? "Equalizador ligado." : "Equalizador desligado: som original.");
                    return;
                case "historico":
                    a.Fim();
                    var lista = cofre.Historico();
                    if (lista.Count == 0) Console.WriteLine("Nenhuma mudança desde a importação.");
                    foreach (var m in Enumerable.Reverse(lista).Take(20)) Console.WriteLine($"{m.Quando}  {m.Quem}: {m.OQue}");
                    return;
                case "desfazer":
                    a.Fim();
                    Console.WriteLine("Desfeito: " + cofre.Desfazer().OQue);
                    return;
                case "aplicar":
                    a.Fim();
                    cofre.Reaplicar();
                    Console.WriteLine("Arquivos do Equalizer APO gerados de novo.");
                    return;
                default: throw new Aviso($"Não conheço \"{comando}\". Veja: sky ajuda");
            }
        }

        static void Editar(Cofre cofre, string quem, Argumentos a)
        {
            var id = a.Exigir("perfil");
            string? nome = a.Opcao("nome"), bandas = a.Opcao("bandas"), graves = a.Opcao("graves"), preamp = a.Opcao("preamp");
            var soltas = a.Opcoes("banda");
            a.Fim();
            if (nome == null && bandas == null && graves == null && preamp == null && soltas.Count == 0) throw new Aviso("Diga o que mudar: --bandas, --banda, --graves, --preamp ou --nome.");
            var oQue = $"Editou {id}:" + (nome != null ? $" nome {nome}" : "") + (bandas != null ? $" bandas {bandas}" : "")
                + string.Concat(soltas.Select(s => $" banda {s}")) + (graves != null ? $" graves {graves}" : "") + (preamp != null ? $" pré-amp {preamp}" : "");
            var e = cofre.Mudar(quem, oQue, x =>
            {
                var p = x.Perfil(id);
                if (nome != null) p.Nome = nome;
                if (bandas != null)
                {
                    p.Bandas = bandas.Split(',').Select(Numero).ToArray();
                    if (p.Bandas.Length != Som.Frequencias.Length) throw new Aviso($"São {Som.Frequencias.Length} bandas, separadas por vírgula, com ponto no decimal.");
                }
                foreach (var s in soltas)
                {
                    var par = s.Split('=');
                    var i = par.Length == 2 ? Array.FindIndex(Som.Frequencias, f => (int)f == (int)Numero(par[0])) : -1;
                    if (i < 0) throw new Aviso($"Banda \"{s}\" inválida. Exemplo: --banda 62=3");
                    p.Bandas[i] = Numero(par[1]);
                }
                if (graves != null) p.Graves = Numero(graves);
                if (preamp != null) p.Preamp = Numero(preamp);
                x.Conferir();
                // Quem escolhe o pré-amp à mão recebe só o aviso.
                if (preamp == null && (bandas != null || soltas.Count > 0 || graves != null)) Som.Proteger(p);
            });
            Mostrar(e.Perfil(id));
        }

        static double Numero(string s) => double.TryParse(s.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v)
            ? v : throw new Aviso($"\"{s}\" não é um número. Use ponto no decimal.");

        static void Mostrar(Estado e)
        {
            Console.WriteLine(e.Ligado ? "Equalizador ligado" : "Equalizador desligado");
            if (e.Aparelhos.Count == 0) Console.WriteLine("Nenhum aparelho ainda. Veja: sky saidas, depois sky adicionar <nome da saída>");
            foreach (var a in e.Aparelhos)
            {
                Console.WriteLine($"{a.Nome} ({a.Id}){(a.Amplificar > 0 ? $", amplificado para {Som.Porcento(a.Amplificar)}" : "")}");
                foreach (var p in e.Perfis.Where(p => p.Aparelho == a.Id))
                    Console.WriteLine($"  {(p.Id == a.PerfilAtivo ? "*" : " ")} {p.Id}: {p.Nome}{Alerta(p)}");
            }
        }

        static void Mostrar(Perfil p)
        {
            Console.WriteLine($"{p.Id}: {p.Nome} ({p.Aparelho})");
            Console.WriteLine("  Hz      " + string.Join(" ", Som.Frequencias.Select(f => ((int)f).ToString().PadLeft(6))));
            Console.WriteLine("  dB      " + string.Join(" ", p.Bandas.Select(b => Som.Num(b).PadLeft(6))));
            Console.WriteLine($"  graves {Som.Num(p.Graves)} dB, pré-amp {Som.Num(p.Preamp)} dB{Alerta(p)}");
        }

        static string Alerta(Perfil p) => Som.PodeDistorcer(p) ? $"  [pode distorcer: pico {Som.Num(Math.Round(Som.Pico(p) + p.Preamp, 1))} dB acima do limite]" : "";
    }

    class Argumentos
    {
        readonly List<string> resto;
        public Argumentos(IEnumerable<string> args) => resto = args.ToList();

        public string? Opcao(string nome)
        {
            var i = resto.IndexOf("--" + nome);
            if (i < 0) return null;
            if (i + 1 >= resto.Count) throw new Aviso($"Falta o valor de --{nome}.");
            var valor = resto[i + 1];
            resto.RemoveRange(i, 2);
            return valor;
        }

        public List<string> Opcoes(string nome)
        {
            var lista = new List<string>();
            for (var v = Opcao(nome); v != null; v = Opcao(nome)) lista.Add(v);
            return lista;
        }

        public bool Marca(string nome) => resto.Remove("--" + nome);

        public string? Proximo()
        {
            if (resto.Count == 0 || resto[0].StartsWith("--")) return null;
            var v = resto[0]; resto.RemoveAt(0); return v;
        }

        public string Exigir(string oQue) => Proximo() ?? throw new Aviso($"Falta dizer o {oQue}.");

        public void Fim() { if (resto.Count > 0) throw new Aviso($"Não entendi: {string.Join(" ", resto)}"); }
    }
}
