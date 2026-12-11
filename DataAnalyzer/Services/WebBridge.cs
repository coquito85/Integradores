using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;

namespace DataAnalyzer.Services;

/// <summary>Ponte JS &lt;-&gt; C#: só transporta mensagens. A regra está no <see cref="DataAnalyzerController"/>.</summary>
public sealed class WebBridge
{
    private readonly CoreWebView2 _wv;
    private readonly SynchronizationContext? _ui;
    private readonly DataAnalyzerController _controller = new(new HostDataAnalyzer());

    public WebBridge(CoreWebView2 wv)
    {
        _wv = wv;
        _ui = SynchronizationContext.Current;
        _controller.Mensagem += Enviar;
    }

    public async Task ReceberAsync(string json) => Enviar(await _controller.ProcessarAsync(json));

    private void Enviar(string json)
    {
        if (_ui is not null) _ui.Post(_ => _wv.PostWebMessageAsJson(json), null);
        else _wv.PostWebMessageAsJson(json);
    }
}