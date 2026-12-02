
using OrionAutomator.Ponte;
using OrionAutomator.Servicos;

using ExecutorService.Model;
using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using ExecutorService.Tema;

namespace OrionAutomator.App
{
    /// <summary>
    /// A UNICA janela do programa. Ela so faz o que o HTML nao consegue: hospedar o WebView2, pintar a barra de titulo
    /// nativa, abrir dialogos de arquivo e rodar o motor de automacao (AutoIt). Todas as telas (Fluxos, Editor,
    /// Historico, Conta) estao em wwwroot\ e conversam com o C# pela ponte (Ponte\Canais.cs).
    /// </summary>
    public sealed class ShellForm : Form
    {
        private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
        private readonly PonteJs _ponte;
        private readonly ServicoTema _tema = new();
        private readonly ServicoConta _conta = new();
        private readonly ServicoCatalogo _catalogo = new();
        private readonly ServicoFluxos _fluxos;
        private readonly ServicoExecucao _execucao;
        private readonly System.Windows.Forms.Timer _tmrRegras = new();

        private bool _sujo;

        public ShellForm()
        {
            Text = "Orion Automator";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1360, 820);
            MinimumSize = new Size(1040, 640);

            _catalogo.Recarregar(_tema.Ui);
            _ponte = new PonteJs(this);
            _fluxos = new ServicoFluxos(_conta, this);
            _execucao = new ServicoExecucao(_catalogo);

            AplicarCoresNativas();
            Controls.Add(_web);

            LigarEventos();
        }

        // ══ Inicializacao do WebView2 ════════════════════════════════════════
        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try { await IniciarWebAsync(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível iniciar a interface (WebView2):\n\n" + ex.Message,
                    "Orion Automator", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private async Task IniciarWebAsync()
        {
            // pasta de dados do WebView2 em %LocalAppData%: a pasta do .exe pode ser somente leitura (Program Files)
            string dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "WebView2");
            Directory.CreateDirectory(dados);

            var ambiente = await CoreWebView2Environment.CreateAsync(null, dados);
            await _web.EnsureCoreWebView2Async(ambiente);
            var core = _web.CoreWebView2;

            var s = core.Settings;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsPinchZoomEnabled = false;
            s.IsSwipeNavigationEnabled = false;
            s.IsGeneralAutofillEnabled = false;
            s.IsPasswordAutosaveEnabled = false;
            s.AreDefaultContextMenusEnabled = false;   // menus de contexto sao da interface
#if DEBUG
            s.AreDevToolsEnabled = true;               // F12
            s.AreBrowserAcceleratorKeysEnabled = true;
            try { await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", "{\"cacheDisabled\":true}"); } catch { }
#else
            s.AreDevToolsEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false; // sem F5/Ctrl+P/Ctrl+F do navegador
#endif

            // https://app.orion/  →  pasta wwwroot (ORION_WWWROOT aponta para a pasta do fonte durante o desenvolvimento)
            string? dev = Environment.GetEnvironmentVariable("ORION_WWWROOT");
            string raiz = !string.IsNullOrWhiteSpace(dev) && Directory.Exists(dev)
                ? dev
                : Path.Combine(AppContext.BaseDirectory, "wwwroot");
            core.SetVirtualHostNameToFolderMapping(Hospedagem.Host, raiz, CoreWebView2HostResourceAccessKind.DenyCors);

            // a janela nao e um navegador: nada fora da interface carrega aqui
            core.NavigationStarting += (_, ev) =>
            {
                if (!EhInterno(ev.Uri)) { ev.Cancel = true; AbrirExterno(ev.Uri); }
            };
            core.NewWindowRequested += (_, ev) => { ev.Handled = true; AbrirExterno(ev.Uri); };
            core.PermissionRequested += (_, ev) => ev.State = CoreWebView2PermissionState.Deny;
            core.WindowCloseRequested += (_, _) => Close();

            _ponte.Conectar(core);
            Canais.Registrar(new ContextoCanais
            {
                Ponte = _ponte,
                Tema = _tema,
                Conta = _conta,
                Catalogo = _catalogo,
                Fluxos = _fluxos,
                Execucao = _execucao,
                DefinirSujo = v => _sujo = v
            });

            core.Navigate(Hospedagem.UrlInicial);
        }

        private static bool EhInterno(string uri) =>
            Uri.TryCreate(uri, UriKind.Absolute, out var u) &&
            string.Equals(u.Host, Hospedagem.Host, StringComparison.OrdinalIgnoreCase);

        private static void AbrirExterno(string uri)
        {
            if (Uri.TryCreate(uri, UriKind.Absolute, out var u) &&
                (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
            {
                try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
            }
        }

        // ══ Eventos do C# que a interface precisa receber ════════════════════
        private void LigarEventos()
        {
            // tema trocado/recarregado (o TemaManager pode disparar de qualquer thread)
            TemaManager.TemaAlterado += OnTemaAlterado;

            // agendador em segundo plano gravou algo (ultima execucao, "ignorado"...)
            AgendamentoStore.Instance.Atualizado += OnAgendamentoAtualizado;

            // licenca/versao reavaliadas periodicamente (prazo pode vencer com o app aberto)
            _tmrRegras.Interval = _conta.IntervaloVerificacaoSegundos * 1000;
            _tmrRegras.Tick += (_, _) => _ponte.Emitir("regras.alteradas", _conta.Estado());
            _tmrRegras.Start();

            // execucao
            _execucao.Log += m => _ponte.Emitir("execucao.log", new { mensagem = m, hora = DateTime.Now.ToString("HH:mm:ss") });
            _execucao.NoAlterado += n => _ponte.Emitir("execucao.no", new { id = n.Id, estado = n.Estado.ToString().ToLowerInvariant() });
            _execucao.EstadoMudou += () => _ponte.Emitir("execucao.estado", new { emExecucao = _execucao.EmExecucao, pausado = _execucao.Pausado });
        }

        private void OnTemaAlterado(object? sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(RecarregarTema));
            else RecarregarTema();
        }

        private void RecarregarTema()
        {
            _tema.Recarregar();
            _catalogo.Recarregar(_tema.Ui);   // cores das acoes vem do tema
            AplicarCoresNativas();
            _ponte.Emitir("tema.alterado", _tema.Dto());
        }

        private void OnAgendamentoAtualizado(string caminho) => _ponte.Emitir("agenda.atualizada", new { caminho });

        // ══ Janela nativa ════════════════════════════════════════════════════
        private void AplicarCoresNativas()
        {
            var ui = _tema.Ui;
            BackColor = ui.Cor("Fundo");
            _web.DefaultBackgroundColor = ui.Cor("Fundo");   // evita o "flash" branco antes da pagina carregar

            if (IsHandleCreated)
                BarraTituloNativa.Aplicar(Handle, ui.Escuro, ui.Cor("BarraTitulo"), ui.Cor("TextoBarraTitulo"), ui.Cor("BordaJanela"));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var ui = _tema.Ui;
            BarraTituloNativa.Aplicar(Handle, ui.Escuro, ui.Cor("BarraTitulo"), ui.Cor("TextoBarraTitulo"), ui.Cor("BordaJanela"));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_sujo || _execucao.EmExecucao)
            {
                string msg = _execucao.EmExecucao
                    ? "Há uma execução em andamento. Deseja interrompê-la e sair?"
                    : "Há alterações não salvas no editor. Deseja sair mesmo assim?";

                var r = MessageBox.Show(this, msg, "Orion Automator", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) { e.Cancel = true; return; }
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            TemaManager.TemaAlterado -= OnTemaAlterado;
            AgendamentoStore.Instance.Atualizado -= OnAgendamentoAtualizado;
            _tmrRegras.Stop();
            _tmrRegras.Dispose();
            _execucao.Dispose();
            base.OnFormClosed(e);
        }
    }
}