using ExecutorService.Acoes;
using ExecutorService.Dados;
using ExecutorService.Controller;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    public sealed class ContextoExecucao
    {
        private static readonly Regex Variavel = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);
        private static readonly Regex Indexada = new(@"^([^\[\]\s]+)\[\s*([^\[\]]+?)\s*\]\.(.+)$", RegexOptions.Compiled);

        public AutoItController AutoIt { get; }
        public Action<string> Log { get; }
        public Dictionary<string, string> Variaveis { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, TabelaDados> Tabelas { get; } = new(StringComparer.OrdinalIgnoreCase);

        public ContextoExecucao(AutoItController autoIt, Action<string> log) { AutoIt = autoIt; Log = log; }

        public string Resolver(string texto) =>
            Variavel.Replace(texto ?? "", m => ResolverNome(m.Groups[1].Value));

        private string ResolverNome(string nome)
        {
            if (Variaveis.TryGetValue(nome, out var v)) return v;

            var m = Indexada.Match(nome);
            if (!m.Success || !Tabelas.TryGetValue(m.Groups[1].Value, out var tabela)) return "";

            string ref_ = m.Groups[2].Value;
            if (!int.TryParse(ref_, out int linha) && Variaveis.TryGetValue(ref_, out var txt)) int.TryParse(txt.Trim(), out linha);
            if (linha < 1 || linha > tabela.Linhas.Count) return "";

            var dados = tabela.Linhas[linha - 1];
            string coluna = m.Groups[3].Value.Trim();

            // colunas virtuais: montam o texto com TODOS os campos escolhidos no card de extração
            if (coluna.Equals("registro", StringComparison.OrdinalIgnoreCase))        // um campo por linha
                return Registro(tabela, dados, "\n");
            if (coluna.Equals("registro_linha", StringComparison.OrdinalIgnoreCase))  // tudo na mesma linha
                return Registro(tabela, dados, " | ");

            return tabela.Valor(dados, coluna);
        }

        private static string Registro(TabelaDados t, IReadOnlyList<string> linha, string separador)
        {
            var partes = new List<string>();
            for (int c = 0; c < t.Colunas.Count; c++)
            {
                string valor = c < linha.Count ? linha[c] : "";
                valor = valor.Replace("\r", " ").Replace("\n", " ");
                partes.Add($"{t.Colunas[c].ToLowerInvariant()}: {valor}");
            }
            return string.Join(separador, partes);
        }
    }

    public interface IExecutorAcao
    {
        IEnumerable<string> Chaves { get; }
        Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct);
    }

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
            .Registrar(new DadosExecutor())
            .Registrar(new ArquivoTxtExecutor());
    }
}