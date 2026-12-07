using System.IO;
using System.Text.Json;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Guarda quando cada fluxo foi usado pela última vez (aberto, salvo ou executado pelo agendador),
    /// para a lista "Recentes" mostrar primeiro o mais recente.
    /// Arquivo: %LocalAppData%\OrionAutomator\ultimo-uso.json
    /// </summary>
    public static class UsoRecenteStore
    {
        private static readonly object _trava = new();
        private static readonly string Arquivo =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "ultimo-uso.json");

        private static Dictionary<string, DateTime>? _cache;

        private static Dictionary<string, DateTime> Carregar()
        {
            if (_cache != null) return _cache;
            try
            {
                if (File.Exists(Arquivo))
                {
                    var d = JsonSerializer.Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(Arquivo));
                    if (d != null) return _cache = new Dictionary<string, DateTime>(d, StringComparer.OrdinalIgnoreCase);
                }
            }
            catch { }
            return _cache = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        }

        private static void Gravar()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
                File.WriteAllText(Arquivo, JsonSerializer.Serialize(_cache));
            }
            catch { }
        }

        public static void Marcar(string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return;
            lock (_trava) { Carregar()[caminho] = DateTime.Now; Gravar(); }
        }

        public static void Esquecer(string caminho)
        {
            lock (_trava) { if (Carregar().Remove(caminho)) Gravar(); }
        }

        /// <summary>Último uso; se nunca foi registrado, usa a data de modificação do arquivo.</summary>
        public static DateTime Obter(string caminho)
        {
            lock (_trava)
            {
                if (Carregar().TryGetValue(caminho, out var d)) return d;
            }
            try { return File.Exists(caminho) ? File.GetLastWriteTime(caminho) : DateTime.MinValue; }
            catch { return DateTime.MinValue; }
        }
    }
}