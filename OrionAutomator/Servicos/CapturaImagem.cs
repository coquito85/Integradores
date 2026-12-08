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

        /// <summary>Só recorta a imagem (cards Localizar/Aguardar/Sumir/Existe).</summary>
        public string Capturar() => Capturar(false);

        /// <summary>
        /// Recorta a imagem e, numa segunda camada, deixa clicar o PONTO DE REFERÊNCIA (onde o Orion deve clicar).
        /// Devolve também deslocX/deslocY em relação ao centro da imagem. Esc/botão direito na 2ª camada = só a imagem.
        /// </summary>
        public string CapturarComPonto() => Capturar(true);

        /// <summary>Chamado pelo WebView2 na thread da interface, então pode abrir o seletor em tela cheia.</summary>
        private string Capturar(bool pedirPonto)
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

                if (pedirPonto)
                {
                    using var marcador = new SeletorPontoForm(foto, area, selecao);
                    if (marcador.ShowDialog() == DialogResult.OK)
                    {
                        // o executor clica em (centro da imagem achada + deslocamento): guarda a distância do ponto ao centro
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

    /// <summary>
    /// Garante que o Esc funcione desde o primeiro instante: o seletor abre com o Orion minimizado e o foco do teclado
    /// continua na janela de trás, então KeyDown não chega. Aqui o foco é forçado e, por garantia, o Esc é lido direto do teclado.
    /// </summary>
    internal static class FocoSeletor
    {
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        private const int VkEscape = 0x1B;

        public static void Ligar(Form f, Action cancelar)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 25 };
            bool soltou = false;   // ignora um Esc que ainda estivesse pressionado quando o seletor abriu

            f.Shown += (_, _) => { f.Activate(); f.Focus(); SetForegroundWindow(f.Handle); timer.Start(); };
            timer.Tick += (_, _) =>
            {
                bool apertado = (GetAsyncKeyState(VkEscape) & 0x8000) != 0;
                if (!apertado) soltou = true;
                else if (soltou) { timer.Stop(); cancelar(); }
            };
            f.FormClosed += (_, _) => { timer.Stop(); timer.Dispose(); };
        }
    }

    /// <summary>
    /// Base das camadas em tela cheia (todos os monitores). Com monitores de escalas diferentes (PerMonitorV2) o Windows manda
    /// WM_DPICHANGED assim que a janela abre e o WinForms REDIMENSIONA o formulário: ele deixa de cobrir a tela virtual, o arrasto
    /// sai da janela e a captura "fecha"/não termina. Aqui o aviso é ignorado, a área é reaplicada em pixels físicos
    /// e o mouse é lido de Cursor.Position (tela), sem depender da escala do formulário.
    /// </summary>
    internal abstract class SeletorTelaCheia : Form
    {
        private const int WM_DPICHANGED = 0x02E0;
        private const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>Tela virtual (todos os monitores) em pixels físicos; (0,0) da foto = Area.Location.</summary>
        protected Rectangle Area { get; }

        protected SeletorTelaCheia(Rectangle area)
        {
            Area = area;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = area;
            TopMost = true;
            ShowInTaskbar = false;
        }

        /// <summary>Posição do mouse em coordenadas da foto.</summary>
        protected System.Drawing.Point MouseNaFoto() => new(Cursor.Position.X - Area.X, Cursor.Position.Y - Area.Y);

        private void Cobrir() => SetWindowPos(Handle, HWND_TOPMOST, Area.X, Area.Y, Area.Width, Area.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Cobrir(); }
        protected override void OnShown(EventArgs e) { Cobrir(); base.OnShown(e); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED) { m.Result = IntPtr.Zero; Cobrir(); return; }   // não deixa o WinForms encolher/ampliar a camada
            base.WndProc(ref m);
        }
    }

    /// <summary>Tela cheia congelada: o usuário arrasta o retângulo da imagem. Esc ou botão direito cancela.</summary>
    internal sealed class SeletorRegiaoForm : SeletorTelaCheia
    {
        private static readonly Color Destaque = Color.FromArgb(29, 158, 117);   // verde do tema
        private readonly Bitmap _foto;
        private System.Drawing.Point _ini, _fim;
        private bool _arrastando;

        /// <summary>Retângulo escolhido, em coordenadas da foto (0,0 = canto da tela virtual).</summary>
        public Rectangle Selecao { get; private set; }

        public SeletorRegiaoForm(Bitmap foto, Rectangle area) : base(area)
        {
            _foto = foto;
            DoubleBuffered = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
            FocoSeletor.Ligar(this, () => DialogResult = DialogResult.Cancel);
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
            _arrastando = true; _ini = _fim = MouseNaFoto(); Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_arrastando) return;
            _fim = MouseNaFoto(); Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!_arrastando || e.Button != MouseButtons.Left) return;
            _arrastando = false;
            _fim = MouseNaFoto();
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
    /// 2ª camada da captura (cards que clicam): a tela continua congelada, o recorte fica destacado e o usuário clica no ponto
    /// de referência (pode ser dentro ou ao lado da imagem). Esc ou botão direito = sem ponto, só a imagem capturada.
    /// </summary>
    internal sealed class SeletorPontoForm : SeletorTelaCheia
    {
        private static readonly Color Destaque = Color.FromArgb(29, 158, 117);
        private static readonly Color Alvo = Color.FromArgb(235, 40, 40);
        private readonly Bitmap _foto;
        private readonly Rectangle _recorte;
        private System.Drawing.Point _mouse;

        /// <summary>Ponto clicado, em coordenadas da foto (mesma base de Selecao).</summary>
        public System.Drawing.Point Ponto { get; private set; }

        public SeletorPontoForm(Bitmap foto, Rectangle area, Rectangle recorte) : base(area)
        {
            _foto = foto; _recorte = recorte;
            DoubleBuffered = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
            _mouse = new System.Drawing.Point(recorte.X + recorte.Width / 2, recorte.Y + recorte.Height / 2);
            FocoSeletor.Ligar(this, () => DialogResult = DialogResult.Cancel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImageUnscaled(_foto, 0, 0);

            using (var veu = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
            {
                g.SetClip(_recorte, CombineMode.Exclude);
                g.FillRectangle(veu, ClientRectangle);
                g.ResetClip();
            }

            using (var caneta = new Pen(Alvo, 2)) g.DrawRectangle(caneta, _recorte);

            // centro da imagem (referência do deslocamento) e mira no mouse
            int cx = _recorte.X + _recorte.Width / 2, cy = _recorte.Y + _recorte.Height / 2;
            using (var fina = new Pen(Color.FromArgb(200, 255, 255, 255), 1) { DashStyle = DashStyle.Dot })
            {
                g.DrawLine(fina, cx - 6, cy, cx + 6, cy);
                g.DrawLine(fina, cx, cy - 6, cx, cy + 6);
                g.DrawLine(fina, cx, cy, _mouse.X, _mouse.Y);
            }
            using (var mira = new Pen(Alvo, 2))
            {
                g.DrawEllipse(mira, _mouse.X - 8, _mouse.Y - 8, 16, 16);
                g.DrawLine(mira, _mouse.X - 14, _mouse.Y, _mouse.X + 14, _mouse.Y);
                g.DrawLine(mira, _mouse.X, _mouse.Y - 14, _mouse.X, _mouse.Y + 14);
            }

            using var fonte = new Font("Segoe UI", 10f, FontStyle.Bold);
            string rotulo = $"Clique no ponto de ação  ·  X {_mouse.X - cx:+0;-0;0}, Y {_mouse.Y - cy:+0;-0;0} do centro  ·  Esc = só a imagem";
            var tam = g.MeasureString(rotulo, fonte);
            var caixa = new RectangleF(Math.Max(8, (Width - tam.Width) / 2 - 12), 24, tam.Width + 24, tam.Height + 12);
            using var fundo = new SolidBrush(Color.FromArgb(225, 15, 15, 15));
            g.FillRectangle(fundo, caixa);
            g.DrawString(rotulo, fonte, Brushes.White, caixa.X + 12, caixa.Y + 6);
        }

        protected override void OnMouseMove(MouseEventArgs e) { _mouse = MouseNaFoto(); Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (e.Button != MouseButtons.Left) return;
            Ponto = MouseNaFoto();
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
            [".png"] = "image/png",
            [".bmp"] = "image/bmp",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".gif"] = "image/gif"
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