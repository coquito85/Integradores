using Microsoft.Web.WebView2.Core;
using OrionAutomator.Servicos;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace OrionAutomator.Ponte
{
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class PonteCapturaImagem
    {
        private static bool _emCaptura;

        private readonly Form _janela;
        private readonly CoreWebView2 _core;

        public PonteCapturaImagem(Form janela, CoreWebView2 core)
        {
            _janela = janela;
            _core = core;
        }

        public string Capturar() => Capturar(false);

        public string CapturarComPonto() => Capturar(true);

        public void Iniciar() => Despachar(false);

        public void IniciarComPonto() => Despachar(true);

        private void Despachar(bool pedirPonto)
        {
            if (_emCaptura) { Publicar("{\"cancelado\":true}"); return; }
            _janela.BeginInvoke(new Action(() => Publicar(Capturar(pedirPonto))));
        }

        private void Publicar(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                string mensagem = JsonSerializer.Serialize(new { tipo = "orionCaptura", resultado = doc.RootElement });
                _core.PostWebMessageAsJson(mensagem);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or COMException) { }
        }

        private string Capturar(bool pedirPonto)
        {
            if (_emCaptura) return Json(new { cancelado = true });
            _emCaptura = true;

            var estado = _janela.WindowState;
            try
            {
                _janela.WindowState = FormWindowState.Minimized;
                Esperar(450);

                var area = SystemInformation.VirtualScreen;
                using var foto = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(foto))
                    g.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size);

                Rectangle selecao;
                using (var seletor = new SeletorRegiaoForm(foto, area))
                {
                    if (seletor.ShowDialog() != DialogResult.OK) return Json(new { cancelado = true });
                    selecao = seletor.Selecao;
                }

                using var recorte = foto.Clone(selecao, foto.PixelFormat);
                string caminho = Salvar(recorte);

                if (pedirPonto)
                {
                    using var marcador = new SeletorPontoForm(foto, area, selecao);
                    if (marcador.ShowDialog() == DialogResult.OK)
                    {
                        int dx = (int)Math.Round(marcador.Ponto.X - (selecao.X + selecao.Width / 2.0));
                        int dy = (int)Math.Round(marcador.Ponto.Y - (selecao.Y + selecao.Height / 2.0));
                        return Json(new { caminho, largura = selecao.Width, altura = selecao.Height, deslocX = dx, deslocY = dy });
                    }
                }
                return Json(new { caminho, largura = selecao.Width, altura = selecao.Height });
            }
            catch (Exception ex) { return Json(new { erro = ex.Message }); }
            finally
            {
                _janela.WindowState = estado == FormWindowState.Minimized ? FormWindowState.Normal : estado;
                _janela.Activate();
                _emCaptura = false;
            }
        }

        private static string Json(object o) => JsonSerializer.Serialize(o);

        private static void Esperar(int ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(10); }
        }

        private static string Salvar(Bitmap imagem)
        {
            string nome = $"template_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
            var pastas = new[]
            {
                @"C:\Capturas",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ServicoExecucao.StrPasteName, "Capturas")
            };

            Exception? ultimo = null;
            foreach (var pasta in pastas)
            {
                try
                {
                    Directory.CreateDirectory(pasta);
                    string caminho = Path.Combine(pasta, nome);
                    imagem.Save(caminho, ImageFormat.Png);
                    return caminho;
                }
                catch (Exception ex) { ultimo = ex; }
            }
            throw new IOException("Não foi possível gravar a captura: " + ultimo?.Message);
        }
    }
}