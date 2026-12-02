namespace OrionAutomator.Servicos
{
    /// <summary>
    /// "Capturar Posição": minimiza a janela do Orion, escurece levemente a(s) tela(s) e mostra, colada no cursor,
    /// uma etiqueta com X/Y em TEMPO REAL enquanto o mouse se move. O próximo clique devolve o ponto (e NÃO chega ao
    /// programa que está embaixo). Esc cancela. Chamar sempre da thread da interface.
    /// </summary>
    public sealed class ServicoCaptura
    {
        private bool _ativa;
        public bool Capturando => _ativa;

        /// <summary>Devolve o ponto em coordenadas de tela (as mesmas do AutoIt) ou null se cancelado.</summary>
        public Task<Point?> CapturarAsync(Form janela)
        {
            var tcs = new TaskCompletionSource<Point?>();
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

        // ── Camada que cobre todos os monitores e recebe o clique ───────────
        private sealed class CamadaCaptura : Form
        {
            private readonly EtiquetaPosicao _etiqueta = new();
            private readonly System.Windows.Forms.Timer _relogio = new() { Interval = 15 };

            public Point? Resultado { get; private set; }

            public CamadaCaptura()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Bounds = SystemInformation.VirtualScreen;      // todos os monitores
                ShowInTaskbar = false;
                TopMost = true;
                BackColor = Color.Black;
                Opacity = 0.2;                                 // 0 nao recebe clique; 0.2 deixa ver a tela por baixo
                Cursor = Cursors.Cross;
                KeyPreview = true;

                MouseDown += (_, e) =>
                {
                    if (e.Button != MouseButtons.Left) return;
                    Resultado = Cursor.Position;
                    Close();
                };
                KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
                _relogio.Tick += (_, _) => _etiqueta.Seguir(Cursor.Position);   // sem depender de MouseMove
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                Activate();
                _etiqueta.Seguir(Cursor.Position);
                _etiqueta.Show();      // depois da camada: fica por cima, sem roubar o foco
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

        // ── Etiqueta "X: 123  Y: 456" que acompanha o cursor ────────────────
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
                    cp.ExStyle |= 0x08000000 | 0x80 | 0x20;   // NOACTIVATE | TOOLWINDOW | TRANSPARENT (cliques passam direto)
                    return cp;
                }
            }

            public void Seguir(Point p)
            {
                string txt = $"X: {p.X}   Y: {p.Y}\nClique para capturar  •  Esc cancela";
                if (txt != _ultimo) { _ultimo = txt; _texto.Text = txt; }

                var area = Screen.FromPoint(p).WorkingArea;
                int x = p.X + 20, y = p.Y + 24;
                if (x + Width > area.Right) x = p.X - 20 - Width;
                if (y + Height > area.Bottom) y = p.Y - 24 - Height;
                Location = new Point(x, y);
            }
        }
    }
}