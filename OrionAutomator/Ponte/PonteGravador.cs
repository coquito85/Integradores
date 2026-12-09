using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace OrionAutomator.Ponte
{
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class PonteGravador
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int VK_F8 = 0x77;
        private const int LLKHF_INJECTED = 0x10;
        private const int LLMHF_INJECTED = 0x01;
        private const int PausaMinimaMs = 400;
        private const int PausaDigitacaoMs = 1500;
        private const int LimiteArrastoPx = 6;

        private delegate IntPtr HookProc(int codigo, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct PONTO { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEHOOK { public PONTO Pt; public uint Dados; public uint Flags; public uint Tempo; public IntPtr Extra; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYHOOK { public uint Vk; public uint Scan; public uint Flags; public uint Tempo; public IntPtr Extra; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int tipo, HookProc proc, IntPtr modulo, uint thread);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int codigo, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vk);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int vk);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr janela, out uint pid);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint thread);

        [DllImport("user32.dll")]
        private static extern int ToUnicodeEx(uint vk, uint scan, byte[] estado, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer, int tamanho, uint flags, IntPtr layout);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string nome);

        private static bool _gravando;

        private readonly Form _janela;
        private readonly CoreWebView2 _core;
        private readonly List<Dictionary<string, object>> _acoes = new();
        private readonly StringBuilder _texto = new();
        private readonly HookProc _procMouse;
        private readonly HookProc _procTeclado;

        private IntPtr _hookMouse = IntPtr.Zero;
        private IntPtr _hookTeclado = IntPtr.Zero;
        private Form? _indicador;
        private long _ultimoEvento;
        private bool _botaoAbaixo;
        private int _botaoVk;
        private string _botaoNome = "Esquerdo";
        private PONTO _inicioBotao;
        private long _ultimoCliqueTick;
        private PONTO _ultimoCliquePos;
        private string _ultimoCliqueBotao = "";
        private Dictionary<string, object>? _ultimoClique;
        private int _rolagem;
        private PONTO _rolagemPos;

        public PonteGravador(Form janela, CoreWebView2 core)
        {
            _janela = janela;
            _core = core;
            _procMouse = HookMouse;
            _procTeclado = HookTeclado;
        }

        public void Iniciar()
        {
            if (_gravando) { Publicar(new { tipo = "orionGravador", resultado = new { erro = "Já existe uma gravação em andamento." } }); return; }
            _gravando = true;
            _janela.BeginInvoke(new Action(Comecar));
        }

        public void Parar()
        {
            _janela.BeginInvoke(new Action(() => Encerrar(false)));
        }

        private async void Comecar()
        {
            try
            {
                _janela.WindowState = FormWindowState.Minimized;
                await Task.Delay(600);
                if (!_gravando) return;

                _acoes.Clear();
                _texto.Clear();
                _botaoAbaixo = false;
                _ultimoClique = null;
                _rolagem = 0;
                _ultimoEvento = Stopwatch.GetTimestamp();

                var modulo = GetModuleHandle(Process.GetCurrentProcess().MainModule?.ModuleName ?? "");
                _hookMouse = SetWindowsHookEx(WH_MOUSE_LL, _procMouse, modulo, 0);
                _hookTeclado = SetWindowsHookEx(WH_KEYBOARD_LL, _procTeclado, modulo, 0);
                if (_hookMouse == IntPtr.Zero || _hookTeclado == IntPtr.Zero)
                    throw new InvalidOperationException("Não foi possível ativar a captura de mouse e teclado.");

                MostrarIndicador();
            }
            catch (Exception ex)
            {
                Encerrar(true, ex.Message);
            }
        }

        private IntPtr HookMouse(int codigo, IntPtr wParam, IntPtr lParam)
        {
            if (codigo >= 0 && _gravando)
            {
                try { ProcessarMouse((int)wParam, Marshal.PtrToStructure<MOUSEHOOK>(lParam)); }
                catch (Exception ex) { Diagnosticar(ex); }
            }
            return CallNextHookEx(_hookMouse, codigo, wParam, lParam);
        }

        private IntPtr HookTeclado(int codigo, IntPtr wParam, IntPtr lParam)
        {
            if (codigo >= 0 && _gravando)
            {
                try
                {
                    int msg = (int)wParam;
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        var k = Marshal.PtrToStructure<KEYHOOK>(lParam);
                        if (k.Vk == VK_F8)
                        {
                            _janela.BeginInvoke(new Action(() => Encerrar(false)));
                            return (IntPtr)1;
                        }
                        if ((k.Flags & LLKHF_INJECTED) == 0) ProcessarTecla(k);
                    }
                }
                catch (Exception ex) { Diagnosticar(ex); }
            }
            return CallNextHookEx(_hookTeclado, codigo, wParam, lParam);
        }

        private void ProcessarMouse(int msg, MOUSEHOOK m)
        {
            if ((m.Flags & LLMHF_INJECTED) != 0) return;

            switch (msg)
            {
                case WM_LBUTTONDOWN: Pressionar(m.Pt, "Esquerdo"); break;
                case WM_RBUTTONDOWN: Pressionar(m.Pt, "Direito"); break;
                case WM_MBUTTONDOWN: Pressionar(m.Pt, "Meio"); break;
                case WM_LBUTTONUP: Soltar(m.Pt, "Esquerdo"); break;
                case WM_RBUTTONUP: Soltar(m.Pt, "Direito"); break;
                case WM_MBUTTONUP: Soltar(m.Pt, "Meio"); break;
                case WM_MOUSEWHEEL:
                    {
                        int delta = (short)((m.Dados >> 16) & 0xFFFF);
                        if (_rolagem != 0 && Math.Sign(delta) != Math.Sign(_rolagem)) FecharRolagem();
                        if (_rolagem == 0) { FecharTexto(); Pausar(); _rolagemPos = m.Pt; }
                        _rolagem += delta;
                        _ultimoEvento = Stopwatch.GetTimestamp();
                        break;
                    }
            }
        }

        private void Pressionar(PONTO p, string botao)
        {
            if (_botaoAbaixo) return;
            FecharTexto();
            FecharRolagem();
            _botaoAbaixo = true;
            _botaoNome = botao;
            _inicioBotao = p;
            _pausaPendente = PausaDesdeUltimo();
        }

        private int _pausaPendente;

        private void Soltar(PONTO p, string botao)
        {
            if (!_botaoAbaixo || botao != _botaoNome) return;
            _botaoAbaixo = false;

            long agora = Stopwatch.GetTimestamp();
            int dx = p.X - _inicioBotao.X, dy = p.Y - _inicioBotao.Y;

            if (Math.Abs(dx) > LimiteArrastoPx || Math.Abs(dy) > LimiteArrastoPx)
            {
                AdicionarPausa(_pausaPendente);
                _acoes.Add(new Dictionary<string, object>
                {
                    ["tipo"] = "arrastar",
                    ["deX"] = _inicioBotao.X, ["deY"] = _inicioBotao.Y,
                    ["paraX"] = p.X, ["paraY"] = p.Y
                });
                _ultimoClique = null;
                _ultimoEvento = agora;
                return;
            }

            double msDesdeClique = (agora - _ultimoCliqueTick) * 1000.0 / Stopwatch.Frequency;
            bool multiplo = _ultimoClique != null
                && _ultimoClique == _acoes.LastOrDefault()
                && botao == _ultimoCliqueBotao
                && msDesdeClique <= SystemInformation.DoubleClickTime
                && Math.Abs(_inicioBotao.X - _ultimoCliquePos.X) <= LimiteArrastoPx
                && Math.Abs(_inicioBotao.Y - _ultimoCliquePos.Y) <= LimiteArrastoPx;

            if (multiplo)
            {
                _ultimoClique!["cliques"] = (int)_ultimoClique["cliques"] + 1;
            }
            else
            {
                AdicionarPausa(_pausaPendente);
                _ultimoClique = new Dictionary<string, object>
                {
                    ["tipo"] = "clique",
                    ["x"] = _inicioBotao.X, ["y"] = _inicioBotao.Y,
                    ["botao"] = botao, ["cliques"] = 1
                };
                _acoes.Add(_ultimoClique);
            }

            _ultimoCliqueTick = agora;
            _ultimoCliquePos = _inicioBotao;
            _ultimoCliqueBotao = botao;
            _ultimoEvento = agora;
        }

        private void ProcessarTecla(KEYHOOK k)
        {
            uint vk = k.Vk;
            if (vk is 0x10 or 0xA0 or 0xA1 or 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5 or 0x5B or 0x5C or 0x14 or 0x90 or 0x91) return;

            FecharRolagem();
            _ultimoClique = null;

            bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
            bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            bool win = (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0;
            bool altGr = ctrl && alt;

            string? nomeEspecial = NomeTecla(vk);
            bool atalho = (ctrl || alt || win) && !altGr;

            if (nomeEspecial == null || (!atalho && vk == 0x20))
            {
                if (!atalho)
                {
                    string? c = Traduzir(k, shift, altGr);
                    if (!string.IsNullOrEmpty(c) && !char.IsControl(c[0]))
                    {
                        int pausa = PausaDesdeUltimo(PausaDigitacaoMs);
                        if (_texto.Length > 0 && pausa > 0) FecharTexto();
                        if (_texto.Length == 0) AdicionarPausa(pausa);
                        _texto.Append(c);
                        _ultimoEvento = Stopwatch.GetTimestamp();
                        return;
                    }
                }
            }

            string nome = nomeEspecial ?? NomeLetra(vk);
            if (string.IsNullOrEmpty(nome)) return;

            FecharTexto();
            AdicionarPausa(PausaDesdeUltimo());
            _acoes.Add(new Dictionary<string, object>
            {
                ["tipo"] = "tecla", ["tecla"] = nome,
                ["ctrl"] = ctrl, ["shift"] = shift, ["alt"] = alt
            });
            _ultimoEvento = Stopwatch.GetTimestamp();
        }

        private void Pausar() => AdicionarPausa(PausaDesdeUltimo());

        private int PausaDesdeUltimo(int minimo = PausaMinimaMs)
        {
            double ms = (Stopwatch.GetTimestamp() - _ultimoEvento) * 1000.0 / Stopwatch.Frequency;
            return ms >= minimo ? (int)Math.Round(ms / 10.0) * 10 : 0;
        }

        private void AdicionarPausa(int ms)
        {
            if (ms <= 0 || _acoes.Count == 0) return;
            _acoes.Add(new Dictionary<string, object> { ["tipo"] = "aguardar", ["tempoMs"] = ms });
        }

        private void FecharTexto()
        {
            if (_texto.Length == 0) return;
            _acoes.Add(new Dictionary<string, object> { ["tipo"] = "digitar", ["texto"] = _texto.ToString() });
            _texto.Clear();
        }

        private void FecharRolagem()
        {
            if (_rolagem == 0) return;
            int passos = _rolagem / 120;
            if (passos == 0) passos = Math.Sign(_rolagem);
            _acoes.Add(new Dictionary<string, object>
            {
                ["tipo"] = "scroll", ["x"] = _rolagemPos.X, ["y"] = _rolagemPos.Y, ["passos"] = passos
            });
            _rolagem = 0;
        }

        private static string? Traduzir(KEYHOOK k, bool shift, bool altGr)
        {
            var estado = new byte[256];
            if (shift) estado[0x10] = 0x80;
            if (altGr) { estado[0x11] = 0x80; estado[0x12] = 0x80; }
            if ((GetKeyState(0x14) & 1) != 0) estado[0x14] = 0x01;

            IntPtr janela = GetForegroundWindow();
            uint thread = GetWindowThreadProcessId(janela, out _);
            IntPtr layout = GetKeyboardLayout(thread);

            var sb = new StringBuilder(8);
            int r = ToUnicodeEx(k.Vk, k.Scan, estado, sb, sb.Capacity, 4, layout);
            return r > 0 ? sb.ToString(0, r) : null;
        }

        private static string? NomeTecla(uint vk) => vk switch
        {
            0x0D => "Enter",
            0x09 => "Tab",
            0x1B => "Escape",
            0x08 => "Backspace",
            0x2E => "Delete",
            0x2D => "Insert",
            0x24 => "Home",
            0x23 => "End",
            0x21 => "PageUp",
            0x22 => "PageDown",
            0x26 => "Up",
            0x28 => "Down",
            0x25 => "Left",
            0x27 => "Right",
            0x20 => "Space",
            0x2C => "PrintScreen",
            >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
            _ => null
        };

        private static string NomeLetra(uint vk)
        {
            if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A) return ((char)vk).ToString();
            return "";
        }

        private void MostrarIndicador()
        {
            var f = new IndicadorForm();
            _indicador = f;
            f.Show();
        }

        private void Encerrar(bool comErro, string? mensagem = null)
        {
            if (!_gravando) return;
            _gravando = false;

            if (_hookMouse != IntPtr.Zero) UnhookWindowsHookEx(_hookMouse);
            if (_hookTeclado != IntPtr.Zero) UnhookWindowsHookEx(_hookTeclado);
            _hookMouse = _hookTeclado = IntPtr.Zero;

            try { _indicador?.Close(); _indicador?.Dispose(); } catch { }
            _indicador = null;

            FecharRolagem();
            FecharTexto();

            _janela.WindowState = FormWindowState.Normal;
            _janela.Activate();

            if (comErro) Publicar(new { tipo = "orionGravador", resultado = new { erro = mensagem ?? "Falha na gravação." } });
            else Publicar(new { tipo = "orionGravador", resultado = new { acoes = _acoes.ToList() } });
            _acoes.Clear();
        }

        private void Publicar(object carga)
        {
            try { _core.PostWebMessageAsJson(JsonSerializer.Serialize(carga)); }
            catch (Exception ex) { Diagnosticar(ex); }
        }

        private static void Diagnosticar(Exception ex)
        {
            Debug.WriteLine("PonteGravador: " + ex);
        }

        private sealed class IndicadorForm : Form
        {
            private const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;

            public IndicadorForm()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                TopMost = true;
                BackColor = Color.FromArgb(24, 24, 28);
                ForeColor = Color.White;
                Size = new Size(290, 36);
                var tela = Screen.PrimaryScreen!.Bounds;
                Location = new Point(tela.Left + (tela.Width - Width) / 2, tela.Top + 12);
                Opacity = 0.92;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;
                    return cp;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var vermelho = new SolidBrush(Color.FromArgb(235, 64, 52));
                e.Graphics.FillEllipse(vermelho, 14, 11, 14, 14);
                using var fonte = new Font("Segoe UI", 10f, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, "Gravando…  F8 para parar", fonte, new Point(38, 8), Color.White);
            }
        }
    }
}
