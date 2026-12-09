using Microsoft.Web.WebView2.Core;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Web;

namespace OrionAutomator.Servicos
{
    public sealed class ServicoCaptura
    {
        private bool _ativa;
        public bool Capturando => _ativa;

        public Task<System.Drawing.Point?> CapturarAsync(Form janela)
        {
            var tcs = new TaskCompletionSource<System.Drawing.Point?>();
            if (_ativa) { tcs.SetResult(null); return tcs.Task; }

            _ativa = true;
            var estadoAnterior = janela.WindowState;
            janela.WindowState = FormWindowState.Minimized;

            var camada = new CamadaCaptura();
            camada.FormClosed += (_, _) =>
            {
                _ativa = false;
                janela.WindowState = estadoAnterior == FormWindowState.Minimized ? FormWindowState.Normal : estadoAnterior;
                janela.Activate();
                tcs.TrySetResult(camada.Resultado);
            };
            camada.Show();
            return tcs.Task;
        }

        private sealed class CamadaCaptura : Form
        {
            private readonly EtiquetaPosicao _etiqueta = new();
            private readonly System.Windows.Forms.Timer _relogio = new() { Interval = 15 };

            public System.Drawing.Point? Resultado { get; private set; }

            public CamadaCaptura()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Bounds = SystemInformation.VirtualScreen;
                ShowInTaskbar = false;
                TopMost = true;
                BackColor = Color.Black;
                Opacity = 0.2;
                Cursor = Cursors.Cross;
                KeyPreview = true;

                MouseDown += (_, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    Resultado = Cursor.Position;
                    Close();
                };
                KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
                _relogio.Tick += (_, _) => _etiqueta.Seguir(Cursor.Position);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                Activate();
                _etiqueta.Seguir(Cursor.Position);
                _etiqueta.Show();
                _relogio.Start();
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                _relogio.Stop();
                _relogio.Dispose();
                _etiqueta.Close();
                base.OnFormClosed(e);
            }
        }

        private sealed class EtiquetaPosicao : Form
        {
            private readonly Label _texto = new()
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(0, 255, 65),
                BackColor = Color.Black,
                Font = new Font("Consolas", 12f, FontStyle.Bold),
                Padding = new Padding(10, 6, 10, 6)
            };
            private string _ultimo = "";

            public EtiquetaPosicao()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                TopMost = true;
                BackColor = Color.Black;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Controls.Add(_texto);
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000 | 0x80 | 0x20;
                    return cp;
                }
            }

            public void Seguir(System.Drawing.Point p)
            {
                string txt = $"X: {p.X}   Y: {p.Y}\nClique para capturar  •  Esc cancela";
                if (txt != _ultimo) { _ultimo = txt; _texto.Text = txt; }

                var area = Screen.FromPoint(p).WorkingArea;
                int x = p.X + 20, y = p.Y + 24;
                if (x + Width > area.Right) x = p.X - 20 - Width;
                if (y + Height > area.Bottom) y = p.Y - 24 - Height;
                Location = new System.Drawing.Point(x, y);
            }
        }
    }

    internal static class FocoSeletor
    {
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        private const int VkEscape = 0x1B;

        public static void Ligar(Form f, Action cancelar)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 25 };
            bool soltou = false;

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

    internal abstract class SeletorTelaCheia : Form
    {
        private const int WM_DPICHANGED = 0x02E0;
        private const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        private bool _cobrindo;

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

        protected System.Drawing.Point MouseNaFoto() => new(Cursor.Position.X - Area.X, Cursor.Position.Y - Area.Y);

        private void Cobrir()
        {
            if (_cobrindo) return;
            _cobrindo = true;
            try { SetWindowPos(Handle, HWND_TOPMOST, Area.X, Area.Y, Area.Width, Area.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW); }
            finally { _cobrindo = false; }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Cobrir(); }
        protected override void OnShown(EventArgs e) { Cobrir(); base.OnShown(e); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED) { m.Result = IntPtr.Zero; Cobrir(); return; }
            base.WndProc(ref m);
        }
    }

    internal sealed class SeletorRegiaoForm : SeletorTelaCheia
    {
        private static readonly Color Destaque = Color.FromArgb(29, 158, 117);
        private readonly Bitmap _foto;
        private System.Drawing.Point _ini, _fim;
        private bool _arrastando;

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
            if (r.Width < 8 || r.Height < 8) { Invalidate(); return; }
            Selecao = r;
            DialogResult = DialogResult.OK;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            base.OnKeyDown(e);
        }
    }

    internal sealed class SeletorPontoForm : SeletorTelaCheia
    {
        private static readonly Color Alvo = Color.FromArgb(235, 40, 40);
        private readonly Bitmap _foto;
        private readonly Rectangle _recorte;
        private System.Drawing.Point _mouse;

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
            try { Desenhar(e.Graphics); }
            catch (Exception ex) when (ex is ExternalException or OutOfMemoryException or ArgumentException or InvalidOperationException) { }
        }

        private void Desenhar(Graphics g)
        {
            g.DrawImageUnscaled(_foto, 0, 0);

            var estado = g.Save();
            using (var veu = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
            {
                g.SetClip(_recorte, CombineMode.Exclude);
                g.FillRectangle(veu, ClientRectangle);
            }
            g.Restore(estado);

            using (var caneta = new Pen(Alvo, 2)) g.DrawRectangle(caneta, _recorte);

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

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var antes = _mouse;
            _mouse = MouseNaFoto();
            if (_mouse == antes) return;

            int cx = _recorte.X + _recorte.Width / 2, cy = _recorte.Y + _recorte.Height / 2;
            int esq = Math.Min(cx, Math.Min(antes.X, _mouse.X)) - 24;
            int topo = Math.Min(cy, Math.Min(antes.Y, _mouse.Y)) - 24;
            int dir = Math.Max(cx, Math.Max(antes.X, _mouse.X)) + 24;
            int baixo = Math.Max(cy, Math.Max(antes.Y, _mouse.Y)) + 24;

            Invalidate(Rectangle.FromLTRB(esq, topo, dir, baixo));
            Invalidate(new Rectangle(0, 0, Width, 80));
        }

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

                    var bytes = File.ReadAllBytes(caminho);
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