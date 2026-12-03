using ExecutorService.Acoes;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace ExecutorService.Model
{
    public sealed class ModeloFluxo
    {
        public const int VersaoArquivo = 1;   // "ignorado"/"pausa" sao Valores do no ("_ignorado"/"_pausa"): o formato do arquivo nao mudou

        public string Nome { get; set; } = "Novo fluxo";
        public List<NoFluxo> Nos { get; } = new();

        public NoFluxo? Buscar(string? id) => id == null ? null : Nos.FirstOrDefault(n => n.Id == id);

        public int TotalConexoes => Nos.Count(n => n.ProximoId != null && Buscar(n.ProximoId) != null);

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
                throw new InvalidDataException(
                    "Este arquivo está no formato JSON do Studio original. O editor novo grava fluxos em XML; " +
                    "a conversão dos fluxos antigos ainda não foi implementada.");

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

        // ── Edicao (menu de contexto) ───────────────────────────────────────
        /// <summary>Duplicar: copia o no ao lado (sem conexoes). Devolve o novo no, ou null se o id nao existe.</summary>
        public NoFluxo? Duplicar(string id, Point deslocamento) =>
            Colar(CopiarComoXml(new[] { id }), deslocamento).FirstOrDefault();

        /// <summary>Excluir: remove o no e religa A → X → B em A → B (igual ao editor JS).</summary>
        public bool Excluir(string id)
        {
            var no = Buscar(id);
            if (no == null) return false;
            Nos.Remove(no);
            foreach (var n in Nos.Where(n => n.ProximoId == id)) n.ProximoId = no.ProximoId;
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
        /// Colar: cria novos nos (novos Ids) a partir do texto copiado. Conexoes entre os nos copiados sao mantidas;
        /// as que apontavam para fora da selecao sao descartadas. Texto invalido = lista vazia.
        /// </summary>
        public List<NoFluxo> Colar(string? xml, Point deslocamento)
        {
            var criados = new List<NoFluxo>();
            if (string.IsNullOrWhiteSpace(xml)) return criados;

            XElement? area;
            try { area = LerXml(xml); } catch (XmlException) { return criados; }
            if (area == null || area.Name.LocalName != "AreaOrion") return criados;

            var mapa = new Dictionary<string, string>();   // id antigo → id novo
            var pares = new List<(NoFluxo no, string? proximoAntigo)>();
            foreach (var e in area.Elements("No"))
            {
                var no = NoDeXml(e, novoId: true);
                string antigo = (string?)e.Attribute("id") ?? "";
                if (antigo.Length > 0) mapa[antigo] = no.Id;
                no.Posicao = new Point(no.Posicao.X + deslocamento.X, no.Posicao.Y + deslocamento.Y);
                pares.Add((no, (string?)e.Attribute("proximo")));
            }

            foreach (var (no, proximoAntigo) in pares)
            {
                no.ProximoId = proximoAntigo != null && mapa.TryGetValue(proximoAntigo, out var novo) ? novo : null;
                Nos.Add(no);
                criados.Add(no);
            }
            return criados;
        }

        // ── XML ─────────────────────────────────────────────────────────────
        private static XElement NoParaXml(NoFluxo n) =>
            new XElement("No",
                new XAttribute("id", n.Id),
                new XAttribute("acao", n.AcaoId),
                new XAttribute("x", n.Posicao.X),
                new XAttribute("y", n.Posicao.Y),
                n.ProximoId != null ? new XAttribute("proximo", n.ProximoId) : null,
                n.Valores.Select(v => new XElement("Valor", new XAttribute("nome", v.Key), v.Value)));

        private static NoFluxo NoDeXml(XElement e, bool novoId)
        {
            var no = new NoFluxo
            {
                Id = novoId ? Guid.NewGuid().ToString("N") : (string?)e.Attribute("id") ?? Guid.NewGuid().ToString("N"),
                AcaoId = (string?)e.Attribute("acao") ?? "",
                Posicao = new Point((int?)e.Attribute("x") ?? 0, (int?)e.Attribute("y") ?? 0),
                ProximoId = novoId ? null : (string?)e.Attribute("proximo")
            };
            foreach (var v in e.Elements("Valor"))
                if ((string?)v.Attribute("nome") is { Length: > 0 } nome) no.Valores[nome] = v.Value;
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