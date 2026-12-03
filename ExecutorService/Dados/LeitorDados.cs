using ClosedXML.Excel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Xml.XPath;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace ExecutorService.Dados
{
    /// <summary>
    /// Leitura de arquivos para TabelaDados (port do DataExtractor do UIAutomator, agora sempre devolvendo tabela).
    /// "prop" devolve o valor ja resolvido de uma propriedade do card (separador, planilha, xpath...).
    /// </summary>
    public static class LeitorDados
    {
        public static TabelaDados Ler(string executor, string caminho, Func<string, string> prop)
        {
            if (!File.Exists(caminho)) throw new FileNotFoundException($"Arquivo não encontrado: {caminho}", caminho);
            return executor.ToLowerInvariant() switch
            {
                "dados.csv" => Csv(caminho, prop("separador"), Flag(prop("cabecalho"), true)),
                "dados.excel" => Excel(caminho, prop("planilha"), Flag(prop("cabecalho"), true)),
                "dados.json" => Json(caminho, prop("caminhoJson")),
                "dados.xml" => Xml(caminho, prop("xpath")),
                "dados.pdf" => Pdf(caminho, prop("paginas"), prop("padrao")),
                _ => throw new InvalidOperationException($"Executor de dados desconhecido: '{executor}'.")
            };
        }

        public static bool Flag(string? v, bool padrao) =>
            string.IsNullOrWhiteSpace(v) ? padrao : v.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);

        // ── CSV ──────────────────────────────────────────────────────────────
        public static TabelaDados Csv(string caminho, string separador, bool cabecalho)
        {
            string texto = LerTexto(caminho);
            return Montar(ParseCsv(texto, Delimitador(separador, texto)), cabecalho);
        }

        // ── Excel ────────────────────────────────────────────────────────────
        public static TabelaDados Excel(string caminho, string planilha, bool cabecalho)
        {
            using var fs = Abrir(caminho);
            using var wb = new XLWorkbook(fs);
            IXLWorksheet ws;
            if (string.IsNullOrWhiteSpace(planilha)) ws = wb.Worksheets.First();
            else if (!wb.Worksheets.TryGetWorksheet(planilha.Trim(), out ws))
                throw new Exception($"Planilha '{planilha}' não encontrada. Disponíveis: {string.Join(", ", wb.Worksheets.Select(w => w.Name))}.");

            var usado = ws.RangeUsed();
            if (usado == null) return new TabelaDados();
            var linhas = usado.Rows().Select(r => r.Cells().Select(c => c.GetFormattedString()).ToArray()).ToList();
            return Montar(linhas, cabecalho);
        }

        // ── JSON ─────────────────────────────────────────────────────────────
        public static TabelaDados Json(string caminho, string jsonPath)
        {
            JToken raiz;
            using (var rd = new JsonTextReader(new StreamReader(Abrir(caminho), Encoding.UTF8, true)))
            {
                rd.DateParseHandling = DateParseHandling.None;
                rd.FloatParseHandling = FloatParseHandling.Decimal;
                raiz = JToken.ReadFrom(rd);
            }

            string expr = (jsonPath ?? "").Trim();
            List<JToken> tokens;
            try { tokens = expr.Length == 0 || expr == "$" ? new List<JToken> { raiz } : raiz.SelectTokens(expr).ToList(); }
            catch (JsonException ex) { throw new Exception($"JSONPath inválido: {ex.Message}", ex); }

            if (tokens.Count == 1 && tokens[0] is JArray arr) tokens = arr.ToList();   // [ {...}, {...} ] vira uma linha por item

            var registros = tokens.Select(t =>
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (t is JObject o) Achatar(o, "", d); else d["valor"] = Escalar(t);
                return d;
            }).ToList();
            return DeRegistros(registros);
        }

        private static void Achatar(JObject o, string prefixo, Dictionary<string, string> d)
        {
            foreach (var p in o.Properties())
            {
                string nome = prefixo.Length == 0 ? p.Name : prefixo + "." + p.Name;
                if (p.Value is JObject filho) Achatar(filho, nome, d);
                else if (p.Value is JArray lista)
                    d[nome] = lista.All(i => i is JValue) ? string.Join("; ", lista.Select(Escalar)) : lista.ToString(Formatting.None);
                else d[nome] = Escalar(p.Value);
            }
        }

        private static string Escalar(JToken t)
        {
            if (t is JValue v)
            {
                if (v.Value == null) return "";
                if (v.Value is bool b) return b ? "true" : "false";
                return Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? "";
            }
            return t.ToString(Formatting.None);
        }

        // ── XML ──────────────────────────────────────────────────────────────
        public static TabelaDados Xml(string caminho, string xpath)
        {
            if (string.IsNullOrWhiteSpace(xpath)) throw new Exception("XPath vazio.");
            XDocument doc;
            using (var fs = Abrir(caminho)) doc = XDocument.Load(fs);
            foreach (var e in doc.Descendants().ToList())
            {
                e.Name = e.Name.LocalName;
                e.Attributes().Where(a => a.IsNamespaceDeclaration).Remove();
            }

            object res;
            try { res = doc.XPathEvaluate(xpath.Trim()); }
            catch (XPathException ex) { throw new Exception($"XPath inválido: {ex.Message}", ex); }

            var itens = res is IEnumerable<object> nos ? nos.ToList() : new List<object> { Convert.ToString(res, CultureInfo.InvariantCulture) ?? "" };
            var registros = new List<Dictionary<string, string>>();
            foreach (var n in itens)
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                switch (n)
                {
                    case XElement el when el.HasElements:
                        foreach (var a in el.Attributes()) d["@" + a.Name.LocalName] = a.Value;
                        foreach (var f in el.Elements())
                        {
                            string chave = f.Name.LocalName;
                            string val = f.HasElements ? string.Concat(f.DescendantNodes().OfType<XText>().Select(x => x.Value)).Trim() : f.Value.Trim();
                            d[chave] = d.TryGetValue(chave, out var ant) ? ant + "; " + val : val;
                        }
                        break;
                    case XElement el: d["valor"] = el.Value.Trim(); break;
                    case XAttribute at: d["valor"] = at.Value; break;
                    case XText tx: d["valor"] = tx.Value.Trim(); break;
                    default: d["valor"] = n.ToString() ?? ""; break;
                }
                registros.Add(d);
            }
            return DeRegistros(registros);
        }

        // ── PDF ──────────────────────────────────────────────────────────────
        /// <summary>Sem padrao: uma linha por linha de texto (colunas pagina, linha). Com regex: uma linha por ocorrencia; grupos nomeados (?&lt;nome&gt;...) viram colunas.</summary>
        public static TabelaDados Pdf(string caminho, string paginas, string padrao)
        {
            var quer = IntervalosPaginas(paginas);
            var textos = new List<(int pagina, string texto)>();
            using (var fs = Abrir(caminho))
            using (var doc = PdfDocument.Open(fs))
                for (int n = 1; n <= doc.NumberOfPages; n++)
                {
                    if (quer != null && !quer.Any(r => n >= r.Item1 && n <= r.Item2)) continue;
                    textos.Add((n, TextoPagina(doc.GetPage(n))));
                }

            var t = new TabelaDados();
            if (string.IsNullOrWhiteSpace(padrao))
            {
                t.Colunas.AddRange(new[] { "pagina", "linha" });
                foreach (var (pg, txt) in textos)
                    foreach (var l in txt.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
                        t.Linhas.Add(new[] { pg.ToString(), l });
                return t;
            }

            Regex rx;
            try { rx = new Regex(padrao, RegexOptions.IgnoreCase | RegexOptions.Multiline, TimeSpan.FromSeconds(5)); }
            catch (ArgumentException ex) { throw new Exception($"Expressão regular inválida: {ex.Message}", ex); }

            var nomes = rx.GetGroupNames().Where(g => !int.TryParse(g, out _)).ToList();
            t.Colunas.Add("pagina");
            if (nomes.Count == 0) t.Colunas.Add("valor"); else t.Colunas.AddRange(nomes);
            foreach (var (pg, txt) in textos)
                foreach (Match m in rx.Matches(txt))
                {
                    var linha = new List<string> { pg.ToString() };
                    if (nomes.Count == 0) linha.Add((m.Groups.Count > 1 ? m.Groups[1].Value : m.Value).Trim());
                    else linha.AddRange(nomes.Select(g => m.Groups[g].Value.Trim()));
                    t.Linhas.Add(linha.ToArray());
                }
            return t;
        }

        private static List<(int, int)>? IntervalosPaginas(string? paginas)
        {
            if (string.IsNullOrWhiteSpace(paginas)) return null;
            var r = new List<(int, int)>();
            foreach (var parte in paginas.Split(',', ';'))
            {
                var tk = parte.Trim();
                if (tk.Length == 0) continue;
                var lim = tk.Split('-');
                if (lim.Length == 1 && int.TryParse(lim[0], out int u)) r.Add((u, u));
                else if (lim.Length == 2 && int.TryParse(lim[0], out int a) && int.TryParse(lim[1], out int b) && a <= b) r.Add((a, b));
                else throw new Exception($"Intervalo de páginas inválido: '{tk}'. Use o formato 1-3,5.");
            }
            return r;
        }

        private static string TextoPagina(Page page)
        {
            var palavras = page.GetWords().OrderByDescending(w => w.BoundingBox.Bottom).ToList();
            var linhas = new List<List<Word>>();
            double base_ = 0;
            foreach (var w in palavras)
            {
                double tol = Math.Max(2.0, w.BoundingBox.Height * 0.5);
                if (linhas.Count == 0 || Math.Abs(base_ - w.BoundingBox.Bottom) > tol) { linhas.Add(new List<Word>()); base_ = w.BoundingBox.Bottom; }
                linhas[^1].Add(w);
            }
            return string.Join("\n", linhas.Select(l => string.Join(" ", l.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text))));
        }

        // ── Utilitarios ──────────────────────────────────────────────────────
        private static TabelaDados DeRegistros(List<Dictionary<string, string>> registros)
        {
            var t = new TabelaDados();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in registros) foreach (var k in r.Keys) if (vistos.Add(k)) t.Colunas.Add(k);
            foreach (var r in registros) t.Linhas.Add(t.Colunas.Select(c => r.TryGetValue(c, out var v) ? v : "").ToArray());
            return t;
        }

        private static TabelaDados Montar(List<string[]> linhas, bool cabecalho)
        {
            var t = new TabelaDados();
            linhas = linhas.Where(l => l.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
            if (linhas.Count == 0) return t;

            int largura = linhas.Max(l => l.Length);
            if (cabecalho) t.Colunas.AddRange(Cabecalhos(linhas[0], largura));
            else t.Colunas.AddRange(Enumerable.Range(1, largura).Select(i => $"Coluna{i}"));

            foreach (var l in cabecalho ? linhas.Skip(1) : linhas)
                t.Linhas.Add(Enumerable.Range(0, largura).Select(i => i < l.Length ? l[i].Trim() : "").ToArray());
            return t;
        }

        private static string[] Cabecalhos(string[] linha, int largura)
        {
            var r = new string[largura];
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < largura; i++)
            {
                string nome = i < linha.Length ? linha[i].Trim() : "";
                if (nome.Length == 0) nome = $"Coluna{i + 1}";
                string unico = nome; int s = 2;
                while (!usados.Add(unico)) unico = $"{nome}_{s++}";
                r[i] = unico;
            }
            return r;
        }

        private static FileStream Abrir(string c) => new(c, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        private static string LerTexto(string caminho)
        {
            byte[] b;
            using (var fs = Abrir(caminho)) using (var ms = new MemoryStream()) { fs.CopyTo(ms); b = ms.ToArray(); }
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1252).GetString(b);
            }
        }

        private static char Delimitador(string separador, string texto)
        {
            switch ((separador ?? "").Trim().ToLowerInvariant())
            {
                case ";": return ';';
                case ",": return ',';
                case "|": return '|';
                case "tab": case "\\t": return '\t';
            }
            string primeira = texto.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
            char melhor = ';'; int max = -1;
            foreach (char c in new[] { ';', ',', '\t', '|' })
            {
                int n = 0; bool asp = false;
                foreach (char ch in primeira) { if (ch == '"') asp = !asp; else if (ch == c && !asp) n++; }
                if (n > max) { melhor = c; max = n; }
            }
            return melhor;
        }

        private static List<string[]> ParseCsv(string texto, char delim)
        {
            var linhas = new List<string[]>(); var linha = new List<string>(); var campo = new StringBuilder(); bool asp = false;
            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                if (asp)
                {
                    if (c != '"') campo.Append(c);
                    else if (i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else asp = false;
                    continue;
                }
                if (c == '"' && campo.Length == 0) asp = true;
                else if (c == delim) { linha.Add(campo.ToString()); campo.Clear(); }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < texto.Length && texto[i + 1] == '\n') i++;
                    linha.Add(campo.ToString()); campo.Clear();
                    linhas.Add(linha.ToArray()); linha.Clear();
                }
                else campo.Append(c);
            }
            if (campo.Length > 0 || linha.Count > 0) { linha.Add(campo.ToString()); linhas.Add(linha.ToArray()); }
            return linhas;
        }
    }
}
