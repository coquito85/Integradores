namespace ExecutorService.Engine
{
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
                    IgnoreInjected = true,
                    DedicatedThread = true,
                    ResolveKeyChar = false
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
            try { hook.Dispose(); } catch { }
        }

        private static void OnEvent(object? sender, RecordedEvent e)
        {
            try
            {
                if (e.Kind != RecordedEvent.EventKind.KeyDown) return;

                bool parar = e.Key == Keys.F7 || e.Key == Keys.Escape;
                bool pausar = e.Key == Keys.F6;
                if (!parar && !pausar) return;

                var ctx = _contexto;
                if (ctx != null) ctx.Post(_ => Disparar(parar), null);
                else ThreadPool.QueueUserWorkItem(_ => Disparar(parar));
            }
            catch { }
        }

        private static void Disparar(bool parar)
        {
            var evento = parar ? StopRequested : PauseRequested;
            if (evento == null) return;
            foreach (Action acao in evento.GetInvocationList())
            {
                try { acao(); } catch { }
            }
        }
    }
}