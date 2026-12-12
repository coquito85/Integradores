using System.IO;
using System.Text.Json;

namespace OrionAutomator.Servicos
{
    public static class UsoRecenteStore
    {
        private static readonly object _trava = new();
        private static readonly string Arquivo =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ServicoExecucao.StrPasteName, "ultimo-uso.json");

        private static Dictionary<string, DateTime>? _cache;

        private static string Chave(string caminho)
        {
            try { return Path.GetFullPath(caminho.Trim()); }
            catch { return caminho.Trim(); }
        }

        private static Dictionary<string, DateTime> Carregar()
        {
            if (_cache != null) return _cache;
            try
            {
                if (File.Exists(Arquivo))
                {
                    var d = JsonSerializer.Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(Arquivo));
                    if (d != null)
                    {
                        var normalizado = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                        foreach (var (k, v) in d)
                        {
                            string c = Chave(k);
                            if (!normalizado.TryGetValue(c, out var atual) || v > atual) normalizado[c] = v;
                        }
                        return _cache = normalizado;
                    }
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
                string temporario = Arquivo + ".tmp";
                File.WriteAllText(temporario, JsonSerializer.Serialize(_cache));
                File.Move(temporario, Arquivo, true);
            }
            catch { }
        }

        public static void Marcar(string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return;
            lock (_trava) { Carregar()[Chave(caminho)] = DateTime.Now; Gravar(); }
        }

        public static void Esquecer(string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return;
            lock (_trava) { if (Carregar().Remove(Chave(caminho))) Gravar(); }
        }

        public static (DateTime Quando, bool Registrado) ObterDetalhe(string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return (DateTime.MinValue, false);

            lock (_trava)
            {
                if (Carregar().TryGetValue(Chave(caminho), out var d)) return (d, true);
            }

            try { return (File.Exists(caminho) ? File.GetLastWriteTime(caminho) : DateTime.MinValue, false); }
            catch { return (DateTime.MinValue, false); }
        }

        public static DateTime Obter(string caminho) => ObterDetalhe(caminho).Quando;
    }
}