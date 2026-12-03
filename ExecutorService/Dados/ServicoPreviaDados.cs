namespace ExecutorService.Dados
{
    /// <summary>
    /// Servico do canal "dados.previa" (botao "Pré-visualizar e escolher campos" do painel de propriedades).
    /// Le o arquivo com as propriedades do card, aplica os filtros e devolve uma amostra. Nao grava nada no fluxo.
    /// </summary>
    public static class ServicoPreviaDados
    {
        public sealed record Resposta(string[] Colunas, string[][] Linhas, int Lidas, int Filtradas, string? Aviso, string? Erro);

        public static Resposta Gerar(string executor, IDictionary<string, string> valores, string filtros, int limite = 100)
        {
            string Prop(string n) => valores.TryGetValue(n, out var v) ? v ?? "" : "";
            try
            {
                string arquivo = Environment.ExpandEnvironmentVariables(Prop("arquivo").Trim());
                if (arquivo.Length == 0) return Falha("Escolha o arquivo primeiro.");
                if (arquivo.Contains("{{") || new[] { "planilha", "separador", "xpath", "caminhoJson", "paginas", "padrao" }.Any(n => Prop(n).Contains("{{")))
                    return Falha("Este card usa {{variável}} no arquivo ou nas opções: a pré-visualização só funciona com valores fixos.");

                var tabela = LeitorDados.Ler(executor, arquivo, Prop);
                int lidas = tabela.Linhas.Count;

                var todas = CondicaoDados.Analisar(filtros);
                var estaticas = todas.Where(c => !c.Dinamica).ToList();
                tabela = tabela.Filtrar(estaticas, s => s);
                string? aviso = todas.Count != estaticas.Count ? "Filtros com {{variável}} são ignorados na pré-visualização." : null;

                return new Resposta(tabela.Colunas.ToArray(), tabela.Linhas.Take(Math.Max(1, limite)).ToArray(), lidas, tabela.Linhas.Count, aviso, null);
            }
            catch (Exception ex) { return Falha(ex.Message); }
        }

        private static Resposta Falha(string m) => new(Array.Empty<string>(), Array.Empty<string[]>(), 0, 0, null, m);
    }
}
