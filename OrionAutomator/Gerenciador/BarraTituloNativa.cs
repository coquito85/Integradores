using System.Runtime.InteropServices;

namespace OrionAutomator.Gerenciador
{
    /// <summary>
    /// Pinta a barra de titulo nativa do Windows 11 com as cores do tema (equivalente ao antigo Desenho.BarraTitulo).
    /// Em versoes sem suporte as chamadas apenas falham em silencio e a barra fica no padrao do sistema.
    /// </summary>
    internal static class BarraTituloNativa
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

        public static void Aplicar(IntPtr hwnd, bool escuro, Color fundo, Color texto, Color borda)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int dark = escuro ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

                int cFundo = ColorRef(fundo), cTexto = ColorRef(texto), cBorda = ColorRef(borda);
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref cFundo, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref cTexto, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref cBorda, sizeof(int));
            }
            catch { /* sistema sem DWM/Win11: mantem a barra padrao */ }
        }

        // COLORREF = 0x00BBGGRR
        private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
    }
}
