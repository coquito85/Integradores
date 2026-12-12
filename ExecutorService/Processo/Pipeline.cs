using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ExecutorService.Processo;

public sealed class ResultadoPipeline
{
    public List<string> Colunas { get; init; } = new();
    public List<string?[]> Original { get; init; } = new();
    public List<string?[]> Corrigido { get; init; } = new();
    public List<int> Indices { get; } = new();
    public int Lidas { get; set; }
    public int Removidas { get; set; }
    public int Alteracoes { get; set; }
    public List<string> Avisos { get; } = new();
    public List<string> ColunasCubo { get; set; } = new();
    public List<string?[]> LinhasCubo { get; set; } = new();
    public bool TemCubo { get; set; }

    public JsonObject ParaJson(int maxLinhas)
    {
        JsonArray Lin(List<string?[]> l) => new(l.Take(maxLinhas)
            .Select(r => (JsonNode)new JsonArray(r.Select(v => (JsonNode?)(v is null ? null : JsonValue.Create(v))).ToArray())).ToArray());
        JsonArray Col(IEnumerable<string> c) => new(c.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

        var o = new JsonObject
        {
            ["colunas"] = Col(Colunas),
            ["original"] = Lin(Original),
            ["corrigido"] = Lin(Corrigido),
            ["indices"] = new JsonArray(Indices.Take(maxLinhas).Select(i => (JsonNode)JsonValue.Create(i)!).ToArray()),
            ["lidas"] = Lidas,
            ["removidas"] = Removidas,
            ["alteracoes"] = Alteracoes,
            ["avisos"] = Col(Avisos),
        };
        if (TemCubo) o["cubo"] = new JsonObject { ["colunas"] = Col(ColunasCubo), ["linhas"] = Lin(LinhasCubo) };
        return o;
    }
}

public static class Pipeline
{
    public static ResultadoPipeline Executar(Tabela t, JsonObject processo)
    {
        var res = new ResultadoPipeline { Lidas = t.Linhas.Count };
        res.Colunas.AddRange(t.Colunas);

        var idx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < t.Colunas.Count; i++) idx.TryAdd(t.Colunas[i], i);
        var regras = (processo["correcoes"] as JsonArray)?.OfType<JsonObject>().Where(r => r["ativa"]?.ToString() != "false").ToList() ?? new();

        var plano = regras.Where(r => r["regra"]?.ToString() != "dedupe")
            .Select(r => (tipo: r["regra"]?.ToString() ?? "",
                          alvos: Alvos(r["coluna"]?.ToString(), idx, res, t.Colunas.Count).ToArray(),
                          p: r["params"] as JsonObject))
            .ToList();

        var edicoes = (processo["edicoes"] as JsonArray)?.OfType<JsonObject>()
            .Select(e => (Linha: int.TryParse(e["linha"]?.ToString(), out var l) ? l : -1, Coluna: e["coluna"]?.ToString() ?? "", Valor: e["valor"]?.ToString()))
            .Where(e => e.Linha >= 0 && idx.ContainsKey(e.Coluna))
            .GroupBy(e => e.Linha)
            .ToDictionary(g => g.Key, g => g.Select(e => (Ci: idx[e.Coluna], e.Valor)).ToList())
            ?? new Dictionary<int, List<(int Ci, string? Valor)>>();

        for (int n = 0; n < t.Linhas.Count; n++)
        {
            var linha = t.Linhas[n];
            var original = (string?[])linha.Clone();
            foreach (var (tipo, alvos, p) in plano)
                foreach (var ci in alvos)
                    linha[ci] = Aplicar(tipo, linha[ci], p);
            if (edicoes.TryGetValue(n, out var manuais))
                foreach (var (ci, valor) in manuais)
                    linha[ci] = valor;
            res.Original.Add(original);
            res.Corrigido.Add(linha);
            res.Indices.Add(n);
        }

        foreach (var r in regras.Where(x => x["regra"]?.ToString() == "dedupe"))
        {
            var chaves = Alvos(r["coluna"]?.ToString(), idx, res, t.Colunas.Count).ToArray();
            var vistos = new HashSet<string>();
            var novoC = new List<string?[]>(res.Corrigido.Count);
            var novoO = new List<string?[]>(res.Corrigido.Count);
            var novoI = new List<int>(res.Corrigido.Count);
            for (int i = 0; i < res.Corrigido.Count; i++)
            {
                var k = string.Join("\u001f", chaves.Select(c => res.Corrigido[i][c] ?? "\u0000"));
                if (!vistos.Add(k)) { res.Removidas++; continue; }
                novoC.Add(res.Corrigido[i]); novoO.Add(res.Original[i]); novoI.Add(res.Indices[i]);
            }
            res.Corrigido.Clear(); res.Corrigido.AddRange(novoC);
            res.Original.Clear(); res.Original.AddRange(novoO);
            res.Indices.Clear(); res.Indices.AddRange(novoI);
        }

        for (int i = 0; i < res.Corrigido.Count; i++)
            for (int c = 0; c < res.Colunas.Count; c++)
                if (res.Corrigido[i][c] != res.Original[i][c]) res.Alteracoes++;

        if (processo["cubo"] is JsonObject cubo && cubo["ativo"]?.ToString().Equals("true", StringComparison.OrdinalIgnoreCase) == true)
            MontarCubo(res, cubo, idx);

        return res;
    }

    private static IEnumerable<int> Alvos(string? colunas, Dictionary<string, int> idx, ResultadoPipeline res, int total)
    {
        if (string.IsNullOrWhiteSpace(colunas) || colunas.Trim() == "*") return Enumerable.Range(0, total);
        var lista = new List<int>();
        foreach (var nome in colunas.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (idx.TryGetValue(nome, out var i)) lista.Add(i);
            else if (!res.Avisos.Contains($"Coluna '{nome}' não existe na origem.")) res.Avisos.Add($"Coluna '{nome}' não existe na origem.");
        }
        return lista;
    }

    private static string? Aplicar(string tipo, string? v, JsonObject? p)
    {
        string P(string k) => p?[k]?.ToString() ?? "";
        switch (tipo)
        {
            case "trim": return v?.Trim();
            case "upper": return v?.ToUpper(new CultureInfo("pt-BR"));
            case "lower": return v?.ToLower(new CultureInfo("pt-BR"));
            case "title": return v is null ? null : new CultureInfo("pt-BR").TextInfo.ToTitleCase(v.ToLower(new CultureInfo("pt-BR")));
            case "replace":
                return v is null || P("de").Length == 0 ? v : v.Replace(P("de"), P("para"));
            case "regex":
                try { return v is null || P("padrao").Length == 0 ? v : Regex.Replace(v, P("padrao"), P("para"), RegexOptions.None, TimeSpan.FromMilliseconds(200)); }
                catch { return v; }
            case "default":
                return string.IsNullOrWhiteSpace(v) ? P("valor") : v;
            case "digits":
                return v is null ? null : new string(v.Where(char.IsDigit).ToArray());
            case "numberbr":
                if (v is null) return null;
                var s = v.Trim().Replace("R$", "").Replace(" ", "");
                return decimal.TryParse(s, NumberStyles.Number, new CultureInfo("pt-BR"), out var d)
                    ? d.ToString(CultureInfo.InvariantCulture) : v;
            case "date":
                if (v is null) return null;
                var fmt = P("formato") is { Length: > 0 } f ? f : "dd/MM/yyyy";
                return DateTime.TryParseExact(v.Trim(), fmt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                    ? dt.ToString("yyyy-MM-dd") : v;
            default: return v;
        }
    }

    private static void MontarCubo(ResultadoPipeline res, JsonObject cubo, Dictionary<string, int> idx)
    {
        var dims = (cubo["dimensoes"] as JsonArray)?.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() ?? new();
        var meds = (cubo["medidas"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        if (dims.Count == 0 && meds.Count == 0) return;

        var di = new List<int>();
        foreach (var d in dims)
            if (idx.TryGetValue(d, out var i)) di.Add(i); else res.Avisos.Add($"Dimensão '{d}' não existe.");

        var mi = new List<(int col, string agg, string nome)>();
        foreach (var m in meds)
        {
            var col = m["coluna"]?.ToString() ?? ""; var agg = m["agg"]?.ToString() ?? "soma";
            if (agg == "contagem" && col.Length == 0) { mi.Add((-1, agg, "Contagem")); continue; }
            if (idx.TryGetValue(col, out var i)) mi.Add((i, agg, $"{Rotulo(agg)} de {col}"));
            else res.Avisos.Add($"Medida '{col}' não existe.");
        }

        var grupos = new Dictionary<string, (string?[] dim, List<string?[]> linhas)>();
        foreach (var l in res.Corrigido)
        {
            var dv = di.Select(i => l[i]).ToArray();
            var k = string.Join("\u001f", dv.Select(x => x ?? ""));
            if (!grupos.TryGetValue(k, out var g)) grupos[k] = g = (dv, new());
            g.linhas.Add(l);
        }

        res.ColunasCubo = dims.Where(d => idx.ContainsKey(d)).Concat(mi.Select(m => m.nome)).ToList();
        foreach (var g in grupos.Values.OrderBy(g => string.Join("|", g.dim)))
        {
            var linha = new List<string?>(g.dim);
            foreach (var (col, agg, _) in mi)
            {
                if (agg == "contagem") { linha.Add(g.linhas.Count(l => col < 0 || !string.IsNullOrEmpty(l[col])).ToString()); continue; }
                var nums = g.linhas.Select(l => decimal.TryParse(l[col], NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? (decimal?)n : null)
                                   .Where(n => n.HasValue).Select(n => n!.Value).ToList();
                linha.Add(nums.Count == 0 ? null : (agg switch
                {
                    "media" => nums.Average(),
                    "min" => nums.Min(),
                    "max" => nums.Max(),
                    _ => nums.Sum(),
                }).ToString(CultureInfo.InvariantCulture));
            }
            res.LinhasCubo.Add(linha.ToArray());
        }
        res.TemCubo = true;
    }

    private static string Rotulo(string agg) => agg switch
    { "media" => "Média", "min" => "Mínimo", "max" => "Máximo", "contagem" => "Contagem", _ => "Soma" };
}