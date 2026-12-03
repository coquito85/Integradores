using AutoIt;
using ExecutorService.Acoes;
using System.IO;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Executa os cards da categoria "Imagem / OCR" (Acoes.Imagem.xml): imagem.localizar | clicar | aguardar | sumir | existe | capturar
    /// e ocr.localizar | clicar | ler. As propriedades já chegam validadas (tipo/min/max/lista/obrigatório) pelo FluxoController.
    /// </summary>
    public sealed class VisaoExecutor : IExecutorAcao
    {
        /// <summary>Nomes de executor tratados aqui — use para registrar (ver RegistroExecutores).</summary>
        public static readonly string[] Executores =
        {
            "imagem.localizar", "imagem.clicar", "imagem.aguardar", "imagem.sumir", "imagem.existe", "imagem.capturar",
            "ocr.localizar", "ocr.clicar", "ocr.ler"
        };

        /// <summary>Chaves (executor="..." do Acoes.xml) que o RegistroExecutores liga a esta classe.</summary>
        public IEnumerable<string> Chaves => Executores;

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            switch (chave.ToLowerInvariant())
            {
                case "imagem.localizar": await ImagemLocalizarAsync(no, ctx, ct, clicar: false); break;
                case "imagem.clicar": await ImagemLocalizarAsync(no, ctx, ct, clicar: true); break;
                case "imagem.aguardar": await ImagemLocalizarAsync(no, ctx, ct, clicar: false, aguardando: true); break;
                case "imagem.sumir": await ImagemSumirAsync(no, ctx, ct); break;
                case "imagem.existe": await ImagemExisteAsync(no, ctx, ct); break;
                case "imagem.capturar": await CapturarAsync(no, ctx, ct); break;
                case "ocr.localizar": await OcrLocalizarAsync(no, ctx, ct, clicar: false); break;
                case "ocr.clicar": await OcrLocalizarAsync(no, ctx, ct, clicar: true); break;
                case "ocr.ler": await OcrLerAsync(no, ctx, ct); break;
                default: throw new NotSupportedException($"VisaoExecutor não trata '{chave}'.");
            }
        }

        // ══ IMAGEM ═════════════════════════════════════════════════════════

        private static async Task ImagemLocalizarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct, bool clicar, bool aguardando = false)
        {
            string modelo = CaminhoImagem(no, ctx);
            string? origem = OrigemEstatica(no, ctx);
            double conf = Confianca(no);
            int timeout = no.Int("timeoutMs", 0);
            var regiao = Regiao(no);
            bool erro = no.Bool("erroSeNaoEncontrar", true);

            if (clicar && origem == null) AtivarJanela(no.Texto("janelaAlvo"));

            ctx.Log(origem != null
                ? $"  🔍 Procurando '{Path.GetFileName(modelo)}' em '{origem}' (confiança ≥ {no.Int("confianca", 80)}%)..."
                : $"  🔍 {(aguardando ? "Aguardando" : "Procurando")} '{Path.GetFileName(modelo)}' (confiança ≥ {no.Int("confianca", 80)}%, tempo limite {timeout} ms)...");

            var achou = await Task.Run(() => VisaoTela.LocalizarImagem(modelo, conf, timeout, regiao, origem, ct, ctx.Log), ct);

            if (achou == null)
            {
                Guardar(ctx, no.Texto("variavel"), "");
                Guardar(ctx, no.Texto("encontradoVar"), "False");
                if (erro) throw new Exception($"Imagem não encontrada: {modelo}");
                ctx.Log("  ⊘ Imagem não encontrada — o fluxo segue.");
                return;
            }

            int x = achou.Value.X + (clicar ? no.Int("deslocX") : 0);
            int y = achou.Value.Y + (clicar ? no.Int("deslocY") : 0);
            Guardar(ctx, no.Texto("variavel"), $"{x},{y}");
            Guardar(ctx, no.Texto("encontradoVar"), "True");
            ctx.Log($"  🎯 Encontrada em ({achou.Value.X}, {achou.Value.Y})" + (clicar ? $", alvo ({x}, {y})" : ""));

            if (clicar) await AgirNoMouseAsync(no, ctx, x, y, origem != null);
        }

        private static async Task ImagemSumirAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string modelo = CaminhoImagem(no, ctx);
            double conf = Confianca(no);
            int timeout = no.Int("timeoutMs", 30000);
            var regiao = Regiao(no);

            ctx.Log($"  ⏳ Aguardando '{Path.GetFileName(modelo)}' sumir (tempo limite {timeout} ms)...");
            bool sumiu = await Task.Run(() => VisaoTela.AguardarSumir(modelo, conf, timeout, regiao, ct, ctx.Log), ct);

            Guardar(ctx, no.Texto("encontradoVar"), sumiu ? "True" : "False");
            if (sumiu) { ctx.Log("  ✓ Imagem sumiu."); return; }
            if (no.Bool("erroSeNaoEncontrar", true)) throw new TimeoutException($"A imagem continuou na tela após {timeout} ms: {modelo}");
            ctx.Log("  ⊘ A imagem continua na tela — o fluxo segue.");
        }

        private static async Task ImagemExisteAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string modelo = CaminhoImagem(no, ctx);
            string? origem = OrigemEstatica(no, ctx);
            var achou = await Task.Run(() => VisaoTela.LocalizarImagem(modelo, Confianca(no), no.Int("timeoutMs", 0), Regiao(no), origem, ct, ctx.Log), ct);

            Guardar(ctx, no.Texto("variavel"), achou != null ? "True" : "False");
            Guardar(ctx, no.Texto("posicaoVar"), achou != null ? $"{achou.Value.X},{achou.Value.Y}" : "");
            ctx.Log(achou != null ? $"  ✓ Existe em ({achou.Value.X}, {achou.Value.Y})." : "  ⊘ Não existe na tela.");
        }

        private static async Task CapturarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string destino = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("destino")).Trim());
            if (destino.Length == 0) throw new Exception("'Salvar em' está vazio.");
            if (!destino.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) destino += ".png";

            var regiao = Regiao(no);
            string salvo = await Task.Run(() => VisaoTela.CapturarParaArquivo(regiao, destino), ct);
            Guardar(ctx, no.Texto("variavel"), salvo);
            ctx.Log($"  📷 Tela capturada em '{salvo}'.");
        }

        // ══ OCR ════════════════════════════════════════════════════════════

        private static async Task OcrLocalizarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct, bool clicar)
        {
            bool numero = no.Texto("modo").Equals("Número em intervalo", StringComparison.OrdinalIgnoreCase);
            string? origem = OrigemEstatica(no, ctx);
            double conf = Confianca(no);
            int timeout = no.Int("timeoutMs", 0);
            var regiao = Regiao(no);

            Func<string, bool> casa;
            string descricao;
            if (numero)
            {
                int min = no.Int("numMin", 1), max = no.Int("numMax", 16);
                casa = VisaoTela.CasaNumero(min, max);
                descricao = $"número entre {Math.Min(min, max)} e {Math.Max(min, max)}";
            }
            else
            {
                string frase = ctx.Resolver(no.Texto("texto"));
                if (string.IsNullOrWhiteSpace(frase)) throw new Exception("'Frase a localizar' está vazia.");
                casa = VisaoTela.CasaTexto(frase, no.Bool("exato"), no.Bool("ignorarCaixa", true));
                descricao = $"\"{frase}\"";
            }

            if (clicar && origem == null) AtivarJanela(no.Texto("janelaAlvo"));
            ctx.Log($"  🔍 OCR: procurando {descricao}" + (origem != null ? $" em '{origem}'..." : $" na tela (tempo limite {timeout} ms)..."));

            var achou = await Task.Run(() => VisaoTela.ProcurarTexto(casa, conf, timeout, regiao, origem, no.Int("ocorrencia", 1), ct, ctx.Log), ct);

            if (achou == null)
            {
                Guardar(ctx, no.Texto("variavel"), "");
                Guardar(ctx, no.Texto("textoVar"), "");
                Guardar(ctx, no.Texto("encontradoVar"), "False");
                if (no.Bool("erroSeNaoEncontrar", true)) throw new Exception($"Texto não encontrado: {descricao}");
                ctx.Log("  ⊘ Texto não encontrado — o fluxo segue.");
                return;
            }

            var c = achou.Centro;
            int x = c.X + (clicar ? no.Int("deslocX") : 0);
            int y = c.Y + (clicar ? no.Int("deslocY") : 0);
            Guardar(ctx, no.Texto("variavel"), $"{x},{y}");
            Guardar(ctx, no.Texto("textoVar"), achou.Texto);
            Guardar(ctx, no.Texto("encontradoVar"), "True");
            ctx.Log($"  🎯 Texto \"{achou.Texto}\" em ({c.X}, {c.Y})" + (clicar ? $", alvo ({x}, {y})" : ""));

            if (clicar) await AgirNoMouseAsync(no, ctx, x, y, origem != null);
        }

        private static async Task OcrLerAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string? origem = OrigemEstatica(no, ctx);
            double conf = Confianca(no);
            int timeout = no.Int("timeoutMs", 0);
            var regiao = Regiao(no);
            string sep = no.Texto("juntarCom").StartsWith("Quebra", StringComparison.OrdinalIgnoreCase) ? Environment.NewLine : " ";
            bool soNumeros = no.Bool("somenteNumeros");

            string texto = "";
            var limite = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeout));
            do
            {
                ct.ThrowIfCancellationRequested();
                var lidos = await Task.Run(() => VisaoTela.LerTextos(regiao, origem, conf, ct), ct);
                texto = string.Join(sep, lidos.Select(l => l.Texto));
                if (soNumeros) texto = Regex.Replace(texto, @"[^\d,.\-]", "");
                if (texto.Length > 0 || origem != null || timeout <= 0) break;
                await Task.Delay(300, ct);
            }
            while (DateTime.UtcNow < limite);

            if (texto.Length == 0 && no.Bool("erroSeVazio")) throw new Exception("O OCR não leu nenhum texto na região.");

            Guardar(ctx, no.Texto("variavel"), texto);
            ctx.Log($"  📖 Texto lido ({texto.Length} caractere(s)): {(texto.Length > 120 ? texto[..120] + "…" : texto)}");
        }

        // ══ Auxiliares ═════════════════════════════════════════════════════

        /// <summary>
        /// ÚNICO ponto que toca no mouse. Se o seu ContextoExecucao/AutoItController tiver outros nomes, ajuste só aqui.
        /// Com imagem de origem (arquivo) a posição é relativa à imagem, então NÃO se age no mouse.
        /// </summary>
        private static async Task AgirNoMouseAsync(NoFluxo no, ContextoExecucao ctx, int x, int y, bool origemEhArquivo)
        {
            if (origemEhArquivo)
            {
                ctx.Log("  ℹ Procura feita numa imagem de origem: a posição foi gravada, mas o mouse não foi usado.");
                return;
            }

            int velocidade = no.Int("velocidade", 20);
            if (no.Texto("acao", "Clicar").Equals("Mover", StringComparison.OrdinalIgnoreCase))
            {
                await ctx.AutoIt.MoveMouseAsync(x, y, velocidade);
                return;
            }

            string botao = no.Texto("botao", "Esquerdo").ToLowerInvariant() switch
            {
                "direito" => "right",
                "meio" => "middle",
                _ => "left"
            };
            await ctx.AutoIt.ClickAsync(x, y, botao, Math.Max(1, no.Int("cliques", 1)), velocidade);
        }

        private static void AtivarJanela(string titulo)
        {
            if (string.IsNullOrWhiteSpace(titulo)) return;
            AutoItX.AutoItSetOption("WinTitleMatchMode", 2);   // 2 = título contém o texto
            AutoItX.WinActivate(titulo);
            AutoItX.WinWaitActive(titulo, "", 3);
            Thread.Sleep(200);
        }

        private static double Confianca(NoFluxo no) => Math.Clamp(no.Int("confianca", 80), 0, 100) / 100.0;

        private static string CaminhoImagem(NoFluxo no, ContextoExecucao ctx)
        {
            string caminho = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("imagem")).Trim());
            if (caminho.Length == 0) throw new Exception("'Imagem' não foi definida.");
            if (!File.Exists(caminho)) throw new FileNotFoundException($"Arquivo de imagem não existe: {caminho}", caminho);
            return caminho;
        }

        /// <summary>"Imagem de origem (variável)": nome da variável (com ou sem {{ }}) que guarda o caminho de um arquivo. Vazio = tela ao vivo.</summary>
        private static string? OrigemEstatica(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeVar(no.Texto("origemVar"));
            if (nome.Length == 0) return null;
            if (!ctx.Variaveis.TryGetValue(nome, out var valor) || string.IsNullOrWhiteSpace(valor))
                throw new Exception($"A variável '{nome}' (imagem de origem) não existe ou está vazia.");
            return Environment.ExpandEnvironmentVariables(valor.Trim());
        }

        /// <summary>Região DeX,DeY → AteX,AteY. Tudo 0 = tela inteira (null).</summary>
        private static System.Drawing.Rectangle? Regiao(NoFluxo no)
        {
            int x1 = no.Int("DeX"), y1 = no.Int("DeY"), x2 = no.Int("AteX"), y2 = no.Int("AteY");
            if (x1 == 0 && y1 == 0 && x2 == 0 && y2 == 0) return null;

            int l = Math.Abs(x2 - x1), a = Math.Abs(y2 - y1);
            if (l < 8 || a < 8)
                throw new Exception($"Região de busca inválida (De {x1},{y1} até {x2},{y2}): precisa ter pelo menos 8x8 pixels. Deixe tudo 0 para usar a tela inteira.");
            return new System.Drawing.Rectangle(Math.Min(x1, x2), Math.Min(y1, y2), l, a);
        }

        private static void Guardar(ContextoExecucao ctx, string nomeVar, string valor)
        {
            string nome = NomeVar(nomeVar);
            if (nome.Length > 0) ctx.Variaveis[nome] = valor;
        }

        private static string NomeVar(string? s)
        {
            var m = Regex.Match(s ?? "", @"\{\{\s*(\w+)\s*\}\}");
            return (m.Success ? m.Groups[1].Value : s ?? "").Trim();
        }
    }
}