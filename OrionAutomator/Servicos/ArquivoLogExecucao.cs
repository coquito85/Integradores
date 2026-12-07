using System.IO;
using System.Text;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Grava o registro de execução (o mesmo que aparece no painel do editor) em disco.
    /// Um arquivo por dia: %LocalAppData%\OrionAutomator\logs\execucao-AAAA-MM-DD.log
    /// Seguro para chamadas de qualquer thread; nunca lança exceção.
    /// </summary>
    public static class ArquivoLogExecucao
    {
        private const int DiasRetencao = 30;
        private static readonly object _trava = new();
        private static bool _limpou;

        public static string Pasta { get; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "logs");

        private static string CaminhoDoDia(DateTime d) => Path.Combine(Pasta, $"execucao-{d:yyyy-MM-dd}.log");

        public static void Gravar(string mensagem)
        {
            try
            {
                var agora = DateTime.Now;
                lock (_trava)
                {
                    Directory.CreateDirectory(Pasta);
                    if (!_limpou) { _limpou = true; LimparAntigos(agora); }
                    File.AppendAllText(CaminhoDoDia(agora), $"{agora:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch { /* log nunca pode derrubar a execução */ }
        }

        private static void LimparAntigos(DateTime agora)
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(Pasta, "execucao-*.log"))
                    if (File.GetLastWriteTime(f) < agora.AddDays(-DiasRetencao)) File.Delete(f);
            }
            catch { }
        }
    }
}
