using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;

namespace DataAnalyzer.Services;

/// <summary>Ponte JS &lt;-&gt; C#: só transporta mensagens. A regra está no <see cref="DataAnalyzerController"/>.</summary>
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

    public async Task HandleAsync(string message) => Enviar(await _controller.ProcessarAsync(message));

    private void Enviar(string json)
    {
        if (_ui.IsDisposed) return;       // janela fechada com execução em andamento
        if (_ui.InvokeRequired) _ui.BeginInvoke(new Action(() => Enviar(json)));
        else _core.PostWebMessageAsJson(json);
    }
}