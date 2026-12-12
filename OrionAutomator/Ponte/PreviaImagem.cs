using System.IO;

namespace OrionAutomator.Ponte
{
    /// <summary>
    /// Canal "sistema.lerImagem": devolve a imagem de um caminho como data URI para a pré-visualização do painel de propriedades
    /// (a página só enxerga a pasta wwwroot e a CSP só aceita img-src 'self' data:).
    /// Registre em Canais.cs, no mesmo estilo dos outros canais, devolvendo o objeto { dados = ... }:
    ///     "sistema.lerImagem" → (dados) => PreviaImagem.Ler(dados.GetProperty("caminho").GetString())
    /// </summary>
    public static class PreviaImagem
    {
        private static readonly string[] Extensoes = { ".png", ".bmp", ".jpg", ".jpeg", ".gif" };
        private const long LimiteBytes = 8 * 1024 * 1024;

        public static object Ler(string? caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return new { dados = (string?)null };

            string completo = Path.GetFullPath(Environment.ExpandEnvironmentVariables(caminho.Trim()));
            string ext = Path.GetExtension(completo).ToLowerInvariant();

            // só imagens, e só arquivos que existem e não são enormes: o canal não pode virar leitor de arquivo qualquer
            if (!Extensoes.Contains(ext) || !File.Exists(completo)) return new { dados = (string?)null };
            if (new FileInfo(completo).Length > LimiteBytes) return new { dados = (string?)null };

            string mime = ext switch { ".png" => "image/png", ".bmp" => "image/bmp", ".gif" => "image/gif", _ => "image/jpeg" };
            using var fs = new FileStream(completo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            return new { dados = $"data:{mime};base64,{Convert.ToBase64String(ms.ToArray())}" };
        }
    }
}