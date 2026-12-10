using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json.Nodes;
using ReferenciaFactory.Classes;

namespace ExecutorService.Processo;

public static class EsquemaBanco
{
    public static JsonArray Tabelas(JsonObject con)
    {
        var tipo = SourceReader.S(con, "tipo").ToLowerInvariant();
        var lista = new JsonArray();
        void Add(string? esquema, string nome) => lista.Add(new JsonObject { ["esquema"] = esquema ?? "", ["nome"] = nome });

        if (tipo == "xl")
        {
            using var fs = new System.IO.FileStream(SourceReader.S(con, "arquivo"), System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite);
            using var wb = new ClosedXML.Excel.XLWorkbook(fs);
            foreach (var ws in wb.Worksheets) Add("", ws.Name);
            return lista;
        }
        if (tipo != "db")
        {
            Add("", System.IO.Path.GetFileName(SourceReader.S(con, "arquivo")));
            return lista;
        }

        var prov = Provider(con);
        var d = prov.Dialect;
        using var cn = FabricaConexao.Criar(con);
        cn.Open();
        if (d.UsesGetSchema)
        {
            var linhas = cn.GetSchema("Tables").Rows.Cast<DataRow>()
                .Where(r => Convert.ToString(r["TABLE_TYPE"]) is "TABLE" or "VIEW")
                .Select(r => Convert.ToString(r["TABLE_NAME"]) ?? "")
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
            foreach (var n in linhas) Add("", n);
            return lista;
        }
        using var cmd = cn.CreateCommand();
        cmd.CommandText = d.ListTablesSql!;
        using var rd = cmd.ExecuteReader();
        while (rd.Read())
        {
            if (d.TablesHaveSchema) Add(Convert.ToString(rd.GetValue(0)), Convert.ToString(rd.GetValue(1)) ?? "");
            else Add("", (Convert.ToString(rd.GetValue(0)) ?? "").Trim());
        }
        return lista;
    }

    public static JsonArray Colunas(JsonObject con, string esquema, string nome)
    {
        var lista = new JsonArray();
        void Add(string n, string tipo, string nativo) => lista.Add(new JsonObject { ["nome"] = n, ["tipo"] = tipo, ["nativo"] = nativo });

        if (SourceReader.S(con, "tipo").ToLowerInvariant() != "db")
        {
            var alvo = con;
            if (SourceReader.S(con, "tipo") == "xl" && nome.Length > 0)
            {
                alvo = (JsonObject)con.DeepClone();
                alvo["planilha"] = nome;
            }
            var t = SourceReader.Ler(alvo, "", 200);
            for (int i = 0; i < t.Colunas.Count; i++)
            {
                var tipo = Inferir(t.Linhas.Select(l => l[i]));
                Add(t.Colunas[i], tipo, "arquivo");
            }
            return lista;
        }

        var d = Provider(con).Dialect;
        var alvoSql = (esquema.Length > 0 ? d.Quote(esquema) + "." : "") + d.Quote(nome);
        using var cn = FabricaConexao.Criar(con);
        cn.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM {alvoSql} WHERE 1 = 0";
        using var rd = cmd.ExecuteReader();
        for (int i = 0; i < rd.FieldCount; i++)
        {
            Type? clr = null;
            var nativo = "";
            try { clr = rd.GetFieldType(i); } catch (Exception ex) when (ex is DbException or InvalidOperationException or NotSupportedException) { }
            try { nativo = rd.GetDataTypeName(i); } catch (Exception ex) when (ex is DbException or InvalidOperationException or NotSupportedException) { }
            Add(rd.GetName(i), Categoria(clr, nativo), nativo);
        }
        return lista;
    }

    private static ProviderInfo Provider(JsonObject con) =>
        ProviderCatalog.TryGet(SourceReader.S(con, "provider"), out var p) && !p.IsFile
            ? p
            : throw new NotSupportedException("Provider não suportado para banco de dados.");

    private static string Categoria(Type? t, string nativo)
    {
        var n = nativo.ToUpperInvariant();
        if (n.Contains("DATE") || n.Contains("TIME")) return "data";
        if (n.Contains("BOOL") || n == "BIT") return "logico";
        if (t is null) return "outro";
        if (t == typeof(byte[])) return "binario";
        if (t == typeof(bool)) return "logico";
        if (t == typeof(DateTime) || t == typeof(DateTimeOffset) || t == typeof(TimeSpan)) return "data";
        if (t == typeof(string) || t == typeof(char)) return "texto";
        return Type.GetTypeCode(t) is >= TypeCode.SByte and <= TypeCode.Decimal ? "numero" : "outro";
    }

    private static string Inferir(IEnumerable<string?> valores)
    {
        var v = valores.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).ToList();
        if (v.Count == 0) return "texto";
        if (v.All(x => !(x.Length > 1 && x[0] == '0' && char.IsDigit(x[1])) && decimal.TryParse(x, NumberStyles.Number, new CultureInfo("pt-BR"), out _))) return "numero";
        string[] f = { "dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss" };
        if (v.All(x => DateTime.TryParseExact(x, f, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))) return "data";
        return "texto";
    }
}
