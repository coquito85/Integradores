using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OrionAutomator.Ponte
{
    /// <summary>Erro com mensagem pronta para o usuario (aparece como aviso na interface).</summary>
    public sealed class PonteException : Exception
    {
        public PonteException(string mensagem) : base(mensagem) { }
    }

    /// <summary>
    /// PONTE entre a interface web (WebView2) e o C#. Dois sentidos:
    ///
    ///   JS → C#  pedido    {"id":7,"canal":"fluxos.abrir","dados":{...}}
    ///   C# → JS  resposta  {"id":7,"ok":true,"dados":{...}}   ou   {"id":7,"ok":false,"erro":"texto"}
    ///   C# → JS  evento    {"evento":"execucao.log","dados":{...}}
    ///
    /// Cada "canal" e registrado uma unica vez (Registrar). A interface so consegue chamar canais registrados:
    /// o JS e tratado como entrada nao confiavel (valida-se tudo aqui, inclusive as permissoes de licenca).
    /// </summary>
    public sealed class PonteJs
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        private readonly Dictionary<string, Func<JsonElement, Task<object?>>> _canais = new(StringComparer.OrdinalIgnoreCase);
        private readonly Control _thread;                 // controle da thread de UI (para marshalling)
        private CoreWebView2? _web;

        public PonteJs(Control threadUi) { _thread = threadUi; }

        // ── Registro ────────────────────────────────────────────────────────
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

        /// <summary>Versoes sincronas (a maioria dos canais nao espera nada). Nome proprio para nao gerar ambiguidade com lambdas.</summary>
        public PonteJs Sincrono<T>(string canal, Func<T, object?> acao) =>
            Registrar<T>(canal, dados => Task.FromResult(acao(dados)));

        public PonteJs Sincrono(string canal, Func<object?> acao) =>
            Registrar(canal, () => Task.FromResult(acao()));

        // ── Ligacao com o WebView2 ──────────────────────────────────────────
        public void Conectar(CoreWebView2 web)
        {
            _web = web;
            web.WebMessageReceived += async (_, e) => await ReceberAsync(e);
        }

        private async Task ReceberAsync(CoreWebView2WebMessageReceivedEventArgs e)
        {
            // so aceita mensagens da propria interface (origem do virtual host)
            if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var origem) ||
                !string.Equals(origem.Host, Hospedagem.Host, StringComparison.OrdinalIgnoreCase))
                return;

            long id = -1;
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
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
                Debug.WriteLine("[Ponte] " + ex);
                Responder(id, false, erro: ex.Message);
            }
        }

        private void Responder(long id, bool ok, object? dados = null, string? erro = null)
        {
            if (id < 0) return;
            Enviar(new { id, ok, dados, erro });
        }

        /// <summary>Evento espontaneo C# → JS. Pode ser chamado de qualquer thread.</summary>
        public void Emitir(string evento, object? dados = null) => Enviar(new { evento, dados });

        private void Enviar(object mensagem)
        {
            if (_web == null || _thread.IsDisposed) return;

            void Postar()
            {
                try { _web.PostWebMessageAsJson(JsonSerializer.Serialize(mensagem, Json)); }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
            }

            if (_thread.InvokeRequired)
            {
                try { _thread.BeginInvoke((Action)Postar); } catch (InvalidOperationException) { }
            }
            else Postar();
        }
    }

    /// <summary>Constantes do virtual host que serve o wwwroot.</summary>
    public static class Hospedagem
    {
        public const string Host = "app.orion";
        public const string UrlInicial = "https://" + Host + "/index.html";
    }
}
