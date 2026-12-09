using Microsoft.Web.WebView2.Core;
using System.Diagnostics;

namespace OrionAutomator.Gerenciador
{
    /// <summary>Verifica se o WebView2 Runtime (Evergreen) esta instalado; sem ele a interface nao abre.</summary>
    internal static class WebView2Runtime
    {
        private const string UrlInstalador = "https://developer.microsoft.com/microsoft-edge/webview2/";

        public static bool Disponivel(out string detalhe)
        {
            try
            {
                detalhe = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return !string.IsNullOrWhiteSpace(detalhe);
            }
            catch (Exception ex)
            {
                detalhe = ex.Message;
                return false;
            }
        }

        public static void AvisarAusente(string detalhe)
        {
            var r = MessageBox.Show(
                "O Orion Automator precisa do Microsoft Edge WebView2 Runtime, que não foi encontrado neste computador.\n\n" +
                "Deseja abrir a página de download?\n\n" + detalhe,
                "Orion Automator", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (r != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(UrlInstalador) { UseShellExecute = true }); } catch { }
        }
    }
}
