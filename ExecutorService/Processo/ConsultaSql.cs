using System.Globalization;
using System.Text.Json.Nodes;

namespace ExecutorService.Processo;

public static class ConsultaSql
{
    private static string S(JsonNode? n, string k) => n?[k]?.ToString() ?? "";

    private static List<JsonObject> L(JsonObject o, string k) => (o[k] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();

    public static bool Definida(JsonObject processo) =>
        processo["consulta"] is JsonObject c && L(c, "tabelas").Count > 0
        && S(c, "conexaoId") == S(processo["origem"], "conexaoId");

    public static string Montar(JsonObject consulta, string provider)
    {
        provider = provider.ToLowerInvariant();
        var tabelas = L(consulta, "tabelas");
        if (tabelas.Count == 0) throw new InvalidOperationException("Adicione ao menos uma tabela na consulta.");

        string Q(string n) => provider switch
        {
            "mysql" => "`" + n.Replace("`", "``") + "`",
            "sqlserver" or "access" => "[" + n.Replace("]", "]]") + "]",
            _ => "\"" + n.Replace("\"", "\"\"") + "\"",
        };

        var porId = tabelas.ToDictionary(t => S(t, "id"));
        string Alias(string id) => porId.TryGetValue(id, out var t) ? Q(S(t, "alias")) : throw new InvalidOperationException("A consulta referencia uma tabela removida.");
        string Col(string id, string c) => Alias(id) + "." + Q(c);
        string Origem(JsonObject t)
        {
            var esquema = S(t, "esquema");
            return (esquema.Length > 0 ? Q(esquema) + "." : "") + Q(S(t, "nome")) + " " + Q(S(t, "alias"));
        }

        var campos = L(consulta, "campos");
        var filtros = L(consulta, "filtros").Where(f => S(f, "c").Length > 0).ToList();
        bool agrupa = campos.Any(c => S(c, "agg").Length > 0) || filtros.Any(f => S(f, "agg").Length > 0);

        string Agg(string agg, string expr) => agg switch
        {
            "" or "agrupar" => expr,
            "count" => $"COUNT({expr})",
            "countd" => provider == "access" ? throw new NotSupportedException("O Access não suporta contagem distinta.") : $"COUNT(DISTINCT {expr})",
            "sum" => $"SUM({expr})",
            "avg" => $"AVG({expr})",
            "min" => $"MIN({expr})",
            "max" => $"MAX({expr})",
            _ => throw new ArgumentException($"Agregação inválida: {agg}"),
        };

        var select = new List<string>();
        var grupo = new List<string>();
        var ordem = new List<string>();
        var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in campos)
        {
            var expr = Col(S(c, "t"), S(c, "c"));
            var agg = S(c, "agg");
            var final = Agg(agg, expr);
            var nome = S(c, "alias").Length > 0 ? S(c, "alias") : S(c, "c");
            if (!nomes.Add(nome)) throw new InvalidOperationException($"Há dois campos com o nome '{nome}'. Altere o apelido de um deles.");
            select.Add($"{final} AS {Q(nome)}");
            if (agrupa && (agg.Length == 0 || agg == "agrupar")) grupo.Add(expr);
            if (S(c, "ordem") is "asc" or "desc") ordem.Add($"{final} {S(c, "ordem").ToUpperInvariant()}");
        }
        if (select.Count == 0)
        {
            if (agrupa) throw new InvalidOperationException("Selecione os campos para agrupar.");
            select.Add(Alias(S(tabelas[0], "id")) + ".*");
        }

        var dentro = new HashSet<string> { S(tabelas[0], "id") };
        var from = Origem(tabelas[0]);
        var joins = L(consulta, "joins");
        bool primeiro = true;
        while (dentro.Count < tabelas.Count)
        {
            var j = joins.FirstOrDefault(x => dentro.Contains(S(x["a"], "t")) != dentro.Contains(S(x["b"], "t")));
            if (j is null)
            {
                var solta = tabelas.First(t => !dentro.Contains(S(t, "id")));
                throw new InvalidOperationException($"Ligue a tabela '{S(solta, "nome")}' arrastando um campo dela até outra tabela.");
            }
            var normal = dentro.Contains(S(j["a"], "t"));
            var nova = S(j[normal ? "b" : "a"], "t");
            var tipo = S(j, "tipo").ToLowerInvariant();
            if (!normal) tipo = tipo == "left" ? "right" : tipo == "right" ? "left" : tipo;
            var palavra = tipo switch
            {
                "left" => "LEFT JOIN",
                "right" => "RIGHT JOIN",
                "full" => provider is "mysql" or "access" ? throw new NotSupportedException("Este banco não suporta FULL JOIN.") : "FULL JOIN",
                _ => "INNER JOIN",
            };
            var on = joins
                .Where(x => (S(x["a"], "t") == nova && dentro.Contains(S(x["b"], "t"))) || (S(x["b"], "t") == nova && dentro.Contains(S(x["a"], "t"))))
                .Select(x => $"{Col(S(x["a"], "t"), S(x["a"], "c"))} = {Col(S(x["b"], "t"), S(x["b"], "c"))}");
            if (provider == "access" && !primeiro) from = "(" + from + ")";
            from += $"\n{palavra} {Origem(porId[nova])} ON {string.Join(" AND ", on)}";
            dentro.Add(nova);
            primeiro = false;
        }

        string Texto(string v)
        {
            if (v.Contains(';')) throw new ArgumentException("O valor do filtro não pode conter ';'.");
            if (provider == "mysql") v = v.Replace("\\", "\\\\");
            return "'" + v.Replace("'", "''") + "'";
        }

        string Literal(string v, string tipo)
        {
            v = v.Trim();
            if (tipo == "numero")
            {
                var t = v.Contains(',') ? v.Replace(".", "").Replace(',', '.') : v;
                if (!decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var n))
                    throw new ArgumentException($"'{v}' não é um número válido.");
                return n.ToString(CultureInfo.InvariantCulture);
            }
            if (tipo == "data")
            {
                string[] formatos = { "dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm", "yyyy-MM-dd HH:mm" };
                if (!DateTime.TryParseExact(v, formatos, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                    throw new ArgumentException($"'{v}' não é uma data válida (use dd/mm/aaaa).");
                var iso = d.ToString(d.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                return provider switch
                {
                    "access" => $"#{iso}#",
                    "sqlserver" => $"'{iso.Replace("-", "")}'",
                    "oracle" => d.TimeOfDay == TimeSpan.Zero ? $"DATE '{iso}'" : $"TIMESTAMP '{iso}'",
                    _ => $"'{iso}'",
                };
            }
            if (tipo == "logico")
            {
                var sim = v.ToLowerInvariant() is "1" or "true" or "sim" or "s" or "verdadeiro";
                return provider is "postgres" or "firebird" or "access" ? (sim ? "TRUE" : "FALSE") : (sim ? "1" : "0");
            }
            return Texto(v);
        }

        var where = new List<(string Ligacao, string Cond)>();
        var having = new List<(string Ligacao, string Cond)>();
        foreach (var f in filtros)
        {
            var agg = S(f, "agg");
            var expr = Agg(agg, Col(S(f, "t"), S(f, "c")));
            var tipo = agg is "count" or "countd" or "sum" or "avg" ? "numero" : S(f, "tipo");
            var op = S(f, "op");
            var v = S(f, "valor");
            var cond = op switch
            {
                "vazio" => $"{expr} IS NULL",
                "preenchido" => $"{expr} IS NOT NULL",
                "contem" => $"{expr} LIKE {Texto("%" + v + "%")}",
                "comeca" => $"{expr} LIKE {Texto(v + "%")}",
                "lista" => $"{expr} IN ({string.Join(", ", v.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => Literal(x, tipo)))})",
                "=" or "<>" or ">" or ">=" or "<" or "<=" => $"{expr} {op} {Literal(v, tipo)}",
                _ => throw new ArgumentException($"Operador de filtro inválido: {op}"),
            };
            (agg.Length > 0 ? having : where).Add((S(f, "e") == "ou" ? "OR" : "AND", cond));
        }

        static string Juntar(List<(string Ligacao, string Cond)> l)
        {
            var r = l[0].Cond;
            for (int i = 1; i < l.Count; i++) r = $"({r} {l[i].Ligacao} {l[i].Cond})";
            return r;
        }

        var distinct = S(consulta, "distinct").Equals("true", StringComparison.OrdinalIgnoreCase);
        var sql = "SELECT " + (distinct ? "DISTINCT " : "") + string.Join(",\n  ", select) + "\nFROM " + from;
        if (where.Count > 0) sql += "\nWHERE " + Juntar(where);
        if (grupo.Count > 0) sql += "\nGROUP BY " + string.Join(", ", grupo);
        if (having.Count > 0) sql += "\nHAVING " + Juntar(having);
        if (ordem.Count > 0) sql += "\nORDER BY " + string.Join(", ", ordem);
        return sql;
    }
}
