using ExecutorService.Acoes;
using ReferenciaFactory.Engine;

namespace ExecutorService.Executores
{
    public sealed class TecladoExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "teclado.digitar", "teclado.tecla" };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (chave.Equals("teclado.digitar", StringComparison.OrdinalIgnoreCase))
            {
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

                int atraso = no.Int("atraso", 30);
                string quebra = no.Texto("quebraLinha", "Shift+Enter");

                // Negrito: ligado por padrao quando o texto tem ** (so desliga se a propriedade for "false").
                // Assim funciona mesmo sem a propriedade existir no Acoes.xml.
                bool negritoAtivo = !string.Equals((no.Texto("formatarNegrito", "true") ?? "true").Trim(),
                                                   "false", StringComparison.OrdinalIgnoreCase);

                if (negritoAtivo && texto.Contains("**"))
                {
                    await DigitarComNegritoAsync(texto, atraso, quebra, ctx, ct);
                    return;
                }

                ctx.Log($"  ⌨ Digitar {texto.Length} caractere(s)");
                await ctx.AutoIt.TypeTextAsync(texto, atraso, ct, quebra);
                return;
            }

            string tecla = no.Texto("tecla").Trim();
            if (tecla.Length == 0) throw new Exception("Tecla especial: informe a tecla.");
            await MouseExecutor.AtivarJanelaAsync(no, ctx, ct);
            if (HotkeyTranslator.SpecialKeyMaps.TryGetValue(tecla, out var mapa)) tecla = mapa.Trim('{', '}');
            else if (tecla.Length == 1 && char.IsLetter(tecla[0])) tecla = tecla.ToLowerInvariant();

            string mods = (no.Bool("ctrl") ? "^" : "") + (no.Bool("shift") ? "+" : "") + (no.Bool("alt") ? "!" : "");
            int repeticoes = Math.Max(1, no.Int("repeticoes", 1));
            int intervalo = Math.Max(0, no.Int("intervaloRepeticao", 100));

            ctx.Log($"  ⌨ Tecla {mods}{{{tecla}}}" + (repeticoes > 1 ? $" ×{repeticoes}" : ""));

            for (int i = 1; i <= repeticoes; i++)
            {
                ct.ThrowIfCancellationRequested();
                await ctx.AutoIt.HotKeyAsync(mods, tecla);
                if (i < repeticoes && intervalo > 0) await Task.Delay(intervalo, ct);
            }

            await Task.Delay(150, ct);
        }

        /// <summary>
        /// Divide o texto nos "**": partes de indice impar sao negrito.
        /// Para cada uma envia Ctrl+B, digita o trecho e envia Ctrl+B de novo.
        /// </summary>
        private static async Task DigitarComNegritoAsync(string texto, int atraso, string quebra, ContextoExecucao ctx, CancellationToken ct)
        {
            var partes = texto.Split("**");
            int trechosNegrito = partes.Length / 2;
            ctx.Log($"  ⌨ Digitar {texto.Length} caractere(s) com {trechosNegrito} trecho(s) em negrito");

            for (int p = 0; p < partes.Length; p++)
            {
                ct.ThrowIfCancellationRequested();
                bool negrito = p % 2 == 1;
                string trecho = partes[p];

                // "**" sem fechamento (ultima parte impar sem par): digita como texto normal
                if (negrito && p == partes.Length - 1)
                {
                    await ctx.AutoIt.TypeTextAsync("**" + trecho, atraso, ct, quebra);
                    continue;
                }

                if (trecho.Length == 0) continue;

                if (negrito)
                {
                    await ctx.AutoIt.HotKeyAsync("^", "b");
                    await Task.Delay(120, ct);
                }

                await ctx.AutoIt.TypeTextAsync(trecho, atraso, ct, quebra);

                if (negrito)
                {
                    await ctx.AutoIt.HotKeyAsync("^", "b");
                    await Task.Delay(120, ct);
                }
            }
        }
    }
}