namespace ExecutorService.Engine
{
    /// <summary>
    /// Atalhos globais durante a execucao: F7 / Esc = parar, F6 = pausar/retomar.
    /// O hook roda em thread propria (nao trava nem some se a interface ficar ocupada) e os eventos sao
    /// entregues FORA do callback nativo, no contexto de quem chamou Install (a thread da UI).
    /// </summary>
    public static class GlobalHook
    {
        private static readonly object _trava = new();
        private static GlobalInputHook? _hook;
        private static SynchronizationContext? _contexto;

        public static event Action? StopRequested;
        public static event Action? PauseRequested;

        public static void Install()
        {
            lock (_trava)
            {
                if (_hook != null) return;

                _contexto = SynchronizationContext.Current;

                var hook = new GlobalInputHook
                {
                    CaptureMouseClicks = false,
                    CaptureMouseMove = false,
                    CaptureKeyboard = true,
                    CaptureScroll = false,
                    TrackWindowFocus = false,
                    DetectPauses = false,
                    IgnoreInjected = true,    // Esc/F6/F7 enviados pelo proprio fluxo (AutoIt) nao contam; so o teclado fisico
                    DedicatedThread = true,   // independe da thread da UI (evita o timeout do Windows)
                    ResolveKeyChar = false    // so precisamos do codigo da tecla; ToUnicode nao e chamado
                };

                hook.EventCaptured += OnEvent;

                try { hook.Start(); }
                catch
                {
                    hook.EventCaptured -= OnEvent;
                    hook.Dispose();
                    throw;
                }

                _hook = hook;
            }
        }

        public static void Uninstall()
        {
            GlobalInputHook? hook;
            lock (_trava)
            {
                hook = _hook;
                _hook = null;
            }

            if (hook == null) return;
            hook.EventCaptured -= OnEvent;
            hook.Dispose();
        }

        // Roda na thread do hook: so decide o que fazer e devolve rapido. Nada pesado aqui.
        private static void OnEvent(object? sender, RecordedEvent e)
        {
            if (e.Kind != RecordedEvent.EventKind.KeyDown) return;

            bool parar = e.Key == Keys.F7 || e.Key == Keys.Escape;
            bool pausar = e.Key == Keys.F6;
            if (!parar && !pausar) return;

            void Disparar()
            {
                var evento = parar ? StopRequested : PauseRequested;
                if (evento == null) return;
                foreach (Action acao in evento.GetInvocationList())
                {
                    try { acao(); } catch { }
                }
            }

            var ctx = _contexto;
            if (ctx != null) ctx.Post(_ => Disparar(), null);
            else ThreadPool.QueueUserWorkItem(_ => Disparar());
        }
    }
}