using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ClosedXML.Excel;
using ReferenciaFactory.Classes;

namespace DataAnalyzer.Engine;

public sealed class ResultadoGravacao
{
    public string Destino { get; init; } = "";
    public int Lidas { get; set; }
    public int Inseridas { get; set; }
    public int Atualizadas { get; set; }
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// Grava o resultado do processo no destino: banco (append / replace / upsert), CSV, TXT, JSON, XML ou Excel.
/// Banco: cria a tabela (colunas de texto) se ela não existir, casa colunas por nome e converte os valores
/// para o tipo da coluna de destino. "replace" é atômico (apaga e insere na mesma transação);
/// "append" e "upsert" confirmam a cada lote.
/// </summary>
public static class DestinationWriter
{
    private static readonly Regex NomeTabela = new(@"^[\w\.\- ]+$", RegexOptions.Compiled);

    public static ResultadoGravacao Gravar(
        JsonObject con, string objeto, string modo, string chave, int lote,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas,
        Action<int>? progresso = null, CancellationToken ct = default)
    {
        modo = string.IsNullOrWhiteSpace(modo) ? "append" : modo.Trim().ToLowerInvariant();
        if (modo is not ("append" or "replace" or "upsert")) throw new ArgumentException($"Modo de gravação inválido: '{modo}'.");
        if (lote < 1) lote = 1000;
        if (colunas.Count == 0) throw new InvalidOperationException("Não há colunas para gravar.");

        return SourceReader.S(con, "tipo").ToLowerInvariant() switch
        {
            "db" => GravarBanco(con, objeto, modo, chave, lote, colunas, linhas, progresso, ct),
            "csv" or "txt" => GravarDelimitado(con, modo, colunas, linhas, ct),
            "json" => GravarJson(con, modo, colunas, linhas, ct),
            "xml" => GravarXml(con, modo, colunas, linhas, ct),
            "xl" => GravarExcel(con, objeto, modo, colunas, linhas, ct),
            var t => throw new NotSupportedException($"Tipo de destino '{t}' não suportado."),
        };
    }

    // ================================================================== banco
    private static ResultadoGravacao GravarBanco(
        JsonObject con, string tabela, string modo, string chave, int lote,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas, Action<int>? progresso, CancellationToken ct)
    {
        tabela = (tabela ?? "").Trim();
        if (tabela.Length == 0) throw new ArgumentException("Informe a tabela de destino.");
        if (!NomeTabela.IsMatch(tabela)) throw new ArgumentException("Nome da tabela de destino inválido (use apenas letras, números, _ e .).");
        if (!ProviderCatalog.TryGet(SourceReader.S(con, "provider"), out var prov))
            throw new NotSupportedException("Provider de destino não suportado.");

        var d = prov.Dialect;
        var nomeSql = d.QuoteQualified(tabela, loose: true);
        var res = new ResultadoGravacao { Destino = tabela, Lidas = linhas.Count };

        using var cn = FabricaConexao.Criar(con, escrita: true);
        cn.Open();

        var esquema = LerEsquema(cn, nomeSql);
        if (esquema is null)
        {
            using var ddl = cn.CreateCommand();
            ddl.CommandText = $"CREATE TABLE {nomeSql} ({string.Join(", ", colunas.Select(c => d.QuoteLoose(c) + " " + TipoTexto(prov.Key)))})";
            ddl.ExecuteNonQuery();
            res.Avisos.Add($"A tabela '{tabela}' não existia e foi criada (todas as colunas como texto).");
            esquema = LerEsquema(cn, nomeSql)
                      ?? throw new InvalidOperationException($"A tabela '{tabela}' foi criada, mas não pôde ser lida em seguida.");
        }

        // origem -> destino, por nome (sem diferenciar maiúsculas)
        var porNome = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < esquema.Count; i++) porNome.TryAdd(esquema[i].Nome, i);

        var mapa = new List<(int Src, int Dst)>();
        for (int j = 0; j < colunas.Count; j++)
        {
            if (porNome.TryGetValue(colunas[j], out var di)) mapa.Add((j, di));
            else res.Avisos.Add($"A coluna '{colunas[j]}' não existe na tabela de destino e foi ignorada.");
        }
        if (mapa.Count == 0) throw new InvalidOperationException("Nenhuma coluna da origem corresponde às colunas da tabela de destino.");

        // ---- comandos
        var cmds = new List<DbCommand>();
        DbCommand Novo(string sql, int nParams)
        {
            var c = cn.CreateCommand();
            c.CommandText = sql;
            c.CommandTimeout = 300;
            for (int i = 0; i < nParams; i++)
            {
                var p = c.CreateParameter();
                p.ParameterName = "p" + i;
                c.Parameters.Add(p);
            }
            cmds.Add(c);
            return c;
        }

        var colSql = mapa.Select(m => d.Quote(esquema[m.Dst].Nome)).ToArray();
        var insert = Novo(
            $"INSERT INTO {nomeSql} ({string.Join(", ", colSql)}) VALUES ({string.Join(", ", mapa.Select((_, i) => d.ParameterMarker(i)))})",
            mapa.Count);

        DbCommand? update = null;
        int[] posChave = Array.Empty<int>(), posValor = Array.Empty<int>();   // posições dentro de "mapa"
        if (modo == "upsert")
        {
            var nomesChave = (chave ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (nomesChave.Length == 0) throw new ArgumentException("No modo Atualizar/Inserir informe a(s) coluna(s)-chave do destino.");

            var pk = new List<int>();
            foreach (var nome in nomesChave)
            {
                int pos = mapa.FindIndex(m => string.Equals(colunas[m.Src], nome, StringComparison.OrdinalIgnoreCase)
                                              || string.Equals(esquema[m.Dst].Nome, nome, StringComparison.OrdinalIgnoreCase));
                if (pos < 0) throw new ArgumentException($"A coluna-chave '{nome}' não existe na origem/destino.");
                if (!pk.Contains(pos)) pk.Add(pos);
            }
            posChave = pk.ToArray();
            posValor = Enumerable.Range(0, mapa.Count).Where(i => !pk.Contains(i)).ToArray();
            if (posValor.Length == 0) throw new ArgumentException("No modo Atualizar/Inserir é preciso ter ao menos uma coluna que não seja chave.");

            int k = 0;
            var set = string.Join(", ", posValor.Select(i => $"{colSql[i]} = {d.ParameterMarker(k++)}"));
            var where = string.Join(" AND ", posChave.Select(i => $"{colSql[i]} = {d.ParameterMarker(k++)}"));
            update = Novo($"UPDATE {nomeSql} SET {set} WHERE {where}", k);
        }

        // ---- gravação
        DbTransaction tx = cn.BeginTransaction();
        void Usar(DbTransaction t) { foreach (var c in cmds) c.Transaction = t; }
        Usar(tx);
        try
        {
            if (modo == "replace")
            {
                using var del = cn.CreateCommand();
                del.Transaction = tx;
                del.CommandText = $"DELETE FROM {nomeSql}";
                del.ExecuteNonQuery();
            }

            int n = 0;
            var valores = new object[mapa.Count];
            foreach (var linha in linhas)
            {
                ct.ThrowIfCancellationRequested();
                n++;
                for (int i = 0; i < mapa.Count; i++)
                    valores[i] = Converter(linha[mapa[i].Src], esquema[mapa[i].Dst].Tipo, colunas[mapa[i].Src], n);

                bool atualizou = false;
                if (update is not null && posChave.All(i => valores[i] != DBNull.Value))
                {
                    int k = 0;
                    foreach (var i in posValor) Atribuir(update.Parameters[k++], valores[i]);
                    foreach (var i in posChave) Atribuir(update.Parameters[k++], valores[i]);
                    atualizou = update.ExecuteNonQuery() > 0;
                }

                if (atualizou) res.Atualizadas++;
                else
                {
                    for (int i = 0; i < mapa.Count; i++) Atribuir(insert.Parameters[i], valores[i]);
                    insert.ExecuteNonQuery();
                    res.Inseridas++;
                }

                if (n % lote == 0)
                {
                    if (modo != "replace")
                    {
                        tx.Commit(); tx.Dispose();
                        tx = cn.BeginTransaction();
                        Usar(tx);
                    }
                    progresso?.Invoke(n);
                }
            }
            tx.Commit();
            progresso?.Invoke(n);
        }
        catch
        {
            try { tx.Rollback(); } catch { /* conexão já perdida */ }
            throw;
        }
        finally
        {
            tx.Dispose();
            foreach (var c in cmds) c.Dispose();
        }
        return res;
    }

    /// <summary>Colunas (nome, tipo .NET) da tabela, ou null se ela não existir.</summary>
    private static List<(string Nome, Type Tipo)>? LerEsquema(DbConnection cn, string nomeSql)
    {
        try
        {
            using var cmd = cn.CreateCommand();
            cmd.CommandText = $"SELECT * FROM {nomeSql} WHERE 1 = 0";
            using var rd = cmd.ExecuteReader();
            var l = new List<(string, Type)>();
            for (int i = 0; i < rd.FieldCount; i++)
            {
                Type t;
                try { t = rd.GetFieldType(i); } catch { t = typeof(string); }
                l.Add((rd.GetName(i), t));
            }
            return l;
        }
        catch (DbException) { return null; }
    }

    private static string TipoTexto(string provider) => provider switch
    {
        "sqlserver" => "NVARCHAR(MAX)",
        "postgres" => "TEXT",
        "mysql" => "LONGTEXT",
        "oracle" => "VARCHAR2(4000)",
        "firebird" => "VARCHAR(255)",
        "access" => "LONGTEXT",
        _ => "TEXT",
    };

    private static void Atribuir(DbParameter p, object valor)
    {
        p.Value = valor;
        if (valor is string or DBNull) return;   // texto: o driver infere o tamanho a cada execução
        p.DbType = valor switch
        {
            int => DbType.Int32, long => DbType.Int64, short => DbType.Int16, byte => DbType.Byte,
            decimal => DbType.Decimal, double => DbType.Double, float => DbType.Single,
            bool => DbType.Boolean, DateTime => DbType.DateTime, Guid => DbType.Guid,
            _ => p.DbType,
        };
    }

    /// <summary>Texto -> tipo da coluna de destino (formato invariável; vazio em coluna não-texto vira NULL).</summary>
    private static object Converter(string? v, Type t, string coluna, int linha)
    {
        if (v is null) return DBNull.Value;
        if (t == typeof(string) || t == typeof(object)) return v;
        var s = v.Trim();
        if (s.Length == 0) return DBNull.Value;

        var inv = CultureInfo.InvariantCulture;
        try
        {
            if (t == typeof(int)) return int.Parse(s, NumberStyles.Integer, inv);
            if (t == typeof(long)) return long.Parse(s, NumberStyles.Integer, inv);
            if (t == typeof(short)) return short.Parse(s, NumberStyles.Integer, inv);
            if (t == typeof(byte)) return byte.Parse(s, NumberStyles.Integer, inv);
            if (t == typeof(decimal)) return decimal.Parse(s, NumberStyles.Number | NumberStyles.AllowExponent, inv);
            if (t == typeof(double)) return double.Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, inv);
            if (t == typeof(float)) return float.Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, inv);
            if (t == typeof(DateTime)) return DateTime.Parse(s, inv, DateTimeStyles.None);
            if (t == typeof(DateTimeOffset)) return DateTimeOffset.Parse(s, inv, DateTimeStyles.None);
            if (t == typeof(TimeSpan)) return TimeSpan.Parse(s, inv);
            if (t == typeof(Guid)) return Guid.Parse(s);
            if (t == typeof(bool))
                return s.ToLowerInvariant() switch
                {
                    "1" or "true" or "t" or "s" or "sim" or "y" or "yes" or "verdadeiro" => true,
                    "0" or "false" or "f" or "n" or "nao" or "não" or "no" or "falso" => false,
                    _ => throw new FormatException(),
                };
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new InvalidDataException($"Linha {linha}, coluna '{coluna}': o valor '{v}' não é válido para o tipo {t.Name} do destino.");
        }
        return v;   // tipo desconhecido: o driver tenta converter
    }

    // ================================================================== CSV / TXT
    private static ResultadoGravacao GravarDelimitado(JsonObject con, string modo,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas, CancellationToken ct)
    {
        SemUpsert(modo, "CSV/TXT");
        var arq = ArquivoDestino(con);
        var sep = SourceReader.Separador(con);
        var enc = SourceReader.Codificacao(con);
        if (enc is UTF8Encoding) enc = new UTF8Encoding(true);   // com BOM: o Excel reconhece os acentos
        bool cab = !string.Equals(SourceReader.S(con, "cabecalho"), "false", StringComparison.OrdinalIgnoreCase);

        var res = new ResultadoGravacao { Destino = arq, Lidas = linhas.Count };
        bool existe = File.Exists(arq) && new FileInfo(arq).Length > 0;
        bool anexar = modo == "append" && existe;
        if (anexar) res.Avisos.Add("Dados adicionados ao final do arquivo existente; confira se as colunas são as mesmas.");

        using var w = new StreamWriter(arq, anexar, enc) { NewLine = "\r\n" };
        if (cab && !anexar) w.WriteLine(string.Join(sep, colunas.Select(c => Escapar(c, sep))));
        foreach (var l in linhas)
        {
            ct.ThrowIfCancellationRequested();
            w.WriteLine(string.Join(sep, l.Select(v => Escapar(v, sep))));
        }
        res.Inseridas = linhas.Count;
        return res;
    }

    private static string Escapar(string? v, char sep)
    {
        if (string.IsNullOrEmpty(v)) return "";
        bool precisa = v.IndexOf(sep) >= 0 || v.IndexOfAny(new[] { '"', '\r', '\n' }) >= 0 || v[0] == ' ' || v[^1] == ' ';
        return precisa ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    // ================================================================== JSON
    private static ResultadoGravacao GravarJson(JsonObject con, string modo,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas, CancellationToken ct)
    {
        SemUpsert(modo, "JSON");
        var arq = ArquivoDestino(con);
        var res = new ResultadoGravacao { Destino = arq, Lidas = linhas.Count };

        var arr = new JsonArray();
        if (modo == "append" && File.Exists(arq) && new FileInfo(arq).Length > 0)
        {
            arr = JsonNode.Parse(File.ReadAllText(arq)) as JsonArray
                  ?? throw new InvalidDataException("O arquivo JSON de destino não é uma lista; não é possível adicionar registros.");
        }
        foreach (var l in linhas)
        {
            ct.ThrowIfCancellationRequested();
            var o = new JsonObject();
            for (int i = 0; i < colunas.Count; i++) o[colunas[i]] = l[i] is null ? null : JsonValue.Create(l[i]);
            arr.Add(o);
        }
        File.WriteAllText(arq, arr.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // mantém acentos legíveis
        }), new UTF8Encoding(false));
        res.Inseridas = linhas.Count;
        return res;
    }

    // ================================================================== XML
    private static ResultadoGravacao GravarXml(JsonObject con, string modo,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas, CancellationToken ct)
    {
        SemUpsert(modo, "XML");
        var arq = ArquivoDestino(con);
        var res = new ResultadoGravacao { Destino = arq, Lidas = linhas.Count };

        var doc = modo == "append" && File.Exists(arq) && new FileInfo(arq).Length > 0
            ? XDocument.Load(arq)
            : new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Registros"));
        var raiz = doc.Root ?? throw new InvalidDataException("XML de destino sem elemento raiz.");

        var nomes = colunas.Select(c => XmlConvert.EncodeLocalName(c)).ToArray();
        foreach (var l in linhas)
        {
            ct.ThrowIfCancellationRequested();
            var reg = new XElement("Registro");
            for (int i = 0; i < nomes.Length; i++)
                if (l[i] is not null) reg.Add(new XElement(nomes[i], l[i]));
            raiz.Add(reg);
        }
        doc.Save(arq);
        res.Inseridas = linhas.Count;
        return res;
    }

    // ================================================================== Excel
    private static ResultadoGravacao GravarExcel(JsonObject con, string objeto, string modo,
        IReadOnlyList<string> colunas, IReadOnlyList<string?[]> linhas, CancellationToken ct)
    {
        SemUpsert(modo, "Excel");
        var arq = ArquivoDestino(con);
        var res = new ResultadoGravacao { Destino = arq, Lidas = linhas.Count };

        var nome = Regex.Replace(string.IsNullOrWhiteSpace(objeto) ? "Dados" : objeto.Trim(), @"[\[\]:*?/\\]", "_");
        if (nome.Length > 31) nome = nome[..31];

        bool existe = File.Exists(arq) && new FileInfo(arq).Length > 0;
        using var wb = existe ? new XLWorkbook(arq) : new XLWorkbook();

        IXLWorksheet ws;
        if (wb.Worksheets.TryGetWorksheet(nome, out var atual))
        {
            if (modo == "replace") { atual.Delete(); ws = wb.Worksheets.Add(nome); }
            else ws = atual;
        }
        else ws = wb.Worksheets.Add(nome);

        int ultima = modo == "append" ? (ws.LastRowUsed()?.RowNumber() ?? 0) : 0;
        if (ultima + 1 + linhas.Count > 1_048_576) throw new InvalidOperationException("Os dados não cabem em uma planilha do Excel (limite de 1.048.576 linhas).");

        int r = ultima;
        if (ultima == 0)
        {
            r = 1;
            for (int c = 0; c < colunas.Count; c++) ws.Cell(1, c + 1).Value = colunas[c];
            ws.Row(1).Style.Font.Bold = true;
        }
        foreach (var l in linhas)
        {
            ct.ThrowIfCancellationRequested();
            r++;
            for (int c = 0; c < l.Length; c++)
                if (l[c] is { } v) ws.Cell(r, c + 1).Value = v;   // texto: preserva zeros à esquerda (CPF, CEP...)
        }
        if (linhas.Count <= 5000) ws.Columns().AdjustToContents();

        wb.SaveAs(arq);
        res.Inseridas = linhas.Count;
        return res;
    }

    // ================================================================== util
    private static string ArquivoDestino(JsonObject con)
    {
        var f = SourceReader.S(con, "arquivo");
        if (string.IsNullOrWhiteSpace(f)) throw new ArgumentException("A conexão de destino não tem arquivo configurado.");
        var pasta = Path.GetDirectoryName(Path.GetFullPath(f));
        if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);
        return f;
    }

    private static void SemUpsert(string modo, string tipo)
    {
        if (modo == "upsert") throw new NotSupportedException($"O modo Atualizar/Inserir só funciona com banco de dados (destino {tipo}).");
    }
}
