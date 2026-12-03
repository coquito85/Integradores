using ExecutorService.Acoes;
using OrionAutomator.Engine;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;


namespace ExecutorService.Executores
{
    /// <summary>
    /// Ações de navegador SEM Selenium: abre o navegador normal e age na janela real via UI Automation.
    /// A "janela do fluxo" (aberta por 'Abrir navegador' ou escolhida em 'Selecionar janela') fica guardada
    /// na variável interna __navegador_handle.
    /// </summary>
    public sealed class NavegadorExecutor : IExecutorAcao
    {
        private const string ChaveHandle = "__navegador_handle";
        private const uint WM_CLOSE = 0x0010;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004;

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);

        public IEnumerable<string> Chaves { get; } = new[]
        {
            "navegador.abrir", "navegador.clicar", "navegador.janela", "navegador.digitar",
            "navegador.texto", "navegador.urlFluxo", "navegador.urlExterno",
            "navegador.aguardar", "navegador.fechar"
        };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct) =>
            Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();
                switch (chave.ToLowerInvariant())
                {
                    case "navegador.abrir": Abrir(no, ctx, ct); break;
                    case "navegador.clicar": Clicar(no, ctx, ct); break;
                    case "navegador.janela": SelecionarJanela(no, ctx); break;
                    case "navegador.digitar": Digitar(no, ctx, ct); break;
                    case "navegador.texto": ExtrairTexto(no, ctx, ct); break;
                    case "navegador.urlfluxo": UrlFluxo(no, ctx); break;
                    case "navegador.urlexterno": UrlExterno(no, ctx, ct); break;
                    case "navegador.aguardar": Aguardar(no, ctx, ct); break;
                    case "navegador.fechar": Fechar(ctx); break;
                    default: throw new NotSupportedException($"Ação de navegador '{chave}' não reconhecida.");
                }
            }, ct);

        // ══ helpers gerais ══════════════════════════════════════════════════
        private static bool Bool(NoFluxo no, string nome, bool padrao = false) =>
            no.Texto(nome, padrao ? "true" : "false").Equals("true", StringComparison.OrdinalIgnoreCase);

        private static string Handle(IntPtr h) => "0x" + h.ToInt64().ToString("X");

        private static void Guardar(NoFluxo no, ContextoExecucao ctx, string prop, string valor)
        {
            string nome = no.Texto(prop).Trim().Trim('{', '}').Trim();
            if (nome.Length > 0) ctx.Variaveis[nome] = valor;
        }

        private static int LerIndice(string bruto, int padrao, string nome, ContextoExecucao ctx)
        {
            if (string.IsNullOrWhiteSpace(bruto)) return padrao;
            string r = ctx.Resolver(bruto).Trim();
            if (!int.TryParse(r, out int v))
                throw new Exception($"Índice da {nome} inválido: '{bruto}' resolveu para '{r}'.");
            return v;
        }

        /// <summary>Nome amigável do navegador → nome do processo. Null = qualquer navegador.</summary>
        private static string? ProcessoDe(string nav) => nav.Trim().ToLowerInvariant() switch
        {
            "chrome" or "google chrome" => "chrome",
            "edge" or "microsoft edge" => "msedge",
            "brave" => "brave",
            "firefox" => "firefox",
            "opera" => "opera",
            "vivaldi" => "vivaldi",
            _ => null   // "Qualquer" (ou vazio)
        };

        /// <summary>Janela do fluxo; se não existir mais, usa o navegador em primeiro plano.</summary>
        private static IntPtr JanelaDoFluxo(ContextoExecucao ctx)
        {
            if (ctx.Variaveis.TryGetValue(ChaveHandle, out var s) &&
                long.TryParse(s.Replace("0x", ""), System.Globalization.NumberStyles.HexNumber, null, out long h) &&
                IsWindow(new IntPtr(h)))
                return new IntPtr(h);

            var fg = GetForegroundWindow();
            if (BrowserUrlReader.GetBrowserWindowsForSelection().Any(w => w.Handle == fg)) return fg;

            throw new Exception("Nenhuma janela de navegador do fluxo. Use 'Abrir navegador' ou 'Selecionar janela' antes deste card.");
        }

        // ══ abrir / fechar ══════════════════════════════════════════════════
        private static void Abrir(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string nav = no.Texto("navegador", "Chrome");
            string url = ctx.Resolver(no.Texto("url"));
            int espera = Math.Max(0, no.Int("aguardarMs", 2000));

            var antes = BrowserUrlReader.GetBrowserWindowsForSelection().Select(w => w.Handle).ToHashSet();
            ctx.Log($"  🌐 Abrindo {nav} → {url}");
            AbrirNormal(nav, url);

            // acha a janela nova; se o navegador abriu só uma aba numa janela existente, usa a que ficou em primeiro plano
            IntPtr achada = IntPtr.Zero;
            var limite = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < limite && achada == IntPtr.Zero)
            {
                ct.ThrowIfCancellationRequested();
                Thread.Sleep(300);
                var janelas = BrowserUrlReader.GetBrowserWindowsForSelection();
                var nova = janelas.FirstOrDefault(w => !antes.Contains(w.Handle));
                if (nova != null) achada = nova.Handle;
                else
                {
                    var fg = GetForegroundWindow();
                    if (janelas.Any(w => w.Handle == fg) && DateTime.UtcNow > limite.AddSeconds(-7)) achada = fg;
                }
            }

            if (achada == IntPtr.Zero)
                ctx.Log("  ⚠ Não identifiquei a janela aberta; os próximos cards usarão o navegador em primeiro plano.");
            else
            {
                ctx.Variaveis[ChaveHandle] = Handle(achada);
                ctx.Log($"  🪟 Janela do fluxo: {Handle(achada)}");
            }

            if (espera > 0) Thread.Sleep(espera);
        }

        private static void Fechar(ContextoExecucao ctx)
        {
            if (!ctx.Variaveis.TryGetValue(ChaveHandle, out var s) ||
                !long.TryParse(s.Replace("0x", ""), System.Globalization.NumberStyles.HexNumber, null, out long h) ||
                !IsWindow(new IntPtr(h)))
            {
                ctx.Log("  🌐 Nenhuma janela do fluxo aberta para fechar.");
                return;
            }
            ctx.Log("  🌐 Fechando a janela do navegador...");
            PostMessage(new IntPtr(h), WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            ctx.Variaveis.Remove(ChaveHandle);
        }

        private static void AbrirNormal(string navegador, string url)
        {
            string pf = Environment.GetEnvironmentVariable("ProgramFiles") ?? @"C:\Program Files";
            string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? @"C:\Program Files (x86)";
            string local = Environment.GetEnvironmentVariable("LocalAppData") ?? "";

            string[] candidatos = navegador.Trim().ToLowerInvariant() switch
            {
                "edge" => new[] { Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"), Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe") },
                "firefox" => new[] { Path.Combine(pf, "Mozilla Firefox", "firefox.exe"), Path.Combine(pf86, "Mozilla Firefox", "firefox.exe") },
                "brave" => new[] { Path.Combine(pf, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"), Path.Combine(pf86, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"), Path.Combine(local, "BraveSoftware", "Brave-Browser", "Application", "brave.exe") },
                _ => new[] { Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"), Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe"), Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe") }
            };

            string? exe = candidatos.FirstOrDefault(File.Exists);
            var psi = new ProcessStartInfo { UseShellExecute = true };
            if (exe != null)
            {
                psi.FileName = exe;
                if (!string.IsNullOrWhiteSpace(url)) psi.Arguments = $"\"{url}\"";
            }
            else psi.FileName = string.IsNullOrWhiteSpace(url) ? "about:blank" : url;   // navegador padrão

            Process.Start(psi);
        }

        // ══ localizar elementos (UI Automation) ═════════════════════════════
        private static ControlType? TipoControle(string nome) => nome switch
        {
            "Botão" => ControlType.Button,
            "Link" => ControlType.Hyperlink,
            "Campo de texto" => ControlType.Edit,
            "Caixa de seleção" => ControlType.CheckBox,
            "Lista suspensa" => ControlType.ComboBox,
            "Texto" => ControlType.Text,
            _ => null
        };

        private static bool Confere(AutomationElement el, string busca, string valor)
        {
            try
            {
                return busca switch
                {
                    "Nome exato" => string.Equals(el.Current.Name, valor, StringComparison.OrdinalIgnoreCase),
                    "ID HTML" => string.Equals(el.Current.AutomationId, valor, StringComparison.Ordinal),
                    _ => el.Current.Name.Contains(valor, StringComparison.OrdinalIgnoreCase)
                };
            }
            catch { return false; }   // elemento sumiu durante a leitura
        }

        private static AutomationElement? ProcurarUmaVez(NoFluxo no, ContextoExecucao ctx, IntPtr hwnd)
        {
            string busca = no.Texto("busca", "Nome contém");
            string valor = ctx.Resolver(no.Texto("valor"));
            int ocorrencia = Math.Max(1, no.Int("ocorrencia", 1));
            var tipo = TipoControle(no.Texto("controle", "Qualquer"));

            AutomationElement raiz;
            try { raiz = AutomationElement.FromHandle(hwnd); } catch { return null; }

            // restringe ao conteúdo da página (ignora a barra de abas/endereço)
            var doc = raiz.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)) ?? raiz;

            Condition cond = tipo != null
                ? new PropertyCondition(AutomationElement.ControlTypeProperty, tipo)
                : Condition.TrueCondition;

            int n = 0;
            foreach (AutomationElement el in doc.FindAll(TreeScope.Descendants, cond))
                if (Confere(el, busca, valor) && ++n == ocorrencia) return el;

            return null;
        }

        /// <summary>Repete a busca até achar ou estourar o tempo (a árvore do Chromium pode demorar a montar).</summary>
        private static AutomationElement? Esperar(NoFluxo no, ContextoExecucao ctx, IntPtr hwnd, int timeoutMs, CancellationToken ct, bool exigirVisivel = true)
        {
            var limite = DateTime.UtcNow.AddMilliseconds(Math.Max(timeoutMs, 100));
            do
            {
                ct.ThrowIfCancellationRequested();
                var el = ProcurarUmaVez(no, ctx, hwnd);
                if (el != null)
                {
                    bool fora = false;
                    try { fora = el.Current.IsOffscreen; } catch { }
                    if (!exigirVisivel || !fora) return el;
                }
                if (ct.WaitHandle.WaitOne(300)) ct.ThrowIfCancellationRequested();
            } while (DateTime.UtcNow < limite);
            return null;
        }

        private static AutomationElement Exigir(NoFluxo no, ContextoExecucao ctx, IntPtr hwnd, CancellationToken ct, bool exigirVisivel = true)
        {
            int timeout = no.Int("timeoutMs", 5000);
            return Esperar(no, ctx, hwnd, timeout, ct, exigirVisivel)
                ?? throw new TimeoutException(
                    $"Elemento não encontrado em {timeout} ms: {no.Texto("busca", "Nome contém")} \"{ctx.Resolver(no.Texto("valor"))}\".");
        }

        // ══ ações na página ═════════════════════════════════════════════════
        private static void Clicar(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            IntPtr hwnd = JanelaDoFluxo(ctx);
            ctx.Log($"  🖱 Clicar: {no.Texto("busca")} \"{ctx.Resolver(no.Texto("valor"))}\"");
            var el = Exigir(no, ctx, hwnd, ct);

            BrowserUrlReader.ActivateWindow(hwnd);

            if (no.Texto("modoClique", "Automático").StartsWith("Autom", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if (el.TryGetCurrentPattern(InvokePattern.Pattern, out object p))
                    {
                        ((InvokePattern)p).Invoke();
                        return;
                    }
                }
                catch { /* cai para o clique físico */ }
            }
            ClicarFisico(el);
        }

        private static void ClicarFisico(AutomationElement el)
        {
            try { if (el.TryGetCurrentPattern(ScrollItemPattern.Pattern, out object s)) ((ScrollItemPattern)s).ScrollIntoView(); }
            catch { }
            Thread.Sleep(100);

            var r = el.Current.BoundingRectangle;
            if (r.IsEmpty || double.IsInfinity(r.X) || double.IsInfinity(r.Y))
                throw new Exception("O elemento não tem posição visível na tela (fora da área da página?).");

            SetCursorPos((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
            Thread.Sleep(60);
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(100);
        }

        private static string EscaparSendKeys(string texto)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in texto)
            {
                if (c == '\r') continue;
                if (c == '\n') sb.Append("{ENTER}");
                else if ("+^%~(){}[]".IndexOf(c) >= 0) sb.Append('{').Append(c).Append('}');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static void Digitar(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            IntPtr hwnd = JanelaDoFluxo(ctx);
            string texto = ctx.Resolver(no.Texto("texto"));
            bool limpar = Bool(no, "limpar", true);
            bool modoTeclado = no.Texto("modoDigitar", "Automático").StartsWith("Teclado", StringComparison.OrdinalIgnoreCase);

            ctx.Log($"  ⌨ Digitar em: {no.Texto("busca")} \"{ctx.Resolver(no.Texto("valor"))}\"");
            var el = Exigir(no, ctx, hwnd, ct);
            BrowserUrlReader.ActivateWindow(hwnd);

            bool feito = false;
            if (!modoTeclado)
            {
                try
                {
                    if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object p))
                    {
                        var v = (ValuePattern)p;
                        if (!v.Current.IsReadOnly)
                        {
                            v.SetValue(limpar ? texto : v.Current.Value + texto);
                            feito = true;
                        }
                    }
                }
                catch { /* usa o teclado */ }
            }

            if (!feito)
            {
                ClicarFisico(el);
                if (limpar) SendKeys.SendWait("^a{DEL}");
                if (texto.Length > 0) SendKeys.SendWait(EscaparSendKeys(texto));
            }

            if (Bool(no, "enter"))
            {
                try { el.SetFocus(); } catch { ClicarFisico(el); }
                Thread.Sleep(80);
                SendKeys.SendWait("{ENTER}");
            }
        }

        private static void ExtrairTexto(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            IntPtr hwnd = JanelaDoFluxo(ctx);
            var el = Exigir(no, ctx, hwnd, ct, exigirVisivel: false);
            string ler = no.Texto("ler", "Automático");

            string valorCampo = "", nome = "";
            try { if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object p)) valorCampo = ((ValuePattern)p).Current.Value ?? ""; } catch { }
            try { nome = el.Current.Name ?? ""; } catch { }

            string resultado = ler.StartsWith("Valor") ? valorCampo
                             : ler.StartsWith("Nome") ? nome
                             : (valorCampo.Length > 0 ? valorCampo : nome);

            if (resultado.Length == 0)   // blocos de texto sem Name: tenta o TextPattern
            {
                try { if (el.TryGetCurrentPattern(TextPattern.Pattern, out object t)) resultado = ((TextPattern)t).DocumentRange.GetText(-1); } catch { }
            }

            Guardar(no, ctx, "variavel", resultado);
            ctx.Log($"  📄 {no.Texto("busca")} \"{ctx.Resolver(no.Texto("valor"))}\" → {{{{{no.Texto("variavel")}}}}} = \"{resultado}\"");
        }

        private static void Aguardar(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            IntPtr hwnd = JanelaDoFluxo(ctx);
            string condicao = no.Texto("condicao", "Visível");
            string valor = ctx.Resolver(no.Texto("valor"));
            int timeout = no.Int("timeoutMs", 10000);
            ctx.Log($"  ⏳ Aguardar ({condicao}): {valor} — até {timeout} ms");

            var limite = DateTime.UtcNow.AddMilliseconds(timeout);
            bool ok = false;

            do
            {
                ct.ThrowIfCancellationRequested();

                if (condicao.StartsWith("URL"))
                    ok = BrowserUrlReader.GetUrlByHandle(hwnd).Contains(valor, StringComparison.OrdinalIgnoreCase);
                else
                {
                    var el = ProcurarUmaVez(no, ctx, hwnd);
                    bool visivel = false;
                    if (el != null) { try { visivel = !el.Current.IsOffscreen; } catch { } }

                    ok = condicao.StartsWith("Sumir") ? el == null
                       : condicao.StartsWith("Presente") ? el != null
                       : visivel;
                }

                if (ok) break;
                if (ct.WaitHandle.WaitOne(300)) ct.ThrowIfCancellationRequested();
            } while (DateTime.UtcNow < limite);

            Guardar(no, ctx, "encontradoVar", ok ? "True" : "False");

            if (!ok)
            {
                if (Bool(no, "erroSeExpirar", true))
                    throw new TimeoutException($"Condição '{condicao}' não atendida em {timeout} ms: {valor}");
                ctx.Log("  ⊘ Tempo esgotado — seguindo o fluxo.");
            }
        }

        // ══ URLs e janelas já abertas ═══════════════════════════════════════
        private static void UrlFluxo(NoFluxo no, ContextoExecucao ctx)
        {
            string url = BrowserUrlReader.GetUrlByHandle(JanelaDoFluxo(ctx));
            Guardar(no, ctx, "variavel", url);
            ctx.Log($"  🔗 URL do fluxo → {{{{{no.Texto("variavel")}}}}} = \"{url}\"");
        }

        private static void SelecionarJanela(NoFluxo no, ContextoExecucao ctx)
        {
            int janela = LerIndice(no.Texto("indiceJanela", "1"), 1, "janela", ctx);
            int aba = LerIndice(no.Texto("indiceAba", "0"), 0, "aba", ctx);   // 1-based; 0 = não trocar
            string nav = no.Texto("navegador", "Qualquer");
            string? proc = ProcessoDe(nav);

            var janelas = BrowserUrlReader.GetBrowserWindowsForSelection();
            if (proc != null)
                janelas = janelas.Where(w => w.ProcessName == proc).ToList();

            string escopo = proc != null ? nav : "navegador";

            int i = janela - 1;
            if (i < 0 || i >= janelas.Count)
            {
                string msg = $"Janela #{janela} não encontrada ({janelas.Count} janela(s) de {escopo} aberta(s)).";
                if (Bool(no, "erroSeNaoEncontrar")) throw new Exception(msg);
                ctx.Log($"  ⊘ {msg}");
                return;
            }

            var w = janelas[i];
            ctx.Log($"  🪟 Janela #{janela}: [{w.ProcessName}] {w.WindowTitle} ({Handle(w.Handle)})");
            GarantirFoco(ctx, w.Handle);

            if (aba > 0)
            {
                bool ok = BrowserUrlReader.SelectTab(w.Handle, aba - 1, out string detalhe);
                ctx.Log(ok ? $"  ✓ Aba {aba}: {detalhe}" : $"  ⚠ Aba {aba} não selecionada: {detalhe}");
                if (!ok && Bool(no, "erroSeNaoEncontrar")) throw new Exception(detalhe);
                Thread.Sleep(300);
                // a automação UIA (SelectTab) pode devolver o foco ao Orion: reativa e CONFIRMA que o navegador ficou na frente
                GarantirFoco(ctx, w.Handle);
            }

            // a janela escolhida passa a ser a "janela do fluxo" (os cards de página agem nela, na aba ativa)
            ctx.Variaveis[ChaveHandle] = Handle(w.Handle);
            Guardar(no, ctx, "variavel", Handle(w.Handle));
        }

        /// <summary>
        /// Traz a janela para a frente e confirma que ela realmente ficou ativa (o fluxo original usava AutoItX.WinActivate,
        /// que é mais confiável que SetForegroundWindow sozinho). Sem isso, as teclas seguintes (Ctrl+L, Digitar...) vão para o Orion.
        /// </summary>
        private static void GarantirFoco(ContextoExecucao ctx, IntPtr hwnd)
        {
            BrowserUrlReader.ActivateWindow(hwnd);

            bool ativa = false;
            try { ativa = ctx.AutoIt.ActivateWindowAsync($"[HANDLE:{Handle(hwnd)}]").GetAwaiter().GetResult(); }
            catch { /* cai para a conferência abaixo */ }

            if (!ativa) ativa = GetForegroundWindow() == hwnd;
            if (!ativa) ctx.Log("  ⚠ O navegador não ficou em primeiro plano; as teclas seguintes podem ir para outra janela.");

            Thread.Sleep(250);
        }

        private static void UrlExterno(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string escopo = no.Texto("escopo", "Janela ativa");
            string destino = no.Texto("variavel").Trim().Trim('{', '}').Trim();
            bool erro = Bool(no, "erroSeNaoEncontrar");

            if (escopo.Equals("Todas as abas", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Log("  🌍 Listando abas (pode trocar de aba momentaneamente)...");
                var abas = BrowserUrlReader.GetAllBrowserTabs(includeUrls: true)
                                           .Where(t => !string.IsNullOrWhiteSpace(t.Url)).ToList();
                ct.ThrowIfCancellationRequested();
                if (abas.Count == 0 && erro) throw new Exception("Nenhuma aba com URL encontrada.");

                ctx.Variaveis[destino] = string.Join("\n", abas.Select(t => $"[{t.ProcessName}] {t.TabTitle} → {t.Url}"));
                ctx.Variaveis[destino + "_Handles"] = string.Join("\n", abas.Select(t => $"{Handle(t.WindowHandle)}|{t.TabIndex}"));
                ctx.Log($"  🌍 {abas.Count} aba(s) → {{{{{destino}}}}} (e {{{{{destino}_Handles}}}})");
            }
            else if (escopo.Equals("Todas as janelas", StringComparison.OrdinalIgnoreCase))
            {
                var wins = BrowserUrlReader.GetAllOpenBrowserWindows().Where(w => !string.IsNullOrWhiteSpace(w.Url)).ToList();
                if (wins.Count == 0 && erro) throw new Exception("Nenhuma janela de navegador encontrada.");

                ctx.Variaveis[destino] = string.Join("\n", wins.Select(w => w.Url));
                ctx.Log($"  🌍 {wins.Count} janela(s) → {{{{{destino}}}}}");
            }
            else
            {
                string url = BrowserUrlReader.GetActiveBrowserInfo()?.Url ?? "";
                if (url.Length == 0 && erro) throw new Exception("Nenhum navegador ativo ou URL encontrada.");

                ctx.Variaveis[destino] = url;
                ctx.Log(url.Length > 0 ? $"  🌍 \"{url}\" → {{{{{destino}}}}}" : "  ⊘ Nenhum navegador ativo.");
            }
        }
    }
}