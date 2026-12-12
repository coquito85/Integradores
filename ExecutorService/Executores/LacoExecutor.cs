using ExecutorService.Acoes;


namespace ExecutorService.Executores
{
    // ══ Chaves de executor dos laços ══════════════════════════════════════════
    public static class Laco
    {
        public static bool EhRepeticao(string? executor) =>
            executor is not null && (executor.Equals("laco.for", StringComparison.OrdinalIgnoreCase)
                                  || executor.Equals("laco.while", StringComparison.OrdinalIgnoreCase)
                                  || executor.Equals("laco.foreach", StringComparison.OrdinalIgnoreCase));

        public static bool EhSinal(string? executor) =>
            executor is not null && (executor.Equals("laco.proximo", StringComparison.OrdinalIgnoreCase)
                                  || executor.Equals("laco.sair", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Só registra as chaves (para o catálogo marcar os cards como disponíveis). Quem executa os laços é o MotorFluxo,
    /// porque um laço precisa rodar os cards do corpo — coisa que um executor comum não consegue fazer.
    /// </summary>
    public sealed class LacoExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "laco.for", "laco.while", "laco.foreach", "laco.proximo", "laco.sair" };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct) =>
            throw new InvalidOperationException($"'{chave}' é tratado pelo MotorFluxo, não por um executor comum.");
    }
}