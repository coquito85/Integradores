using System.Text.RegularExpressions;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Valores DINAMICOS entre cards. No editor, "Posição de outro card" grava no campo (ex.: X e Y) uma referencia
    ///
    ///     {no:&lt;idDoCard&gt;.&lt;Propriedade&gt;}      ex.:  {no:3f9c...e1.X}
    ///
    /// em vez de um numero fixo. Na execucao, ANTES de validar/converter os valores de um card, o motor chama
    /// <see cref="ResolverTodos"/>: cada referencia e trocada pelo valor atual do card de origem.
    ///
    /// O valor atual de um card de origem e, nesta ordem:
    ///   1. o que ele PRODUZIU nesta execucao (saidas): e assim que um card futuro, como "Achar imagem na tela",
    ///      publica o X/Y encontrado e os cards seguintes passam a usa-lo sem nenhuma mudanca no fluxo;
    ///   2. senao, o valor CONFIGURADO nele (o que aparece no painel de propriedades).
    /// </summary>
    public static class ReferenciasNo
    {
        private static readonly Regex Padrao =
            new(@"\{no:(?<id>[0-9A-Za-z_]+)\.(?<prop>[A-Za-z_]\w*)\}", RegexOptions.Compiled);

        private const int ProfundidadeMaxima = 8;   // A -> B -> C ...; protege contra ciclos

        public static bool Tem(string? valor) => valor != null && Padrao.IsMatch(valor);

        /// <summary>Troca cada {no:id.Prop} pelo valor devolvido por <paramref name="fonte"/>(id, prop). Sem valor, mantem o texto (o erro de conversao aponta o campo).</summary>
        public static string Resolver(string? valor, Func<string, string, string?> fonte, int nivel = 0)
        {
            if (string.IsNullOrEmpty(valor) || nivel >= ProfundidadeMaxima) return valor ?? "";
            return Padrao.Replace(valor, m =>
            {
                string? v = fonte(m.Groups["id"].Value, m.Groups["prop"].Value);
                return v == null ? m.Value : Resolver(v, fonte, nivel + 1);   // a origem tambem pode ser uma referencia
            });
        }

        /// <summary>Resolve todos os valores de um card e devolve uma copia.</summary>
        public static Dictionary<string, string> ResolverTodos(
            IReadOnlyDictionary<string, string> valores, Func<string, string, string?> fonte)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in valores) r[kv.Key] = Resolver(kv.Value, fonte);
            return r;
        }

        /// <summary>
        /// Monta a "fonte": saidas produzidas na execucao (por id do card) e, como reserva, os valores configurados.
        /// Ambos os dicionarios: idDoCard -> (propriedade -> valor).
        /// </summary>
        public static Func<string, string, string?> Fonte(
            IReadOnlyDictionary<string, Dictionary<string, string>> configurados,
            IReadOnlyDictionary<string, Dictionary<string, string>> saidas)
        {
            return (id, prop) =>
            {
                if (saidas.TryGetValue(id, out var s) && Procurar(s, prop) is { } produzido) return produzido;
                if (configurados.TryGetValue(id, out var c) && Procurar(c, prop) is { } configurado) return configurado;
                return null;
            };
        }

        private static string? Procurar(Dictionary<string, string> d, string prop)
        {
            foreach (var kv in d)
                if (string.Equals(kv.Key, prop, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }
    }
}
