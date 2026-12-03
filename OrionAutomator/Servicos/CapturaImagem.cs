using Microsoft.Web.WebView2.Core;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Web;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Captura de imagem para os cards "Localizar/Clicar/Aguardar imagem": o botão de captura do painel de propriedades chama
    /// window.chrome.webview.hostObjects.orionCaptura.Capturar(). O Orion minimiza, congela a tela, o usuário arrasta o retângulo
    /// e o recorte é gravado em C:\Capturas\template_AAAAMMDD_HHMMSS_fff.png (como no UIAutomator). Devolve JSON:
    /// { caminho, largura, altura } | { cancelado: true } | { erro: "..." }.
    /// Registro (ShellForm.IniciarWebAsync):  core.AddHostObjectToScript("orionCaptura", new PonteCapturaImagem(this));
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class PonteCapturaImagem
    {
        private readonly Form _janela;
        public PonteCapturaImagem(Form janela) => _janela = janela;

        /// <summary>Chamado pelo WebView2 na thread da interface, então pode abrir o seletor em tela cheia.</summary>
        public string Capturar()
        {
            var estado = _janela.WindowState;
            try
            {
                _janela.WindowState = FormWindowState.Minimized;
                Esperar(450);   // dá tempo da animação de minimizar terminar antes de fotografar a tela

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
                return Json(new { caminho, largura = selecao.Width, altura = selecao.Height });
            }
            catch (Exception ex) { return Json(new { erro = ex.Message }); }
            finally
            {
                _janela.WindowState = estado == FormWindowState.Minimized ? FormWindowState.Normal : estado;
                _janela.Activate();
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
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrionAutomator", "Capturas")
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
                catch (Exception ex) { ultimo = ex; }   // sem permissão em C:\ → tenta a pasta do usuário
            }
            throw new IOException("Não foi possível gravar a captura: " + ultimo?.Message);
        }
    }

    /// <summary>Tela cheia congelada: o usuário arrasta o retângulo da imagem. Esc ou botão direito cancela.</summary>
    internal sealed class SeletorRegiaoForm : Form
    {
        private static readonly Color Destaque = Color.FromArgb(29, 158, 117);   // verde do tema
        private readonly Bitmap _foto;
        private System.Drawing.Point _ini, _fim;
        private bool _arrastando;

        /// <summary>Retângulo escolhido, em coordenadas da foto (0,0 = canto da tela virtual).</summary>
        public Rectangle Selecao { get; private set; }

        public SeletorRegiaoForm(Bitmap foto, Rectangle area)
        {
            _foto = foto;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = area;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
        }

        private Rectangle Retangulo() => Rectangle.FromLTRB(
            Math.Min(_ini.X, _fim.X), Math.Min(_ini.Y, _fim.Y), Math.Max(_ini.X, _fim.X), Math.Max(_ini.Y, _fim.Y));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImageUnscaled(_foto, 0, 0);

            using var veu = new SolidBrush(Color.FromArgb(130, 0, 0, 0));
            var r = Retangulo();
            bool tem = _arrastando && r.Width > 0 && r.Height > 0;

            if (tem) g.SetClip(r, CombineMode.Exclude);
            g.FillRectangle(veu, ClientRectangle);
            g.ResetClip();

            using var fonte = new Font("Segoe UI", 10f, FontStyle.Bold);
            if (tem)
            {
                using var caneta = new Pen(Destaque, 2);
                g.DrawRectangle(caneta, r);

                string medida = $"{r.Width} × {r.Height}";
                var tam = g.MeasureString(medida, fonte);
                var caixa = new RectangleF(r.X, Math.Max(0, r.Y - tam.Height - 6), tam.Width + 12, tam.Height + 4);
                using var fundo = new SolidBrush(Destaque);
                g.FillRectangle(fundo, caixa);
                g.DrawString(medida, fonte, Brushes.White, caixa.X + 6, caixa.Y + 2);
            }
            else
            {
                const string dica = "Arraste para selecionar a imagem  ·  Esc cancela";
                var tam = g.MeasureString(dica, fonte);
                var caixa = new RectangleF((Width - tam.Width) / 2 - 12, 24, tam.Width + 24, tam.Height + 12);
                using var fundo = new SolidBrush(Color.FromArgb(220, 15, 15, 15));
                g.FillRectangle(fundo, caixa);
                g.DrawString(dica, fonte, Brushes.White, caixa.X + 12, caixa.Y + 6);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (e.Button != MouseButtons.Left) return;
            _arrastando = true; _ini = _fim = e.Location; Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_arrastando) return;
            _fim = e.Location; Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!_arrastando || e.Button != MouseButtons.Left) return;
            _arrastando = false;
            _fim = e.Location;
            var r = Rectangle.Intersect(Retangulo(), new Rectangle(0, 0, _foto.Width, _foto.Height));
            if (r.Width < 8 || r.Height < 8) { Invalidate(); return; }   // clique solto/arrasto minúsculo: tenta de novo
            Selecao = r;
            DialogResult = DialogResult.OK;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            base.OnKeyDown(e);
        }
    }

    /// <summary>
    /// Pré-visualização de imagens no painel de propriedades SEM canal da ponte: o WebView2 atende
    /// https://previa.orion/?p=CAMINHO lendo o arquivo (só imagens, até 20 MB). Exige "https://previa.orion" no img-src da CSP do index.html.
    /// </summary>
    public static class PreviaImagemWeb
    {
        public const string Host = "previa.orion";
        private static readonly Dictionary<string, string> Tipos = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png", [".bmp"] = "image/bmp", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".gif"] = "image/gif"
        };
        private const long LimiteBytes = 20 * 1024 * 1024;

        public static void Ligar(CoreWebView2 core)
        {
            core.AddWebResourceRequestedFilter($"https://{Host}/*", CoreWebView2WebResourceContext.Image);
            core.WebResourceRequested += (_, ev) =>
            {
                try
                {
                    string? pedido = HttpUtility.ParseQueryString(new Uri(ev.Request.Uri).Query)["p"];
                    string? caminho = Resolver(pedido);
                    if (caminho == null) { ev.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store"); return; }

                    var bytes = File.ReadAllBytes(caminho);   // lê tudo: não trava o arquivo para o executor
                    ev.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK",
                        $"Content-Type: {Tipos[Path.GetExtension(caminho)]}\r\nCache-Control: no-store");
                }
                catch { ev.Response = core.Environment.CreateWebResourceResponse(new MemoryStream(), 404, "Not Found", "Cache-Control: no-store"); }
            };
        }

        private static string? Resolver(string? pedido)
        {
            if (string.IsNullOrWhiteSpace(pedido)) return null;
            string completo = Path.GetFullPath(Environment.ExpandEnvironmentVariables(pedido.Trim()));
            if (!Tipos.ContainsKey(Path.GetExtension(completo)) || !File.Exists(completo)) return null;
            return new FileInfo(completo).Length > LimiteBytes ? null : completo;
        }
    }
}
