using ExecutorService.Acoes;
using ExecutorService.Model;
using ExecutorService.Tema;
using Microsoft.Web.WebView2.Core;
using OrionAutomator.Ponte;
using OrionAutomator.Servicos;
using ReferenciaFactory.Collections;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OrionAutomator.App
{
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
        private System.Threading.Timer? _batimento;
        private volatile string _ultimoLog = "";                 // ultima linha do log de execucao (vai no batimento)
        private readonly long _inicioApp = Environment.TickCount64;
        private bool _reiniciarAoTerminar;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);   // 0 = objetos GDI, 1 = objetos USER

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
            RegistrarFalhasGlobais();
            InitializeComponent();

            _catalogo.Recarregar(_tema.Ui);
            _ponte = new PonteJs(this);
            _fluxos = new ServicoFluxos(_conta, this);
            _execucao = new ServicoExecucao(_catalogo);
            _agendador = new ServicoAgendador(() => _execucao.EmExecucao, ExecutarFluxoAgendadoAsync);

            AplicarCoresNativas();

            LigarEventos();
            Registrar($"Iniciado. Verificação de regras a cada {_conta.IntervaloVerificacaoSegundos} s.");
            _batimento = new System.Threading.Timer(_ => Batimento(), null, 5000, 15000);
        }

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
            string dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "WebView2");
            Directory.CreateDirectory(dados);

            // O diagnostico.log mostrou "GpuProcessExited / Crashed" repetidas vezes nesta maquina. O WebView2 costuma se
            // recuperar sozinho, mas a GPU instavel e o suspeito mais forte de queda da interface. A interface e simples
            // (HTML/CSS), entao renderizar por software nao faz diferenca visivel. Para religar: ORION_WEBVIEW_GPU=1.
            var opcoes = new CoreWebView2EnvironmentOptions();
            if (Environment.GetEnvironmentVariable("ORION_WEBVIEW_GPU") != "1")
                opcoes.AdditionalBrowserArguments = "--disable-gpu";

            var ambiente = await CoreWebView2Environment.CreateAsync(null, dados, opcoes);
            await _web.EnsureCoreWebView2Async(ambiente);
            var core = _web.CoreWebView2;

            var s = core.Settings;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsPinchZoomEnabled = false;
            s.IsSwipeNavigationEnabled = false;
            s.IsGeneralAutofillEnabled = false;
            s.IsPasswordAutosaveEnabled = false;
            s.AreDefaultContextMenusEnabled = false;
#if DEBUG
            s.AreDevToolsEnabled = true;
            s.AreBrowserAcceleratorKeysEnabled = true;
            try { await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled", "{\"cacheDisabled\":true}"); } catch { }
#else
            s.AreDevToolsEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;
#endif

            string raiz = ResolverWwwroot();
            core.SetVirtualHostNameToFolderMapping(Hospedagem.Host, raiz, CoreWebView2HostResourceAccessKind.DenyCors);

            core.NavigationStarting += (_, ev) =>
            {
                if (!EhInterno(ev.Uri)) { ev.Cancel = true; AbrirExterno(ev.Uri); }
            };
            core.NewWindowRequested += (_, ev) => { ev.Handled = true; AbrirExterno(ev.Uri); };
            core.PermissionRequested += (_, ev) => ev.State = CoreWebView2PermissionState.Deny;
            core.WindowCloseRequested += (_, _) => { Registrar("A interface (JavaScript) pediu para fechar a janela."); Close(); };
            core.ProcessFailed += (_, ev) =>
            {
                Registrar($"WebView2 falhou: tipo={ev.ProcessFailedKind}, motivo={ev.Reason}, código={ev.ExitCode}");
                TratarFalhaWebView(ev.ProcessFailedKind);
            };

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

            core.AddHostObjectToScript("orionCaptura", new PonteCapturaImagem(this));
            PreviaImagemWeb.Ligar(core);
            core.AddHostObjectToScript("orionJanela", new PonteJanela(ModoPip, AplicarCoresDaInterface));

            core.Navigate(Hospedagem.UrlInicial);
            _agendador?.Iniciar();
        }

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

        private void LigarEventos()
        {
            TemaManager.TemaAlterado += OnTemaAlterado;

            AgendamentoStore.Instance.Atualizado += OnAgendamentoAtualizado;

            _tmrRegras.Interval = _conta.IntervaloVerificacaoSegundos * 1000;
            _tmrRegras.Tick += (_, _) =>
            {
                try { RegistrarRegras(); _ponte.Emitir("regras.alteradas", _conta.Estado()); }
                catch (Exception ex) { Registrar("Tick das regras falhou: " + ex); }
            };
            _tmrRegras.Start();

            _execucao.Log += EmitirLog;
            _execucao.Diagnostico += m => Registrar("Execução: " + m);
            _execucao.EstadoMudou += () =>
            {
                if (_reiniciarAoTerminar && !_execucao.EmExecucao && !IsDisposed)
                {
                    _reiniciarAoTerminar = false;
                    BeginInvoke(new Action(() => { Registrar("Reiniciando o aplicativo (WebView2 havia caído)."); Application.Restart(); }));
                }
            };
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
            _catalogo.Recarregar(_tema.Ui);
            AplicarCoresNativas();
            _ponte.Emitir("tema.alterado", _tema.Dto());
        }

        private void OnAgendamentoAtualizado(string caminho) => _ponte.Emitir("agenda.atualizada", new { caminho });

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

        private void AplicarCoresNativas()
        {
            var ui = _tema.Ui;
            BackColor = ui.Cor("Fundo");
            _web.DefaultBackgroundColor = ui.Cor("Fundo");

            if (IsHandleCreated)
                BarraTituloNativa.Aplicar(Handle, ui.Escuro, ui.Cor("BarraTitulo"), ui.Cor("TextoBarraTitulo"), ui.Cor("BordaJanela"));
        }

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
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var ui = _tema.Ui;
            BarraTituloNativa.Aplicar(Handle, ui.Escuro, ui.Cor("BarraTitulo"), ui.Cor("TextoBarraTitulo"), ui.Cor("BordaJanela"));
        }

        // Envia a linha para a interface e grava no arquivo de log (logs\execucao-AAAA-MM-DD.log)
        private void EmitirLog(string m)
        {
            _ultimoLog = m;
            try { ArquivoLogExecucao.Gravar(m); }
            catch (Exception ex) { Registrar("ArquivoLogExecucao falhou: " + ex.Message); }

            try { _ponte.Emitir("execucao.log", new { mensagem = m, hora = DateTime.Now.ToString("HH:mm:ss") }); }
            catch (Exception ex) { Registrar("Emitir(execucao.log) falhou: " + ex.Message); }
        }

        private static readonly object _travaLog = new();

        // Existe enquanto o app esta aberto e e apagada no fechamento normal. Se ela ainda existir na proxima
        // abertura, a sessao anterior morreu sem passar por FormClosed (crash nativo, kill, "Parar depuracao"...).
        private static readonly string ArquivoSessao =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "sessao.ativa");

        private static readonly string ArquivoLog =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "diagnostico.log");

        private static void Registrar(string mensagem)
        {
            try
            {
                lock (_travaLog)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ArquivoLog)!);

                    var info = new FileInfo(ArquivoLog);
                    if (info.Exists && info.Length > 5_000_000) File.Move(ArquivoLog, ArquivoLog + ".old", true);

                    File.AppendAllText(ArquivoLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}");
                }
            }
            catch { }
        }

        private void Batimento()
        {
            try
            {
                using var p = Process.GetCurrentProcess();
                string ultimo = _ultimoLog.Replace('\r', ' ').Replace('\n', ' ');
                if (ultimo.Length > 100) ultimo = ultimo[..100];

                Registrar($"Batimento. Privada: {p.PrivateMemorySize64 >> 20} MB, GC: {GC.GetTotalMemory(false) >> 20} MB, " +
                          $"handles: {p.HandleCount}, GDI: {GetGuiResources(p.Handle, 0)}, USER: {GetGuiResources(p.Handle, 1)}, " +
                          $"threads: {p.Threads.Count}, executando: {_execucao.EmExecucao}, último: {ultimo}");
            }
            catch (Exception ex) { Registrar("Batimento falhou: " + ex.Message); }   // callback de Timer: nunca pode lancar
        }

        /// <summary>Executa na thread da UI e espera terminar. Excecoes voltam para quem chamou.</summary>
        private Task NaUiAsync(Action acao)
        {
            if (!InvokeRequired) { acao(); return Task.CompletedTask; }

            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            BeginInvoke(new Action(() =>
            {
                try { acao(); tcs.SetResult(); }
                catch (Exception ex) { tcs.SetException(ex); }
            }));
            return tcs.Task;
        }

        private void TratarFalhaWebView(CoreWebView2ProcessFailedKind tipo)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => TratarFalhaWebView(tipo))); return; }

            try
            {
                switch (tipo)
                {
                    case CoreWebView2ProcessFailedKind.RenderProcessExited:
                    case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                        Registrar("Recarregando a interface após falha do renderizador.");
                        _web.CoreWebView2?.Reload();
                        break;

                    case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                        // O controle fica inutilizavel. Reinicia o app, mas nunca no meio de uma execucao e
                        // nunca em loop (so se ja estava de pe ha mais de 1 minuto).
                        if (Environment.TickCount64 - _inicioApp < 60_000) { Registrar("WebView2 caiu logo na abertura; não reiniciando."); break; }
                        if (_execucao.EmExecucao) { Registrar("WebView2 caiu durante uma execução; reinicia ao terminar."); _reiniciarAoTerminar = true; }
                        else { Registrar("WebView2 caiu; reiniciando o aplicativo."); Application.Restart(); }
                        break;
                }
            }
            catch (Exception ex) { Registrar("TratarFalhaWebView: " + ex); }
        }

        private void RegistrarRegras()
        {
            try { Registrar("Regras: " + System.Text.Json.JsonSerializer.Serialize(_conta.Estado())); }
            catch (Exception ex) { Registrar("Regras: falha ao ler o estado: " + ex.Message); }
        }

        private static void RegistrarFalhasGlobais()
        {
            try
            {
                if (File.Exists(ArquivoSessao))
                    Registrar("⚠ A sessão anterior NÃO terminou normalmente (crash, processo encerrado à força ou depurador parado).");
                Directory.CreateDirectory(Path.GetDirectoryName(ArquivoSessao)!);
                File.WriteAllText(ArquivoSessao, DateTime.Now.ToString("o"));
            }
            catch { }

            AppDomain.CurrentDomain.ProcessExit += (_, _) => Registrar("Processo encerrando (ProcessExit).");
            AppDomain.CurrentDomain.UnhandledException += (_, ev) => Registrar("Exceção não tratada: " + ev.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, ev) => Registrar("Task não observada: " + ev.Exception);
            Application.ThreadException += (_, ev) => Registrar("Exceção na interface: " + ev.Exception);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Registrar($"Fechando a janela. Motivo={e.CloseReason}, sujo={_sujo}, executando={_execucao.EmExecucao}{Environment.NewLine}{Environment.StackTrace}");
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
            Registrar("Janela fechada.");
            try { File.Delete(ArquivoSessao); } catch { }
            _batimento?.Dispose();
            if (_pip) GuardarLimitesPip();
            TemaManager.TemaAlterado -= OnTemaAlterado;
            AgendamentoStore.Instance.Atualizado -= OnAgendamentoAtualizado;
            _tmrRegras.Stop();
            _agendador?.Dispose();
            _execucao.Dispose();
            base.OnFormClosed(e);
        }

        private const bool MinimizarDuranteAgendada = true;

        private async Task<(IsStatusExecute, string?)> ExecutarFluxoAgendadoAsync(string caminho)
        {
            string nome = Path.GetFileNameWithoutExtension(caminho);
            UsoRecenteStore.Marcar(caminho);
            void Log(string m) => EmitirLog(m);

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

            var estadoAnterior = FormWindowState.Normal;
            bool minimizou = false;
            try
            {
                Log($"▶ [Agendador] iniciando \"{nome}\"");

                // O agendador pode chamar daqui de uma thread do pool; janela e motor de execucao pertencem a thread da UI.
                await NaUiAsync(() =>
                {
                    estadoAnterior = WindowState;
                    if (MinimizarDuranteAgendada && !_pip && WindowState != FormWindowState.Minimized)
                    {
                        WindowState = FormWindowState.Minimized;
                        minimizou = true;
                    }

                    _execucao.Iniciar(modelo);
                });

                var sw = Stopwatch.StartNew();
                while (!terminou.Task.IsCompleted)
                {
                    await Task.WhenAny(terminou.Task, Task.Delay(500));
                    if (_execucao.EmExecucao) iniciou = true;
                    else if (iniciou) break;
                    else if (sw.Elapsed > TimeSpan.FromSeconds(5)) break;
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
                if (minimizou && !IsDisposed)
                {
                    try { await NaUiAsync(() => { WindowState = estadoAnterior; Activate(); }); }
                    catch (Exception ex) { Registrar("Restaurar janela após agendada: " + ex.Message); }
                }
            }
        }
    }
}