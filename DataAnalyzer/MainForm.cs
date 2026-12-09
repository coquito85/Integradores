using DataAnalyzer.Services;
using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;

namespace DataAnalyzer;

/// <summary>Janela única: hospeda o WebView2 e entrega as mensagens à ponte (WebBridge).</summary>
public sealed partial class MainForm : Form
{
    private WebBridge? _bridge;

    public MainForm()
    {
        InitializeComponent();   // controles e propriedades da janela: MainForm.Designer.cs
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
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataAnalyzerController.RaizDataAnalyzer, "WebView2"));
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