using ExecutorService.Acoes;
using ExecutorService.Dados;
using System.IO;

namespace ExecutorService.Executores
{
    public sealed class GravarDadosExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "dados.csvgravar" };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            string arquivo = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto("arquivo")).Trim());
            if (arquivo.Length == 0) throw new Exception("Informe o arquivo CSV.");

            var modo = no.Texto("modo", "Linha pelo número") switch
            {
                "Linha pela chave" => ModoGravacao.LinhaPorChave,
                "Última linha" => ModoGravacao.UltimaLinha,
                "Nova linha no final" => ModoGravacao.NovaLinha,
                _ => ModoGravacao.LinhaPorNumero
            };

            int numero = 0;
            if (modo == ModoGravacao.LinhaPorNumero)
            {
                string txt = ctx.Resolver(no.Texto("linha", "1")).Trim();
                if (!int.TryParse(txt, out numero)) throw new Exception($"Linha inválida: '{txt}'. Use um número (1 = primeira linha de dados).");
            }

            string colunaChave = ctx.Resolver(no.Texto("colunaChave")).Trim();
            string valorChave = ctx.Resolver(no.Texto("valorChave"));
            if (modo == ModoGravacao.LinhaPorChave && colunaChave.Length == 0)
                throw new Exception("Informe a coluna chave para localizar a linha.");

            var celulas = new List<(string, string)>();
            foreach (var bruto in (no.Texto("valores") ?? "").Split('\n'))
            {
                string linha = bruto.TrimEnd('\r');
                if (linha.Trim().Length == 0) continue;
                var partes = linha.Split('|', 2);
                if (partes.Length < 2 || partes[0].Trim().Length == 0)
                    throw new Exception($"Valor inválido: '{linha.Trim()}'. Use Coluna|valor.");
                celulas.Add((ctx.Resolver(partes[0]).Trim(), ctx.Resolver(partes[1])));
            }

            var r = EscritorCsv.Gravar(
                arquivo,
                ctx.Resolver(no.Texto("separador", "Auto")),
                no.Texto("cabecalho", "True").Equals("True", StringComparison.OrdinalIgnoreCase),
                modo, numero, colunaChave, valorChave,
                no.Texto("todasCorrespondentes", "False").Equals("True", StringComparison.OrdinalIgnoreCase),
                celulas,
                no.Texto("criarColunas", "True").Equals("True", StringComparison.OrdinalIgnoreCase));

            string onde = modo switch
            {
                ModoGravacao.NovaLinha => "nova linha no final",
                ModoGravacao.UltimaLinha => "última linha",
                ModoGravacao.LinhaPorChave => $"{r.LinhasAlteradas} linha(s) com {colunaChave} = '{valorChave}'",
                _ => $"linha {numero}"
            };
            ctx.Log($"  ✎ CSV '{Path.GetFileName(arquivo)}': {celulas.Count} valor(es) gravado(s) em {onde}.");
            if (r.ColunasCriadas.Count > 0) ctx.Log($"  ✎ Colunas criadas: {string.Join(", ", r.ColunasCriadas)}.");
            if (r.CodificacaoAlterada) ctx.Log("  ⚠ O arquivo foi regravado em UTF-8: a codificação original não suportava todos os caracteres.");

            return Task.CompletedTask;
        }
    }
}
