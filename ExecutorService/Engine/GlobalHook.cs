namespace ExecutorService.Engine
{
    public static class GlobalHook
    {
        private static GlobalInputHook? _hook;
        public static event Action? StopRequested;
        public static event Action? PauseRequested;

        public static void Install()
        {
            if (_hook != null) return;

            _hook = new GlobalInputHook
            {
                CaptureMouseClicks = false,
                CaptureMouseMove = false,
                CaptureKeyboard = true,
                CaptureScroll = false,
                TrackWindowFocus = false,
                DetectPauses = false,
                IgnoreInjected = true   // Esc/F6/F7 enviados pelo proprio fluxo (AutoIt) nao contam; so o teclado fisico
            };

            _hook.EventCaptured += OnEvent;
            _hook.Start();
        }

        public static void Uninstall()
        {
            if (_hook == null) return;
            _hook.EventCaptured -= OnEvent;
            _hook.Stop();
            _hook.Dispose();
            _hook = null;
        }

        private static void OnEvent(object? sender, RecordedEvent e)
        {
            if (e.Kind != RecordedEvent.EventKind.KeyDown) return;

            if (e.Key == Keys.F7 || e.Key == Keys.Escape)
                StopRequested?.Invoke();
            else if (e.Key == Keys.F6)
                PauseRequested?.Invoke();
        }
    }
}