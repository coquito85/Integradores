using System.Globalization;

namespace ExecutorService.Dados
{
    /// <summary>Uma condicao de filtro de linhas: Coluna + operador + valor (mesmos operadores do card If).</summary>
    public sealed record CondicaoDados(string Coluna, string Operador, string Valor)
    {
        public static readonly string[] Operadores =
        {
            "igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a",
            "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"
        };

        /// <summary>Le o texto da propriedade "filtros": uma condicao por linha, no formato  Coluna|operador|valor.</summary>
        public static List<CondicaoDados> Analisar(string? texto)
        {
            var lista = new List<CondicaoDados>();
            foreach (var linha in (texto ?? "").Split('\n'))
            {
                var t = linha.Trim('\r', ' ');
                if (t.Length == 0) continue;
                var p = t.Split('|', 3);
                if (p.Length < 2 || p[0].Trim().Length == 0) throw new Exception($"Filtro inválido: '{t}'. Use Coluna|operador|valor.");
                string op = p[1].Trim();
                if (!Operadores.Contains(op, StringComparer.OrdinalIgnoreCase)) throw new Exception($"Operador de filtro desconhecido: '{op}'.");
                lista.Add(new CondicaoDados(p[0].Trim(), op, p.Length > 2 ? p[2] : ""));
            }
            return lista;
        }

        public bool Dinamica => Valor.Contains("{{");

        public bool Testar(string celula, string valor)
        {
            switch (Operador.ToLowerInvariant())
            {
                case "está vazio": return string.IsNullOrWhiteSpace(celula);
                case "não está vazio": return !string.IsNullOrWhiteSpace(celula);
                case "contém": return celula.Contains(valor, StringComparison.OrdinalIgnoreCase);
                case "não contém": return !celula.Contains(valor, StringComparison.OrdinalIgnoreCase);
                case "começa com": return celula.StartsWith(valor, StringComparison.OrdinalIgnoreCase);
                case "termina com": return celula.EndsWith(valor, StringComparison.OrdinalIgnoreCase);
            }

            int cmp;
            if (TentarNumero(celula, out double a) && TentarNumero(valor, out double b)) cmp = a.CompareTo(b);
            else cmp = string.Compare(celula.Trim(), valor.Trim(), StringComparison.OrdinalIgnoreCase);

            return Operador.ToLowerInvariant() switch
            {
                "igual a" => cmp == 0,
                "diferente de" => cmp != 0,
                "maior que" => cmp > 0,
                "maior ou igual a" => cmp >= 0,
                "menor que" => cmp < 0,
                "menor ou igual a" => cmp <= 0,
                _ => false
            };
        }

        /// <summary>Aceita 1234.5 e 1.234,5 (formato brasileiro).</summary>
        public static bool TentarNumero(string? texto, out double numero)
        {
            numero = 0;
            string t = (texto ?? "").Trim();
            if (t.Length == 0) return false;
            if (t.Contains(',')) t = t.Replace(".", "").Replace(',', '.');
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out numero);
        }
    }

    /// <summary>Tabela em memoria: o que toda extracao (CSV, Excel, PDF, XML, JSON) devolve. Tudo texto, como as variaveis do fluxo.</summary>
    public sealed class TabelaDados
    {
        public List<string> Colunas { get; } = new();
        public List<string[]> Linhas { get; } = new();

        public int Indice(string coluna) => Colunas.FindIndex(c => string.Equals(c, coluna?.Trim(), StringComparison.OrdinalIgnoreCase));

        public string Valor(string[] linha, string coluna)
        {
            int i = Indice(coluna);
            return i >= 0 && i < linha.Length ? linha[i] : "";
        }

        /// <summary>Mantem so as colunas pedidas, na ordem pedida. Lista vazia = todas. Coluna inexistente = erro com as disponiveis.</summary>
        public TabelaDados Selecionar(IReadOnlyList<string> campos)
        {
            if (campos.Count == 0) return this;
            var idx = new List<int>();
            foreach (var c in campos)
            {
                int i = Indice(c);
                if (i < 0) throw new Exception($"Campo '{c}' não encontrado. Disponíveis: {string.Join(", ", Colunas)}.");
                idx.Add(i);
            }
            var nova = new TabelaDados();
            nova.Colunas.AddRange(idx.Select(i => Colunas[i]));
            foreach (var l in Linhas) nova.Linhas.Add(idx.Select(i => i < l.Length ? l[i] : "").ToArray());
            return nova;
        }

        /// <summary>Todas as condicoes precisam ser verdadeiras (E). O valor de cada condicao passa por "resolver" ({{variavel}}).</summary>
        public TabelaDados Filtrar(IEnumerable<CondicaoDados> condicoes, Func<string, string> resolver)
        {
            var regras = condicoes.Select(c =>
            {
                int i = Indice(c.Coluna);
                if (i < 0) throw new Exception($"Filtro: coluna '{c.Coluna}' não encontrada. Disponíveis: {string.Join(", ", Colunas)}.");
                return (c, i, valor: resolver(c.Valor));
            }).ToList();
            if (regras.Count == 0) return this;

            var nova = new TabelaDados();
            nova.Colunas.AddRange(Colunas);
            foreach (var l in Linhas)
                if (regras.All(r => r.c.Testar(r.i < l.Length ? l[r.i] : "", r.valor))) nova.Linhas.Add(l);
            return nova;
        }

        public TabelaDados SemDuplicadas()
        {
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var nova = new TabelaDados();
            nova.Colunas.AddRange(Colunas);
            foreach (var l in Linhas) if (vistos.Add(string.Join("\u001F", l))) nova.Linhas.Add(l);
            return nova;
        }

        public TabelaDados Limitar(int max)
        {
            if (max <= 0 || Linhas.Count <= max) return this;
            var nova = new TabelaDados();
            nova.Colunas.AddRange(Colunas);
            nova.Linhas.AddRange(Linhas.Take(max));
            return nova;
        }
    }
}
