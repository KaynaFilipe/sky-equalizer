using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SkyEqualizer
{
    /// <summary>Erro que a pessoa pode entender e resolver.</summary>
    public class Aviso : Exception { public Aviso(string texto) : base(texto) { } }

    /// <summary>O APO já tem ajustes, mas de um jeito que os perfis do app não representam.</summary>
    public class NaoImportavel : Aviso { public NaoImportavel(string texto) : base(texto) { } }

    [DataContract]
    public class Perfil
    {
        [DataMember(Name = "id", Order = 0)] public string Id = "";
        [DataMember(Name = "nome", Order = 1)] public string Nome = "";
        [DataMember(Name = "aparelho", Order = 2)] public string Aparelho = "";
        [DataMember(Name = "preamp", Order = 3)] public double Preamp;
        [DataMember(Name = "graves", Order = 4)] public double Graves;
        [DataMember(Name = "bandas", Order = 5)] public double[] Bandas = new double[Som.Frequencias.Length];
    }

    [DataContract]
    public class Aparelho
    {
        [DataMember(Name = "id", Order = 0)] public string Id = "";
        [DataMember(Name = "nome", Order = 1)] public string Nome = "";
        /// <summary>Palavras que o Equalizer APO procura no nome da saída do Windows.</summary>
        [DataMember(Name = "saida", Order = 2)] public string Saida = "";
        [DataMember(Name = "perfilAtivo", Order = 3)] public string PerfilAtivo = "";
        /// <summary>Só para o Baseus BC1: religar a baixa latência a cada conexão.</summary>
        [DataMember(Name = "baixaLatencia", Order = 4, EmitDefaultValue = false)] public bool BaixaLatencia;
        /// <summary>Volume extra do aparelho em dB, somado ao pré-amp de qualquer perfil dele.</summary>
        [DataMember(Name = "amplificar", Order = 5, EmitDefaultValue = false)] public double Amplificar;
    }

    [DataContract]
    public class Estado
    {
        [DataMember(Name = "ligado", Order = 0)] public bool Ligado = true;
        [DataMember(Name = "aparelhos", Order = 1)] public List<Aparelho> Aparelhos = new List<Aparelho>();
        [DataMember(Name = "perfis", Order = 2)] public List<Perfil> Perfis = new List<Perfil>();

        public Perfil Perfil(string id) => Perfis.FirstOrDefault(p => p.Id == id)
            ?? throw new Aviso($"Não existe o perfil \"{id}\". Perfis: {string.Join(", ", Perfis.Select(p => p.Id))}.");

        public Aparelho Aparelho(string id) => Aparelhos.FirstOrDefault(a => a.Id == id)
            ?? throw new Aviso($"Não existe o aparelho \"{id}\". Aparelhos: {string.Join(", ", Aparelhos.Select(a => a.Id))}.");

        /// <summary>O aparelho desta saída, ou nulo quando ela ainda não tem perfil.</summary>
        public Aparelho? Da(Saida? saida) => saida == null ? null : Aparelhos.FirstOrDefault(a => saida.Combina(a.Saida));

        /// <summary>Registra uma saída do Windows, com um perfil que não muda o som.</summary>
        public Aparelho NovoAparelho(Saida saida)
        {
            var a = new Aparelho { Id = IdLivre(saida.NomeCurto), Nome = saida.NomeCurto, Saida = saida.Palavras };
            Aparelhos.Add(a);
            a.PerfilAtivo = NovoPerfil(a, "Original", new Perfil()).Id;
            return a;
        }

        /// <summary>Traz um aparelho e o som dele como estavam no APO, sem mexer no pré-amp.</summary>
        public void AparelhoImportado(string saida, string nome, Perfil p)
        {
            var a = new Aparelho { Id = IdLivre(saida), Nome = saida, Saida = saida };
            Aparelhos.Add(a);
            p.Id = a.PerfilAtivo = IdLivre(a.Id + " " + nome); p.Nome = nome; p.Aparelho = a.Id;
            Perfis.Add(p);
        }

        /// <summary>Cria um perfil no aparelho com o som de outro.</summary>
        public Perfil NovoPerfil(Aparelho a, string nome, Perfil de)
        {
            var livre = nome;
            for (var n = 2; Perfis.Any(p => p.Aparelho == a.Id && p.Nome == livre); n++) livre = $"{nome} {n}";
            var novo = Json.Copiar(de);
            novo.Id = IdLivre(a.Id + " " + livre); novo.Nome = livre; novo.Aparelho = a.Id;
            Som.Proteger(novo);
            Perfis.Add(novo);
            return novo;
        }

        string IdLivre(string texto)
        {
            var letras = texto.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(c => c < 128).Select(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' ? c : ' ');
            var id = string.Join("-", string.Concat(letras).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (id == "") id = "aparelho";
            var livre = id;
            for (var n = 2; Aparelhos.Any(a => a.Id == livre) || Perfis.Any(p => p.Id == livre); n++) livre = $"{id}-{n}";
            return livre;
        }

        /// <summary>O arquivo pode ter sido editado à mão, então tudo é conferido antes de chegar ao APO.</summary>
        public void Conferir()
        {
            if (Aparelhos == null || Perfis == null) throw new Aviso("perfis.json está incompleto.");
            foreach (var id in Aparelhos.Select(a => a.Id).Concat(Perfis.Select(p => p.Id)))
                if (string.IsNullOrEmpty(id) || id.Any(c => !(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')))
                    throw new Aviso($"O id \"{id}\" só pode ter letras minúsculas sem acento, números e hífen.");
            if (Perfis.Select(p => p.Id).Distinct().Count() != Perfis.Count) throw new Aviso("Há dois perfis com o mesmo id.");
            if (Aparelhos.Select(a => a.Id).Distinct().Count() != Aparelhos.Count) throw new Aviso("Há dois aparelhos com o mesmo id.");
            foreach (var p in Perfis)
            {
                if (string.IsNullOrWhiteSpace(p.Nome)) throw new Aviso($"O perfil \"{p.Id}\" está sem nome.");
                Aparelho(p.Aparelho);
                if (p.Bandas == null || p.Bandas.Length != Som.Frequencias.Length) throw new Aviso($"{p.Id}: são {Som.Frequencias.Length} bandas.");
                foreach (var b in p.Bandas) Faixa(p.Id, "banda", b, -12, 12);
                Faixa(p.Id, "graves", p.Graves, 0, 12);
                Faixa(p.Id, "pré-amp", p.Preamp, -30, 0);
            }
            foreach (var a in Aparelhos)
            {
                if (string.IsNullOrWhiteSpace(a.Saida) || a.Saida.IndexOfAny(new[] { '\r', '\n', ';' }) >= 0) throw new Aviso($"{a.Id}: saída inválida.");
                if (Perfil(a.PerfilAtivo).Aparelho != a.Id) throw new Aviso($"O perfil \"{a.PerfilAtivo}\" não é do aparelho \"{a.Id}\".");
                Faixa(a.Id, "amplificação", a.Amplificar, 0, Som.AmplificarMaximo);
            }
        }

        static void Faixa(string id, string nome, double v, double min, double max)
        {
            // A comparação negada também recusa NaN.
            if (!(v >= min && v <= max)) throw new Aviso($"{id}: {nome} deve ficar entre {min} e {max} dB.");
        }
    }

    public static class Json
    {
        public static string Escrever<T>(T valor)
        {
            using var memoria = new MemoryStream();
            using (var w = JsonReaderWriterFactory.CreateJsonWriter(memoria, new UTF8Encoding(false), false, true, "  "))
                new DataContractJsonSerializer(typeof(T)).WriteObject(w, valor);
            return Encoding.UTF8.GetString(memoria.ToArray()) + "\n";
        }

        public static T Ler<T>(string texto)
        {
            try
            {
                using var memoria = new MemoryStream(Encoding.UTF8.GetBytes(texto.TrimStart('\uFEFF')));
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(memoria);
            }
            catch (Exception e) when (e is SerializationException || e is FormatException || e is System.Xml.XmlException)
            {
                throw new Aviso("O arquivo JSON não pôde ser lido: " + e.Message);
            }
        }

        public static T Copiar<T>(T valor) => Ler<T>(Escrever(valor));
    }
}
