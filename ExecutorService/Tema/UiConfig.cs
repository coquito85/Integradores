using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.Globalization;

namespace ExecutorService.Tema
{
    public sealed record FonteSpec(string Familia, float Tamanho, FontStyle Estilo);

    /// <summary>
    /// Tema + propriedades de controles. Camadas (a ultima vence, mesclando por nome):
    ///   1) padroes embutidos no codigo (a UI continua bonita mesmo sem nenhum XML);
    ///   2) UiConfig.xml embutido na DLL ReferenciaStandard;
    ///   3) tema escolhido (TemaManager): Tema_*.xml embutido ou arquivo da pasta de temas;
    ///   4) Config\UiConfig.xml ao lado do .exe (opcional, so precisa conter o que muda).
    /// A leitura do XML e feita pelo XmlHelper; aqui so se converte texto em Color/Font.
    /// </summary>
    public sealed class UiConfig
    {
        public const string NomeArquivo = "UiConfig";

        public Dictionary<string, Color> Cores { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, FonteSpec> Fontes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Metricas { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Entid_JanelaDados> Janelas { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Problemas de leitura (null = tudo ok). Os padroes embutidos continuam valendo.</summary>
        public string? Erro { get; private set; }

        /// <summary>Fator de escala da tela (DeviceDpi / 96). Usado em tudo que e desenhado manualmente.</summary>
        public float Escala { get; set; } = 1f;

        /// <summary>Id do tema usado nesta carga (ver TemaManager).</summary>
        public string TemaId { get; private set; } = TemaManager.IdPadrao;

        /// <summary>True para temas escuros (metrica "TemaEscuro" = 1): barra de titulo e barras de rolagem escuras.</summary>
        public bool Escuro => Metrica("TemaEscuro", 1) != 0;

        private readonly Dictionary<string, Font> _cacheFontes = new(StringComparer.OrdinalIgnoreCase);

        private UiConfig() { AplicarPadroes(); }

        public static UiConfig Carregar()
        {
            var cfg = new UiConfig();
            var erros = new List<string>();

            cfg.LerCamada(FilesRepository.LerEmbutido(NomeArquivo), "UiConfig.xml embutido", erros);

            // tema escolhido pelo usuario (cores/fontes/metricas); se nao puder ser lido, o visual base continua valendo
            var tema = TemaManager.Atual;
            cfg.TemaId = tema.Id;
            string? xmlTema = TemaManager.LerXml(tema);
            if (xmlTema != null) cfg.LerCamada(xmlTema, $"Tema '{tema.Nome}'", erros);
            else erros.Add($"Tema '{tema.Nome}': não foi possível ler ({TemaManager.UltimoErro ?? "arquivo não encontrado"})");

            // sobreposicao externa e opcional: arquivo ausente nao e erro, arquivo invalido e (e e ignorado)
            string? externo = FilesRepository.LerExterno(NomeArquivo);
            if (externo != null) cfg.LerCamada(externo, "Config\\UiConfig.xml", erros);

            cfg.Erro = erros.Count == 0 ? null : string.Join(" | ", erros);
            return cfg;
        }

        // ── Consultas ───────────────────────────────────────────────────────
        public Color Cor(string nome) => Cores.TryGetValue(nome, out var c) ? c : Color.Magenta;
        public int Metrica(string nome, int padrao) => Metricas.TryGetValue(nome, out var m) ? m : padrao;
        public int Escalar(int valor) => (int)Math.Round(valor * Escala);

        public Font Fonte(string nome)
        {
            if (_cacheFontes.TryGetValue(nome, out var f)) return f;
            if (!Fontes.TryGetValue(nome, out var s)) s = new FonteSpec("Segoe UI", 9f, FontStyle.Regular);
            f = CriarFonte(s);
            _cacheFontes[nome] = f;
            return f;
        }

        public Color? ResolverCor(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            valor = valor.Trim();

            if (valor[0] == '@')
                return Cores.TryGetValue(valor[1..], out var c) ? c : null;

            if (valor[0] == '#')
            {
                var hex = valor[1..];
                if (hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                    return Color.FromArgb(255, Color.FromArgb(rgb));
                if (hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb))
                    return Color.FromArgb((int)argb);
                return null;
            }

            var nomeada = Color.FromName(valor);
            return nomeada.IsKnownColor ? nomeada : null;
        }

        public Font? ResolverFonte(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            valor = valor.Trim();
            if (valor[0] == '@') return Fonte(valor[1..]);

            var p = valor.Split(';');
            if (p.Length < 2 || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var tam)) return null;
            return CriarFonte(new FonteSpec(p[0].Trim(), tam, p.Length > 2 ? ParseEstilo(p[2]) : FontStyle.Regular));
        }

        // ── Leitura ─────────────────────────────────────────────────────────
        private void LerCamada(string? xml, string origem, List<string> erros)
        {
            if (string.IsNullOrWhiteSpace(xml))
            {
                erros.Add($"{origem}: não encontrado ({FilesRepository.UltimoErro})");
                return;
            }

            try { Aplicar(XmlHelper.LerUiConfig(xml)); }
            catch (Exception ex) { erros.Add($"{origem}: {ex.Message}"); }
        }

        private void Aplicar(Entid_UiConfigDados dados)
        {
            // cores podem referenciar outras cores (valor="@Primaria"): repete ate nao haver mais o que resolver
            var pendentes = dados.Cores.Where(c => !string.IsNullOrEmpty(c.Nome)).ToList();
            for (int passada = 0; passada < 4 && pendentes.Count > 0; passada++)
            {
                var proximos = new List<Entid_Atributos>();
                foreach (var e in pendentes)
                {
                    var cor = ResolverCor(e.Texto("valor"));
                    if (cor.HasValue) Cores[e.Nome!] = cor.Value; else proximos.Add(e);
                }
                if (proximos.Count == pendentes.Count) break;
                pendentes = proximos;
            }

            foreach (var e in dados.Fontes)
            {
                if (string.IsNullOrEmpty(e.Nome)) continue;
                float tam = (float)(e.Numero("tamanho") ?? 0);
                Fontes[e.Nome] = new FonteSpec(e.Texto("familia") ?? "Segoe UI", tam > 0 ? tam : 9f, ParseEstilo(e.Texto("estilo")));
                _cacheFontes.Remove(e.Nome);
            }

            foreach (var e in dados.Metricas)
                if (!string.IsNullOrEmpty(e.Nome) && e.Int("valor") is { } v) Metricas[e.Nome] = v;

            foreach (var j in dados.Janelas)
            {
                if (string.IsNullOrEmpty(j.Nome)) continue;

                if (!Janelas.TryGetValue(j.Nome, out var atual))
                    Janelas[j.Nome] = atual = new Entid_JanelaDados { Nome = j.Nome };
                atual.Mesclar(j);

                foreach (var c in j.Controles)
                {
                    if (string.IsNullOrEmpty(c.Nome)) continue;
                    var existente = atual.Controles.FirstOrDefault(x => string.Equals(x.Nome, c.Nome, StringComparison.OrdinalIgnoreCase));
                    if (existente == null) atual.Controles.Add(c); else existente.Mesclar(c);
                }
            }
        }

        private static FontStyle ParseEstilo(string? s)
        {
            var r = FontStyle.Regular;
            if (string.IsNullOrWhiteSpace(s)) return r;
            foreach (var parte in s.Split(new[] { '|', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (Enum.TryParse<FontStyle>(parte, true, out var fs)) r |= fs;
            return r;
        }

        private static Font CriarFonte(FonteSpec s)
        {
            try { return new Font(s.Familia, s.Tamanho, s.Estilo); }
            catch { return new Font("Segoe UI", s.Tamanho, s.Estilo); }
        }

        // Padroes embutidos: a UI continua bonita mesmo sem o XML.
        private void AplicarPadroes()
        {
            void C(string n, string hex) => Cores[n] = ResolverCor(hex)!.Value;
            C("Fundo", "#000000"); C("Superficie", "#040A05"); C("SuperficieAlt", "#0A1A0E"); C("Borda", "#0F3D1A");
            C("Primaria", "#00FF41"); C("PrimariaHover", "#5CFF85"); C("PrimariaPressionada", "#00C832"); C("PrimariaSuave", "#00200A");
            C("TextoSobrePrimaria", "#000000"); C("Texto", "#D6FFE0"); C("TextoSecundario", "#4FBF6B"); C("TextoDesabilitado", "#1F5C2E");
            C("Perigo", "#F43F5E"); C("PerigoHover", "#FB7185"); C("Aviso", "#FACC15"); C("Sucesso", "#00FF41");

            // estados e cabecalho
            C("PerigoSuave", "#2A1015"); C("PerigoPressionado", "#3A1520"); C("TextoSobrePerigo", "#FFFFFF"); C("TextoSobreAviso", "#000000");
            C("Cabecalho", "#000000"); C("TextoCabecalho", "#D6FFE0"); C("SubtituloCabecalho", "#00FF41");
            C("VersaoCabecalho", "#4FBF6B"); C("DestaqueCabecalho", "#00FF41");
            // barra de titulo do Windows
            C("BarraTitulo", "#000000"); C("TextoBarraTitulo", "#D6FFE0"); C("BordaJanela", "#0F3D1A");
            // interruptor e editor
            C("ToggleBolinhaOn", "#0A0A0B"); C("ToggleBolinhaOff", "#A1A1AA"); C("ToggleTrilhoDesab", "#28282E"); C("ToggleTextoDesab", "#52525B");
            C("CanvasFundo", "#020A04"); C("CanvasGrade", "#0B2412"); C("CanvasGradeForte", "#12401F");
        }
    }

}
