using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;


namespace OrionAutomator.Engine
{
    public static class BrowserUrlReader
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        private const uint GW_OWNER = 4;
        private const int SW_RESTORE = 9;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const byte VK_CONTROL = 0x11;

        // ------------------------------------------------------------------
        //  ATIVAR JANELA
        // ------------------------------------------------------------------

        /// <summary>
        /// Traz a janela para o primeiro plano. Só restaura se estiver MINIMIZADA
        /// (assim uma janela maximizada continua maximizada).
        /// </summary>
        public static bool ActivateWindow(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return false;
            try
            {
                if (IsIconic(handle)) ShowWindow(handle, SW_RESTORE);
                return ForceForeground(handle);
            }
            catch { return false; }
        }

        /// <summary>
        /// SetForegroundWindow costuma ser bloqueado pelo Windows quando o processo chamador não está
        /// em primeiro plano. Anexar a thread de entrada à da janela atual contorna o bloqueio.
        /// </summary>
        private static bool ForceForeground(IntPtr h)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == h) return true;

            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out _) : 0;
            uint me = GetCurrentThreadId();

            bool anexou = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
            try { return SetForegroundWindow(h); }
            finally { if (anexou) AttachThreadInput(me, fgThread, false); }
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        /// <summary>
        /// Enumera as janelas de topo. Uma excecao que escapa de um callback chamado pelo codigo nativo (EnumWindows)
        /// nao pode ser capturada por ninguem acima e derruba o processo; por isso tudo e engolido aqui.
        /// (UI Automation lanca ElementNotAvailableException com frequencia quando uma aba muda durante a leitura.)
        /// </summary>
        private static void EnumerarJanelas(Func<IntPtr, bool> visitar)
        {
            EnumWindows((hwnd, _) =>
            {
                try { return visitar(hwnd); }
                catch { return true; }
            }, IntPtr.Zero);
        }

        private static string? NomeProcesso(uint pid)
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                return p.ProcessName.ToLowerInvariant();
            }
            catch { return null; }
        }

        private static readonly string[] KnownBrowserProcesses =
        {
            "chrome", "msedge", "brave", "firefox", "opera", "vivaldi", "iexplore"
        };

        public record BrowserWindowInfo(string Url, string ProcessName, string WindowTitle, IntPtr Handle);

        public record BrowserTabInfo(IntPtr WindowHandle, string ProcessName, int TabIndex, string TabTitle, string? Url);
        public static string GetUrlByHandle(IntPtr handle) => TryReadBrowserWindow(handle)?.Url ?? "";

        // ------------------------------------------------------------------
        //  SELECIONAR ABA
        // ------------------------------------------------------------------

        /// <summary>Compatível com o código existente (FocusWindowNode / código gerado).</summary>
        public static bool SelectTab(IntPtr windowHandle, int tabIndex)
            => SelectTab(windowHandle, tabIndex, out _);

        /// <summary>
        /// Seleciona a aba (0-based) da janela. Roda em thread STA dedicada, confirma via IsSelected
        /// e usa, nesta ordem: UI Automation, clique físico e atalho Ctrl+N.
        /// </summary>
        public static bool SelectTab(IntPtr windowHandle, int tabIndex, out string detalhe)
        {
            bool ok = false;
            string info = "";
            var cancelar = new CancellationTokenSource();

            var thread = new Thread(() =>
            {
                try { ok = SelectTabCore(windowHandle, tabIndex, out info, cancelar.Token); }
                catch (Exception ex) { ok = false; info = $"exceção: {ex.Message}"; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            if (!thread.Join(TimeSpan.FromSeconds(10)))
            {
                cancelar.Cancel();   // a thread abandonada nao pode mais mexer no mouse/teclado
                detalhe = "timeout (10s) ao selecionar a aba.";
                return false;
            }

            detalhe = info;
            Debug.WriteLine($"[SelectTab] {info}");
            return ok;
        }

        private static bool IsTabSelected(AutomationElement tab)
        {
            try
            {
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object p))
                    return ((SelectionItemPattern)p).Current.IsSelected;
            }
            catch { }
            return false;
        }

        private static void SendCtrlKey(byte vk)
        {
            keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static bool SelectTabCore(IntPtr windowHandle, int tabIndex, out string detalhe, CancellationToken ct)
        {
            if (windowHandle == IntPtr.Zero)
            {
                detalhe = "handle da janela inválido.";
                return false;
            }

            // A janela precisa estar em primeiro plano para o Chromium aceitar a troca
            // (só restaura se minimizada; maximizada continua maximizada).
            ActivateWindow(windowHandle);
            Thread.Sleep(150);

            AutomationElement? root;
            try { root = AutomationElement.FromHandle(windowHandle); }
            catch (Exception ex)
            {
                detalhe = $"FromHandle falhou: {ex.Message}";
                return false;
            }
            if (root == null)
            {
                detalhe = "FromHandle retornou nulo.";
                return false;
            }

            var tabItems = FindTabItems(root);
            if (tabIndex < 0 || tabIndex >= tabItems.Count)
            {
                detalhe = $"índice fora do range: idx={tabIndex}, abas encontradas={tabItems.Count}.";
                return false;
            }

            var tab = tabItems[tabIndex];
            string nomeAba = SafeGet(() => tab.Current.Name) ?? "?";

            // 1) Tentativa via UI Automation
            try
            {
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object patternObj))
                {
                    var sel = (SelectionItemPattern)patternObj;
                    if (sel.Current.IsSelected)
                    {
                        detalhe = $"aba {tabIndex} \"{nomeAba}\" já estava selecionada (abas={tabItems.Count}).";
                        return true;
                    }

                    sel.Select();
                    Thread.Sleep(250);

                    if (sel.Current.IsSelected)
                    {
                        detalhe = $"aba {tabIndex} \"{nomeAba}\" selecionada via UIA (abas={tabItems.Count}).";
                        return true;
                    }
                }
            }
            catch { /* segue para o fallback */ }

            string motivoClique = "";

            if (ct.IsCancellationRequested) { detalhe = "cancelado (timeout)."; return false; }

            // 2) Fallback: clique físico no centro da aba
            try
            {
                var r = tab.Current.BoundingRectangle;
                if (r.IsEmpty || double.IsInfinity(r.X) || double.IsInfinity(r.Y))
                {
                    motivoClique = "aba sem retângulo visível (fora da tela?)";
                }
                else
                {
                    int cx = (int)(r.X + r.Width / 2);
                    int cy = (int)(r.Y + r.Height / 2);

                    ActivateWindow(windowHandle);
                    GetCursorPos(out POINT antigo);
                    SetCursorPos(cx, cy);
                    Thread.Sleep(60);
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(40);
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                    Thread.Sleep(250);
                    SetCursorPos(antigo.X, antigo.Y);

                    if (IsTabSelected(tab))
                    {
                        detalhe = $"aba {tabIndex} \"{nomeAba}\" selecionada via clique físico ({cx},{cy}).";
                        return true;
                    }
                    motivoClique = $"clique físico em ({cx},{cy}) não confirmou";
                }
            }
            catch (Exception ex)
            {
                motivoClique = $"clique físico falhou: {ex.Message}";
            }

            if (ct.IsCancellationRequested) { detalhe = "cancelado (timeout)."; return false; }

            // 3) Fallback: atalho nativo do navegador Ctrl+1..Ctrl+8
            if (tabIndex < 8)
            {
                try
                {
                    ActivateWindow(windowHandle);
                    Thread.Sleep(100);
                    SendCtrlKey((byte)(0x31 + tabIndex));   // '1'..'8'
                    Thread.Sleep(300);

                    if (IsTabSelected(tab))
                    {
                        detalhe = $"aba {tabIndex} \"{nomeAba}\" selecionada via Ctrl+{tabIndex + 1} (abas={tabItems.Count}).";
                        return true;
                    }
                    detalhe = $"nenhum método confirmou a aba {tabIndex} (abas={tabItems.Count}). UIA: sem efeito; clique: {motivoClique}; Ctrl+{tabIndex + 1}: sem confirmação.";
                    return false;
                }
                catch (Exception ex)
                {
                    detalhe = $"fallback Ctrl+N falhou: {ex.Message}. Clique: {motivoClique}.";
                    return false;
                }
            }

            detalhe = $"nenhum método selecionou a aba {tabIndex} (abas={tabItems.Count}). Clique: {motivoClique}.";
            return false;
        }

        // ------------------------------------------------------------------
        //  LEITURA DE JANELAS / ABAS
        // ------------------------------------------------------------------

        public static (string Url, string ProcessName, string WindowTitle)? GetActiveBrowserInfo()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;

            var info = TryReadBrowserWindow(hwnd);
            return info == null ? null : (info.Url, info.ProcessName, info.WindowTitle);
        }

        public static List<BrowserTabInfo> GetAllBrowserTabs()
        {
            var results = new List<BrowserTabInfo>();

            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return results;

            GetWindowThreadProcessId(hwnd, out uint pid);

            string? processName = NomeProcesso(pid);
            if (processName == null || !KnownBrowserProcesses.Contains(processName))
                return results;

            AutomationElement? root;
            try { root = AutomationElement.FromHandle(hwnd); }
            catch { return results; }

            if (root == null)
                return results;

            var tabItems = FindTabItems(root);

            if (tabItems.Count == 0)
            {
                string? url = FindAddressBarValue(root);
                string title = SafeGet(() => root.Current.Name) ?? string.Empty;

                results.Add(new BrowserTabInfo(hwnd, processName, 0, title, url));
                return results;
            }

            for (int i = 0; i < tabItems.Count; i++)
            {
                var tab = tabItems[i];

                string title = SafeGet(() => tab.Current.Name) ?? $"Aba {i + 1}";
                string? url = null;
                bool isSelected = IsTabSelected(tab);

                if (isSelected)
                    url = FindAddressBarValue(root);

                results.Add(new BrowserTabInfo(hwnd, processName, i, title, url));
            }

            return results;
        }

        public static string? GetActiveBrowserUrl() => GetActiveBrowserInfo()?.Url;

        public static List<BrowserWindowInfo> GetAllOpenBrowserWindows()
        {
            var results = new List<BrowserWindowInfo>();
            var seenHandles = new HashSet<IntPtr>();

            EnumerarJanelas(hwnd =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                if (GetWindowTextLength(hwnd) == 0) return true;
                if (!seenHandles.Add(hwnd)) return true;

                var info = TryReadBrowserWindow(hwnd);
                if (info != null)
                    results.Add(info);

                return true;
            });

            return results;
        }

        public static List<BrowserWindowInfo> GetBrowserWindowsForSelection()
        {
            var results = new List<BrowserWindowInfo>();

            EnumerarJanelas(hwnd =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                if (GetWindow(hwnd, GW_OWNER) != IntPtr.Zero) return true;   // ignora janelas filhas/popups
                if (GetWindowTextLength(hwnd) == 0) return true;

                GetWindowThreadProcessId(hwnd, out uint pid);

                string? procName = NomeProcesso(pid);
                if (procName == null || !KnownBrowserProcesses.Contains(procName)) return true;

                AutomationElement? root;
                try { root = AutomationElement.FromHandle(hwnd); }
                catch { return true; }
                if (root == null) return true;

                // Janela principal de navegador = tem barra de abas (independe da URL)
                if (FindTabItems(root).Count == 0) return true;

                string url = FindAddressBarValue(root);

                var sb = new StringBuilder(256);
                GetWindowText(hwnd, sb, sb.Capacity);

                results.Add(new BrowserWindowInfo((url ?? "").Trim(), procName, sb.ToString(), hwnd));
                return true;
            });

            return results.OrderBy(w => w.Handle.ToInt64()).ToList();
        }

        public static List<BrowserTabInfo> GetAllBrowserTabs(bool includeUrls = false)
        {
            var results = new List<BrowserTabInfo>();
            var windows = GetAllOpenBrowserWindows();

            foreach (var win in windows)
            {
                AutomationElement? root;
                try { root = AutomationElement.FromHandle(win.Handle); }
                catch { continue; }
                if (root == null) continue;

                var tabItems = FindTabItems(root);
                if (tabItems.Count == 0)
                {
                    results.Add(new BrowserTabInfo(win.Handle, win.ProcessName, 0, win.WindowTitle, win.Url));
                    continue;
                }

                for (int i = 0; i < tabItems.Count; i++)
                {
                    var tab = tabItems[i];
                    string title = SafeGet(() => tab.Current.Name) ?? $"Aba {i + 1}";
                    string? url = null;

                    if (includeUrls)
                        url = TrySelectTabAndReadUrl(root, tab);

                    results.Add(new BrowserTabInfo(win.Handle, win.ProcessName, i, title, url));
                }
            }

            return results;
        }

        // ------------------------------------------------------------------
        //  LOCALIZAÇÃO DAS ABAS DO NAVEGADOR (ignora conteúdo da página)
        // ------------------------------------------------------------------

        private static List<AutomationElement> FindTabItems(AutomationElement root)
        {
            var list = new List<AutomationElement>();

            try
            {
                // 1) Container da barra de abas (ControlType.Tab) fora do conteúdo da página.
                var tabStripCondition = new PropertyCondition(
                    AutomationElement.ControlTypeProperty, ControlType.Tab);

                var strips = root.FindAll(TreeScope.Descendants, tabStripCondition);

                AutomationElement? browserStrip = null;
                foreach (AutomationElement strip in strips)
                {
                    if (IsInsideDocument(strip)) continue;   // ignora tabs da página (ex.: chips do YouTube)
                    browserStrip = strip;
                    break;                                   // o primeiro fora do Document é a barra do navegador
                }

                if (browserStrip != null)
                {
                    var tabItemCondition = new PropertyCondition(
                        AutomationElement.ControlTypeProperty, ControlType.TabItem);

                    foreach (AutomationElement el in browserStrip.FindAll(TreeScope.Descendants, tabItemCondition))
                        list.Add(el);

                    if (list.Count > 0) return list;
                }

                // 2) Fallback (Firefox etc.): TabItems que não estão dentro de um Document
                var allTabItems = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));

                foreach (AutomationElement el in allTabItems)
                    if (!IsInsideDocument(el))
                        list.Add(el);
            }
            catch
            {
                return new List<AutomationElement>();
            }

            return list;
        }

        /// <summary>True se o elemento está dentro do conteúdo da página web (ControlType.Document).</summary>
        private static bool IsInsideDocument(AutomationElement element)
        {
            try
            {
                var walker = TreeWalker.RawViewWalker;
                var parent = walker.GetParent(element);
                int guard = 0;

                while (parent != null && guard++ < 40)
                {
                    if (parent.Current.ControlType == ControlType.Document)
                        return true;
                    parent = walker.GetParent(parent);
                }
            }
            catch { }

            return false;
        }

        private static string? TrySelectTabAndReadUrl(AutomationElement windowRoot, AutomationElement tab)
        {
            try
            {
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object patternObj))
                {
                    var selectPattern = (SelectionItemPattern)patternObj;
                    selectPattern.Select();
                    System.Threading.Thread.Sleep(150);
                }
            }
            catch
            {
                return null;
            }

            return FindAddressBarValue(windowRoot);
        }

        private static BrowserWindowInfo? TryReadBrowserWindow(IntPtr hwnd)
        {
            GetWindowThreadProcessId(hwnd, out uint pid);

            string? procName = NomeProcesso(pid);
            if (procName == null || !KnownBrowserProcesses.Contains(procName))
                return null;

            AutomationElement? root;
            try { root = AutomationElement.FromHandle(hwnd); }
            catch { return null; }
            if (root == null) return null;

            string url = FindAddressBarValue(root);
            if (string.IsNullOrWhiteSpace(url))
                return null;

            var sb = new StringBuilder(256);
            GetWindowText(hwnd, sb, sb.Capacity);

            return new BrowserWindowInfo(url.Trim(), procName, sb.ToString(), hwnd);
        }

        private static string FindAddressBarValue(AutomationElement root)
        {
            var condition = new PropertyCondition(
                AutomationElement.ControlTypeProperty, ControlType.Edit);

            AutomationElementCollection editElements;
            try { editElements = root.FindAll(TreeScope.Descendants, condition); }
            catch { return ""; }

            foreach (AutomationElement el in editElements)
            {
                string automationId = SafeGet(() => el.Current.AutomationId) ?? "";
                string name = SafeGet(() => el.Current.Name) ?? "";

                bool looksLikeAddressBar =
                    automationId.Contains("omnibox", StringComparison.OrdinalIgnoreCase) ||
                    automationId.Contains("urlbar", StringComparison.OrdinalIgnoreCase) ||
                    automationId.Contains("url-bar", StringComparison.OrdinalIgnoreCase) ||
                    automationId.Contains("address", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Address and search bar", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Search or enter address", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("barra de endereço", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("pesquisar ou digitar endereço", StringComparison.OrdinalIgnoreCase);

                if (!looksLikeAddressBar) continue;

                try
                {
                    if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object patternObj))
                    {
                        var value = ((ValuePattern)patternObj).Current.Value;
                        if (!string.IsNullOrWhiteSpace(value))
                            return value;
                    }
                }
                catch { /* elemento sumiu durante a leitura: tenta o proximo */ }
            }

            return "";
        }

        private static string? SafeGet(Func<string> getter)
        {
            try { return getter(); }
            catch { return null; }
        }
    }
}