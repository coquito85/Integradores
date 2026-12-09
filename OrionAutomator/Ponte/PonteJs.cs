using Microsoft.Web.WebView2.Core;
using OrionAutomator.Servicos;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrionAutomator.Ponte
{
    public sealed class PonteException : Exception
    {
        public PonteException(string mensagem) : base(mensagem) { }
    }

    public sealed class PonteJs
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        private readonly Dictionary<string, Func<JsonElement, Task<object?>>> _canais = new(StringComparer.OrdinalIgnoreCase);
        private readonly Control _thread;
        private CoreWebView2? _web;
        private static readonly object _travaLog = new();

        public PonteJs(Control threadUi) { _thread = threadUi; }

        public PonteJs Registrar(string canal, Func<Task<object?>> acao)
        {
            _canais[canal] = _ => acao();
            return this;
        }

        public PonteJs Registrar<T>(string canal, Func<T, Task<object?>> acao)
        {
            _canais[canal] = dados =>
            {
                var valor = dados.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                    ? default
                    : dados.Deserialize<T>(Json);
                if (valor == null) throw new PonteException($"Canal '{canal}': dados ausentes ou inválidos.");
                return acao(valor);
            };
            return this;
        }

        public PonteJs Sincrono<T>(string canal, Func<T, object?> acao) =>
            Registrar<T>(canal, dados => Task.FromResult(acao(dados)));

        public PonteJs Sincrono(string canal, Func<object?> acao) =>
            Registrar(canal, () => Task.FromResult(acao()));

        public void Conectar(CoreWebView2 web)
        {
            _web = web;
            web.WebMessageReceived += async (_, e) =>
            {
                try { await ReceberAsync(e); }
                catch (Exception ex) { Registrar_Log("WebMessageReceived", ex); }
            };
        }

        private async Task ReceberAsync(CoreWebView2WebMessageReceivedEventArgs e)
        {
            string origemTxt, json;
            try { origemTxt = e.Source; json = e.WebMessageAsJson; }
            catch (Exception ex) { Registrar_Log("leitura da mensagem", ex); return; }

            if (!Uri.TryCreate(origemTxt, UriKind.Absolute, out var origem) ||
                !string.Equals(origem.Host, Hospedagem.Host, StringComparison.OrdinalIgnoreCase))
                return;

            await Task.Yield();

            long id = -1;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var raiz = doc.RootElement;
                if (raiz.TryGetProperty("id", out var idEl) && idEl.TryGetInt64(out var idv)) id = idv;

                string canal = raiz.TryGetProperty("canal", out var c) ? c.GetString() ?? "" : "";
                var dados = raiz.TryGetProperty("dados", out var d) ? d.Clone() : default;

                if (!_canais.TryGetValue(canal, out var acao))
                    throw new PonteException($"Canal desconhecido: '{canal}'.");

                var resultado = await acao(dados);
                Responder(id, ok: true, dados: resultado);
            }
            catch (PonteException ex) { Responder(id, false, erro: ex.Message); }
            catch (Exception ex)
            {
                Registrar_Log("canal", ex);
                Responder(id, false, erro: ex.Message);
            }
        }

        private void Responder(long id, bool ok, object? dados = null, string? erro = null)
        {
            if (id < 0) return;
            try { Enviar(new { id, ok, dados, erro }); }
            catch (Exception ex)
            {
                Registrar_Log("serializar resposta", ex);
                try { Enviar(new { id, ok = false, dados = (object?)null, erro = "Falha ao montar a resposta: " + ex.Message }); } catch { }
            }
        }

        public void Emitir(string evento, object? dados = null)
        {
            try { Enviar(new { evento, dados }); }
            catch (Exception ex) { Registrar_Log("evento " + evento, ex); }
        }

        private void Enviar(object mensagem)
        {
            if (_web == null || _thread.IsDisposed) return;

            string texto = JsonSerializer.Serialize(mensagem, Json);

            void Postar()
            {
                try { _web?.PostWebMessageAsJson(texto); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                catch (Exception ex) { Registrar_Log("PostWebMessage", ex); }
            }

            if (_thread.InvokeRequired)
            {
                try { _thread.BeginInvoke((Action)Postar); } catch (InvalidOperationException) { }
            }
            else Postar();
        }

        public static void Registrar_Log(string onde, Exception ex)
        {
            var linha = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{onde}] {ex}{Environment.NewLine}";
            Debug.WriteLine("[Ponte] " + linha);
            try
            {
                var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ServicoExecucao.StrPasteName);
                Directory.CreateDirectory(pasta);
                lock (_travaLog)
                {
                    var arquivo = Path.Combine(pasta, "ponte.log");
                    var info = new FileInfo(arquivo);
                    if (info.Exists && info.Length > 2_000_000) File.Move(arquivo, arquivo + ".old", true);
                    File.AppendAllText(arquivo, linha);
                }
            }
            catch { }
        }
    }

    public static class Hospedagem
    {
        public const string Host = "app.orion";
        public const string UrlInicial = "https://" + Host + "/index.html";
    }
}