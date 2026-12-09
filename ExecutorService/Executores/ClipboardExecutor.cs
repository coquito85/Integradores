using ExecutorService.Acoes;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ExecutorService.Executores
{
    /// <summary>Área de transferência: copiar um texto (e colar com Ctrl+V) ou ler o conteúdo atual para uma variável.</summary>
    public sealed class ClipboardExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "clipboard.copiar", "clipboard.ler" };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (chave.Equals("clipboard.ler", StringComparison.OrdinalIgnoreCase))
            {
                string variavel = VisaoExecutor.NomeVar(no.Texto("variavel"));
                if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável de destino.");

                int timeout = int.TryParse(ctx.Resolver(no.Texto("timeoutMs")).Trim(), out int t) ? t : 0;
                var limite = DateTime.Now.AddMilliseconds(timeout);
                string texto;
                while (true)
                {
                    texto = await EmSta(() => Clipboard.ContainsText() ? Clipboard.GetText() : "", ct);
                    if (texto.Length > 0 || DateTime.Now >= limite) break;
                    await Task.Delay(200, ct);
                }

                if (no.Bool("aparar")) texto = texto.Trim();
                if (texto.Length == 0 && no.Bool("erroSeVazio")) throw new InvalidOperationException("A área de transferência está vazia.");

                ctx.Variaveis[variavel] = texto;
                ctx.Log($"  📋 Área de transferência → {{{{{variavel}}}}} ({texto.Length} caractere(s))");
                return;
            }

            string conteudo = ctx.Resolver(no.Texto("texto"));
            bool colar = no.Bool("colar");
            string janela = ctx.Resolver(no.Texto("janelaAlvo")).Trim();

            if (colar && janela.Length > 0 && !await AtivarJanelaAsync(janela, ct))
                throw new InvalidOperationException($"Janela não encontrada: {janela}");

            await EmSta(() =>
            {
                if (conteudo.Length == 0) Clipboard.Clear();
                else Clipboard.SetDataObject(conteudo, true, 10, 100);
                return true;
            }, ct);

            if (colar)
            {
                await Task.Delay(80, ct);
                await EmSta(() => { SendKeys.SendWait("^v"); return true; }, ct);
                ctx.Log($"  📋 Colado: {Resumo(conteudo)}");
            }
            else ctx.Log($"  📋 Copiado para a área de transferência: {Resumo(conteudo)}");
        }

        private static string Resumo(string s)
        {
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > 60 ? s[..60] + "…" : s;
        }

        private static Task<T> EmSta<T>(Func<T> acao, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                for (int tentativa = 1; ; tentativa++)
                {
                    try { tcs.TrySetResult(acao()); return; }
                    catch (ExternalException) when (tentativa < 10) { Thread.Sleep(100); }
                    catch (Exception ex) { tcs.TrySetException(ex); return; }
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            return tcs.Task.WaitAsync(ct);
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);

        private static async Task<bool> AtivarJanelaAsync(string parteTitulo, CancellationToken ct)
        {
            var processo = System.Diagnostics.Process.GetProcesses()
                .FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero &&
                                     p.MainWindowTitle.Contains(parteTitulo, StringComparison.OrdinalIgnoreCase));
            if (processo == null) return false;

            var h = processo.MainWindowHandle;
            if (IsIconic(h)) ShowWindow(h, 9);
            SetForegroundWindow(h);
            await Task.Delay(150, ct);
            return true;
        }
    }
}