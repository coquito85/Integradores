using ExecutorService.Acoes;

namespace ExecutorService.Executores
{


    // ══ Fluxo basico ══════════════════════════════════════════════════════════
    public sealed class FluxoBasicoExecutor : IExecutorAcao
    {
     
        public IEnumerable<string> Chaves { get; } = new[] { "fluxo.inicio", "fluxo.fim", "fluxo.aguardar", "fluxo.comentario", "fluxo.if", "fluxo.elseif" };
        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (chave.Equals("fluxo.aguardar", StringComparison.OrdinalIgnoreCase))
            {
                int ms = Math.Max(0, no.Int("tempoMs", 1000));
                ctx.Log($"  ⏳ Aguardar {ms} ms");
                await Task.Delay(ms, ct);
            }
            // inicio, fim e comentario nao fazem nada aqui (o motor trata o "fim")
        }

       
    }


}