using System.Globalization;

namespace ExecutorService.Dados
{
    public sealed record CondicaoDados(string Coluna, string Operador, string Valor)
    {
        public static readonly string[] Operadores =
        {
            "igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a",
            "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"
        };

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

        public static bool TentarNumero(string? texto, out double numero)
        {
            numero = 0;
            string t = (texto ?? "").Trim();
            if (t.Length == 0) return false;
            if (t.Contains(',')) t = t.Replace(".", "").Replace(',', '.');
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out numero);
        }
    }

    public sealed class TabelaDados
    {
        public List<string> Colunas { get; } = new();
        public List<string[]> Linhas { get; } = new();
        public List<int> Origem { get; } = new();

        public int LinhaOrigem(int indice) => indice < Origem.Count ? Origem[indice] : indice + 1;

        private TabelaDados Vazia()
        {
            var nova = new TabelaDados();
            nova.Colunas.AddRange(Colunas);
            return nova;
        }

        private void Adicionar(string[] linha, int origem)
        {
            Linhas.Add(linha);
            Origem.Add(origem);
        }

        public int Indice(string coluna) => Colunas.FindIndex(c => string.Equals(c, coluna?.Trim(), StringComparison.OrdinalIgnoreCase));

        public string Valor(string[] linha, string coluna)
        {
            int i = Indice(coluna);
            return i >= 0 && i < linha.Length ? linha[i] : "";
        }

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
            for (int n = 0; n < Linhas.Count; n++)
            {
                var l = Linhas[n];
                nova.Adicionar(idx.Select(i => i < l.Length ? l[i] : "").ToArray(), LinhaOrigem(n));
            }
            return nova;
        }

        public TabelaDados Filtrar(IEnumerable<CondicaoDados> condicoes, Func<string, string> resolver)
        {
            var regras = condicoes.Select(c =>
            {
                int i = Indice(c.Coluna);
                if (i < 0) throw new Exception($"Filtro: coluna '{c.Coluna}' não encontrada. Disponíveis: {string.Join(", ", Colunas)}.");
                return (c, i, valor: resolver(c.Valor));
            }).ToList();
            if (regras.Count == 0) return this;

            var nova = Vazia();
            for (int n = 0; n < Linhas.Count; n++)
            {
                var l = Linhas[n];
                if (regras.All(r => r.c.Testar(r.i < l.Length ? l[r.i] : "", r.valor))) nova.Adicionar(l, LinhaOrigem(n));
            }
            return nova;
        }

        public TabelaDados SemDuplicadas()
        {
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var nova = Vazia();
            for (int n = 0; n < Linhas.Count; n++)
                if (vistos.Add(string.Join("\u001F", Linhas[n]))) nova.Adicionar(Linhas[n], LinhaOrigem(n));
            return nova;
        }

        public TabelaDados Limitar(int max)
        {
            if (max <= 0 || Linhas.Count <= max) return this;
            var nova = Vazia();
            for (int n = 0; n < max; n++) nova.Adicionar(Linhas[n], LinhaOrigem(n));
            return nova;
        }
    }
}