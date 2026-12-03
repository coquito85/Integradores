
using ExecutorService.Executores;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace ExecutorService.Acoes
{
    // ══ Sinais de controle ════════════════════════════════════════════════════
    /// <summary>"Próximo loop" e "Sair do loop" viajam como exceção até o laço mais próximo (o motor captura).</summary>
    public abstract class SinalLaco : Exception { protected SinalLaco(string m) : base(m) { } }
    public sealed class ProximoLacoSinal : SinalLaco { public ProximoLacoSinal() : base("Próximo loop") { } }
    public sealed class SairLacoSinal : SinalLaco { public SairLacoSinal() : base("Sair do loop") { } }

    // ══ Saídas do nó ══════════════════════════════════════════════════════════
    public static class NoFluxoSaidas
    {
        private static readonly PropertyInfo? Prop = typeof(NoFluxo).GetProperty("Proximos");

        /// <summary>
        /// Saídas do nó em ordem de execução. Num laço: [0] = corpo (↻ repete), [1] = depois (➜ segue ao terminar).
        /// ÚNICO ponto que sabe como o NoFluxo guarda as saídas: se a propriedade da lista não se chamar "Proximos",
        /// ajuste aqui (sem ela, só a 1ª saída existe e o laço avisa que falta o "depois").
        /// </summary>
        public static IReadOnlyList<string> Saidas(this NoFluxo no)
        {
            if (Prop?.GetValue(no) is IEnumerable<string> lista)
                return lista.Where(s => !string.IsNullOrEmpty(s)).ToList();
            return string.IsNullOrEmpty(no.ProximoId) ? Array.Empty<string>() : new[] { no.ProximoId };
        }
    }

    // ══ Texto / número ════════════════════════════════════════════════════════
    internal static class TextoUtil
    {
        /// <summary>Minúsculas, sem acento e sem espaços nas pontas: "Não está vazio" → "nao esta vazio".</summary>
        public static string Normalizar(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Aceita "i" ou "{{i}}" e devolve "i". Vazio ou com chaves soltas é erro.</summary>
        public static string NomeVariavel(string? bruto, string campo)
        {
            string n = (bruto ?? "").Trim();
            if (n.StartsWith("{{") && n.EndsWith("}}")) n = n[2..^2].Trim();
            if (n.Length == 0) throw new Exception($"{campo}: informe o nome da variável.");
            if (n.Contains('{') || n.Contains('}')) throw new Exception($"{campo}: nome de variável inválido ('{bruto}').");
            return n;
        }
    }

    public static class Numero
    {
        /// <summary>Lê 1234.5, 1234,5, 1.234,5 e 1,234.5. Um único "." é ponto decimal; vários "." são milhar.</summary>
        public static bool TentarLer(string? s, out decimal valor)
        {
            valor = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().Replace(" ", "").Replace("\u00A0", "");

            int v = s.LastIndexOf(','), p = s.LastIndexOf('.');
            if (v >= 0 && p >= 0)
            {
                char dec = v > p ? ',' : '.', mil = dec == ',' ? '.' : ',';
                s = s.Replace(mil.ToString(), "").Replace(dec, '.');
            }
            else if (v >= 0)
                s = s.Count(c => c == ',') > 1 ? s.Replace(",", "") : s.Replace(',', '.');
            else if (p >= 0 && s.Count(c => c == '.') > 1)
                s = s.Replace(".", "");

            return decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
        }
    }

    // ══ Condição (While, Próximo loop, Sair do loop) ══════════════════════════
    public static class AvaliadorCondicao
    {
        /// <summary>
        /// Compara A com B. Se os dois forem números, compara como número (1.234,5 = 1234.5); senão compara como texto,
        /// sem diferenciar maiúsculas e ignorando espaços nas pontas. "sempre" é sempre verdadeiro.
        /// </summary>
        public static bool Avaliar(string? a, string? operador, string? b)
        {
            a ??= ""; b ??= "";
            switch (TextoUtil.Normalizar(operador))
            {
                case "": case "sempre": return true;
                case "esta vazio": return string.IsNullOrWhiteSpace(a);
                case "nao esta vazio": return !string.IsNullOrWhiteSpace(a);
                case "contem": return a.Contains(b, StringComparison.OrdinalIgnoreCase);
                case "nao contem": return !a.Contains(b, StringComparison.OrdinalIgnoreCase);
                case "comeca com": return a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
                case "termina com": return a.EndsWith(b, StringComparison.OrdinalIgnoreCase);
            }

            int cmp = Numero.TentarLer(a, out var na) && Numero.TentarLer(b, out var nb)
                ? na.CompareTo(nb)
                : string.Compare(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

            return TextoUtil.Normalizar(operador) switch
            {
                "igual a" => cmp == 0,
                "diferente de" => cmp != 0,
                "maior que" => cmp > 0,
                "maior ou igual a" => cmp >= 0,
                "menor que" => cmp < 0,
                "menor ou igual a" => cmp <= 0,
                _ => throw new Exception($"Condição: operador '{operador}' não reconhecido.")
            };
        }
    }

    // ══ Lista a partir de texto (ForEach) ═════════════════════════════════════
    public static class ListaTexto
    {
        public static List<string> Dividir(string texto, string tipo, string personalizado, bool aparar, bool ignorarVazios)
        {
            string[] seps = TextoUtil.Normalizar(tipo) switch
            {
                "virgula" => new[] { "," },
                "ponto e virgula" => new[] { ";" },
                "quebra de linha" => new[] { "\r\n", "\n", "\r" },
                "barra vertical" => new[] { "|" },
                "tabulacao" => new[] { "\t" },
                "espaco" => new[] { " " },
                "personalizado" => !string.IsNullOrEmpty(personalizado)
                    ? new[] { personalizado.Replace("\\n", "\n").Replace("\\t", "\t") }
                    : throw new Exception("Para cada: informe o separador personalizado."),
                _ => throw new Exception($"Para cada: separador '{tipo}' não reconhecido.")
            };

            var itens = new List<string>();
            foreach (var parte in (texto ?? "").Split(seps, StringSplitOptions.None))
            {
                string item = aparar ? parte.Trim() : parte;
                if (ignorarVazios && string.IsNullOrWhiteSpace(item)) continue;
                itens.Add(item);
            }
            return itens;
        }
    }

    // ══ Voltas de cada tipo de laço ═══════════════════════════════════════════
    /// <summary>Uma repetição: variáveis a gravar antes de rodar o corpo e a linha do log.</summary>
    public sealed record Volta(IReadOnlyList<(string Nome, string Valor)> Atribuicoes, string Log);

    /// <summary>
    /// Gera as repetições sob demanda (o motor chama MoveNext antes de cada volta). Os limites do For e a lista do ForEach
    /// são lidos UMA vez, quando o laço começa; a condição do While é reavaliada a cada volta.
    /// </summary>
    public static class Voltas
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly (string, string)[] Nenhuma = Array.Empty<(string, string)>();

        public static bool Ligado(NoFluxo no, string nome, bool padrao) =>
            bool.TryParse(no.Texto(nome, padrao ? "True" : "False"), out var b) ? b : padrao;

        private static int Inteiro(NoFluxo no, ContextoExecucao ctx, string prop, string rotulo)
        {
            string bruto = ctx.Resolver(no.Texto(prop)).Trim();
            if (int.TryParse(bruto, NumberStyles.AllowLeadingSign, Inv, out int v)) return v;
            if (Numero.TentarLer(bruto, out var d) && d == decimal.Truncate(d) && d >= int.MinValue && d <= int.MaxValue) return (int)d;
            throw new Exception($"Para (contador): '{rotulo}' deve ser um número inteiro (valor: '{bruto}').");
        }

        // ── For ─────────────────────────────────────────────────────────────
        public static IEnumerable<Volta> For(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = TextoUtil.NomeVariavel(no.Texto("variavel", "i"), "Para (contador): variável do contador");
            long de = Inteiro(no, ctx, "de", "De"), ate = Inteiro(no, ctx, "ate", "Até"), passo = Inteiro(no, ctx, "passo", "Passo");
            if (passo == 0) throw new Exception("Para (contador): o passo não pode ser 0.");

            long total = passo > 0
                ? (ate >= de ? (ate - de) / passo + 1 : 0)
                : (de >= ate ? (de - ate) / -passo + 1 : 0);
            if (total == 0) ctx.Log($"  ⚠ Para {nome}: de {de} até {ate} (passo {passo}) não gera nenhuma repetição.");

            long n = 0;
            for (long i = de; passo > 0 ? i <= ate : i >= ate; i += passo)
            {
                n++;
                yield return new Volta(new[] { (nome, i.ToString(Inv)) }, $"For {nome}={i}  ({n}/{total})");
            }
        }

        // ── While ───────────────────────────────────────────────────────────
        public static IEnumerable<Volta> While(NoFluxo no, ContextoExecucao ctx)
        {
            bool ateQue = TextoUtil.Normalizar(no.Texto("modo", "Enquanto")).StartsWith("ate");
            string cont = no.Texto("contadorVar").Trim();
            if (cont.Length > 0) cont = TextoUtil.NomeVariavel(cont, "Enquanto: variável do contador");
            string operador = no.Texto("operador", "igual a");

            long n = 0;
            while (true)
            {
                bool cond = AvaliadorCondicao.Avaliar(ctx.Resolver(no.Texto("valorA")), operador, ctx.Resolver(no.Texto("valorB")));
                if (cond == ateQue) yield break;   // Enquanto: para quando falsa. Até que: para quando verdadeira.

                n++;
                yield return new Volta(cont.Length > 0 ? new[] { (cont, n.ToString(Inv)) } : Nenhuma,
                    $"{(ateQue ? "Até que" : "Enquanto")} #{n}");
            }
        }

        // ── ForEach ─────────────────────────────────────────────────────────
        public static IEnumerable<Volta> ForEach(NoFluxo no, ContextoExecucao ctx)
        {
            string itemVar = TextoUtil.NomeVariavel(no.Texto("itemVar", "item"), "Para cada: variável do item");
            string indiceVar = no.Texto("indiceVar").Trim();
            if (indiceVar.Length > 0) indiceVar = TextoUtil.NomeVariavel(indiceVar, "Para cada: variável do índice");

            string origemVar = no.Texto("listaVar").Trim(), bruto;
            if (origemVar.Length > 0)
            {
                origemVar = TextoUtil.NomeVariavel(origemVar, "Para cada: lista de origem (variável)");
                if (!ctx.Variaveis.TryGetValue(origemVar, out bruto!))
                    throw new Exception($"Para cada: a variável '{origemVar}' não existe.");
            }
            else
            {
                bruto = ctx.Resolver(no.Texto("lista"));
                if (string.IsNullOrWhiteSpace(bruto))
                    throw new Exception("Para cada: informe a lista (campo Lista ou variável de origem).");
            }

            var itens = ListaTexto.Dividir(bruto, no.Texto("separador", "Vírgula"), no.Texto("separadorTexto"),
                Ligado(no, "aparar", true), Ligado(no, "ignorarVazios", true));
            if (itens.Count == 0) ctx.Log("  ⚠ Para cada: a lista está vazia, nenhuma repetição.");

            for (int i = 0; i < itens.Count; i++)
            {
                var atrib = new List<(string, string)> { (itemVar, itens[i]) };
                if (indiceVar.Length > 0) atrib.Add((indiceVar, (i + 1).ToString(Inv)));
                yield return new Volta(atrib, $"ForEach {itemVar}=\"{itens[i]}\"  ({i + 1}/{itens.Count})");
            }
        }
    }

 
}
