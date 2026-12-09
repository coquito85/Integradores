using ExecutorService.Acoes;
using ExecutorService.Dados;
using System.IO;
using System.Text;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Extracao de dados (CSV, Excel, PDF, XML, JSON) e leitura de TXT.
    /// Tabelas publicadas no fluxo:
    ///   {{tabela.total}}        quantidade de linhas
    ///   {{tabela.colunas}}      nomes das colunas separados por virgula
    ///   {{tabela.Coluna}}       valores da coluna, um por linha
    ///   {{tabela.indices}}      1, 2, 3... um por linha
    ///   {{tabela.linhas}}       numero de cada linha no arquivo original, um por linha
    ///   {{tabela[3].Coluna}}    valor da coluna na linha 3 (ou {{tabela[i].Coluna}})
    /// TXT (dados.txt): grava numa variavel o texto inteiro, uma linha ou a contagem de linhas.
    /// </summary>
    public sealed class DadosExecutor : IExecutorAcao
    {
        private const string ChaveTxt = "dados.txt";
        private const string ChaveTxtAntiga = "arquivo.txt";

        public IEnumerable<string> Chaves { get; } = new[]
        {
            "dados.csv", "dados.excel", "dados.pdf", "dados.xml", "dados.json", ChaveTxt, ChaveTxtAntiga
        };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            if (EhTxt(chave)) return LerTxtAsync(no, ctx, ct);

            string Prop(string nome) => ctx.Resolver(no.Texto(nome) ?? "");

            string arquivo = Prop("arquivo").Trim();
            string tabelaNome = Prop("variavel").Trim();
            if (arquivo.Length == 0) throw new Exception("Extração: 'Arquivo' não informado.");
            if (tabelaNome.Length == 0) tabelaNome = "dados";
            arquivo = Environment.ExpandEnvironmentVariables(arquivo);

            return Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();

                var tabela = LeitorDados.Ler(chave, arquivo, Prop);
                int lidas = tabela.Linhas.Count;

                var filtros = CondicaoDados.Analisar(no.Texto("filtros"));
                tabela = tabela.Filtrar(filtros, ctx.Resolver);
                int filtradas = tabela.Linhas.Count;

                var campos = Prop("campos").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                tabela = tabela.Selecionar(campos);
                if (LeitorDados.Flag(Prop("semDuplicadas"), false)) tabela = tabela.SemDuplicadas();
                if (int.TryParse(Prop("maxLinhas"), out int max)) tabela = tabela.Limitar(max);

                Publicar(ctx, tabelaNome, tabela);

                var sb = new StringBuilder($"  📥 {Path.GetFileName(arquivo)} → {{{{{tabelaNome}}}}} = {tabela.Linhas.Count} linha(s), {tabela.Colunas.Count} campo(s)");
                if (filtros.Count > 0) sb.Append($" (filtro: {filtradas} de {lidas})");
                ctx.Log(sb.ToString());
                if (tabela.Linhas.Count == 0) ctx.Log("  ⚠ Nenhuma linha encontrada — confira o arquivo, a planilha/separador/expressão e os filtros.");
            }, ct);
        }

        private static bool EhTxt(string chave) =>
            chave.Equals(ChaveTxt, StringComparison.OrdinalIgnoreCase) ||
            chave.Equals(ChaveTxtAntiga, StringComparison.OrdinalIgnoreCase);

        private static void Publicar(ContextoExecucao ctx, string nome, TabelaDados t)
        {
            foreach (var k in ctx.Variaveis.Keys.Where(k => k.StartsWith(nome + ".", StringComparison.OrdinalIgnoreCase)).ToList())
                ctx.Variaveis.Remove(k);

            ctx.Tabelas[nome] = t;
            ctx.Variaveis[nome + ".total"] = t.Linhas.Count.ToString();
            ctx.Variaveis[nome + ".colunas"] = string.Join(", ", t.Colunas);
            ctx.Variaveis[nome + ".indices"] = string.Join("\n", Enumerable.Range(1, t.Linhas.Count));
            ctx.Variaveis[nome + ".linhas"] = string.Join("\n", Enumerable.Range(0, t.Linhas.Count).Select(t.LinhaOrigem));
            for (int c = 0; c < t.Colunas.Count; c++)
                ctx.Variaveis[nome + "." + t.Colunas[c]] = string.Join("\n",
                    t.Linhas.Select(l => (c < l.Length ? l[c] : "").Replace("\r", " ").Replace("\n", " ")));
        }

        private static async Task LerTxtAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string variavel = no.Texto("variavel").Trim();
            if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável de destino.");

            string caminho = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("arquivo")).Trim().Trim('"'));
            if (caminho.Length == 0) throw new InvalidOperationException("Informe o arquivo TXT.");
            if (!File.Exists(caminho)) throw new FileNotFoundException($"Arquivo não encontrado: {caminho}", caminho);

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
                if (linhas.Count > 0 && linhas[^1].Length == 0) linhas.RemoveAt(linhas.Count - 1);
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
                        resultado = n <= linhas.Count ? linhas[n - 1] : "";
                        break;
                    case "Contar linhas":
                        resultado = linhas.Count.ToString();
                        break;
                    default:
                        resultado = string.Join(Environment.NewLine, linhas);
                        break;
                }
            }

            ctx.Variaveis[variavel] = resultado;
            ctx.Log($"  📄 {Path.GetFileName(caminho)} → {{{{{variavel}}}}} ({resultado.Length} caractere(s))");
        }

        private static string Decodificar(byte[] bytes, string codificacao)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            switch ((codificacao ?? "Auto").Trim())
            {
                case "UTF-8": return new UTF8Encoding(false).GetString(SemBom(bytes, 0xEF, 0xBB, 0xBF));
                case "Windows-1252": return Encoding.GetEncoding(1252).GetString(bytes);
                case "UTF-16": return new UnicodeEncoding(false, true).GetString(SemBom(bytes, 0xFF, 0xFE));
                default:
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