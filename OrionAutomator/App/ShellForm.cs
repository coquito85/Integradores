using ExecutorService.Acoes;
using ExecutorService.Model;
using ExecutorService.Tema;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using OrionAutomator.Ponte;
using OrionAutomator.Servicos;
using ReferenciaFactory.Collections;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OrionAutomator.App
{
    /// <summary>
    /// A UNICA janela do programa. Ela so faz o que o HTML nao consegue: hospedar o WebView2, pintar a barra de titulo
    /// nativa, abrir dialogos de arquivo e rodar o motor de automacao (AutoIt). Todas as telas (Fluxos, Editor,
    /// Historico, Conta) estao em wwwroot\ e conversam com o C# pela ponte (Ponte\Canais.cs).
    /// </summary>
    public sealed partial class ShellForm : Form
    {
        private readonly PonteJs _ponte;
        private readonly ServicoTema _tema = new();
        private readonly ServicoConta _conta = new();
        private readonly ServicoCatalogo _catalogo = new();
        private readonly ServicoFluxos _fluxos;
        private readonly ServicoExecucao _execucao;
        private readonly ServicoCaptura _captura = new();
        private ServicoAgendador? _agendador;
        private bool _sujo;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private volatile bool _pip;
        private Rectangle _limitesAntesPip;
        private FormWindowState _estadoAntesPip;
        private Size _minimoAntesPip;
        private bool _topoAntesPip;
        private Rectangle? _limitesPip;

        private static readonly string ArquivoPip =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "pip.json");

        public ShellForm()
        {
            InitializeComponent();   // controles e propriedades da janela: ShellForm.Designer.cs

            _catalogo.Recarregar(_tema.Ui);
            _ponte = new PonteJs(this);
            _fluxos = new ServicoFluxos(_conta, this);
            _execucao = new ServicoExecucao(_catalogo);
            _agendador = new ServicoAgendador(() => _execucao.EmExecucao, ExecutarFluxoAgendadoAsync);

            AplicarCoresNativas();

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
            string raiz = ResolverWwwroot();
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
                DefinirSujo = v => _sujo = v,
                Captura = _captura,
                Janela = this
            });

            // captura de imagem (cards Localizar/Clicar/Aguardar imagem) e pre-visualizacao https://previa.orion/?p=CAMINHO
            core.AddHostObjectToScript("orionCaptura", new PonteCapturaImagem(this));
            PreviaImagemWeb.Ligar(core);
            core.AddHostObjectToScript("orionJanela", new PonteJanela(ModoPip, AplicarCoresDaInterface));

            core.Navigate(Hospedagem.UrlInicial);
            _agendador?.Iniciar();
        }

        /// <summary>
        /// Acha a pasta da interface (a que tem index.html). Ordem: ORION_WWWROOT, wwwroot ao lado do .exe e, em
        /// desenvolvimento, wwwroot do fonte (sobe a partir de bin\Debug\...). Sem ela o WebView2 falha com 0x80070003.
        /// </summary>
        private static string ResolverWwwroot()
        {
            var tentativas = new List<string>();
            string? dev = Environment.GetEnvironmentVariable("ORION_WWWROOT");
            if (!string.IsNullOrWhiteSpace(dev)) tentativas.Add(Path.GetFullPath(dev));
            tentativas.Add(Path.Combine(AppContext.BaseDirectory, "wwwroot"));

            var pasta = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 6 && pasta.Parent != null; i++)
            {
                pasta = pasta.Parent;
                tentativas.Add(Path.Combine(pasta.FullName, "wwwroot"));
            }

            foreach (var t in tentativas)
                if (File.Exists(Path.Combine(t, "index.html"))) return t;

            throw new DirectoryNotFoundException(
                "A pasta da interface (wwwroot, com index.html) não foi encontrada. Procurei em:\n" + string.Join("\n", tentativas));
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
            _execucao.EstadoMudou += () => { if (_pip && !_execucao.EmExecucao) ModoPip(false); };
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

        // ══ Picture in Picture ═══════════════════════════════════════════════
        private void ModoPip(bool ativo)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => ModoPip(ativo))); return; }
            if (ativo == _pip) return;
            if (ativo && !_execucao.EmExecucao) return;

            if (ativo) EntrarPip(); else SairPip();
        }

        private void EntrarPip()
        {
            _estadoAntesPip = WindowState;
            _limitesAntesPip = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            _minimoAntesPip = MinimumSize;
            _topoAntesPip = TopMost;

            if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
            MinimumSize = Size.Empty;
            Bounds = LimitesPip();
            TopMost = true;
            SemFoco(true);
            _pip = true;
        }

        private Rectangle LimitesPip()
        {
            var minimo = LogicalToDeviceUnits(new Size(320, 240));

            if ((_limitesPip ??= LerLimitesPip()) is { } salvo)
            {
                var area = Screen.FromRectangle(salvo).WorkingArea;
                int w = Math.Clamp(salvo.Width, Math.Min(minimo.Width, area.Width), area.Width);
                int h = Math.Clamp(salvo.Height, Math.Min(minimo.Height, area.Height), area.Height);
                int x = Math.Clamp(salvo.X, area.Left, area.Right - w);
                int y = Math.Clamp(salvo.Y, area.Top, area.Bottom - h);
                return new Rectangle(x, y, w, h);
            }

            var tela = Screen.FromRectangle(_limitesAntesPip).WorkingArea;
            var padrao = LogicalToDeviceUnits(new Size(420, 340));
            int margem = LogicalToDeviceUnits(16);
            return new Rectangle(tela.Right - padrao.Width - margem, tela.Bottom - padrao.Height - margem, padrao.Width, padrao.Height);
        }

        private static Rectangle? LerLimitesPip()
        {
            try
            {
                if (!File.Exists(ArquivoPip)) return null;
                var d = System.Text.Json.JsonSerializer.Deserialize<int[]>(File.ReadAllText(ArquivoPip));
                return d is { Length: 4 } ? new Rectangle(d[0], d[1], d[2], d[3]) : null;
            }
            catch { return null; }
        }

        private void GuardarLimitesPip()
        {
            if (WindowState != FormWindowState.Normal) return;
            _limitesPip = Bounds;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ArquivoPip)!);
                File.WriteAllText(ArquivoPip, System.Text.Json.JsonSerializer.Serialize(new[] { Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height }));
            }
            catch { }
        }

        private void SairPip()
        {
            GuardarLimitesPip();
            _pip = false;
            SemFoco(false);
            TopMost = _topoAntesPip;
            MinimumSize = _minimoAntesPip;
            Bounds = _limitesAntesPip;
            if (_estadoAntesPip == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
            Activate();
        }

        private void SemFoco(bool ativo)
        {
            if (!IsHandleCreated) return;
            int estilo = GetWindowLong(Handle, GWL_EXSTYLE);
            SetWindowLong(Handle, GWL_EXSTYLE, ativo ? estilo | WS_EX_NOACTIVATE : estilo & ~WS_EX_NOACTIVATE);
        }

        // ══ Janela nativa ════════════════════════════════════════════════════
        private void AplicarCoresNativas()
        {
            var ui = _tema.Ui;
            BackColor = ui.Cor("Fundo");
            _web.DefaultBackgroundColor = ui.Cor("Fundo");   // evita o "flash" branco antes da pagina carregar

            if (IsHandleCreated)
                BarraTituloNativa.Aplicar(Handle, ui.Escuro, ui.Cor("BarraTitulo"), ui.Cor("TextoBarraTitulo"), ui.Cor("BordaJanela"));
        }

        /// <summary>Cores escolhidas na tela Aparencia (estilos prontos / ajuste fino) para a barra de titulo e borda nativas.</summary>
        private void AplicarCoresDaInterface(bool escuro, string fundo, string texto, string borda)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => AplicarCoresDaInterface(escuro, fundo, texto, borda))); return; }
            try
            {
                var cFundo = ColorTranslator.FromHtml(fundo);
                var cTexto = ColorTranslator.FromHtml(texto);
                var cBorda = ColorTranslator.FromHtml(borda);

                BackColor = cFundo;
                _web.DefaultBackgroundColor = cFundo;
                if (IsHandleCreated) BarraTituloNativa.Aplicar(Handle, escuro, cFundo, cTexto, cBorda);
            }
            catch { /* cor invalida: mantem as cores atuais */ }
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
            if (_pip) GuardarLimitesPip();
            TemaManager.TemaAlterado -= OnTemaAlterado;
            AgendamentoStore.Instance.Atualizado -= OnAgendamentoAtualizado;
            _tmrRegras.Stop();
            _agendador?.Dispose();
            _execucao.Dispose();
            base.OnFormClosed(e);
        }

        // ══ Agendador ════════════════════════════════════════════════════════
        // Minimiza o Orion durante a execucao agendada para ele nao ficar na frente do que o fluxo vai clicar.
        private const bool MinimizarDuranteAgendada = true;

        private async Task<(IsStatusExecute, string?)> ExecutarFluxoAgendadoAsync(string caminho)
        {
            string nome = Path.GetFileNameWithoutExtension(caminho);
            void Log(string m) => _ponte.Emitir("execucao.log", new { mensagem = m, hora = DateTime.Now.ToString("HH:mm:ss") });

            ModeloFluxo modelo;
            try { modelo = ModeloFluxo.Abrir(caminho); }
            catch (Exception ex)
            {
                Log($"❌ [Agendador] não foi possível abrir \"{nome}\": {ex.Message}");
                return (IsStatusExecute.Erro, "Não foi possível abrir o fluxo: " + ex.Message);
            }

            bool iniciou = false, houveErro = false, interrompido = false;
            string? ultimoErro = null;
            var terminou = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            void OnEstado()
            {
                if (_execucao.EmExecucao) iniciou = true;
                else if (iniciou) terminou.TrySetResult(true);
            }
            void OnNo(NoFluxo n)
            {
                if (string.Equals(n.Estado.ToString(), "Erro", StringComparison.OrdinalIgnoreCase)) houveErro = true;
            }
            void OnLog(string m)
            {
                if (Regex.IsMatch(m, "❌|erro|falh", RegexOptions.IgnoreCase)) ultimoErro = m;
                if (Regex.IsMatch(m, "interromp|cancel|⛔|⊘", RegexOptions.IgnoreCase)) interrompido = true;
            }

            _execucao.EstadoMudou += OnEstado;
            _execucao.NoAlterado += OnNo;
            _execucao.Log += OnLog;

            var estadoAnterior = WindowState;
            bool minimizou = false;
            try
            {
                Log($"▶ [Agendador] iniciando \"{nome}\"");

                if (MinimizarDuranteAgendada && !_pip && WindowState != FormWindowState.Minimized)
                {
                    WindowState = FormWindowState.Minimized;
                    minimizou = true;
                }

                _execucao.Iniciar(modelo);   // dispara e retorna; o fim vem por EmExecucao

                var sw = Stopwatch.StartNew();
                while (!terminou.Task.IsCompleted)
                {
                    await Task.WhenAny(terminou.Task, Task.Delay(500));
                    if (_execucao.EmExecucao) iniciou = true;
                    else if (iniciou) break;                              // terminou
                    else if (sw.Elapsed > TimeSpan.FromSeconds(5)) break; // nunca ficou "em execucao" (acabou rapido ou nao iniciou)
                }

                if (houveErro) return (IsStatusExecute.Erro, ultimoErro ?? "Uma etapa terminou com erro.");
                if (interrompido) return (IsStatusExecute.Nenhum, "Execução interrompida.");
                return (IsStatusExecute.Sucesso, "Concluído.");
            }
            catch (Exception ex)
            {
                Log($"❌ [Agendador] {nome}: {ex.Message}");
                return (IsStatusExecute.Erro, ex.Message);
            }
            finally
            {
                _execucao.EstadoMudou -= OnEstado;
                _execucao.NoAlterado -= OnNo;
                _execucao.Log -= OnLog;
                if (minimizou && !IsDisposed) { WindowState = estadoAnterior; Activate(); }
            }
        }
    }
}