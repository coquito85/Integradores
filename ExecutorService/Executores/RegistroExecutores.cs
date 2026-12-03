using ExecutorService.Acoes;
using ExecutorService.Controller;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    /// <summary>Tudo o que um executor precisa para agir: controlador AutoIt, variaveis do fluxo e log.</summary>
    public sealed class ContextoExecucao
    {
        private static readonly Regex Variavel = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

        public AutoItController AutoIt { get; }
        public Action<string> Log { get; }
        public Dictionary<string, string> Variaveis { get; } = new(StringComparer.OrdinalIgnoreCase);

        public ContextoExecucao(AutoItController autoIt, Action<string> log) { AutoIt = autoIt; Log = log; }

        /// <summary>Troca {{nome}} pelo valor da variavel (variavel inexistente vira texto vazio).</summary>
        public string Resolver(string texto) =>
            Variavel.Replace(texto ?? "", m => Variaveis.TryGetValue(m.Groups[1].Value, out var v) ? v : "");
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
            .Registrar(new JanelaExecutor());
    }
}