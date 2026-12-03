using ExecutorService.Acoes;
using ExecutorService.Dados;
using ExecutorService.Controller;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    /// <summary>Tudo o que um executor precisa para agir: controlador AutoIt, variaveis do fluxo e log.</summary>
    public sealed class ContextoExecucao
    {
        private static readonly Regex Variavel = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);
        private static readonly Regex Indexada = new(@"^([^\[\]\s]+)\[\s*([^\[\]]+?)\s*\]\.(.+)$", RegexOptions.Compiled);

        public AutoItController AutoIt { get; }
        public Action<string> Log { get; }
        public Dictionary<string, string> Variaveis { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tabelas das extracoes de dados (CSV, Excel...), por nome. Lidas por {{tabela[i].Coluna}}.</summary>
        public Dictionary<string, TabelaDados> Tabelas { get; } = new(StringComparer.OrdinalIgnoreCase);

        public ContextoExecucao(AutoItController autoIt, Action<string> log) { AutoIt = autoIt; Log = log; }

        /// <summary>Troca {{nome}} pelo valor da variavel (variavel inexistente vira texto vazio). Aceita {{tabela[i].Coluna}}.</summary>
        public string Resolver(string texto) =>
            Variavel.Replace(texto ?? "", m => ResolverNome(m.Groups[1].Value));

        private string ResolverNome(string nome)
        {
            if (Variaveis.TryGetValue(nome, out var v)) return v;

            var m = Indexada.Match(nome);
            if (!m.Success || !Tabelas.TryGetValue(m.Groups[1].Value, out var tabela)) return "";

            string ref_ = m.Groups[2].Value;                       // numero (1 = primeira linha) ou nome de variavel
            if (!int.TryParse(ref_, out int linha) && Variaveis.TryGetValue(ref_, out var txt)) int.TryParse(txt.Trim(), out linha);
            if (linha < 1 || linha > tabela.Linhas.Count) return "";
            return tabela.Valor(tabela.Linhas[linha - 1], m.Groups[3].Value.Trim());
        }
    }

    /// <summary>Executa uma ou mais "chaves" de executor (atributo executor="..." do Acoes.xml).</summary>
    public interface IExecutorAcao
    {
        IEnumerable<string> Chaves { get; }
        Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct);
    }

    /// <summary>
    /// CENTRALIZADOR de execucao: liga a chave do XML ao codigo. Acrescentar uma acao nova que ja tenha executor
    /// e so registrar a classe aqui; o catalogo, o painel de propriedades e o cartao nao mudam.
    /// </summary>
    public sealed class RegistroExecutores
    {
        private readonly Dictionary<string, IExecutorAcao> _porChave = new(StringComparer.OrdinalIgnoreCase);

        public RegistroExecutores Registrar(IExecutorAcao executor)
        {
            foreach (var chave in executor.Chaves) _porChave[chave] = executor;
            return this;
        }

        public bool Tem(string? chave) => !string.IsNullOrEmpty(chave) && _porChave.ContainsKey(chave);

        public IExecutorAcao? Buscar(string chave) => _porChave.TryGetValue(chave, out var e) ? e : null;

        public static RegistroExecutores Padrao() => new RegistroExecutores()
            .Registrar(new MouseExecutor())
            .Registrar(new TecladoExecutor())
            .Registrar(new FluxoBasicoExecutor())
            .Registrar(new LacoExecutor())
            .Registrar(new VariavelExecutor())
            .Registrar(new VisaoExecutor())
            .Registrar(new NavegadorExecutor())
            .Registrar(new JanelaExecutor())
            .Registrar(new DadosExecutor());
    }
}