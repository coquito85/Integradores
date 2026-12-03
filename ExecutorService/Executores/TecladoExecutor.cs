using ExecutorService.Acoes;
using ReferenciaFactory.Engine;

namespace ExecutorService.Executores
{
    // ══ Teclado ═══════════════════════════════════════════════════════════════
    public sealed class TecladoExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "teclado.digitar", "teclado.tecla" };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (chave.Equals("teclado.digitar", StringComparison.OrdinalIgnoreCase))
            {
                // Origem do texto: variavel (se "textoVar" estiver preenchida) ou o campo Texto (com {{nome}} so se "interpretar").
                string textoVar = no.Texto("textoVar").Trim();
                string texto;
                if (textoVar.Length > 0)
                {
                    if (!ctx.Variaveis.TryGetValue(textoVar, out var valorVar))
                        throw new Exception($"Digitar texto: a variável '{textoVar}' não existe.");
                    texto = valorVar;
                }
                else
                {
                    texto = no.Texto("texto");
                    if (no.Bool("interpretar")) texto = ctx.Resolver(texto);
                }
                await MouseExecutor.AtivarJanelaAsync(no, ctx, ct);
                ctx.Log($"  ⌨ Digitar {texto.Length} caractere(s)");
                //await ctx.AutoIt.TypeTextAsync(texto, no.Int("atraso", 30));
                await ctx.AutoIt.TypeTextAsync(texto, no.Int("atraso", 30), ct);
                return;
            }

            string tecla = no.Texto("tecla").Trim();
            if (tecla.Length == 0) throw new Exception("Tecla especial: informe a tecla.");
            await MouseExecutor.AtivarJanelaAsync(no, ctx, ct);
            if (HotkeyTranslator.SpecialKeyMaps.TryGetValue(tecla, out var mapa)) tecla = mapa.Trim('{', '}');
            // AutoIt: letra MAIUSCULA em Send() embute o Shift ("^{L}" vira Ctrl+Shift+L, que nao faz nada no navegador).
            // Para atalhos, a letra vai sempre minuscula; o Shift so entra se o toggle "Shift" estiver ligado.
            else if (tecla.Length == 1 && char.IsLetter(tecla[0])) tecla = tecla.ToLowerInvariant();

            string mods = (no.Bool("ctrl") ? "^" : "") + (no.Bool("shift") ? "+" : "") + (no.Bool("alt") ? "!" : "");
            ctx.Log($"  ⌨ Tecla {(mods.Length > 0 ? mods : "")}{{{tecla}}}");
            await ctx.AutoIt.HotKeyAsync(mods, tecla);
            await Task.Delay(150, ct);   // deixa o atalho (ex.: Ctrl+L focar a barra) fazer efeito antes do proximo passo
        }
    }
}