namespace ExecutorService.Engine
{
    /// <summary>
    /// Cards de condição (If / Else If). Igual aos laços, as saídas valem pela ORDEM em que foram ligadas:
    ///   1ª saída = ✓ Sim (condição verdadeira)   2ª saída = ✗ Não (condição falsa).
    /// "Else If" é só outra condição ligada na 2ª saída da anterior; o motor trata os dois do mesmo jeito.
    /// </summary>
    public static class Condicao
    {
        public static bool EhCondicao(string? executor) =>
            executor != null &&
            (executor.Equals("fluxo.if", StringComparison.OrdinalIgnoreCase) ||
             executor.Equals("fluxo.elseif", StringComparison.OrdinalIgnoreCase));
    }
}
