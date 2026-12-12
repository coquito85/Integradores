using ExecutorService.Acoes;

namespace ExecutorService.Executores
{
      // ══ Mouse (porta do MouseNodeExecutor original) ═══════════════════════════
    public sealed class MouseExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[]
        {
            "mouse.clique", "mouse.mover", "mouse.arrastar", "mouse.scroll", "mouse.palavra", "mouse.texto"
        };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            switch (chave.ToLowerInvariant())
            {
                case "mouse.clique": await ClicarAsync(no, ctx, ct); break;

                case "mouse.mover":
                    {
                        var (x, y) = LerPosicao(no, ctx, "Mover mouse");
                        int vel = Velocidade(no.Int("velocidade", 10));
                        await AtivarJanelaAsync(no, ctx, ct);
                        ctx.Log($"  🖱 Mover mouse para ({x},{y}) vel={vel}");
                        await ctx.AutoIt.MoveMouseAsync(x, y, vel, ct);
                        await Task.Delay(50, ct);
                        break;
                    }

                case "mouse.arrastar":
                    {
                        int x1 = no.Int("DeX"), y1 = no.Int("DeY"), x2 = no.Int("ParaX"), y2 = no.Int("ParaY");
                        int vel = Velocidade(no.Int("velocidade", 5));
                        ValidarCoordenadas("Arrastar", x1, y1, x2, y2);
                        await AtivarJanelaAsync(no, ctx, ct);
                        ctx.Log($"  🖱 Arrastar de ({x1},{y1}) para ({x2},{y2}) vel={vel}");
                        await ctx.AutoIt.MoveMouseAsync(x1, y1, vel, ct);
                        await ctx.AutoIt.DragAsync(x1, y1, x2, y2, vel);
                        break;
                    }

                case "mouse.scroll":
                    {
                        var (x, y) = LerPosicao(no, ctx, "Scroll");
                        int cliques = Math.Max(1, no.Int("cliques", 3));
                        string dir = no.Texto("direcao", "Down").Equals("Down", StringComparison.OrdinalIgnoreCase) ? "down" : "up";
                        await AtivarJanelaAsync(no, ctx, ct);
                        ctx.Log($"  🖱 Scroll {dir} ×{cliques} em ({x},{y})");
                        await ctx.AutoIt.MoveMouseAsync(x, y, Velocidade(no.Int("velocidade", 10)), ct);
                        await ctx.AutoIt.MouseWheelAsync(dir, cliques, ct);
                        break;
                    }

                case "mouse.palavra":
                    {
                        var (x, y) = LerPosicao(no, ctx, "Selecionar palavra");
                        int cliques = Math.Max(1, no.Int("cliques", 2));
                        int vel = Velocidade(no.Int("velocidade", 20));
                        await AtivarJanelaAsync(no, ctx, ct);
                        ctx.Log($"  ▣ Selecionar palavra ×{cliques} em ({x},{y}) vel={vel}");
                        await ctx.AutoIt.MoveMouseAsync(x, y, vel, ct);
                        await ctx.AutoIt.ClickAsync(x, y, "left", cliques, vel);
                        await Task.Delay(80, ct);
                        break;
                    }

                case "mouse.texto":
                    {
                        int x1 = no.Int("DeX"), y1 = no.Int("DeY"), x2 = no.Int("AteX"), y2 = no.Int("AteY");
                        int vel = Velocidade(no.Int("velocidade", 5));
                        ValidarCoordenadas("Selecionar texto", x1, y1, x2, y2);
                        await AtivarJanelaAsync(no, ctx, ct);
                        ctx.Log($"  ▤ Selecionar texto de ({x1},{y1}) até ({x2},{y2})");
                        await ctx.AutoIt.SelectTextAsync(x1, y1, x2, y2, vel);
                        await Task.Delay(80, ct);
                        break;
                    }

                default:
                    throw new NotSupportedException($"MouseExecutor não trata '{chave}'.");
            }
        }

        private static async Task ClicarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            var (x, y) = LerPosicao(no, ctx, "Clique");
            string botao = BotaoAutoIt(no.Texto("botao", "Esquerdo"));
            int cliques = Math.Max(1, no.Int("cliques", 1));
            int vel = Velocidade(no.Int("velocidade", 20));

            await AtivarJanelaAsync(no, ctx, ct);
            ctx.Log($"  🖱 Clique {botao} ×{cliques} em ({x},{y}) vel={vel}");

            await ctx.AutoIt.MoveMouseAsync(x, y, vel, ct);
            await ctx.AutoIt.ClickAsync(x, y, botao, cliques, vel);
        }

        /// <summary>Ativa a janela de "janelaAlvo" (se informada) e espera um instante. Se nao ativar, so avisa no log.</summary>
        internal static async Task AtivarJanelaAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string janela = ctx.Resolver(no.Texto("janelaAlvo")).Trim();
            if (janela.Length > 0 && !await ctx.AutoIt.ActivateWindowAsync(janela, ct))
                ctx.Log($"  ⚠ Janela '{janela}' não ficou ativa; seguindo mesmo assim.");
            await Task.Delay(80, ct);
        }

        /// <summary>Le X/Y do nó; se "posVar" estiver preenchida, usa a posição "X,Y" guardada na variável (ex.: ponto marcado numa captura).</summary>
        private static (int x, int y) LerPosicao(NoFluxo no, ContextoExecucao ctx, string nome)
        {
            int x = no.Int("X"), y = no.Int("Y");

            string posVar = no.Texto("posVar").Trim();
            if (posVar.Length > 0)
            {
                string bruto = ctx.Resolver("{{" + posVar + "}}");
                var partes = bruto.Split(',');
                if (partes.Length == 2 && int.TryParse(partes[0].Trim(), out int vx) && int.TryParse(partes[1].Trim(), out int vy))
                { x = vx; y = vy; }
                else
                    throw new Exception($"{nome}: a variável '{posVar}' não contém uma posição válida ('X,Y'). Valor: '{bruto}'");
            }

            ValidarCoordenadas(nome, x, y);
            return (x, y);
        }

        private static void ValidarCoordenadas(string nome, params int[] valores)
        {
            if (valores.Any(v => v < 0)) throw new Exception($"{nome}: coordenadas inválidas ({string.Join(", ", valores)}).");
        }

        /// <summary>Esquerdo/Direito/Meio (ou Left/Right/Middle) → left/right/middle, que é o que o AutoIt aceita.</summary>
        private static string BotaoAutoIt(string botao) => botao.Trim().ToLowerInvariant() switch
        {
            "direito" or "right" => "right",
            "meio" or "middle" => "middle",
            _ => "left"
        };

        private static int Velocidade(int v) => Math.Clamp(v, 1, 100);
    }
}