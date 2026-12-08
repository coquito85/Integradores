using ExecutorService.Acoes;
using ExecutorService.Dados;
using System.IO;
using System.Text;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Extracao de dados (CSV, Excel, PDF, XML, JSON). Le o arquivo, aplica filtros/campos e publica a tabela no fluxo:
    ///   {{tabela.total}}        quantidade de linhas
    ///   {{tabela.colunas}}      nomes das colunas separados por virgula
    ///   {{tabela.Coluna}}       valores da coluna, um por linha (use no ForEach com separador "Quebra de linha")
    ///   {{tabela.indices}}      1, 2, 3... um por linha (ForEach por LINHA: item=i  →  {{tabela[i].Coluna}})
    ///   {{tabela.linhas}}       numero de cada linha no arquivo original (1 = primeira linha de dados), um por linha
    ///   {{tabela[3].Coluna}}    valor da coluna na linha 3 (ou na linha dada por uma variavel: {{tabela[i].Coluna}})
    /// ForEach com Lista = {{tabela}}: percorre as linhas e publica {{item.Coluna}} e {{item.linha}} a cada volta.
    /// </summary>
    public sealed class DadosExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "dados.csv", "dados.excel", "dados.pdf", "dados.xml", "dados.json" };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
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
                tabela = tabela.Filtrar(filtros, ctx.Resolver);                      // 1) filtra com TODAS as colunas disponiveis
                int filtradas = tabela.Linhas.Count;

                var campos = (Prop("campos")).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                tabela = tabela.Selecionar(campos);                                  // 2) depois escolhe os campos
                if (LeitorDados.Flag(Prop("semDuplicadas"), false)) tabela = tabela.SemDuplicadas();
                if (int.TryParse(Prop("maxLinhas"), out int max)) tabela = tabela.Limitar(max);

                Publicar(ctx, tabelaNome, tabela);

                var sb = new StringBuilder($"  📥 {Path.GetFileName(arquivo)} → {{{{{tabelaNome}}}}} = {tabela.Linhas.Count} linha(s), {tabela.Colunas.Count} campo(s)");
                if (filtros.Count > 0) sb.Append($" (filtro: {filtradas} de {lidas})");
                ctx.Log(sb.ToString());
                if (tabela.Linhas.Count == 0) ctx.Log("  ⚠ Nenhuma linha encontrada — confira o arquivo, a planilha/separador/expressão e os filtros.");
            }, ct);
        }

        private static void Publicar(ContextoExecucao ctx, string nome, TabelaDados t)
        {
            foreach (var k in ctx.Variaveis.Keys.Where(k => k.StartsWith(nome + ".", StringComparison.OrdinalIgnoreCase)).ToList())
                ctx.Variaveis.Remove(k);                                             // colunas de uma extracao anterior com o mesmo nome

            ctx.Tabelas[nome] = t;
            ctx.Variaveis[nome + ".total"] = t.Linhas.Count.ToString();
            ctx.Variaveis[nome + ".colunas"] = string.Join(", ", t.Colunas);
            ctx.Variaveis[nome + ".indices"] = string.Join("\n", Enumerable.Range(1, t.Linhas.Count));
            ctx.Variaveis[nome + ".linhas"] = string.Join("\n", Enumerable.Range(0, t.Linhas.Count).Select(t.LinhaOrigem));
            for (int c = 0; c < t.Colunas.Count; c++)
                ctx.Variaveis[nome + "." + t.Colunas[c]] = string.Join("\n",
                    t.Linhas.Select(l => (c < l.Length ? l[c] : "").Replace("\r", " ").Replace("\n", " ")));
        }
    }
}