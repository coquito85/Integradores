using ExecutorService.Acoes;
using ExecutorService.Executores;
using ExecutorService.Model;
using ExecutorService.Tema;
using OrionAutomator.Ponte;


namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Catalogos de acoes (um por tipo de fluxo) + registro de executores. Recarregue quando o tema mudar: as cores "@Nome"
    /// do Acoes.xml / AcoesTI.xml sao resolvidas na carga.
    ///   Catalogo   = RPA assistido (Acoes.xml)
    ///   CatalogoTI = Automacao de TI (AcoesTI.xml + blocos neutros do Acoes.xml)
    /// </summary>
    public sealed class ServicoCatalogo
    {
        public CatalogoAcoes Catalogo { get; private set; } = null!;
        public CatalogoAcoes CatalogoTI { get; private set; } = null!;
        public RegistroExecutores Registro { get; } = RegistroExecutores.Padrao();

        /// <summary>Catalogo do tipo pedido (vazio/desconhecido = RPA assistido).</summary>
        public CatalogoAcoes Obter(string? tipo) =>
            string.Equals(tipo, CatalogoAcoes.TipoAutomacaoTI, StringComparison.OrdinalIgnoreCase) ? CatalogoTI : Catalogo;

        /// <summary>
        /// Catalogo para EXECUTAR um fluxo. Com tipo explicito ("assistida"/"automacaoTI") usa o dele. Sem tipo, ou com o nome antigo
        /// "naoAssistida" (que era RPA sem usuario na frente), deduz pelas acoes: o catalogo em que todas existem (RPA tem preferencia).
        /// </summary>
        public CatalogoAcoes Para(ModeloFluxo modelo, string? tipo = null)
        {
            if (string.Equals(tipo, CatalogoAcoes.TipoAutomacaoTI, StringComparison.OrdinalIgnoreCase)) return CatalogoTI;
            if (string.Equals(tipo, CatalogoAcoes.TipoAssistida, StringComparison.OrdinalIgnoreCase)) return Catalogo;

            if (modelo.Nos.All(n => Catalogo.Buscar(n.AcaoId) != null)) return Catalogo;
            if (modelo.Nos.All(n => CatalogoTI.Buscar(n.AcaoId) != null)) return CatalogoTI;
            return Catalogo;
        }

        public CatalogoDto Dto(string? tipo = null)
        {
            var cat = Obter(tipo);
            System.Diagnostics.Debug.WriteLine($"[Catalogo:{tipo ?? CatalogoAcoes.TipoAssistida}] {cat.Todas.Count()} acoes; erro: {cat.Erro ?? "nenhum"}");
            foreach (var a in cat.Todas.Where(a => !Registro.Tem(a.Executor)))
                System.Diagnostics.Debug.WriteLine($"[Catalogo] '{a.Id}': executor '{a.Executor}' NAO registrado");
            return Conversor.Catalogo(cat, Registro);
        }

        public void Recarregar(UiConfig ui)
        {
            Catalogo = CatalogoAcoes.Carregar(ui);
            CatalogoTI = CatalogoAcoes.Carregar(ui, CatalogoAcoes.TipoAutomacaoTI);
        }
    }
}