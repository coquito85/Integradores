using DataAnalyzer.Services;
using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;

namespace DataAnalyzer.Gerenciador
{
    public sealed partial class frmTelaDataAnalyzer : Form
    {
        private const string Host = "app.local";
        private WebBridge? _bridge;

        public frmTelaDataAnalyzer()
        {
            InitializeComponent();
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

            // A interface é local (wwwroot ao lado do .exe): sem cache, para o WebView2 nunca mostrar um .js/.css antigo
            await core.CallDevToolsProtocolMethodAsync("Network.enable", "{}");
            await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", "{\"cacheDisabled\":true}");

            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.Deny);
            core.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            core.NewWindowRequested += (_, e) => e.Handled = true;

            var controller = new DataAnalyzerController(new HostDataAnalyzer(this));
            // como no Orion: o controller só dispara os eventos; o aplicativo grava em logs\
            controller.Log += ArquivoLogExecucao.Gravar;
            controller.Diagnostico += ArquivoLogExecucao.GravarDiagnostico;
            controller.ExecucaoIniciada += ArquivoLogExecucao.NovaExecucao;
            controller.ExecucaoEncerrada += ArquivoLogExecucao.EncerrarExecucao;
            controller.ArquivoLogAtual = () => ArquivoLogExecucao.ArquivoAtual;

            _bridge = new WebBridge(core, this, controller);
            core.WebMessageReceived += (_, e) => _ = _bridge.HandleAsync(e.WebMessageAsJson);

            core.Navigate($"https://{Host}/index.html");
        }

        private async void frmTelaDataAnalyzer_Load(object sender, EventArgs e)
        {
            try { await IniciarAsync(); }
            catch (WebView2RuntimeNotFoundException)
            {
                Falhar("O WebView2 Runtime não está instalado.\nBaixe em https://developer.microsoft.com/microsoft-edge/webview2/");
            }
            catch (Exception ex) { Falhar("Não foi possível iniciar a tela.\n\n" + ex.Message); }
        }
    }
}