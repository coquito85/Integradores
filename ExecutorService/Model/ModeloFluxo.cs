using ExecutorService.Acoes;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace ExecutorService.Model
{
    public sealed class ModeloFluxo
    {
        // Continua 1: o formato só ganhou elementos <Saida> opcionais; arquivos antigos abrem normalmente.
        public const int VersaoArquivo = 1;

        public string Nome { get; set; } = "Novo fluxo";
        public List<NoFluxo> Nos { get; } = new();

        /// <summary>Observações da importação de um fluxo no formato antigo (JSON): o que não pôde ser convertido 1 para 1. Vazia para arquivos XML.</summary>
        public List<string> AvisosImportacao { get; } = new();

        public NoFluxo? Buscar(string? id) => id == null ? null : Nos.FirstOrDefault(n => n.Id == id);

        public int TotalConexoes => Nos.Sum(n => n.Saidas().Count(s => !string.IsNullOrEmpty(s) && Buscar(s) != null));

        // ── Arquivo ─────────────────────────────────────────────────────────
        public void Salvar(string caminho)
        {
            var raiz = new XElement("Fluxo",
                new XAttribute("versao", VersaoArquivo),
                new XAttribute("nome", Nome),
                Nos.Select(NoParaXml));

            new XDocument(new XDeclaration("1.0", "utf-8", null), raiz).Save(caminho);
        }

        public static ModeloFluxo Abrir(string caminho)
        {
            string texto = File.ReadAllText(caminho);
            if (texto.TrimStart('\uFEFF', ' ', '\t', '\r', '\n').StartsWith("{"))
            {
                // Formato JSON do Studio original: converte (imagens incluídas, em base64) e guarda uma cópia do original,
                // porque salvar no mesmo caminho troca o arquivo para o formato XML.
                var legado = ImportadorLegado.Importar(texto, caminho);
                GuardarCopiaLegado(caminho);
                return legado;
            }

            var raiz = LerXml(texto) ?? throw new InvalidDataException("Arquivo sem elemento raiz.");

            if (raiz.Name.LocalName != "Fluxo") throw new InvalidDataException("Arquivo não é um fluxo do Orion Automator.");
            int versao = (int?)raiz.Attribute("versao") ?? 1;
            if (versao > VersaoArquivo)
                throw new InvalidDataException($"Fluxo gravado numa versão mais nova ({versao}). Atualize o programa.");

            var modelo = new ModeloFluxo { Nome = (string?)raiz.Attribute("nome") ?? Path.GetFileNameWithoutExtension(caminho) };
            foreach (var e in raiz.Elements("No"))
                modelo.Nos.Add(NoDeXml(e, novoId: false));
            return modelo;
        }

        private static void GuardarCopiaLegado(string caminho)
        {
            try
            {
                string copia = caminho + ".legado.json";
                if (!File.Exists(copia)) File.Copy(caminho, copia);
            }
            catch { /* pasta somente leitura etc.: a importação continua sem a cópia */ }
        }

        // ── Edicao (menu de contexto) ───────────────────────────────────────
        /// <summary>Duplicar: copia o no ao lado (sem conexoes). Devolve o novo no, ou null se o id nao existe.</summary>
        public NoFluxo? Duplicar(string id, Point deslocamento) =>
            Colar(CopiarComoXml(new[] { id }), deslocamento).FirstOrDefault();

        /// <summary>Excluir: remove o no e religa A → X → B em A → B, em TODAS as saídas de A (If/laços incluídos).</summary>
        public bool Excluir(string id)
        {
            var no = Buscar(id);
            if (no == null) return false;
            Nos.Remove(no);

            string substituto = no.ProximoId ?? "";
            foreach (var n in Nos)
            {
                var saidas = n.Saidas().ToList();
                if (!saidas.Contains(id)) continue;
                n.DefinirSaidas(saidas.Select(s => s == id ? substituto : s));
            }
            return true;
        }

        /// <summary>Copiar: texto (XML) dos nos escolhidos, pronto para a area de transferencia.</summary>
        public string CopiarComoXml(IEnumerable<string> ids)
        {
            var escolhidos = ids.ToHashSet();
            var area = new XElement("AreaOrion", Nos.Where(n => escolhidos.Contains(n.Id)).Select(NoParaXml));
            return area.ToString(SaveOptions.DisableFormatting);
        }

        /// <summary>
        /// Colar: cria novos nos (novos Ids) a partir do texto copiado. Conexoes entre os nos copiados sao mantidas
        /// (todas as saídas, na ordem); as que apontavam para fora da selecao viram vazias. Texto invalido = lista vazia.
        /// </summary>
        public List<NoFluxo> Colar(string? xml, Point deslocamento)
        {
            var criados = new List<NoFluxo>();
            if (string.IsNullOrWhiteSpace(xml)) return criados;

            XElement? area;
            try { area = LerXml(xml); } catch (XmlException) { return criados; }
            if (area == null || area.Name.LocalName != "AreaOrion") return criados;

            var mapa = new Dictionary<string, string>();   // id antigo → id novo
            var pares = new List<(NoFluxo no, List<string> saidasAntigas)>();
            foreach (var e in area.Elements("No"))
            {
                var no = NoDeXml(e, novoId: true);
                string antigo = (string?)e.Attribute("id") ?? "";
                if (antigo.Length > 0) mapa[antigo] = no.Id;
                no.Posicao = new Point(no.Posicao.X + deslocamento.X, no.Posicao.Y + deslocamento.Y);
                pares.Add((no, LerSaidasXml(e)));
            }

            foreach (var (no, saidasAntigas) in pares)
            {
                no.DefinirSaidas(saidasAntigas.Select(s => s.Length > 0 && mapa.TryGetValue(s, out var novo) ? novo : ""));
                Nos.Add(no);
                criados.Add(no);
            }
            return criados;
        }

        // ── XML ─────────────────────────────────────────────────────────────
        // A "_saidas" fica fora dos <Valor>: o arquivo guarda as saídas como atributo "proximo" (1ª) + <Saida> (demais).
        private static XElement NoParaXml(NoFluxo n)
        {
            var saidas = n.Saidas().ToList();
            string? primeira = saidas.Count > 0 && !string.IsNullOrEmpty(saidas[0]) ? saidas[0] : null;

            return new XElement("No",
                new XAttribute("id", n.Id),
                new XAttribute("acao", n.AcaoId),
                new XAttribute("x", n.Posicao.X),
                new XAttribute("y", n.Posicao.Y),
                primeira != null ? new XAttribute("proximo", primeira) : null,
                saidas.Skip(1).Select(s => new XElement("Saida", s ?? "")),
                n.Valores
                    .Where(v => !v.Key.Equals(NoFluxoSaidasExt.ChaveSaidasExtras, StringComparison.OrdinalIgnoreCase))
                    .Select(v => new XElement("Valor", new XAttribute("nome", v.Key), v.Value)));
        }

        /// <summary>Saídas do elemento: atributo "proximo" (ou "" se ausente, p/ manter a posição) + cada &lt;Saida&gt;.</summary>
        private static List<string> LerSaidasXml(XElement e)
        {
            var lista = new List<string> { (string?)e.Attribute("proximo") ?? "" };
            foreach (var s in e.Elements("Saida")) lista.Add(s.Value ?? "");
            return lista;
        }

        private static NoFluxo NoDeXml(XElement e, bool novoId)
        {
            var no = new NoFluxo
            {
                Id = novoId ? Guid.NewGuid().ToString("N") : (string?)e.Attribute("id") ?? Guid.NewGuid().ToString("N"),
                AcaoId = (string?)e.Attribute("acao") ?? "",
                Posicao = new Point((int?)e.Attribute("x") ?? 0, (int?)e.Attribute("y") ?? 0)
            };
            foreach (var v in e.Elements("Valor"))
                if ((string?)v.Attribute("nome") is { Length: > 0 } nome) no.Valores[nome] = v.Value;

            // Ao colar, as saídas são remapeadas depois (Colar); ao abrir, valem como estão no arquivo.
            if (!novoId) no.DefinirSaidas(LerSaidasXml(e));
            return no;
        }

        private static XElement? LerXml(string texto)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var leitor = XmlReader.Create(new StringReader(texto.TrimStart('\uFEFF')), settings);
            return XDocument.Load(leitor).Root;
        }
    }
}