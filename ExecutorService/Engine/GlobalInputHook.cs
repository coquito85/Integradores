using ReferenciaFactory.Engine;
using System.Diagnostics;
using System.Runtime.InteropServices;


namespace ExecutorService.Engine
{
    public class RecordedEvent
    {
        public enum EventKind { MouseClick, MouseMove, KeyDown, KeyUp, Scroll, WindowFocus }
        public EventKind Kind { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public MouseButtons Button { get; set; }
        public bool IsDoubleClick { get; set; }
        public Keys Key { get; set; }
        public string KeyChar { get; set; } = "";
        public bool IsCtrl { get; set; }
        public bool IsAlt { get; set; }
        public bool IsShift { get; set; }
        public int ScrollDelta { get; set; }
        public string WindowTitle { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public TimeSpan DelayFromPrev { get; set; }

        public string GetLabel() => Kind switch
        {
            EventKind.MouseClick => $"{(IsDoubleClick ? "Duplo " : "")}Clique {Button}",
            EventKind.MouseMove => "Mover mouse",
            EventKind.KeyDown => BuildKeyLabel(),
            EventKind.Scroll => $"Scroll {(ScrollDelta > 0 ? "↑" : "↓")}",
            EventKind.WindowFocus => $"Foco: {WindowTitle}",
            _ => Kind.ToString()
        };

        public string GetDetail() => Kind switch
        {
            EventKind.MouseClick => $"X:{X}  Y:{Y}",
            EventKind.MouseMove => $"X:{X}  Y:{Y}",
            EventKind.KeyDown => BuildKeyLabel(),
            EventKind.Scroll => $"X:{X}  Y:{Y}  Δ:{ScrollDelta}",
            EventKind.WindowFocus => WindowTitle,
            _ => ""
        };

        private string BuildKeyLabel()
        {
            string k = IsCtrl ? "Ctrl+" : "";
            k += IsAlt ? "Alt+" : "";
            k += IsShift ? "Shift+" : "";
            k += KeyChar.Length > 0 ? KeyChar : Key.ToString();
            return k;
        }
    }

    public class GlobalInputHook : IDisposable
    {
        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? lpModuleName);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG lpMsg);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG lpMsg);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint idThread, uint Msg, UIntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int count);

        [DllImport("user32.dll")]
        static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
            System.Text.StringBuilder pwszBuff, int cchBuff, uint wFlags);

        [DllImport("user32.dll")]
        static extern bool GetKeyboardState(byte[] lpKeyState);

        private const int WH_MOUSE_LL = 14;
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const uint WM_QUIT = 0x0012;

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public UIntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX, ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public int X, Y;
            public uint mouseData, flags, time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode, scanCode, flags, time;
            public IntPtr dwExtraInfo;
        }

        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _keyHook = IntPtr.Zero;

        private readonly HookProc _mouseProc;
        private readonly HookProc _keyProc;
        private GCHandle _mouseProcHandle;
        private GCHandle _keyProcHandle;

        private DateTime _lastEvent = DateTime.Now;
        private System.Drawing.Point _lastMousePos;
        private string _lastWindowTitle = "";
        private DateTime _lastClickTime = DateTime.MinValue;
        private System.Drawing.Point _lastClickPos;

        private volatile bool _stopped = true;

        public event EventHandler<RecordedEvent>? EventCaptured;

        public bool CaptureMouseClicks { get; set; } = true;
        public bool CaptureMouseMove { get; set; } = false;
        public bool CaptureKeyboard { get; set; } = true;
        public bool CaptureScroll { get; set; } = false;
        public bool DetectPauses { get; set; } = true;
        public bool TrackWindowFocus { get; set; } = true;
        /// <summary>Ignora teclas sinteticas (SendInput/AutoIt). Padrao false: o gravador continua vendo tudo.</summary>
        public bool IgnoreInjected { get; set; } = false;

        /// <summary>
        /// true = o hook roda numa thread propria, com loop de mensagens proprio. Assim ele NAO depende da thread da
        /// interface: se a UI ficar ocupada por mais de ~300 ms, o Windows remove em silencio um hook de baixo nivel
        /// (LowLevelHooksTimeout) e o F6/F7/Esc simplesmente para de funcionar. Nesse modo EventCaptured dispara
        /// nessa thread (nao na da UI). Padrao false = comportamento antigo (gravador).
        /// </summary>
        public bool DedicatedThread { get; set; } = false;

        /// <summary>
        /// Resolve o caractere digitado (ToUnicode). So o gravador precisa; o executor so usa o codigo da tecla.
        /// </summary>
        public bool ResolveKeyChar { get; set; } = true;

        private Thread? _thread;
        private uint _threadId;
        private readonly object _trava = new();

        public GlobalInputHook()
        {
            _mouseProc = MouseHookCallback;
            _keyProc = KeyboardHookCallback;
        }

        public void Start()
        {
            lock (_trava)
            {
                Stop();
                _stopped = false;
                _lastEvent = DateTime.Now;

                try
                {
                    if (DedicatedThread) StartDedicado();
                    else InstalarHooks();
                }
                catch
                {
                    _stopped = true;
                    throw;
                }
            }
        }

        /// <summary>Instala so os hooks necessarios (o de mouse custa uma chamada gerenciada a CADA movimento do mouse).</summary>
        private void InstalarHooks()
        {
            IntPtr hMod = GetModuleHandle(null);
            bool precisaMouse = CaptureMouseClicks || CaptureMouseMove || CaptureScroll || TrackWindowFocus;

            try
            {
                if (precisaMouse)
                {
                    _mouseProcHandle = GCHandle.Alloc(_mouseProc);
                    _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
                    if (_mouseHook == IntPtr.Zero)
                        throw new InvalidOperationException("SetWindowsHookEx (mouse) falhou. Win32=" + Marshal.GetLastWin32Error());
                }

                if (CaptureKeyboard)
                {
                    _keyProcHandle = GCHandle.Alloc(_keyProc);
                    _keyHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyProc, hMod, 0);
                    if (_keyHook == IntPtr.Zero)
                        throw new InvalidOperationException("SetWindowsHookEx (teclado) falhou. Win32=" + Marshal.GetLastWin32Error());
                }
            }
            catch
            {
                RemoverHooks();
                throw;
            }
        }

        private void RemoverHooks()
        {
            if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            if (_keyHook != IntPtr.Zero) { UnhookWindowsHookEx(_keyHook); _keyHook = IntPtr.Zero; }
            if (_mouseProcHandle.IsAllocated) _mouseProcHandle.Free();
            if (_keyProcHandle.IsAllocated) _keyProcHandle.Free();
        }

        private void StartDedicado()
        {
            var pronto = new ManualResetEventSlim(false);   // sem Dispose de proposito: a thread ainda pode sinalizar depois de um timeout
            Exception? erro = null;

            var t = new Thread(() =>
            {
                try
                {
                    _threadId = GetCurrentThreadId();
                    PeekMessage(out _, IntPtr.Zero, 0, 0, 0);   // forca a criacao da fila de mensagens desta thread
                    InstalarHooks();
                }
                catch (Exception ex) { erro = ex; }
                finally { pronto.Set(); }

                if (erro != null) return;

                try
                {
                    while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                }
                catch { }
                finally { RemoverHooks(); }
            })
            { IsBackground = true, Name = "OrionGlobalHook" };

            t.Start();

            if (!pronto.Wait(5000))
            {
                if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
                throw new InvalidOperationException("Tempo esgotado ao instalar o hook de teclado/mouse.");
            }

            if (erro != null) throw new InvalidOperationException(erro.Message, erro);
            _thread = t;
        }

        public void Stop()
        {
            Thread? t;
            uint id;

            lock (_trava)
            {
                _stopped = true;
                t = _thread;
                id = _threadId;
                _thread = null;
                _threadId = 0;
                if (t == null) RemoverHooks();
            }

            if (t != null)
            {
                PostThreadMessage(id, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);   // a propria thread remove os hooks ao sair do loop
                if (t != Thread.CurrentThread) t.Join(2000);
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (_stopped || nCode < 0)
                return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

            try
            {
                var ms = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                int msg = (int)wParam;

                CheckWindowFocus();

                if (CaptureMouseClicks &&
                    (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN ||
                     msg == WM_MBUTTONDOWN || msg == WM_LBUTTONDBLCLK))
                {
                    var btn = msg == WM_RBUTTONDOWN ? MouseButtons.Right :
                              msg == WM_MBUTTONDOWN ? MouseButtons.Middle : MouseButtons.Left;

                    bool isDbl = false;
                    var now = DateTime.Now;
                    var pos = new System.Drawing.Point(ms.X, ms.Y);
                    if (btn == MouseButtons.Left &&
                        (now - _lastClickTime).TotalMilliseconds < 500 &&
                        Math.Abs(pos.X - _lastClickPos.X) < 5 &&
                        Math.Abs(pos.Y - _lastClickPos.Y) < 5)
                        isDbl = true;
                    _lastClickTime = now;
                    _lastClickPos = pos;

                    Emit(new RecordedEvent
                    {
                        Kind = RecordedEvent.EventKind.MouseClick,
                        X = ms.X,
                        Y = ms.Y,
                        Button = btn,
                        IsDoubleClick = isDbl
                    });
                }

                if (CaptureMouseMove && msg == WM_MOUSEMOVE)
                {
                    var pos = new System.Drawing.Point(ms.X, ms.Y);
                    if (Math.Abs(pos.X - _lastMousePos.X) > 5 || Math.Abs(pos.Y - _lastMousePos.Y) > 5)
                    {
                        _lastMousePos = pos;
                        Emit(new RecordedEvent { Kind = RecordedEvent.EventKind.MouseMove, X = ms.X, Y = ms.Y });
                    }
                }

                if (CaptureScroll && msg == WM_MOUSEWHEEL)
                {
                    int delta = (short)(ms.mouseData >> 16);
                    Emit(new RecordedEvent { Kind = RecordedEvent.EventKind.Scroll, X = ms.X, Y = ms.Y, ScrollDelta = delta });
                }
            }
            catch { }

            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (_stopped || nCode < 0)
                return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);

            try
            {
                if (CaptureKeyboard)
                {
                    int msg = (int)wParam;
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        var kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                        if (IgnoreInjected && (kb.flags & 0x10) != 0) goto done;   // LLKHF_INJECTED
                        var key = (Keys)kb.vkCode;

                        bool ctrl = (Control.ModifierKeys & Keys.Control) != 0;
                        bool alt = (Control.ModifierKeys & Keys.Alt) != 0;
                        bool shift = (Control.ModifierKeys & Keys.Shift) != 0;

                        if (key == Keys.LControlKey || key == Keys.RControlKey ||
                            key == Keys.LMenu || key == Keys.RMenu ||
                            key == Keys.LShiftKey || key == Keys.RShiftKey)
                            goto done;



                        string keyChar = ResolveKeyChar ? GetKeyChar(kb.vkCode, kb.scanCode) : "";

                        CheckWindowFocus();
                        Emit(new RecordedEvent
                        {
                            Kind = RecordedEvent.EventKind.KeyDown,
                            Key = key,
                            KeyChar = keyChar,
                            IsCtrl = ctrl,
                            IsAlt = alt,
                            IsShift = shift,
                        });
                    }
                }
            }
            catch { }

        done:
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        private static string GetKeyChar(uint vkCode, uint scanCode)
        {
            byte[] keyState = new byte[256];
            GetKeyboardState(keyState);

            var sb = new System.Text.StringBuilder(4);
            // flag 0x4 = NAO alterar o estado do teclado. Com 0, o ToUnicode consome as teclas mortas (´ ~ ^ `) e o
            // usuario perde os acentos do teclado ABNT2 enquanto o hook esta ativo.
            int result = ToUnicode(vkCode, scanCode, keyState, sb, sb.Capacity, 0x4);

            if (result == 1)
            {
                return sb.ToString();
            }
            return HotkeyTranslator.KeyCodeCollection(vkCode);
        }

        private void CheckWindowFocus()
        {
            if (!TrackWindowFocus) return;
            var hwnd = GetForegroundWindow();
            var sb = new System.Text.StringBuilder(256);
            GetWindowText(hwnd, sb, 256);
            string title = sb.ToString();
            if (title.Length > 0 && title != _lastWindowTitle)
            {
                _lastWindowTitle = title;
                Emit(new RecordedEvent { Kind = RecordedEvent.EventKind.WindowFocus, WindowTitle = title });
            }
        }

        private void Emit(RecordedEvent e)
        {
            if (_stopped) return;
            var now = DateTime.Now;
            e.DelayFromPrev = now - _lastEvent;
            _lastEvent = now;
            EventCaptured?.Invoke(this, e);
        }

        public void Dispose() => Stop();
    }


}