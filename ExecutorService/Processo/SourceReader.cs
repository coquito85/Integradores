using System.Data.Common;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Globalization;
using ClosedXML.Excel;
using ReferenciaFactory.Classes;
using ReferenciaStandard.Helpers;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace ExecutorService.Processo;

public sealed class Tabela
{
    public List<string> Colunas { get; } = new();
    public List<string?[]> Linhas { get; } = new();
}

public static class SourceReader
{
    static SourceReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static string S(JsonNode? n, string chave) => n?[chave]?.ToString() ?? "";

    public static DatabaseConnection Abrir(JsonObject con, bool escrita = false) =>
        DatabaseConnection.Open(DatabaseConnection.CriarPerfil(con, Segredos.Revelar(S(con, "senha")), escrita));

    public static Tabela Ler(JsonObject con, string objeto, int limite, CancellationToken ct = default)
    {
        return S(con, "tipo").ToLowerInvariant() switch
        {
            "db" => LerBanco(con, objeto, limite, ct),
            "csv" or "txt" => LerDelimitado(con, limite, ct),
            "json" => LerJson(con, limite),
            "xml" => LerXml(con, limite),
            "xl" => LerExcel(con, limite, ct),
            "online" => ComPlanilhaBaixada(con, ct, local => objeto.StartsWith("juncao:")
                ? LerJuncao(local, objeto[7..], limite, ct)
                : LerExcel(ComAbas(local, objeto), limite, ct)),
            var t => throw new NotSupportedException($"Tipo de origem '{t}' ainda não é suportado."),
        };
    }

    internal static char Separador(JsonObject con) => S(con, "delimitador") switch
    {
        "" => ';',
        "tab" or "\\t" => '\t',
        var d => d[0],
    };

    internal static Encoding Codificacao(JsonObject con) => S(con, "encoding").ToLowerInvariant() switch
    {
        "latin1" or "windows-1252" => Encoding.GetEncoding(1252),
        "utf-16" => Encoding.Unicode,
        _ => new UTF8Encoding(false),
    };

    private static Tabela LerDelimitado(JsonObject con, int limite, CancellationToken ct)
    {
        var arquivo = ArquivoOuErro(con);
        var sep = Separador(con);
        var enc = Codificacao(con);
        bool cab = !string.Equals(S(con, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);

        var t = new Tabela();
        using var rd = new StreamReader(arquivo, enc, true);
        bool primeira = true;
        foreach (var campos in ParseDelimitado(rd, sep))
        {
            ct.ThrowIfCancellationRequested();
            if (campos.Length == 1 && campos[0].Length == 0) continue;
            if (primeira)
            {
                primeira = false;
                if (cab) { t.Colunas.AddRange(NomesUnicos(campos)); continue; }
                for (int i = 0; i < campos.Length; i++) t.Colunas.Add($"Coluna{i + 1}");
            }
            var linha = new string?[t.Colunas.Count];
            for (int i = 0; i < linha.Length && i < campos.Length; i++) linha[i] = campos[i];
            t.Linhas.Add(linha);
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    private static IEnumerable<string[]> ParseDelimitado(TextReader r, char sep)
    {
        var sb = new StringBuilder(); var row = new List<string>(); bool aspas = false; int c;
        while ((c = r.Read()) >= 0)
        {
            char ch = (char)c;
            if (aspas)
            {
                if (ch == '"') { if (r.Peek() == '"') { sb.Append('"'); r.Read(); } else aspas = false; }
                else sb.Append(ch);
            }
            else if (ch == '"') aspas = true;
            else if (ch == sep) { row.Add(sb.ToString()); sb.Clear(); }
            else if (ch == '\r') { }
            else if (ch == '\n') { row.Add(sb.ToString()); sb.Clear(); yield return row.ToArray(); row.Clear(); }
            else sb.Append(ch);
        }
        if (sb.Length > 0 || row.Count > 0) { row.Add(sb.ToString()); yield return row.ToArray(); }
    }

    private static Tabela LerExcel(JsonObject con, int limite, CancellationToken ct)
    {
        var arquivo = ArquivoOuErro(con);
        var nome = S(con, "planilha").Trim();
        bool cab = !string.Equals(S(con, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);

        using var fs = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var wb = new XLWorkbook(fs);
        if (nome.Length == 0) return LerAba(wb.Worksheets.First(), cab, limite, ct);
        if (wb.Worksheets.TryGetWorksheet(nome, out var unica)) return LerAba(unica, cab, limite, ct);

        // "*" = todas as abas; ou vários nomes separados por vírgula
        var nomes = nome == "*"
            ? wb.Worksheets.Select(w => w.Name).ToArray()
            : nome.Split(new[] { ',', '/' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var abas = new List<IXLWorksheet>();
        foreach (var n in nomes)
        {
            if (!wb.Worksheets.TryGetWorksheet(n, out var ws))
                throw new ArgumentException($"A planilha '{n}' não existe no arquivo. Planilhas: {string.Join(", ", wb.Worksheets.Select(w => w.Name))}.");
            abas.Add(ws);
        }
        return JuntarAbas(abas, cab, limite, ct);
    }

    /// <summary>Junta as abas em uma tabela: colunas casadas pelo nome e uma coluna com o nome da aba.</summary>
    private static Tabela JuntarAbas(List<IXLWorksheet> abas, bool cab, int limite, CancellationToken ct)
    {
        var lidas = abas.Select(ws => (ws.Name, Dados: LerAba(ws, cab, limite, ct))).ToList();

        var total = new Tabela();
        total.Colunas.Add("Aba da planilha");
        var indice = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, dados) in lidas)
            foreach (var col in dados.Colunas)
                if (indice.TryAdd(col, total.Colunas.Count)) total.Colunas.Add(col);

        // na prévia (limite > 0) as linhas são repartidas, para todas as abas aparecerem
        var cota = new int[lidas.Count];
        int restante = limite > 0 ? limite : int.MaxValue;
        if (limite <= 0) for (int a = 0; a < cota.Length; a++) cota[a] = lidas[a].Dados.Linhas.Count;
        else
            for (bool andou = true; andou && restante > 0;)
            {
                andou = false;
                for (int a = 0; a < cota.Length && restante > 0; a++)
                    if (cota[a] < lidas[a].Dados.Linhas.Count) { cota[a]++; restante--; andou = true; }
            }

        for (int a = 0; a < lidas.Count; a++)
        {
            var (aba, dados) = lidas[a];
            foreach (var origem in dados.Linhas.Take(cota[a]))
            {
                var linha = new string?[total.Colunas.Count];
                linha[0] = aba;
                for (int i = 0; i < origem.Length; i++) linha[indice[dados.Colunas[i]]] = origem[i];
                total.Linhas.Add(linha);
            }
        }
        return total;
    }

    private static Tabela LerAba(IXLWorksheet ws, bool cab, int limite, CancellationToken ct)
    {
        var t = new Tabela();
        var usado = ws.RangeUsed();
        if (usado is null) return t;

        int l0 = usado.RangeAddress.FirstAddress.RowNumber, l1 = usado.RangeAddress.LastAddress.RowNumber;
        int c0 = usado.RangeAddress.FirstAddress.ColumnNumber, c1 = usado.RangeAddress.LastAddress.ColumnNumber;
        int n = c1 - c0 + 1;

        bool primeira = true;
        for (int r = l0; r <= l1; r++)
        {
            ct.ThrowIfCancellationRequested();
            var campos = new string?[n];
            bool vazia = true;
            for (int c = 0; c < n; c++)
            {
                campos[c] = CelulaTexto(ws.Cell(r, c0 + c));
                if (!string.IsNullOrEmpty(campos[c])) vazia = false;
            }
            if (vazia) continue;

            if (primeira)
            {
                primeira = false;
                if (cab) { t.Colunas.AddRange(NomesUnicos(campos.Select(x => x ?? "").ToArray())); continue; }
                for (int i = 0; i < n; i++) t.Colunas.Add($"Coluna{i + 1}");
            }
            t.Linhas.Add(campos);
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    // ---------------------------------------------- planilha online (Google Sheets / Excel Online), só leitura

    /// <summary>"abas:A/B" vem da tela de Consulta e vale mais que o campo Planilha da conexão.</summary>
    private static JsonObject ComAbas(JsonObject con, string objeto)
    {
        if (objeto.StartsWith("abas:")) con["planilha"] = objeto[5..];
        return con;
    }

    /// <summary>Cada aba como uma "tabela" da tela de Consulta.</summary>
    public static JsonArray ListarAbas(JsonObject con) => ComPlanilhaBaixada(con, default, local =>
    {
        using var wb = new XLWorkbook(S(local, "arquivo"));
        return new JsonArray(wb.Worksheets.Select(w => (JsonNode)new JsonObject { ["nome"] = w.Name, ["esquema"] = "" }).ToArray());
    });

    public static JsonArray ColunasDaAba(JsonObject con, string aba) => ComPlanilhaBaixada(con, default, local =>
    {
        local["planilha"] = aba;
        var t = LerExcel(local, 1, default);
        return new JsonArray(t.Colunas.Select(c => (JsonNode)new JsonObject { ["nome"] = c, ["tipo"] = "texto" }).ToArray());
    });

    // ---------------------------------------------- ligações (join) entre abas, feitas na tela de Consulta

    private static Tabela LerJuncao(JsonObject con, string json, int limite, CancellationToken ct)
    {
        const int maximo = 1_000_000;
        var spec = JsonNode.Parse(json)!.AsObject();
        bool cab = !string.Equals(S(con, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);
        using var wb = new XLWorkbook(S(con, "arquivo"));
        var abas = spec["abas"]!.AsArray().Select(a => a!.ToString()).ToList();
        var dados = abas.ToDictionary(a => a, a => wb.Worksheets.TryGetWorksheet(a, out var ws)
            ? LerAba(ws, cab, 0, ct)
            : throw new ArgumentException($"A aba '{a}' não existe mais na planilha."));

        var pendentes = spec["joins"]!.AsArray().Select(j => (Tipo: S(j, "tipo"), A: S(j, "a"), Ac: S(j, "ac"), B: S(j, "b"), Bc: S(j, "bc"))).ToList();

        var total = new Tabela();
        var posicao = new Dictionary<(string Aba, string Col), int>();
        var dentro = new HashSet<string>();

        void Colunas(string aba)
        {
            dentro.Add(aba);
            foreach (var col in dados[aba].Colunas)
            {
                var nome = total.Colunas.Contains(col, StringComparer.OrdinalIgnoreCase) ? $"{col}_{aba}" : col;
                var final = nome; int k = 2;
                while (total.Colunas.Contains(final, StringComparer.OrdinalIgnoreCase)) final = $"{nome}{k++}";
                posicao[(aba, col)] = total.Colunas.Count;
                total.Colunas.Add(final);
            }
        }
        int Indice(string aba, string col) => dados[aba].Colunas.IndexOf(col) is var i && i >= 0
            ? i : throw new ArgumentException($"A coluna '{col}' não existe na aba '{aba}'. Refaça a ligação.");
        static string Chave(string? v) => (v ?? "").Trim().ToUpperInvariant();

        var primeira = pendentes[0].A;
        Colunas(primeira);
        var linhas = dados[primeira].Linhas.Select(l => (string?[])l.Clone()).ToList();

        while (pendentes.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            int n = pendentes.FindIndex(p => dentro.Contains(p.A) || dentro.Contains(p.B));
            if (n < 0) throw new ArgumentException("Há ligações separadas. Ligue todas as abas entre si.");
            var j = pendentes[n];
            pendentes.RemoveAt(n);
            Indice(j.A, j.Ac); Indice(j.B, j.Bc);

            if (dentro.Contains(j.A) && dentro.Contains(j.B))   // segunda ligação entre abas já unidas: vira condição
            {
                int x = posicao[(j.A, j.Ac)], y = posicao[(j.B, j.Bc)];
                linhas = linhas.Where(l => Chave(l[x]) == Chave(l[y])).ToList();
                continue;
            }

            bool invertido = !dentro.Contains(j.A);
            var (velha, colVelha, nova, colNova) = invertido ? (j.B, j.Bc, j.A, j.Ac) : (j.A, j.Ac, j.B, j.Bc);
            bool mantemAtual = j.Tipo == "full" || j.Tipo == (invertido ? "right" : "left");
            bool mantemNova = j.Tipo == "full" || j.Tipo == (invertido ? "left" : "right");

            int ondeEsta = posicao[(velha, colVelha)], naNova = Indice(nova, colNova), inicio = total.Colunas.Count;
            var mapa = dados[nova].Linhas.Where(l => Chave(l[naNova]).Length > 0).ToLookup(l => Chave(l[naNova]));
            Colunas(nova);
            var usadas = new HashSet<string?[]>();
            var saida = new List<string?[]>();

            void Emitir(string?[]? atual, string?[]? outra)
            {
                var r = new string?[total.Colunas.Count];
                atual?.CopyTo(r, 0);
                outra?.CopyTo(r, inicio);
                saida.Add(r);
                if (saida.Count > maximo) throw new InvalidOperationException("A ligação gerou mais de 1.000.000 de linhas. Confira as colunas ligadas.");
            }

            foreach (var l in linhas)
            {
                ct.ThrowIfCancellationRequested();
                bool achou = false;
                foreach (var m in mapa[Chave(l[ondeEsta])]) { achou = true; usadas.Add(m); Emitir(l, m); }
                if (!achou && mantemAtual) Emitir(l, null);
            }
            if (mantemNova)
                foreach (var m in dados[nova].Linhas.Where(x => !usadas.Contains(x))) Emitir(null, m);
            linhas = saida;
        }

        var soltas = abas.Where(a => !dentro.Contains(a)).ToList();
        if (soltas.Count > 0)
            throw new ArgumentException($"Sem ligação: {string.Join(", ", soltas)}. Ligue essas abas ou remova-as do quadro.");

        total.Linhas.AddRange(limite > 0 ? linhas.Take(limite) : linhas);
        return total;
    }

    public static string TestarOnline(JsonObject con) => ComPlanilhaBaixada(con, default, local =>
    {
        var t = LerExcel(local, 0, default);
        bool cab = !string.Equals(S(local, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);
        using var wb = new XLWorkbook(S(local, "arquivo"));
        var abas = wb.Worksheets.Select(w =>
        {
            try { return $"{w.Name}: {LerAba(w, cab, 0, default).Linhas.Count}"; }
            catch (Exception ex) { return $"{w.Name}: erro ({ex.Message})"; }
        });
        return $"Planilha ok · serão lidas {t.Linhas.Count} linhas · por aba: {string.Join(", ", abas)}";
    });

    /// <summary>Baixa para um .xlsx temporário, entrega como conexão "xl" e apaga o arquivo no final.</summary>
    private static T ComPlanilhaBaixada<T>(JsonObject con, CancellationToken ct, Func<JsonObject, T> ler)
    {
        var temp = Path.Combine(Path.GetTempPath(), $"da_online_{Guid.NewGuid():N}.xlsx");
        try
        {
            Baixar(S(con, "url").Trim(), temp, ct).GetAwaiter().GetResult();
            var local = (JsonObject)con.DeepClone();
            local["tipo"] = "xl";
            local["arquivo"] = temp;
            return ler(local);
        }
        finally { try { File.Delete(temp); } catch { } }
    }

    private static IEnumerable<string> EnderecosDownload(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Cole o link completo da planilha (começando com https://).");

        var host = u.Host.ToLowerInvariant();
        if (host == "docs.google.com")
        {
            var m = Regex.Match(u.AbsolutePath, @"^/spreadsheets/d/([\w-]+)");
            if (!m.Success) throw new ArgumentException("Esse link não é de uma planilha do Google.");
            var id = m.Groups[1].Value;
            yield return $"https://docs.google.com/spreadsheets/d/{id}/export?format=xlsx";
            // .xlsx enviado ao Drive: a exportação não vale, baixa o arquivo original
            yield return $"https://drive.google.com/uc?export=download&id={id}";
        }
        else if (host.EndsWith(".sharepoint.com") || host is "1drv.ms" or "onedrive.live.com")
        {
            var semAncora = u.GetLeftPart(UriPartial.Query);
            yield return semAncora + (u.Query.Length > 0 ? "&" : "?") + "download=1";
        }
        else throw new ArgumentException("Use um link do Google Sheets ou do Excel Online (OneDrive/SharePoint).");
    }

    private static async Task Baixar(string url, string destino, CancellationToken ct)
    {
        const long limiteBytes = 100 * 1024 * 1024;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
            foreach (var alvo in EnderecosDownload(url))
            {
                using var r = await http.GetAsync(alvo, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!r.IsSuccessStatusCode) continue;
                if (r.Content.Headers.ContentLength > limiteBytes)
                    throw new InvalidOperationException("A planilha passa de 100 MB.");
                await using (var f = File.Create(destino))
                    await r.Content.CopyToAsync(f, ct);
                if (EhXlsx(destino)) return;     // página de login não é um .xlsx
            }
        }
        catch (HttpRequestException ex) { throw new InvalidOperationException("Falha ao acessar a planilha: " + ex.Message); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("A planilha demorou demais para responder.");
        }
        throw new InvalidOperationException("Não foi possível baixar a planilha. Compartilhe como \"Qualquer pessoa com o link\" (leitura).");
    }

    private static bool EhXlsx(string arquivo)
    {
        try
        {
            using var zip = ZipFile.OpenRead(arquivo);
            return zip.GetEntry("xl/workbook.xml") is not null;
        }
        catch (InvalidDataException) { return false; }
    }

    private static string? CelulaTexto(IXLCell c)
    {
        if (c.IsEmpty()) return null;
        switch (c.DataType)
        {
            case XLDataType.DateTime:
                {
                    var d = c.GetDateTime();
                    return d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                                                        : d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                }
            case XLDataType.Number: return c.GetDouble().ToString("R", CultureInfo.InvariantCulture);
            case XLDataType.Boolean: return c.GetBoolean() ? "true" : "false";
            default: return c.GetString();
        }
    }

    private static Tabela LerJson(JsonObject con, int limite)
    {
        var itens = JsonHelper.LerRegistros(ArquivoOuErro(con));
        var t = new Tabela();
        foreach (var o in itens) foreach (var p in o) if (!t.Colunas.Contains(p.Key)) t.Colunas.Add(p.Key);
        foreach (var o in itens)
        {
            t.Linhas.Add(t.Colunas.Select(c => JsonHelper.NoParaTexto(o[c])).ToArray());
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    private static Tabela LerXml(JsonObject con, int limite)
    {
        var regs = XmlHelper.LerRegistros(ArquivoOuErro(con));
        var t = new Tabela();
        foreach (var d in regs) foreach (var k in d.Keys) if (!t.Colunas.Contains(k)) t.Colunas.Add(k);
        foreach (var d in regs)
        {
            t.Linhas.Add(t.Colunas.Select(c => d.TryGetValue(c, out var v) ? v : null).ToArray());
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    private static readonly Regex NomeSeguro = new(@"^[\w\.\[\]""`\- ]+$", RegexOptions.Compiled);

    private static Tabela LerBanco(JsonObject con, string objeto, int limite, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(objeto)) throw new ArgumentException("Informe a tabela, view ou SELECT de origem.");
        objeto = objeto.Trim();

        string sql;
        if (objeto.StartsWith("select ", StringComparison.OrdinalIgnoreCase))
        {
            if (objeto.Contains(';')) throw new ArgumentException("Use um único SELECT, sem ';'.");
            sql = objeto;
        }
        else
        {
            if (!NomeSeguro.IsMatch(objeto)) throw new ArgumentException("Nome de tabela/view inválido.");
            sql = $"SELECT * FROM {objeto}";
        }

        using var db = Abrir(con);
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandTimeout = db.CommandTimeoutSeconds;
        cmd.CommandText = sql;
        using var rd = cmd.ExecuteReader();

        var t = new Tabela();
        for (int i = 0; i < rd.FieldCount; i++) t.Colunas.Add(rd.GetName(i));
        while (rd.Read())
        {
            ct.ThrowIfCancellationRequested();
            var linha = new string?[rd.FieldCount];
            for (int i = 0; i < linha.Length; i++)
                linha[i] = rd.IsDBNull(i) ? null : Convert.ToString(rd.GetValue(i), System.Globalization.CultureInfo.InvariantCulture);
            t.Linhas.Add(linha);
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    private static string ArquivoOuErro(JsonObject con)
    {
        var f = S(con, "arquivo");
        if (string.IsNullOrWhiteSpace(f)) throw new ArgumentException("A conexão não tem arquivo configurado.");
        if (!File.Exists(f)) throw new FileNotFoundException("Arquivo não encontrado: " + f);
        return f;
    }

    private static IEnumerable<string> NomesUnicos(string[] nomes)
    {
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < nomes.Length; i++)
        {
            var n = string.IsNullOrWhiteSpace(nomes[i]) ? $"Coluna{i + 1}" : nomes[i].Trim();
            var b = n; int k = 2;
            while (!vistos.Add(n)) n = $"{b}_{k++}";
            yield return n;
        }
    }
}