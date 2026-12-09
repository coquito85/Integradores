using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Logs ao lado do executável, na pasta "logs" (sem permissão de gravação, cai para %LocalAppData%\OrionAutomator\logs):
    ///   logs\execucao\AAAA-MM-DD\HH-mm-ss_NomeDoFluxo.log   uma execução por arquivo
    ///   logs\execucao\AAAA-MM-DD\_geral.log                 mensagens fora de uma execução
    ///   logs\diagnostico\diagnostico-AAAA-MM-DD.log         falhas internas e batimento do app
    /// </summary>
    public static class ArquivoLogExecucao
    {
        private const int DiasRetencao = 30;
        private const long LimiteDiagnosticoBytes = 5_000_000;
        private const string NomeGeral = "_geral.log";
        private static readonly object _trava = new();
        private static bool _limpou;
        private static string? _arquivoExecucao;
        private static string? _ultimoExecucao;

        public static string Pasta { get; } = EscolherPasta();
        public static string PastaExecucao => Path.Combine(Pasta, "execucao");
        public static string PastaDiagnostico => Path.Combine(Pasta, "diagnostico");
        public static string PastaCapturas => Path.Combine(Pasta, "capturas");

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

        /// <summary>Log de uma execução do fluxo: o que começou mais perto de "inicio" (até 2 min) ou, sem isso, o mais recente do fluxo.</summary>
        public static string? LocalizarDoFluxo(string? nomeFluxo, DateTime? inicio)
        {
            try
            {
                if (!Directory.Exists(PastaExecucao)) return null;
                string sufixo = "_" + Sanear(nomeFluxo);
                var candidatos = new DirectoryInfo(PastaExecucao)
                    .EnumerateFiles("*.log", SearchOption.AllDirectories)
                    .Where(f => DoFluxo(f.Name, sufixo))
                    .ToList();
                if (candidatos.Count == 0) return null;

                if (inicio is { } i)
                {
                    string? perto = candidatos
                        .Select(f => (f, ini: InicioDoArquivo(f)))
                        .Where(x => x.ini is { } d && Math.Abs((d - i).TotalSeconds) <= 120)
                        .OrderBy(x => Math.Abs((x.ini!.Value - i).TotalSeconds))
                        .Select(x => x.f.FullName)
                        .FirstOrDefault();
                    if (perto != null) return perto;
                }

                return candidatos.OrderByDescending(f => f.LastWriteTime).First().FullName;
            }
            catch { return null; }
        }

        /// <summary>Apaga um log de execução. Recusa o arquivo da execução em andamento e qualquer caminho fora da pasta de logs.</summary>
        public static bool ApagarArquivo(string arquivo, out string? motivo)
        {
            motivo = null;
            try
            {
                string completo = Path.GetFullPath(arquivo);
                if (!DentroDe(completo, PastaExecucao)) { motivo = "Arquivo fora da pasta de logs."; return false; }

                lock (_trava)
                {
                    if (string.Equals(completo, _arquivoExecucao, StringComparison.OrdinalIgnoreCase))
                    { motivo = "Este log é da execução em andamento."; return false; }

                    if (File.Exists(completo)) File.Delete(completo);
                    if (string.Equals(completo, _ultimoExecucao, StringComparison.OrdinalIgnoreCase)) _ultimoExecucao = null;
                    RemoverPastaVazia(Path.GetDirectoryName(completo));
                }
                return true;
            }
            catch (Exception ex) { motivo = ex.Message; return false; }
        }

        /// <summary>Apaga todos os logs de execução (menos o da execução em andamento). Retorna quantos arquivos saíram.</summary>
        public static int LimparExecucoes()
        {
            int total = 0;
            lock (_trava)
            {
                if (!Directory.Exists(PastaExecucao)) return 0;
                foreach (var f in Directory.EnumerateFiles(PastaExecucao, "*", SearchOption.AllDirectories).ToList())
                {
                    if (string.Equals(f, _arquivoExecucao, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(f); total++; } catch { }
                }
                foreach (var dia in Directory.EnumerateDirectories(PastaExecucao).ToList()) RemoverPastaVazia(dia);
                if (_ultimoExecucao != null && !File.Exists(_ultimoExecucao)) _ultimoExecucao = null;
            }
            return total;
        }

        /// <summary>Apaga os arquivos de diagnóstico. Retorna quantos arquivos saíram.</summary>
        public static int LimparDiagnostico()
        {
            int total = 0;
            lock (_trava)
            {
                if (!Directory.Exists(PastaDiagnostico)) return 0;
                foreach (var f in Directory.EnumerateFiles(PastaDiagnostico).ToList())
                {
                    try { File.Delete(f); total++; } catch { }
                }
            }
            return total;
        }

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

        private static bool DoFluxo(string arquivo, string sufixo)
        {
            string n = Path.GetFileNameWithoutExtension(arquivo);
            if (n.Length <= 8) return false;
            string resto = n[8..];
            if (resto.Equals(sufixo, StringComparison.OrdinalIgnoreCase)) return true;
            return resto.StartsWith(sufixo + "_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(resto[(sufixo.Length + 1)..], out _);
        }

        private static DateTime? InicioDoArquivo(FileInfo f)
        {
            string dia = f.Directory?.Name ?? "";
            string hora = f.Name.Length >= 8 ? f.Name[..8] : "";
            return DateTime.TryParseExact($"{dia} {hora}", "yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d : null;
        }

        private static string EscolherPasta()
        {
            var bases = new[]
            {
                AppContext.BaseDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ServicoExecucao.StrPasteName)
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
            return Path.Combine(Path.GetTempPath(), ServicoExecucao.StrPasteName, "logs");
        }

        public static void NovaExecucao(string? nomeFluxo)
        {
            try
            {
                var agora = DateTime.Now;
                lock (_trava)
                {
                    string pasta = Path.Combine(PastaExecucao, $"{agora:yyyy-MM-dd}");
                    Directory.CreateDirectory(pasta);
                    if (!_limpou) { _limpou = true; LimparAntigos(agora); }

                    string nome = $"{agora:HH-mm-ss}_{Sanear(nomeFluxo)}";
                    string arquivo = Path.Combine(pasta, nome + ".log");
                    for (int i = 2; File.Exists(arquivo); i++) arquivo = Path.Combine(pasta, $"{nome}_{i}.log");

                    _arquivoExecucao = arquivo;
                    _ultimoExecucao = arquivo;
                    File.AppendAllText(arquivo,
                        $"# Fluxo: {(string.IsNullOrWhiteSpace(nomeFluxo) ? "(sem nome)" : nomeFluxo)}{Environment.NewLine}" +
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
            try
            {
                if (Directory.Exists(PastaCapturas))
                    foreach (var dia in Directory.EnumerateDirectories(PastaCapturas))
                        if (Directory.GetLastWriteTime(dia) < limite) Directory.Delete(dia, true);
            }
            catch { }
        }

        /// <summary>Apaga os prints de erro. Retorna quantos arquivos saíram.</summary>
        public static int LimparCapturas()
        {
            int total = 0;
            lock (_trava)
            {
                if (!Directory.Exists(PastaCapturas)) return 0;
                foreach (var f in Directory.EnumerateFiles(PastaCapturas, "*", SearchOption.AllDirectories).ToList())
                {
                    try { File.Delete(f); total++; } catch { }
                }
                foreach (var dia in Directory.EnumerateDirectories(PastaCapturas).ToList()) RemoverPastaVazia(dia);
            }
            return total;
        }
    }
}