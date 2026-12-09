using System.Data.Common;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Xml.Linq;
using ClosedXML.Excel;
using DataAnalyzer.Services;
using ReferenciaFactory.Classes;
using ReferenciaStandard.Entidades;

namespace DataAnalyzer.Engine;

/// <summary>Tabela em memória: colunas + linhas (valores sempre texto; a tipagem vem das correções).</summary>
public sealed class Tabela
{
    public List<string> Colunas { get; } = new();
    public List<string?[]> Linhas { get; } = new();
}

/// <summary>Lê a origem de um processo: banco, CSV, TXT, JSON ou XML.</summary>
public static class SourceReader
{
    static SourceReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static string S(JsonNode? n, string chave) => n?[chave]?.ToString() ?? "";

    /// <param name="limite">0 = todas as linhas.</param>
    public static Tabela Ler(JsonObject con, string objeto, int limite, CancellationToken ct = default)
    {
        return S(con, "tipo").ToLowerInvariant() switch
        {
            "db" => LerBanco(con, objeto, limite, ct),
            "csv" or "txt" => LerDelimitado(con, limite, ct),
            "json" => LerJson(con, limite),
            "xml" => LerXml(con, limite),
            "xl" => LerExcel(con, limite, ct),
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

    // ---------------------------------------------------------------- CSV / TXT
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
            if (campos.Length == 1 && campos[0].Length == 0) continue; // linha em branco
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

    // ---------------------------------------------------------------- Excel
    private static Tabela LerExcel(JsonObject con, int limite, CancellationToken ct)
    {
        var arquivo = ArquivoOuErro(con);
        var nome = S(con, "planilha").Trim();
        bool cab = !string.Equals(S(con, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);

        // abre com FileShare.ReadWrite: o usuário pode estar com a planilha aberta no Excel
        using var fs = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var wb = new XLWorkbook(fs);
        IXLWorksheet ws;
        if (nome.Length == 0) ws = wb.Worksheets.First();
        else if (!wb.Worksheets.TryGetWorksheet(nome, out ws!))
            throw new ArgumentException($"A planilha '{nome}' não existe no arquivo. Planilhas: {string.Join(", ", wb.Worksheets.Select(w => w.Name))}.");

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

    // ---------------------------------------------------------------- JSON
    private static Tabela LerJson(JsonObject con, int limite)
    {
        var raiz = JsonNode.Parse(File.ReadAllText(ArquivoOuErro(con)));
        var arr = raiz as JsonArray
                  ?? (raiz as JsonObject)?.Select(p => p.Value).OfType<JsonArray>().FirstOrDefault()
                  ?? throw new InvalidDataException("O JSON precisa ser uma lista de objetos (ou conter uma).");

        var itens = arr.OfType<JsonObject>().ToList();
        var t = new Tabela();
        foreach (var o in itens) foreach (var p in o) if (!t.Colunas.Contains(p.Key)) t.Colunas.Add(p.Key);
        foreach (var o in itens)
        {
            t.Linhas.Add(t.Colunas.Select(c => o[c] switch
            {
                null => null,
                JsonValue v => v.ToString(),
                var n => n.ToJsonString(),
            }).ToArray());
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    // ---------------------------------------------------------------- XML
    private static Tabela LerXml(JsonObject con, int limite)
    {
        var no = XDocument.Load(ArquivoOuErro(con)).Root ?? throw new InvalidDataException("XML vazio.");
        while (no.Elements().Count() == 1 && no.Elements().First().HasElements) no = no.Elements().First();

        var grupo = no.Elements().GroupBy(e => e.Name).OrderByDescending(g => g.Count()).FirstOrDefault()
                    ?? throw new InvalidDataException("Nenhum registro repetido encontrado no XML.");

        var regs = grupo.Select(e =>
        {
            var d = new Dictionary<string, string?>();
            foreach (var a in e.Attributes()) d[a.Name.LocalName] = a.Value;
            foreach (var f in e.Elements()) d[f.Name.LocalName] = f.HasElements ? f.ToString(System.Xml.Linq.SaveOptions.DisableFormatting) : f.Value;
            if (d.Count == 0) d[e.Name.LocalName] = e.Value;
            return d;
        }).ToList();

        var t = new Tabela();
        foreach (var d in regs) foreach (var k in d.Keys) if (!t.Colunas.Contains(k)) t.Colunas.Add(k);
        foreach (var d in regs)
        {
            t.Linhas.Add(t.Colunas.Select(c => d.TryGetValue(c, out var v) ? v : null).ToArray());
            if (limite > 0 && t.Linhas.Count >= limite) break;
        }
        return t;
    }

    // ---------------------------------------------------------------- Banco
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

        using var cn = FabricaConexao.Criar(con);
        cn.Open();
        using var cmd = cn.CreateCommand();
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

    // ---------------------------------------------------------------- util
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

/// <summary>
/// Cria a DbConnection do provider da conexão cadastrada. Reaproveita o ReferenciaFactory
/// (strings de conexão, drivers e detecção do provider OLE DB do Access): SQL Server, PostgreSQL, MySQL,
/// Oracle, Firebird, SQLite e Access.
/// </summary>
public static class FabricaConexao
{
    /// <param name="escrita">true = destino (o SQLite abre em leitura/escrita e cria o arquivo se faltar).</param>
    public static DbConnection Criar(JsonObject c, bool escrita = false)
    {
        string S(string k) => SourceReader.S(c, k);
        bool Marcado(string k) => string.Equals(S(k), "true", StringComparison.OrdinalIgnoreCase);

        var chave = S("provider").ToLowerInvariant();
        if (!ProviderCatalog.TryGet(chave, out var prov) || prov.IsFile)
            throw new NotSupportedException($"Provider '{chave}' não suportado para banco de dados.");

        var perfil = new ConnectionProfile { ProviderKey = prov.Key };
        var raw = S("stringConexao");
        if (raw.Length > 0 && prov.SupportsRaw)
        {
            perfil.Mode = "raw";
            perfil.RawConnectionString = raw;
        }
        else
        {
            var f = perfil.Fields;
            f["server"] = S("servidor");
            f["port"] = S("porta");
            f["database"] = S("banco");
            f["user"] = S("usuario");
            f["password"] = Segredos.Revelar(S("senha"));
            f["integrated"] = Marcado("winauth") ? "true" : "false";
            f["file"] = S("arquivo");
            f["dbpassword"] = f["password"];
            f["connectTimeout"] = "10";
            if (prov.Key == "sqlite" && escrita) f["extra"] = "Mode=ReadWriteCreate";
        }

        var cn = DatabaseConnection.GetFactory(prov.Key).CreateConnection()
                 ?? throw new InvalidOperationException($"O driver de {prov.DisplayName} não criou a conexão.");
        cn.ConnectionString = DatabaseConnection.BuildConnectionString(perfil);
        return cn;
    }
}
