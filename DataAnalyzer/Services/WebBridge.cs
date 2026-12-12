using System.Text.Json;
using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;

namespace DataAnalyzer.Services
{
    public sealed class WebBridge
    {
        private readonly CoreWebView2 _core;
        private readonly Form _ui;
        private readonly DataAnalyzerController _controller;

        public WebBridge(CoreWebView2 core, Form ui, DataAnalyzerController controller)
        {
            _core = core;
            _ui = ui;
            _controller = controller;
            _controller.Mensagem += Enviar;   // progresso vem de thread de trabalho
        }

        public async Task HandleAsync(string message)
        {
            // logs ficam no aplicativo (ArquivoLogExecucao), não no controller
            if (TentarComandoLog(message, out var resposta)) { Enviar(resposta); return; }
            Enviar(await _controller.ProcessarAsync(message));
        }

        private static bool TentarComandoLog(string message, out string resposta)
        {
            resposta = "";
            int id = 0;
            try
            {
                using var doc = JsonDocument.Parse(message);
                var raiz = doc.RootElement;
                var cmd = raiz.TryGetProperty("cmd", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                if (cmd is not ("logs.info" or "logs.abrir" or "logs.limpar")) return false;
                if (raiz.TryGetProperty("id", out var i) && i.TryGetInt32(out var n)) id = n;

                string Arg(string nome) =>
                    raiz.TryGetProperty("args", out var a) && a.ValueKind == JsonValueKind.Object
                    && a.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

                object? data = null;
                switch (cmd)
                {
                    case "logs.info": data = ArquivoLogExecucao.Info(); break;
                    case "logs.abrir": ArquivoLogExecucao.Abrir(Arg("alvo"), Arg("arquivo")); break;
                    case "logs.limpar": data = new { apagados = ArquivoLogExecucao.Limpar() }; break;
                }
                resposta = JsonSerializer.Serialize(new { id, ok = true, data });
                return true;
            }
            catch (JsonException) { return false; }
            catch (Exception ex)
            {
                ArquivoLogExecucao.GravarDiagnostico("comando de log: " + ex);
                resposta = JsonSerializer.Serialize(new { id, ok = false, error = ex.Message });
                return true;
            }
        }

        private void Enviar(string json)
        {
            if (_ui.IsDisposed) return;       // janela fechada com execução em andamento
            if (_ui.InvokeRequired) _ui.BeginInvoke(new Action(() => Enviar(json)));
            else _core.PostWebMessageAsJson(json);
        }
    }
}