using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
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
            // async void: NENHUMA excecao pode escapar daqui, senao o processo inteiro cai (foi o que fechava o app ao salvar).
            web.WebMessageReceived += async (_, e) =>
            {
                try { await ReceberAsync(e); }
                catch (Exception ex) { Registrar_Log("WebMessageReceived", ex); }
            };
        }

        private async Task ReceberAsync(CoreWebView2WebMessageReceivedEventArgs e)
        {
            // Le TUDO do evento antes de ceder a vez: depois do await o objeto do WebView2 nao deve mais ser usado.
            string origemTxt, json;
            try { origemTxt = e.Source; json = e.WebMessageAsJson; }
            catch (Exception ex) { Registrar_Log("leitura da mensagem", ex); return; }

            // so aceita mensagens da propria interface (origem do virtual host)
            if (!Uri.TryCreate(origemTxt, UriKind.Absolute, out var origem) ||
                !string.Equals(origem.Host, Hospedagem.Host, StringComparison.OrdinalIgnoreCase))
                return;

            // Devolve o controle ao WebView2 ANTES de executar o canal. Canais "sincronos" que abrem dialogo modal
            // (Salvar, Abrir...) rodavam dentro do callback do WebView2, com o loop de mensagens reentrante: causa classica de
            // travamento/fechamento. Com o Yield, o callback termina e o canal continua na thread de UI (SynchronizationContext).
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
                // resposta que nao serializa (ex.: objeto estranho): avisa o JS em vez de deixa-lo esperando para sempre
                Registrar_Log("serializar resposta", ex);
                try { Enviar(new { id, ok = false, dados = (object?)null, erro = "Falha ao montar a resposta: " + ex.Message }); } catch { }
            }
        }

        /// <summary>Evento espontaneo C# → JS. Pode ser chamado de qualquer thread.</summary>
        public void Emitir(string evento, object? dados = null)
        {
            try { Enviar(new { evento, dados }); }
            catch (Exception ex) { Registrar_Log("evento " + evento, ex); }
        }

        private void Enviar(object mensagem)
        {
            if (_web == null || _thread.IsDisposed) return;

            // serializa fora do try do Post: erro de serializacao precisa chegar ao chamador (Responder)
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

        // ── Log de erros (para descobrir a causa real quando algo falha) ────
        /// <summary>Grava em %LocalAppData%\OrionAutomator\ponte.log e no Debug.</summary>
        public static void Registrar_Log(string onde, Exception ex)
        {
            var linha = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{onde}] {ex}{Environment.NewLine}";
            Debug.WriteLine("[Ponte] " + linha);
            try
            {
                var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator");
                Directory.CreateDirectory(pasta);
                File.AppendAllText(Path.Combine(pasta, "ponte.log"), linha);
            }
            catch { /* log nunca pode derrubar o app */ }
        }
    }

    /// <summary>Constantes do virtual host que serve o wwwroot.</summary>
    public static class Hospedagem
    {
        public const string Host = "app.orion";
        public const string UrlInicial = "https://" + Host + "/index.html";
    }
}