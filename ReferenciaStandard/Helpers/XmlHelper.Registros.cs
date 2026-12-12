using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace ReferenciaStandard.Helpers
{
#pragma warning disable
    public partial class XmlHelper
    {
        // =====================================================================================
        //  Arquivos XML de dados (origem/destino do processo do DataAnalyzer).
        //  O ExecutorService (SourceReader / DestinationWriter) so decide QUANDO ler/gravar;
        //  o formato do arquivo fica aqui.
        // =====================================================================================

        /// <summary>
        /// Le os registros de um XML: desce pelos elementos que tem um unico filho com conteudo e usa o
        /// elemento que mais se repete como "registro". Cada registro vira nome->valor (atributos e elementos filhos;
        /// filho com subelementos vira o proprio XML; registro simples vira o nome do elemento -> texto).
        /// </summary>
        public static List<Dictionary<string, string>> LerRegistros(string caminho)
        {
            XElement no = XDocument.Load(caminho).Root;
            if (no == null) throw new InvalidDataException("XML vazio.");
            while (no.Elements().Count() == 1 && no.Elements().First().HasElements)
                no = no.Elements().First();

            IGrouping<XName, XElement> grupo = no.Elements().GroupBy(e => e.Name).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (grupo == null) throw new InvalidDataException("Nenhum registro repetido encontrado no XML.");

            return grupo.Select(e =>
            {
                var d = new Dictionary<string, string>();
                foreach (XAttribute a in e.Attributes()) d[a.Name.LocalName] = a.Value;
                foreach (XElement f in e.Elements())
                    d[f.Name.LocalName] = f.HasElements ? f.ToString(SaveOptions.DisableFormatting) : f.Value;
                if (d.Count == 0) d[e.Name.LocalName] = e.Value;
                return d;
            }).ToList();
        }

        /// <summary>
        /// Grava (ou acrescenta a) uma lista de registros num XML: &lt;Registros&gt;&lt;Registro&gt;&lt;coluna&gt;valor&lt;/coluna&gt;...
        /// Valor null nao gera elemento. Nomes de coluna invalidos para XML sao codificados.
        /// </summary>
        public static void GravarRegistros(string caminho, IReadOnlyList<string> colunas, IReadOnlyList<string[]> linhas,
            bool anexar, CancellationToken ct = default(CancellationToken))
        {
            XDocument doc = anexar && File.Exists(caminho) && new FileInfo(caminho).Length > 0
                ? XDocument.Load(caminho)
                : new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Registros"));
            XElement raiz = doc.Root;
            if (raiz == null) throw new InvalidDataException("XML de destino sem elemento raiz.");

            string[] nomes = colunas.Select(c => XmlConvert.EncodeLocalName(c)).ToArray();
            foreach (string[] l in linhas)
            {
                ct.ThrowIfCancellationRequested();
                var reg = new XElement("Registro");
                for (int i = 0; i < nomes.Length; i++)
                    if (l[i] != null) reg.Add(new XElement(nomes[i], l[i]));
                raiz.Add(reg);
            }
            doc.Save(caminho);
        }
    }
}
