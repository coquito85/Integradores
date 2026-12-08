using ExecutorService.Acoes;
using OrionAutomator.App;

namespace OrionAutomator
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            ApplicationConfiguration.Initialize();

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => MostrarFalha(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => MostrarFalha(e.ExceptionObject as Exception);

            if (!WebView2Runtime.Disponivel(out string detalhe))
            {
                WebView2Runtime.AvisarAusente(detalhe);
                return;
            }

            _ = Task.Run(() => { try { VisaoTela.Aquecer(); } catch { } });

            Application.Run(new ShellForm());
        }

        private static void MostrarFalha(Exception? ex)
        {
            try
            {
                MessageBox.Show("Erro inesperado:\n\n" + (ex?.Message ?? "desconhecido"), "Orion Automator",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}