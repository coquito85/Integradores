using DataAnalyzer.Services;
using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;

namespace DataAnalyzer.Gerenciador
{

    /// <summary>Janela única: hospeda o WebView2 com a interface (wwwroot) e liga a ponte JS &lt;-&gt; C#.</summary>
    public sealed partial class frmTelaDataAnalyzer : Form
    {
        private const string Host = "app.local";
        private WebBridge? _bridge;

        public frmTelaDataAnalyzer()
        {
            InitializeComponent();   // controles e propriedades da janela: MainForm.Designer.cs
        }



        private void Falhar(string mensagem)
        {
            MessageBox.Show(mensagem, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }

        private async Task IniciarAsync()
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(DataAnalyzerController.RaizDataAnalyzer, "WebView2"));
            await _web.EnsureCoreWebView2Async(env);

            var core = _web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = Debugger.IsAttached;
            core.Settings.AreDefaultContextMenusEnabled = Debugger.IsAttached;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;

            // https://app.local/ -> pasta wwwroot ao lado do .exe; só a própria tela navega nela
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.Deny);
            core.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            core.NewWindowRequested += (_, e) => e.Handled = true;

            _bridge = new WebBridge(core, this, new DataAnalyzerController(new HostDataAnalyzer(this)));
            core.WebMessageReceived += (_, e) => _ = _bridge.HandleAsync(e.WebMessageAsJson);

            core.Navigate($"https://{Host}/index.html");
        }

        private async void frmTelaDataAnalyzer_Load(object sender, EventArgs e)
        {
            base.OnLoad(e);
            try { await IniciarAsync(); }
            catch (WebView2RuntimeNotFoundException)
            {
                Falhar("O WebView2 Runtime não está instalado.\nBaixe em https://developer.microsoft.com/microsoft-edge/webview2/");
            }
            catch (Exception ex) { Falhar("Não foi possível iniciar a tela.\n\n" + ex.Message); }
        }
    }
}