using OpenCvSharp;
using OpenCvSharp.Extensions;
using Sdcb.PaddleInference;
using Sdcb.PaddleOCR;
using Sdcb.PaddleOCR.Models.Local;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ExecutorService.Acoes
{
    /// <summary>Um trecho de texto lido pelo OCR. Caixa em coordenadas de TELA (ou da imagem, quando a origem é um arquivo).</summary>
    public sealed record TextoOcr(string Texto, double Confianca, System.Drawing.Rectangle Caixa)
    {
        public System.Drawing.Point Centro => new(Caixa.X + Caixa.Width / 2, Caixa.Y + Caixa.Height / 2);
    }

    /// <summary>
    /// Visão computacional do Orion: localizar imagem (OpenCV template matching) e ler texto (PaddleOCR).
    /// Portado do ScreenVision do UIAutomator, mantendo a lógica já calibrada de busca (rápida + passada tolerante).
    /// Tudo aqui é síncrono e bloqueante: o VisaoExecutor chama dentro de Task.Run.
    /// Pacotes NuGet: OpenCvSharp4, OpenCvSharp4.Extensions, OpenCvSharp4.runtime.win, Sdcb.PaddleOCR, Sdcb.PaddleInference,
    /// Sdcb.PaddleInference.runtime.win64.mkl, Sdcb.PaddleOCR.Models.Local.
    /// </summary>
    public static class VisaoTela
    {
        // ── Parâmetros do template matching (os mesmos do projeto antigo) ───
        private static readonly double[] Escalas = { 1.00, 0.95, 0.90, 0.85, 0.80, 0.75, 0.70, 0.65, 0.60 };
        private static readonly double[] EscalaRapida = { 1.00 };
        private static readonly double[] EscalasCinza = { 1.00, 0.95, 0.90, 0.85, 0.80 };
        private const double SaidaAntecipada = 0.97;
        private const int AreaMinCinza = 6000;
        private const int TolBorda = 25, FolgaBorda = 2, LadoMinBorda = 16, AreaMinBorda = 600;
        private const int IntervaloMs = 300;

        // ── Parâmetros do OCR ───────────────────────────────────────────────
        // Imagem pequena (região): 1 passada em escala 1.0 — mais precisa. Imagem grande (tela cheia): 2x2 seções a 0.6 — como antes.
        private const long AreaMaxPassadaUnica = 700_000;
        private const double EscalaOcrSecoes = 0.6;

        private static PaddleOcrAll? _ocr;
        private static readonly object _trava = new();

        private static PaddleOcrAll Ocr()
        {
            if (_ocr != null) return _ocr;
            lock (_trava)
            {
                _ocr ??= new PaddleOcrAll(LocalFullModels.ChineseV5, PaddleDevice.Mkldnn())
                {
                    AllowRotateDetection = false,
                    Enable180Classification = false,
                };
            }
            return _ocr;
        }

        // ══ IMAGEM ═════════════════════════════════════════════════════════

        /// <summary>
        /// Procura o modelo na tela (ou numa imagem salva). Devolve o CENTRO em coordenadas de tela, ou null.
        /// soRapido = só a busca rápida (escala 100% em cor), sem a passada tolerante final: usado para "sumir".
        /// Com origemEstatica, as coordenadas são relativas à imagem de origem.
        /// </summary>
        public static System.Drawing.Point? LocalizarImagem(string caminhoModelo, double confianca, int timeoutMs,
            System.Drawing.Rectangle? regiao, string? origemEstatica, CancellationToken ct, Action<string>? log = null, bool soRapido = false)
        {
            if (string.IsNullOrWhiteSpace(caminhoModelo)) throw new ArgumentException("Caminho da imagem vazio.");
            if (!File.Exists(caminhoModelo)) throw new FileNotFoundException("Imagem não encontrada.", caminhoModelo);

            string nome = Path.GetFileName(caminhoModelo);
            using var cheio = Cv2.ImRead(caminhoModelo, ImreadModes.Color);
            if (cheio.Empty()) throw new Exception($"Não foi possível carregar a imagem: {caminhoModelo}");

            // Remove a margem uniforme; dx/dy compensam o centro para o clique continuar no centro do ORIGINAL.
            using var modelo = AparaBordaUniforme(cheio, out int dx, out int dy);
            if (modelo.Width != cheio.Width || modelo.Height != cheio.Height)
                log?.Invoke($"   ✂ [{nome}] borda uniforme removida: {cheio.Width}x{cheio.Height} → {modelo.Width}x{modelo.Height}");

            System.Drawing.Point Ajusta(System.Drawing.Point p, double e) =>
                new(p.X + (int)Math.Round(dx * e), p.Y + (int)Math.Round(dy * e));

            using Mat? cinza = modelo.Width * modelo.Height >= AreaMinCinza ? ParaCinza(modelo) : null;

            // Origem estática: uma única passada tolerante, sem timeout.
            if (!string.IsNullOrWhiteSpace(origemEstatica))
            {
                if (!File.Exists(origemEstatica)) throw new FileNotFoundException("Imagem de origem não encontrada.", origemEstatica);
                using var src = Cv2.ImRead(origemEstatica, ImreadModes.Color);
                if (src.Empty()) throw new Exception($"Não foi possível carregar a imagem de origem: {origemEstatica}");

                var r = CasarTolerante(src, modelo, cinza, confianca);
                log?.Invoke($"   📊 [{nome}] melhor escala {r.Escala:P0}: confiança {r.Nota:P1} (exigido {confianca:P0}, modo {r.Modo}) — imagem de origem");
                return r.Nota >= confianca ? Ajusta(r.Centro, r.Escala) : null;
            }

            int offX = regiao?.X ?? 0, offY = regiao?.Y ?? 0;

            // Fase 1: busca rápida repetida durante todo o timeout.
            var limite = timeoutMs > 0 ? DateTime.UtcNow.AddMilliseconds(timeoutMs) : DateTime.UtcNow;
            double melhorRapida = 0;
            int tentativa = 0;
            do
            {
                if (ct.IsCancellationRequested) return null;
                tentativa++;
                var sw = System.Diagnostics.Stopwatch.StartNew();

                using var tela = CapturarMat(regiao);
                var rapida = CasarMelhorEscala(tela, modelo, EscalaRapida);
                melhorRapida = Math.Max(melhorRapida, rapida.Nota);
                log?.Invoke($"   📊 [{nome}] tentativa {tentativa}: confiança {rapida.Nota:P1} (melhor {melhorRapida:P1}, exigido {confianca:P0}) — {sw.ElapsedMilliseconds}ms");

                if (rapida.Nota >= confianca)
                {
                    var a = Ajusta(rapida.Centro, 1.0);
                    return new System.Drawing.Point(offX + a.X, offY + a.Y);
                }

                if (timeoutMs > 0 && ct.WaitHandle.WaitOne(IntervaloMs) && ct.IsCancellationRequested) return null;
            }
            while (timeoutMs > 0 && DateTime.UtcNow < limite);

            if (ct.IsCancellationRequested || soRapido) return null;

            // Fase 2: UMA passada tolerante no fim (várias escalas + cinza) — cobre diferença de DPI/antialiasing.
            using (var tela = CapturarMat(regiao))
            {
                var t = CasarTolerante(tela, modelo, cinza, confianca);
                log?.Invoke($"   📊 [{nome}] passada tolerante: escala {t.Escala:P0} → confiança {t.Nota:P1} (exigido {confianca:P0}, modo {t.Modo})");
                if (t.Nota >= confianca)
                {
                    var a = Ajusta(t.Centro, t.Escala);
                    return new System.Drawing.Point(offX + a.X, offY + a.Y);
                }
            }
            return null;
        }

        /// <summary>Espera a imagem SUMIR. true = sumiu; false = ainda está na tela ao fim do timeout.</summary>
        public static bool AguardarSumir(string caminhoModelo, double confianca, int timeoutMs,
            System.Drawing.Rectangle? regiao, CancellationToken ct, Action<string>? log = null)
        {
            var limite = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMs));
            do
            {
                ct.ThrowIfCancellationRequested();
                if (LocalizarImagem(caminhoModelo, confianca, 0, regiao, null, ct, null, soRapido: true) == null) return true;
                log?.Invoke("   ⏳ imagem ainda na tela...");
                if (ct.WaitHandle.WaitOne(IntervaloMs)) ct.ThrowIfCancellationRequested();
            }
            while (DateTime.UtcNow < limite);
            return false;
        }

        // ══ OCR ════════════════════════════════════════════════════════════

        /// <summary>Lê todos os textos da região da tela (ou da imagem de origem), já em ordem de leitura.</summary>
        public static List<TextoOcr> LerTextos(System.Drawing.Rectangle? regiao, string? origemEstatica, double confMin, CancellationToken ct)
        {
            bool estatica = !string.IsNullOrWhiteSpace(origemEstatica);
            if (estatica && !File.Exists(origemEstatica)) throw new FileNotFoundException("Imagem de origem não encontrada.", origemEstatica);

            using Mat src = estatica ? Cv2.ImRead(origemEstatica!, ImreadModes.Color) : CapturarMat(regiao);
            if (src.Empty()) throw new Exception("Imagem vazia ou inválida para o OCR.");

            int baseX = estatica ? 0 : regiao?.X ?? 0, baseY = estatica ? 0 : regiao?.Y ?? 0;
            var achados = new List<TextoOcr>();

            void Rodar(Mat parte, int offX, int offY, double escala)
            {
                using var uso = new Mat();
                if (escala == 1.0) parte.CopyTo(uso);
                else Cv2.Resize(parte, uso, new OpenCvSharp.Size(), escala, escala, InterpolationFlags.Area);

                PaddleOcrResult res = Ocr().Run(uso);
                foreach (PaddleOcrResultRegion r in res.Regions)
                {
                    string t = r.Text?.Trim() ?? "";
                    if (t.Length == 0) continue;
                    if (confMin > 0 && r.Score < confMin) continue;

                    OpenCvSharp.Rect b = r.Rect.BoundingRect();
                    var caixa = new System.Drawing.Rectangle(
                        baseX + offX + (int)(b.X / escala), baseY + offY + (int)(b.Y / escala),
                        (int)(b.Width / escala), (int)(b.Height / escala));

                    // seções se sobrepõem um pouco: descarta o mesmo texto lido duas vezes no mesmo lugar
                    if (achados.Any(a => a.Texto == t && a.Caixa.IntersectsWith(caixa))) continue;
                    achados.Add(new TextoOcr(t, r.Score, caixa));
                }
            }

            if ((long)src.Width * src.Height <= AreaMaxPassadaUnica)
                Rodar(src, 0, 0, 1.0);
            else
                foreach (var (mat, ox, oy) in Dividir(src, 2, 2))
                {
                    using (mat) { ct.ThrowIfCancellationRequested(); Rodar(mat, ox, oy, EscalaOcrSecoes); }
                }

            // ordem de leitura: de cima para baixo (linhas de ~12 px) e da esquerda para a direita
            return achados.OrderBy(a => a.Caixa.Y / 12).ThenBy(a => a.Caixa.X).ToList();
        }

        /// <summary>Repete a leitura até algum texto casar (ou o timeout acabar). ocorrencia: 1 = primeira.</summary>
        public static TextoOcr? ProcurarTexto(Func<string, bool> casa, double confMin, int timeoutMs, System.Drawing.Rectangle? regiao,
            string? origemEstatica, int ocorrencia, CancellationToken ct, Action<string>? log = null)
        {
            bool estatica = !string.IsNullOrWhiteSpace(origemEstatica);
            var limite = (!estatica && timeoutMs > 0) ? DateTime.UtcNow.AddMilliseconds(timeoutMs) : DateTime.UtcNow;
            int tentativa = 0;
            List<TextoOcr> ultimos = new();

            do
            {
                ct.ThrowIfCancellationRequested();
                tentativa++;
                ultimos = LerTextos(regiao, origemEstatica, confMin, ct);
                var certos = ultimos.Where(t => casa(t.Texto)).ToList();
                if (certos.Count >= Math.Max(1, ocorrencia))
                {
                    var r = certos[Math.Max(1, ocorrencia) - 1];
                    log?.Invoke($"   📊 OCR achou \"{r.Texto}\" ({r.Confianca:P0}) na tentativa {tentativa}");
                    return r;
                }
                if (!estatica && timeoutMs > 0 && ct.WaitHandle.WaitOne(IntervaloMs)) ct.ThrowIfCancellationRequested();
            }
            while (!estatica && timeoutMs > 0 && DateTime.UtcNow < limite);

            log?.Invoke($"   ⚠ OCR: nada casou após {tentativa} leitura(s). Lido por último: " +
                        (ultimos.Count == 0 ? "(nada)" : string.Join(" | ", ultimos.Take(15).Select(t => $"{t.Texto} ({t.Confianca:P0})"))));
            return null;
        }

        /// <summary>Compara sem acentos e sem pontuação; minúsculas só se ignorarCaixa.</summary>
        public static string Normalizar(string s, bool ignorarCaixa = true)
        {
            var d = (s ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in d)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) sb.Append(ignorarCaixa ? char.ToLowerInvariant(c) : c);
                else if (char.IsWhiteSpace(c)) sb.Append(' ');
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        public static Func<string, bool> CasaTexto(string frase, bool exato, bool ignorarCaixa)
        {
            string alvo = Normalizar(frase, ignorarCaixa);
            return lido => { var n = Normalizar(lido, ignorarCaixa); return exato ? n == alvo : n.Contains(alvo); };
        }

        public static Func<string, bool> CasaNumero(int min, int max)
        {
            if (min > max) (min, max) = (max, min);
            return lido => int.TryParse(lido.Trim(), out int n) && n >= min && n <= max;
        }

        // ══ CAPTURA ════════════════════════════════════════════════════════

        public static string CapturarParaArquivo(System.Drawing.Rectangle? regiao, string destino)
        {
            string pasta = Path.GetDirectoryName(Path.GetFullPath(destino)) ?? "";
            if (pasta.Length > 0) Directory.CreateDirectory(pasta);
            using var bmp = CapturarBitmap(regiao);
            bmp.Save(destino, System.Drawing.Imaging.ImageFormat.Png);
            return Path.GetFullPath(destino);
        }

        private static System.Drawing.Bitmap CapturarBitmap(System.Drawing.Rectangle? regiao)
        {
            var area = regiao is { Width: > 0, Height: > 0 } r ? r : System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            var bmp = new System.Drawing.Bitmap(area.Width, area.Height);
            using var g = System.Drawing.Graphics.FromImage(bmp);
            g.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size);
            return bmp;
        }

        private static Mat CapturarMat(System.Drawing.Rectangle? regiao)
        {
            using var bmp = CapturarBitmap(regiao);
            var mat = BitmapConverter.ToMat(bmp);
            if (mat.Channels() != 4) return mat;
            var bgr = new Mat();
            Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
            mat.Dispose();
            return bgr;
        }

        // ══ Internos (template matching) ═══════════════════════════════════

        private static Mat ParaCinza(Mat src)
        {
            if (src.Channels() == 1) return src.Clone();
            var g = new Mat();
            Cv2.CvtColor(src, g, ColorConversionCodes.BGR2GRAY);
            return g;
        }

        private static (double Nota, System.Drawing.Point Centro, double Escala, string Modo) CasarTolerante(Mat cena, Mat cor, Mat? cinza, double confianca)
        {
            var c = CasarMelhorEscala(cena, cor, Escalas);
            if (c.Nota >= confianca || cinza == null) return (c.Nota, c.Centro, c.Escala, "cor");

            using var cenaCinza = ParaCinza(cena);
            var g = CasarMelhorEscala(cenaCinza, cinza, EscalasCinza);
            return g.Nota > c.Nota ? (g.Nota, g.Centro, g.Escala, "cinza") : (c.Nota, c.Centro, c.Escala, "cor");
        }

        private static (double Nota, System.Drawing.Point Centro, double Escala) CasarMelhorEscala(Mat cena, Mat modelo, double[] escalas)
        {
            double melhor = -1, melhorEscala = 1.0;
            System.Drawing.Point centro = default;

            foreach (double e in escalas)
            {
                int w = (int)(modelo.Width * e), h = (int)(modelo.Height * e);
                if (w < 8 || h < 8 || w > cena.Width || h > cena.Height) continue;

                Mat uso = modelo;
                Mat? dono = null;
                if (e != 1.0)
                {
                    dono = new Mat();
                    Cv2.Resize(modelo, dono, new OpenCvSharp.Size(w, h), 0, 0, InterpolationFlags.Area);
                    uso = dono;
                }

                try
                {
                    using var res = new Mat();
                    Cv2.MatchTemplate(cena, uso, res, TemplateMatchModes.CCoeffNormed);
                    Cv2.MinMaxLoc(res, out _, out double max, out _, out OpenCvSharp.Point loc);
                    if (max > melhor)
                    {
                        melhor = max; melhorEscala = e;
                        centro = new System.Drawing.Point(loc.X + w / 2, loc.Y + h / 2);
                    }
                    if (melhor >= SaidaAntecipada) break;
                }
                finally { dono?.Dispose(); }
            }
            return (melhor, centro, melhorEscala);
        }

        private static Mat AparaBordaUniforme(Mat src, out int offX, out int offY)
        {
            offX = 0; offY = 0;
            if (src.Channels() != 3 || src.Width < LadoMinBorda * 2 || src.Height < LadoMinBorda * 2) return src.Clone();

            Vec3b bg = src.At<Vec3b>(0, 0);
            foreach (var c in new[] { src.At<Vec3b>(0, src.Width - 1), src.At<Vec3b>(src.Height - 1, 0), src.At<Vec3b>(src.Height - 1, src.Width - 1) })
                if (Math.Abs(c.Item0 - bg.Item0) > TolBorda || Math.Abs(c.Item1 - bg.Item1) > TolBorda || Math.Abs(c.Item2 - bg.Item2) > TolBorda)
                    return src.Clone();

            using var fundo = new Mat(src.Size(), MatType.CV_8UC3, new Scalar(bg.Item0, bg.Item1, bg.Item2));
            using var dif = new Mat();
            Cv2.Absdiff(src, fundo, dif);
            using var cz = new Mat();
            Cv2.CvtColor(dif, cz, ColorConversionCodes.BGR2GRAY);
            using var mascara = new Mat();
            Cv2.Threshold(cz, mascara, TolBorda, 255, ThresholdTypes.Binary);
            if (Cv2.CountNonZero(mascara) == 0) return src.Clone();

            OpenCvSharp.Rect box = Cv2.BoundingRect(mascara);
            int x0 = Math.Max(0, box.X - FolgaBorda), y0 = Math.Max(0, box.Y - FolgaBorda);
            int x1 = Math.Min(src.Width, box.X + box.Width + FolgaBorda), y1 = Math.Min(src.Height, box.Y + box.Height + FolgaBorda);
            int w = x1 - x0, h = y1 - y0;
            if (w < LadoMinBorda || h < LadoMinBorda || w * h < AreaMinBorda || (w == src.Width && h == src.Height)) return src.Clone();

            offX = src.Width / 2 - (x0 + w / 2);
            offY = src.Height / 2 - (y0 + h / 2);
            using var roi = new Mat(src, new OpenCvSharp.Rect(x0, y0, w, h));
            return roi.Clone();
        }

        private static IEnumerable<(Mat Mat, int OffX, int OffY)> Dividir(Mat src, int linhas, int colunas, double sobreposicao = 0.05)
        {
            int bw = src.Width / colunas, bh = src.Height / linhas;
            int ox = (int)(bw * sobreposicao), oy = (int)(bh * sobreposicao);
            for (int r = 0; r < linhas; r++)
                for (int c = 0; c < colunas; c++)
                {
                    int x0 = Math.Max(0, c * bw - ox), y0 = Math.Max(0, r * bh - oy);
                    int x1 = c == colunas - 1 ? src.Width : Math.Min(src.Width, (c + 1) * bw + ox);
                    int y1 = r == linhas - 1 ? src.Height : Math.Min(src.Height, (r + 1) * bh + oy);
                    yield return (new Mat(src, new OpenCvSharp.Rect(x0, y0, x1 - x0, y1 - y0)), x0, y0);
                }
        }
    }
}