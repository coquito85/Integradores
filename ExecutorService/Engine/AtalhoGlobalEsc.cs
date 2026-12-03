using System.Runtime.InteropServices;

namespace ExecutorService.Engine
{
    /// <summary>
    /// Escuta a tecla Esc em QUALQUER janela enquanto existir (hook global de teclado de baixo nivel, numa thread propria
    /// com loop de mensagens, entao funciona mesmo com o foco em outro programa).
    /// Esc "injetado" (enviado pelo proprio fluxo via AutoIt, ex.: card Tecla especial = Esc) e ignorado,
    /// para que so o Esc fisico do usuario interrompa a execucao.
    /// O callback roda numa thread do pool: nao toque na tela de dentro dele.
    /// </summary>
    public sealed class AtalhoGlobalEsc : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104, WM_QUIT = 0x0012;
        private const uint VK_ESCAPE = 0x1B, LLKHF_INJECTED = 0x10, PM_NOREMOVE = 0;

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public UIntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public UIntPtr wParam; public IntPtr lParam; public uint time; public int ptX, ptY; }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint threadId, uint msg, UIntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);

        private readonly Action _aoEsc;
        private readonly HookProc _proc;            // campo: impede o GC de coletar o delegate enquanto o hook existe
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _pronto = new(false);
        private uint _threadId;
        private int _disparado;

        public AtalhoGlobalEsc(Action aoEsc)
        {
            _aoEsc = aoEsc;
            _proc = Callback;
            _thread = new Thread(Loop) { IsBackground = true, Name = "AtalhoGlobalEsc" };
            _thread.Start();
            _pronto.Wait(1000);
        }

        private void Loop()
        {
            _threadId = GetCurrentThreadId();
            PeekMessage(out _, IntPtr.Zero, 0, 0, PM_NOREMOVE);   // cria a fila de mensagens da thread (para o WM_QUIT do Dispose)
            IntPtr hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
            _pronto.Set();
            if (hook == IntPtr.Zero) return;
            try { while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { } }
            finally { UnhookWindowsHookEx(hook); }
        }

        private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (k.vkCode == VK_ESCAPE && (k.flags & LLKHF_INJECTED) == 0 && Interlocked.Exchange(ref _disparado, 1) == 0)
                    Task.Run(_aoEsc);   // sai do hook na hora (o Windows desliga hooks lentos)
            }
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);   // nao "engole" o Esc
        }

        public void Dispose()
        {
            if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
            _thread.Join(500);
            _pronto.Dispose();
        }
    }
}
