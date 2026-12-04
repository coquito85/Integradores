using ExecutorService.Acoes;
using ExecutorService.Executores;
using ExecutorService.Tema;
using OrionAutomator.Ponte;


namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Catalogo de acoes + registro de executores. Recarregue o catalogo quando o tema mudar: as cores "@Nome"
    /// do Acoes.xml sao resolvidas na carga.
    /// </summary>
    public sealed class ServicoCatalogo
    {
        public CatalogoAcoes Catalogo { get; private set; } = null!;

        public CatalogoDto Dto()
        {
            System.Diagnostics.Debug.WriteLine($"[Catalogo] arquivo.txt registrado? {Registro.Tem("arquivo.txt")}");
            foreach (var a in Catalogo.Todas.Where(a => a.Id == "lerTxt"))
                System.Diagnostics.Debug.WriteLine($"[Catalogo] lerTxt executor='{a.Executor}' registrado? {Registro.Tem(a.Executor)}");
            return Conversor.Catalogo(Catalogo, Registro);
        }
        public RegistroExecutores Registro { get; } = RegistroExecutores.Padrao();

        public void Recarregar(UiConfig ui) => Catalogo = CatalogoAcoes.Carregar(ui);

     //   public CatalogoDto Dto() => Conversor.Catalogo(Catalogo, Registro);
    }

  
}