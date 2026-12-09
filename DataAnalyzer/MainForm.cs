using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using DataAnalyzer.Services;

namespace DataAnalyzer;

/// <summary>Janela única: hospeda o WebView2 e entrega as mensagens à ponte (WebBridge).</summary>
public sealed class MainForm : Form
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private WebBridge? _bridge;

    public MainForm()
    {
        Text = "DataAnalyzer";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1360, 820);
        MinimumSize = new Size(1080, 680);
        Controls.Add(_web);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try { await IniciarAsync(); }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Não foi possível iniciar o WebView2.\n\nInstale o WebView2 Runtime (Evergreen) da Microsoft.\n\n" + ex.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    private async Task IniciarAsync()
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppPaths.Raiz, "WebView2"));
        await _web.EnsureCoreWebView2Async(env);

        var wv = _web.CoreWebView2;
        wv.Settings.AreDevToolsEnabled = Debugger.IsAttached;
        wv.Settings.AreDefaultContextMenusEnabled = Debugger.IsAttached;
        wv.Settings.IsStatusBarEnabled = false;

        // https://app.local/ -> pasta wwwroot ao lado do .exe (sem servidor HTTP, sem file://)
        wv.SetVirtualHostNameToFolderMapping(
            "app.local", Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            CoreWebView2HostResourceAccessKind.Allow);

        _bridge = new WebBridge(wv);
        wv.WebMessageReceived += async (_, a) => await _bridge.ReceberAsync(a.WebMessageAsJson);

        wv.Navigate("https://app.local/index.html");
    }
}
