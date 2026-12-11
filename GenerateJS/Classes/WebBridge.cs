using ExecutorService.Controller;
using GenerateJS.Gerenciador;
using Microsoft.Web.WebView2.Core;

namespace GenerateJS.Classes
{
    /// <summary>
    /// Ponte JS &lt;-&gt; C#: só transporta mensagens. Toda a regra do GeneratorJS está no
    /// <see cref="GeneratorJsController"/> (projeto ExecutorService).
    ///   JS -> C#: { id, cmd, args }      C# -> JS: { id, ok, data | error }  ou  { event, data }
    /// </summary>
    internal sealed class WebBridge
    {
        private readonly CoreWebView2 _core;
        private readonly frmTelaGeneratorJS _ui;
        private readonly GeneratorJsController _controller;

        public WebBridge(CoreWebView2 core, frmTelaGeneratorJS ui, GeneratorJsController controller)
        {
            _core = core;
            _ui = ui;
            _controller = controller;
            _controller.Mensagem += Enviar;   // eventos da geração (log / done), vindos de thread de trabalho
        }

        public async Task HandleAsync(string message) => Enviar(await _controller.ProcessarAsync(message));

        private void Enviar(string json)
        {
            if (_ui.InvokeRequired) _ui.BeginInvoke(new Action(() => _core.PostWebMessageAsJson(json)));
            else _core.PostWebMessageAsJson(json);
        }
    }
}
