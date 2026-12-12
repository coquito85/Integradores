using OrionAutomator.Servicos;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace OrionAutomator.Ponte
{
    /// <summary>
    /// Pasta de logs na tela Conta. A página só escolhe entre alvos fixos; nunca envia caminho.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class PonteLogs
    {
        public string Info()
        {
            try
            {
                string? ultimo = ArquivoLogExecucao.ArquivoAtual ?? ArquivoLogExecucao.UltimoArquivo;
                return Json(new
                {
                    pasta = ArquivoLogExecucao.Pasta,
                    execucao = ArquivoLogExecucao.PastaExecucao,
                    diagnostico = ArquivoLogExecucao.PastaDiagnostico,
                    ultimo,
                    ultimoExiste = ultimo != null && File.Exists(ultimo)
                });
            }
            catch (Exception ex) { return Json(new { erro = ex.Message }); }
        }

        public string Abrir(string alvo)
        {
            try
            {
                switch ((alvo ?? "").Trim().ToLowerInvariant())
                {
                    case "raiz": AbrirPasta(ArquivoLogExecucao.Pasta); break;
                    case "execucao": AbrirPasta(ArquivoLogExecucao.PastaExecucao); break;
                    case "diagnostico": AbrirPasta(ArquivoLogExecucao.PastaDiagnostico); break;
                    case "capturas": AbrirPasta(ArquivoLogExecucao.PastaCapturas); break;
                    case "ultimo":
                        {
                            string? arq = ArquivoLogExecucao.ArquivoAtual ?? ArquivoLogExecucao.UltimoArquivo;
                            if (arq == null || !File.Exists(arq)) return Json(new { erro = "Ainda não há log de execução." });
                            SelecionarArquivo(arq);
                            break;
                        }
                    default: return Json(new { erro = "Destino de log inválido." });
                }
                return Json(new { ok = true });
            }
            catch (Exception ex) { return Json(new { erro = "Não foi possível abrir a pasta: " + ex.Message }); }
        }

        public string AbrirDoFluxo(string nome, string inicio)
        {
            try
            {
                string? arq = ArquivoLogExecucao.LocalizarDoFluxo(nome, Quando(inicio));
                if (arq == null) return Json(new { erro = $"Não há log gravado para \"{nome}\"." });
                SelecionarArquivo(arq);
                return Json(new { ok = true });
            }
            catch (Exception ex) { return Json(new { erro = "Não foi possível abrir o log: " + ex.Message }); }
        }

        public string ApagarDoFluxo(string nome, string inicio)
        {
            try
            {
                string? arq = ArquivoLogExecucao.LocalizarDoFluxo(nome, Quando(inicio));
                if (arq == null) return Json(new { erro = $"Não há log gravado para \"{nome}\"." });
                return ArquivoLogExecucao.ApagarArquivo(arq, out var motivo)
                    ? Json(new { ok = true, arquivo = Path.GetFileName(arq) })
                    : Json(new { erro = "Não foi possível apagar o log: " + motivo });
            }
            catch (Exception ex) { return Json(new { erro = "Não foi possível apagar o log: " + ex.Message }); }
        }

        /// <summary>alvo: "execucao" | "diagnostico" | "tudo".</summary>
        public string Limpar(string alvo)
        {
            try
            {
                int total = (alvo ?? "").Trim().ToLowerInvariant() switch
                {
                    "execucao" => ArquivoLogExecucao.LimparExecucoes(),
                    "diagnostico" => ArquivoLogExecucao.LimparDiagnostico(),
                    "capturas" => ArquivoLogExecucao.LimparCapturas(),
                    "tudo" => ArquivoLogExecucao.LimparExecucoes() + ArquivoLogExecucao.LimparDiagnostico() + ArquivoLogExecucao.LimparCapturas(),
                    _ => -1
                };
                return total < 0 ? Json(new { erro = "Destino de log inválido." }) : Json(new { ok = true, total });
            }
            catch (Exception ex) { return Json(new { erro = "Não foi possível limpar os logs: " + ex.Message }); }
        }

        private static DateTime? Quando(string? inicio) =>
            DateTime.TryParse(inicio, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var d)
                ? d.ToLocalTime() : null;

        private static void SelecionarArquivo(string arquivo) =>
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{arquivo}\"") { UseShellExecute = true });

        private static void AbrirPasta(string pasta)
        {
            Directory.CreateDirectory(pasta);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{pasta}\"") { UseShellExecute = true });
        }

        private static string Json(object o) => JsonSerializer.Serialize(o);
    }
}