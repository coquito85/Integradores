using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ExecutorService.Processo;
using ReferenciaStandard.Helpers;


namespace ExecutorService.Controller
{
    /// <summary>Baixa a planilha online para um .xlsx temporário e a entrega como uma conexão "xl".</summary>
    internal sealed class OrigemOnline : IDisposable
    {
        private const long LimiteBytes = 100 * 1024 * 1024;
        private readonly string? _temp;
        public JsonObject Conexao { get; }

        private OrigemOnline(JsonObject conexao, string? temp) { Conexao = conexao; _temp = temp; }

        public static bool Eh(JsonObject c) => SourceReader.S(c, "tipo") == "online";

        public static OrigemOnline Resolver(JsonObject c, CancellationToken ct = default)
        {
            if (!Eh(c)) return new OrigemOnline(c, null);   // demais tipos passam direto

            var temp = Path.Combine(Path.GetTempPath(), $"da_online_{Guid.NewGuid():N}.xlsx");
            try
            {
                Baixar(SourceReader.S(c, "url").Trim(), temp, ct).GetAwaiter().GetResult();
                var local = JsonHelper.Clonar(c)!;
                local["tipo"] = "xl";
                local["arquivo"] = temp;
                return new OrigemOnline(local, temp);
            }
            catch { Apagar(temp); throw; }
        }

        public static string Testar(JsonObject c)
        {
            using var o = Resolver(c);
            var abas = Abas(o.Conexao["arquivo"]!.GetValue<string>());
            var t = SourceReader.Ler(o.Conexao, "", 5);
            return $"Planilha ok · {t.Colunas.Count} colunas · abas: {string.Join(", ", abas)}";
        }

        private static IEnumerable<Uri> Candidatos(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
                throw new GeneratorException("Cole o link completo da planilha (começando com https://).");

            var host = u.Host.ToLowerInvariant();
            if (host == "docs.google.com")
            {
                var m = Regex.Match(u.AbsolutePath, @"^/spreadsheets/d/([\w-]+)");
                if (!m.Success) throw new GeneratorException("Esse link não é de uma planilha do Google.");
                var id = m.Groups[1].Value;
                yield return new Uri($"https://docs.google.com/spreadsheets/d/{id}/export?format=xlsx");
                // .xlsx enviado ao Drive e aberto no Sheets: a exportação não vale, baixa o arquivo original
                yield return new Uri($"https://drive.google.com/uc?export=download&id={id}");
            }
            else if (host.EndsWith(".sharepoint.com") || host is "1drv.ms" or "onedrive.live.com")
            {
                yield return new Uri(url + (u.Query.Length > 0 ? "&" : "?") + "download=1");
            }
            else throw new GeneratorException("Use um link do Google Sheets ou do Excel Online (OneDrive/SharePoint).");
        }

        private static async Task Baixar(string url, string destino, CancellationToken ct)
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
                foreach (var alvo in Candidatos(url))
                {
                    using var r = await http.GetAsync(alvo, HttpCompletionOption.ResponseHeadersRead, ct);
                    if (!r.IsSuccessStatusCode) continue;
                    if (r.Content.Headers.ContentLength > LimiteBytes)
                        throw new GeneratorException("A planilha passa de 100 MB.");
                    await using (var f = File.Create(destino))
                        await r.Content.CopyToAsync(f, ct);
                    if (EhExcel(destino)) return;     // página de login não é um .xlsx
                }
            }
            catch (HttpRequestException ex) { throw new GeneratorException("Falha ao acessar a planilha: " + ex.Message); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new GeneratorException("A planilha demorou demais para responder.");
            }
            throw new GeneratorException("Não foi possível baixar a planilha. Compartilhe como \"Qualquer pessoa com o link\" (leitura).");
        }

        private static bool EhExcel(string arquivo)
        {
            try
            {
                using var zip = ZipFile.OpenRead(arquivo);
                return zip.GetEntry("xl/workbook.xml") is not null;
            }
            catch (InvalidDataException) { return false; }
        }

        private static List<string> Abas(string arquivo)
        {
            using var zip = ZipFile.OpenRead(arquivo);
            using var s = zip.GetEntry("xl/workbook.xml")!.Open();
            return XDocument.Load(s).Descendants().Where(e => e.Name.LocalName == "sheet")
                .Select(e => (string?)e.Attribute("name") ?? "").ToList();
        }

        private static void Apagar(string arquivo) { try { File.Delete(arquivo); } catch { } }

        public void Dispose() { if (_temp is not null) Apagar(_temp); }
    }
}