using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

namespace DataAnalyzer.Services
{
    /// <summary>
    /// Logs ao lado do executável, na pasta "logs" (sem permissão de gravação, cai para %LocalAppData%\DataAnalyzer\logs):
    ///   logs\execucao\AAAA-MM-DD\HH-mm-ss_NomeDoProcesso.log   uma execução por arquivo
    ///   logs\execucao\AAAA-MM-DD\_geral.log                    mensagens fora de uma execução (prévia, etc.)
    ///   logs\diagnostico\diagnostico-AAAA-MM-DD.log            falhas internas, com stack trace
    /// Mesmo modelo do Orion: o controller só dispara os eventos Log/Diagnostico; quem grava é o aplicativo.
    /// </summary>
    public static class ArquivoLogExecucao
    {
        private const int DiasRetencao = 30;
        private const long LimiteDiagnosticoBytes = 5_000_000;
        private const string NomeGeral = "_geral.log";
        private const string NomeApp = "DataAnalyzer";
        private static readonly object _trava = new();
        private static bool _limpou;
        private static string? _arquivoExecucao;
        private static string? _ultimoExecucao;

        public static string Pasta { get; } = EscolherPasta();
        public static string PastaExecucao => Path.Combine(Pasta, "execucao");
        public static string PastaDiagnostico => Path.Combine(Pasta, "diagnostico");

        public static string? ArquivoAtual { get { lock (_trava) return _arquivoExecucao; } }

        /// <summary>Arquivo da última execução: o desta sessão ou, se não houver, o mais recente gravado em disco.</summary>
        public static string? UltimoArquivo
        {
            get
            {
                lock (_trava)
                {
                    if (_ultimoExecucao != null && File.Exists(_ultimoExecucao)) return _ultimoExecucao;
                }
                try
                {
                    if (!Directory.Exists(PastaExecucao)) return null;
                    return new DirectoryInfo(PastaExecucao)
                        .EnumerateFiles("*.log", SearchOption.AllDirectories)
                        .Where(f => !string.Equals(f.Name, NomeGeral, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(f => f.LastWriteTime)
                        .Select(f => f.FullName)
                        .FirstOrDefault();
                }
                catch { return null; }
            }
        }

        public static void NovaExecucao(string? nomeProcesso)
        {
            try
            {
                var agora = DateTime.Now;
                lock (_trava)
                {
                    string pasta = Path.Combine(PastaExecucao, $"{agora:yyyy-MM-dd}");
                    Directory.CreateDirectory(pasta);
                    if (!_limpou) { _limpou = true; LimparAntigos(agora); }

                    string nome = $"{agora:HH-mm-ss}_{Sanear(nomeProcesso)}";
                    string arquivo = Path.Combine(pasta, nome + ".log");
                    for (int i = 2; File.Exists(arquivo); i++) arquivo = Path.Combine(pasta, $"{nome}_{i}.log");

                    _arquivoExecucao = arquivo;
                    _ultimoExecucao = arquivo;
                    File.AppendAllText(arquivo,
                        $"# Processo: {(string.IsNullOrWhiteSpace(nomeProcesso) ? "(sem nome)" : nomeProcesso)}{Environment.NewLine}" +
                        $"# Início: {agora:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}",
                        Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void EncerrarExecucao()
        {
            lock (_trava) _arquivoExecucao = null;
        }

        public static void Gravar(string mensagem)
        {
            try
            {
                var agora = DateTime.Now;
                lock (_trava)
                {
                    string arquivo = _arquivoExecucao ?? Geral(agora);
                    Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
                    if (!_limpou) { _limpou = true; LimparAntigos(agora); }
                    File.AppendAllText(arquivo, $"{agora:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void GravarDiagnostico(string mensagem)
        {
            try
            {
                var agora = DateTime.Now;
                lock (_trava)
                {
                    Directory.CreateDirectory(PastaDiagnostico);
                    string arquivo = Path.Combine(PastaDiagnostico, $"diagnostico-{agora:yyyy-MM-dd}.log");
                    var info = new FileInfo(arquivo);
                    if (info.Exists && info.Length > LimiteDiagnosticoBytes) File.Move(arquivo, arquivo + ".old", true);
                    File.AppendAllText(arquivo, $"{agora:yyyy-MM-dd HH:mm:ss} {mensagem}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch { }
        }

        // ------------------------------------------------------- comandos da tela

        public static JsonObject Info()
        {
            var ultimo = UltimoArquivo;
            return new JsonObject
            {
                ["pasta"] = Pasta,
                ["execucao"] = PastaExecucao,
                ["diagnostico"] = PastaDiagnostico,
                ["ultimo"] = ultimo,
                ["ultimoExiste"] = ultimo is not null,
            };
        }

        /// <summary>alvo: raiz | execucao | diagnostico | ultimo | arquivo (caminho informado, obrigatoriamente dentro de logs\).</summary>
        public static void Abrir(string alvo, string? arquivo)
        {
            string? caminho = alvo switch
            {
                "raiz" => Pasta,
                "execucao" => PastaExecucao,
                "diagnostico" => PastaDiagnostico,
                "ultimo" => UltimoArquivo,
                "arquivo" => arquivo,
                _ => null,
            };
            if (string.IsNullOrWhiteSpace(caminho)) throw new InvalidOperationException("Ainda não há log para abrir.");

            string completo = Path.GetFullPath(caminho);
            bool ehPasta = alvo is "raiz" or "execucao" or "diagnostico";
            if (ehPasta) Directory.CreateDirectory(completo);
            else
            {
                if (!DentroDe(completo, Pasta)) throw new InvalidOperationException("Arquivo fora da pasta de logs.");
                if (!File.Exists(completo)) throw new FileNotFoundException("O log não existe mais (guardado por 30 dias).");
            }
            Process.Start(new ProcessStartInfo(completo) { UseShellExecute = true });
        }

        /// <summary>Apaga os logs de execução (menos o em andamento) e o diagnóstico. Retorna quantos arquivos saíram.</summary>
        public static int Limpar()
        {
            int total = 0;
            lock (_trava)
            {
                foreach (var pasta in new[] { PastaExecucao, PastaDiagnostico })
                {
                    if (!Directory.Exists(pasta)) continue;
                    foreach (var f in Directory.EnumerateFiles(pasta, "*", SearchOption.AllDirectories).ToList())
                    {
                        if (string.Equals(f, _arquivoExecucao, StringComparison.OrdinalIgnoreCase)) continue;
                        try { File.Delete(f); total++; } catch { }
                    }
                    foreach (var dia in Directory.EnumerateDirectories(pasta).ToList()) RemoverPastaVazia(dia);
                }
                if (_ultimoExecucao != null && !File.Exists(_ultimoExecucao)) _ultimoExecucao = null;
            }
            return total;
        }

        // ---------------------------------------------------------------- apoio

        private static bool DentroDe(string caminho, string pasta)
        {
            string raiz = Path.GetFullPath(pasta).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return caminho.StartsWith(raiz, StringComparison.OrdinalIgnoreCase);
        }

        private static void RemoverPastaVazia(string? pasta)
        {
            try
            {
                if (pasta != null && Directory.Exists(pasta) && !Directory.EnumerateFileSystemEntries(pasta).Any())
                    Directory.Delete(pasta);
            }
            catch { }
        }

        private static string EscolherPasta()
        {
            var bases = new[]
            {
                AppContext.BaseDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), NomeApp),
            };
            foreach (var b in bases)
            {
                try
                {
                    string pasta = Path.Combine(b, "logs");
                    Directory.CreateDirectory(pasta);
                    string teste = Path.Combine(pasta, ".escrita");
                    File.WriteAllText(teste, "");
                    File.Delete(teste);
                    return pasta;
                }
                catch { }
            }
            return Path.Combine(Path.GetTempPath(), NomeApp, "logs");
        }

        private static string Geral(DateTime d) => Path.Combine(PastaExecucao, $"{d:yyyy-MM-dd}", NomeGeral);

        private static string Sanear(string? nome)
        {
            nome = (nome ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
            if (nome.Length > 60) nome = nome[..60].TrimEnd();
            return nome.Length == 0 ? "SemNome" : nome;
        }

        private static void LimparAntigos(DateTime agora)
        {
            var limite = agora.AddDays(-DiasRetencao);
            try
            {
                if (Directory.Exists(PastaExecucao))
                    foreach (var dia in Directory.EnumerateDirectories(PastaExecucao))
                        if (Directory.GetLastWriteTime(dia) < limite) Directory.Delete(dia, true);
            }
            catch { }
            try
            {
                if (Directory.Exists(PastaDiagnostico))
                    foreach (var f in Directory.EnumerateFiles(PastaDiagnostico))
                        if (File.GetLastWriteTime(f) < limite) File.Delete(f);
            }
            catch { }
        }
    }
}