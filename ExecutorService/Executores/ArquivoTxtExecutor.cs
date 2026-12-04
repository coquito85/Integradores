using ExecutorService.Acoes;
using System.IO;
using System.Text;

namespace ExecutorService.Executores
{
    /// <summary>Acao "Ler arquivo TXT" (chave arquivo.txt): le um arquivo de texto e guarda o resultado numa variavel.</summary>
    public sealed class ArquivoTxtExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "arquivo.txt" };

        public async Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string variavel = no.Texto("variavel").Trim();
            if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável de destino.");

            string caminho = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("arquivo")).Trim().Trim('"'));
            if (caminho.Length == 0) throw new InvalidOperationException("Informe o arquivo TXT.");
            if (!File.Exists(caminho)) throw new FileNotFoundException($"Arquivo não encontrado: {caminho}", caminho);

            // FileShare.ReadWrite: le mesmo que outro programa (Bloco de Notas, Excel, um log) esteja com o arquivo aberto
            byte[] bytes;
            using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, useAsync: true))
            using (var ms = new MemoryStream())
            {
                await fs.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
            }

            string texto = Decodificar(bytes, no.Texto("codificacao", "Auto"));
            bool aparar = no.Bool("aparar");
            bool ignorarVazias = no.Bool("ignorarVazias");
            string modo = no.Texto("modo", "Texto inteiro");

            string resultado;
            if (modo.Equals("Texto inteiro", StringComparison.OrdinalIgnoreCase) && !ignorarVazias)
            {
                resultado = aparar ? texto.Trim() : texto;
            }
            else
            {
                var linhas = texto.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None).ToList();
                if (linhas.Count > 0 && linhas[^1].Length == 0) linhas.RemoveAt(linhas.Count - 1); // \n final nao cria linha extra
                if (aparar) linhas = linhas.Select(l => l.Trim()).ToList();
                if (ignorarVazias) linhas = linhas.Where(l => l.Trim().Length > 0).ToList();

                switch (modo)
                {
                    case "Primeira linha":
                        resultado = linhas.Count > 0 ? linhas[0] : "";
                        break;
                    case "Última linha":
                        resultado = linhas.Count > 0 ? linhas[^1] : "";
                        break;
                    case "Linha específica":
                        string txt = ctx.Resolver(no.Texto("linha")).Trim();
                        if (!int.TryParse(txt, out int n) || n < 1)
                            throw new InvalidOperationException($"Número de linha inválido: '{txt}'.");
                        resultado = n <= linhas.Count ? linhas[n - 1] : "";   // alem do fim = vazio
                        break;
                    case "Contar linhas":
                        resultado = linhas.Count.ToString();
                        break;
                    default: // Texto inteiro (com ignorarVazias)
                        resultado = string.Join(Environment.NewLine, linhas);
                        break;
                }
            }

            ctx.Variaveis[variavel] = resultado;
            ctx.Log($"  📄 {Path.GetFileName(caminho)} → {{{{{variavel}}}}} ({resultado.Length} caractere(s))");
        }

        private static string Decodificar(byte[] bytes, string codificacao)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);   // habilita Windows-1252

            switch ((codificacao ?? "Auto").Trim())
            {
                case "UTF-8": return new UTF8Encoding(false).GetString(SemBom(bytes, 0xEF, 0xBB, 0xBF));
                case "Windows-1252": return Encoding.GetEncoding(1252).GetString(bytes);
                case "UTF-16": return new UnicodeEncoding(false, true).GetString(SemBom(bytes, 0xFF, 0xFE));
                default: // Auto: BOM → UTF-8 estrito → Windows-1252
                    if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return new UnicodeEncoding(false, true).GetString(bytes, 2, bytes.Length - 2);
                    if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return new UnicodeEncoding(true, true).GetString(bytes, 2, bytes.Length - 2);
                    if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
                    try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
                    catch (DecoderFallbackException) { return Encoding.GetEncoding(1252).GetString(bytes); }
            }
        }

        private static byte[] SemBom(byte[] bytes, params byte[] bom)
        {
            if (bytes.Length < bom.Length) return bytes;
            for (int i = 0; i < bom.Length; i++) if (bytes[i] != bom[i]) return bytes;
            return bytes[bom.Length..];
        }
    }
}