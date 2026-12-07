using ExecutorService.Acoes;
using ExecutorService.Model;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace OrionAutomator.Ponte
{
    /// <summary>
    /// Guarda as imagens dos cards (campo "imagem") DENTRO do .uax, em base64, e as recria no disco quando faltarem.
    /// Assim o fluxo continua funcionando se for aberto em outro PC ou se a pasta C:\Capturas for apagada.
    ///
    /// No XML, cada card com imagem ganha um valor extra, ao lado do caminho:
    ///     &lt;Valor nome="imagem"&gt;C:\Capturas\template_x.png&lt;/Valor&gt;
    ///     &lt;Valor nome="_imagemBase64"&gt;iVBORw0KGgo...&lt;/Valor&gt;
    /// O prefixo "_" segue o mesmo padrão de "_ignorado" e "_pausa": a página repassa sem mexer e o catálogo não conhece.
    ///
    /// Uso:
    ///   Salvar  → ImagensEmbutidas.EmbutirNoArquivo(caminho)   (depois de modelo.Salvar)
    ///   Abrir   → ImagensEmbutidas.Restaurar(modelo)           (depois de ModeloFluxo.Abrir)
    ///   Executar→ ImagensEmbutidas.Restaurar(modelo)           (ServicoExecucao.Iniciar, cobre também o agendador)
    /// </summary>
    public static class ImagensEmbutidas
    {
        public const string CampoImagem = "imagem";
        public const string CampoBytes = "_imagemBase64";
        private const long LimiteBytes = 8 * 1024 * 1024;

        private static bool Igual(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>Caminho fixo (sem {{variável}}) vira caminho completo; senão null.</summary>
        private static string? CaminhoCompleto(string? bruto)
        {
            if (string.IsNullOrWhiteSpace(bruto) || bruto.Contains("{{")) return null;
            try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(bruto.Trim())); }
            catch { return null; }
        }

        private static string? LerBase64(string? caminho)
        {
            string? completo = CaminhoCompleto(caminho);
            if (completo == null) return null;
            try
            {
                var fi = new FileInfo(completo);
                if (!fi.Exists || fi.Length == 0 || fi.Length > LimiteBytes) return null;
                using var fs = new FileStream(completo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var ms = new MemoryStream();
                fs.CopyTo(ms);
                return Convert.ToBase64String(ms.ToArray());
            }
            catch { return null; }
        }

        /// <summary>
        /// Salvar: lê cada imagem do disco e grava os bytes (base64) no .uax já salvo.
        /// Se o arquivo da imagem não existir mais, mantém os bytes que já estavam no fluxo.
        /// Se o campo "imagem" foi esvaziado (ou virou {{variável}}), remove os bytes que sobraram.
        /// </summary>
        /// <returns>Quantidade de imagens gravadas/atualizadas no arquivo.</returns>
        public static int EmbutirNoArquivo(string caminhoUax)
        {
            XDocument doc;
            try { doc = XDocument.Load(caminhoUax); }
            catch { return 0; }                                   // não é o XML do Orion: não mexe
            if (doc.Root == null || !Igual(doc.Root.Name.LocalName, "Fluxo")) return 0;

            int gravadas = 0;
            bool mudou = false;

            foreach (var no in doc.Root.Elements("No"))
            {
                var valores = no.Elements("Valor").ToList();
                var imagem = valores.FirstOrDefault(v => Igual((string?)v.Attribute("nome"), CampoImagem));
                var bytes = valores.FirstOrDefault(v => Igual((string?)v.Attribute("nome"), CampoBytes));
                if (imagem == null && bytes == null) continue;

                if (CaminhoCompleto(imagem?.Value) == null)       // sem caminho fixo: bytes antigos não servem mais
                {
                    if (bytes != null) { bytes.Remove(); mudou = true; }
                    continue;
                }

                string? b64 = LerBase64(imagem!.Value);
                if (b64 == null) continue;                        // arquivo sumiu: preserva os bytes já guardados

                if (bytes == null) no.Add(new XElement("Valor", new XAttribute("nome", CampoBytes), b64));
                else if (bytes.Value != b64) bytes.Value = b64;
                else continue;

                gravadas++;
                mudou = true;
            }

            if (!mudou) return 0;

            var cfg = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                NewLineChars = "\r\n",
                NewLineHandling = NewLineHandling.Replace,
                Encoding = new UTF8Encoding(true)                 // mesmo formato do arquivo original (UTF-8 com BOM, CRLF)
            };
            string tmp = caminhoUax + ".tmp";
            using (var w = XmlWriter.Create(tmp, cfg)) doc.Save(w);
            File.Move(tmp, caminhoUax, true);                     // troca atômica: nunca deixa o .uax pela metade
            return gravadas;
        }

        /// <summary>
        /// Abrir/Executar: para cada card com imagem cujo arquivo NÃO existe neste PC, recria o arquivo a partir dos bytes do fluxo.
        /// Só lê o modelo (não altera nada nele). Arquivos que já existem nunca são sobrescritos.
        /// </summary>
        public static (int Restauradas, List<string> Falhas) Restaurar(ModeloFluxo modelo)
        {
            int restauradas = 0;
            var falhas = new List<string>();

            foreach (var no in modelo.Nos)
            {
                string? b64 = no.Texto(CampoBytes);
                string? completo = CaminhoCompleto(no.Texto(CampoImagem));
                if (completo == null || string.IsNullOrWhiteSpace(b64)) continue;

                try
                {
                    if (File.Exists(completo)) continue;

                    byte[] dados = Convert.FromBase64String(b64.Trim());
                    string? pasta = Path.GetDirectoryName(completo);
                    if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);
                    File.WriteAllBytes(completo, dados);
                    restauradas++;
                }
                catch (Exception ex)
                {
                    falhas.Add($"Não foi possível recriar a imagem '{completo}': {ex.Message}");
                }
            }
            return (restauradas, falhas);
        }
    }
}