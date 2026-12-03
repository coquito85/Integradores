using ExecutorService.Acoes;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    public sealed class JanelaExecutor : IExecutorAcao
    {
        private static readonly Regex PorHandle = new(@"^\[HANDLE:(0x[0-9A-Fa-f]+)(\|\d+)?\]$", RegexOptions.Compiled);

        public IEnumerable<string> Chaves { get; } = new[] { "janela.abrir", "janela.focar" };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (chave.Equals("janela.abrir", StringComparison.OrdinalIgnoreCase))
                await AbrirAsync(no, ctx, ct);
            else if (chave.Equals("janela.focar", StringComparison.OrdinalIgnoreCase))
                await FocarAsync(no, ctx, ct);
        }

        private static async Task AbrirAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string caminho = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("caminho")).Trim());
            string argumentos = ctx.Resolver(no.Texto("argumentos")).Trim();

            if (caminho.Length == 0) throw new Exception("'Caminho' é obrigatório.");

            string comando = argumentos.Length == 0 ? caminho : $"{caminho} {argumentos}";
            ctx.Log($"  🚀 Abrindo: {comando}");
            await ctx.AutoIt.OpenAppAsync(comando, ct);

            if (no.Texto("aguardarCarregamento", "true").Equals("true", StringComparison.OrdinalIgnoreCase))
                await Task.Delay(1500, ct);
        }

        private static async Task FocarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string titulo = ctx.Resolver(no.Texto("tituloJanela")).Trim();
            if (titulo.Length == 0) throw new Exception("'Título da janela' é obrigatório.");

            var porHandle = PorHandle.Match(titulo);
            if (porHandle.Success)
            {
                string handle = porHandle.Groups[1].Value;
                ctx.Log($"  🪟 Focando janela (handle {handle})");
                if (porHandle.Groups[2].Success)
                    ctx.Log("  ⚠ Seleção de aba não é suportada neste card; só a janela foi focada.");
                await ctx.AutoIt.ActivateWindowAsync($"[HANDLE:{handle}]", ct);
            }
            else
            {
                ctx.Log($"  🪟 Focando janela: '{titulo}'");
                await ctx.AutoIt.ActivateWindowAsync(titulo, ct);
            }

            await Task.Delay(200, ct);
        }
    }
}
