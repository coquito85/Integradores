using ExecutorService.Acoes;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ExecutorService.Executores
{
    /// <summary>Área de transferência: copiar um texto (e colar com Ctrl+V) ou ler o conteúdo atual para uma variável.</summary>
    public sealed class ClipboardExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "clipboard.copiar", "clipboard.ler" };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct) =>
            chave.Equals("clipboard.ler", StringComparison.OrdinalIgnoreCase)
                ? LerAsync(no, ctx, ct)
                : CopiarEColarAsync(no, ctx, ct);

        private static async Task LerAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string variavel = VisaoExecutor.NomeVar(no.Texto("variavel"));
            if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável de destino.");

            int timeout = int.TryParse(ctx.Resolver(no.Texto("timeoutMs")).Trim(), out int t) ? t : 0;
            long limite = Environment.TickCount64 + timeout;
            string texto;
            while (true)
            {
                texto = await EmSta(() => Clipboard.ContainsText() ? Clipboard.GetText() : "", ct);
                if (texto.Length > 0 || Environment.TickCount64 >= limite) break;
                await Task.Delay(200, ct);
            }

            if (no.Bool("aparar")) texto = texto.Trim();
            if (texto.Length == 0 && no.Bool("erroSeVazio")) throw new InvalidOperationException("A área de transferência está vazia.");

            ctx.Variaveis[variavel] = texto;
            ctx.Log($"  📋 Área de transferência → {{{{{variavel}}}}} ({texto.Length} caractere(s))");
        }

        private static async Task CopiarEColarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            // padrao="True" no XML: cards antigos, sem a chave, contam como ligados.
            bool interpretar = !no.Texto("interpretar").Equals("false", StringComparison.OrdinalIgnoreCase);
            bool negrito = !no.Texto("formatarNegrito").Equals("false", StringComparison.OrdinalIgnoreCase);

            string conteudo = interpretar ? ctx.Resolver(no.Texto("texto")) : no.Texto("texto");
            bool colar = no.Bool("colar");
            string janela = ctx.Resolver(no.Texto("janelaAlvo")).Trim();

            if (colar && janela.Length > 0 && !await AtivarJanelaAsync(janela, ct))
                throw new InvalidOperationException($"Janela não encontrada: {janela}");

            await CopiarAsync(conteudo, negrito, ct);

            if (colar)
            {
                await Task.Delay(80, ct);
                await EmSta(() => { SendKeys.SendWait("^v"); return true; }, ct);
                ctx.Log($"  📋 Colado: {Resumo(conteudo)}");
            }
            else ctx.Log($"  📋 Copiado para a área de transferência: {Resumo(conteudo)}");
        }

        /// <summary>Copia o texto; com negrito, os trechos entre ** vão também em formato HTML.</summary>
        internal static Task CopiarAsync(string texto, bool negrito, CancellationToken ct = default) =>
            EmSta(() => { Copiar(texto, negrito); return true; }, ct);

        private static void Copiar(string texto, bool negrito)
        {
            if (texto.Length == 0)
            {
                Clipboard.Clear();
                return;
            }

            texto = texto.Replace("\r\n", "\n").Replace('\r', '\n');
            var simples = new StringBuilder();
            var html = new StringBuilder("<span style=\"white-space:pre-wrap\">");
            bool temNegrito = false;

            var partes = negrito ? texto.Split("**") : new[] { texto };
            for (int p = 0; p < partes.Length; p++)
            {
                string trecho = partes[p];
                bool destacado = p % 2 == 1;
                if (destacado && p == partes.Length - 1)
                {
                    trecho = "**" + trecho; // ** sem par: mantém literal
                    destacado = false;
                }
                if (trecho.Length == 0) continue;

                simples.Append(trecho);
                string codificado = WebUtility.HtmlEncode(trecho).Replace("\n", "<br>");
                if (destacado)
                {
                    html.Append("<b>").Append(codificado).Append("</b>");
                    temNegrito = true;
                }
                else html.Append(codificado);
            }
            html.Append("</span>");

            var dados = new DataObject();
            dados.SetData(DataFormats.UnicodeText, simples.ToString().Replace("\n", "\r\n"));
            if (temNegrito)
                dados.SetData(DataFormats.Html, new MemoryStream(MontarHtml(html.ToString())));

            Clipboard.SetDataObject(dados, true, 10, 100);
        }

        private static byte[] MontarHtml(string fragmento)
        {
            const string abertura = "<html><body><!--StartFragment-->";
            const string fechamento = "<!--EndFragment--></body></html>";
            const string cabecalho = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";

            int inicioHtml = string.Format(cabecalho, 0, 0, 0, 0).Length;
            int inicioFragmento = inicioHtml + Encoding.UTF8.GetByteCount(abertura);
            int fimFragmento = inicioFragmento + Encoding.UTF8.GetByteCount(fragmento);
            int fimHtml = fimFragmento + Encoding.UTF8.GetByteCount(fechamento);

            return Encoding.UTF8.GetBytes(
                string.Format(cabecalho, inicioHtml, fimHtml, inicioFragmento, fimFragmento) + abertura + fragmento + fechamento);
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
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);

        private static async Task<bool> AtivarJanelaAsync(string parteTitulo, CancellationToken ct)
        {
            IntPtr h = IntPtr.Zero;
            foreach (var processo in System.Diagnostics.Process.GetProcesses())
            {
                using (processo)
                {
                    if (h == IntPtr.Zero && processo.MainWindowHandle != IntPtr.Zero &&
                        processo.MainWindowTitle.Contains(parteTitulo, StringComparison.OrdinalIgnoreCase))
                        h = processo.MainWindowHandle;
                }
            }
            if (h == IntPtr.Zero) return false;

            if (IsIconic(h)) ShowWindow(h, 9);
            // Evita colar na janela errada quando o Windows recusa a troca de foco.
            if (!SetForegroundWindow(h) && GetForegroundWindow() != h)
                throw new InvalidOperationException($"Não foi possível ativar a janela: {parteTitulo}");
            await Task.Delay(150, ct);
            return true;
        }
    }
}