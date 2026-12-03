using ExecutorService.Acoes;
using ExecutorService.Controller;
using ExecutorService.Executores;
using ExecutorService.Model;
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
        public RegistroExecutores Registro { get; } = RegistroExecutores.Padrao();

        public void Recarregar(UiConfig ui) => Catalogo = CatalogoAcoes.Carregar(ui);

        public CatalogoDto Dto() => Conversor.Catalogo(Catalogo, Registro);
    }

    /// <summary>
    /// Liga o MotorFluxo (inalterado) ao AutoIt e expoe eventos simples para a ponte.
    /// Os eventos disparam na thread de UI (o motor continua na thread de quem iniciou), entao podem ir direto ao WebView2.
    /// </summary>
    public sealed class ServicoExecucao : IDisposable
    {
        private readonly FluxoController _motor = new();
        private readonly AutoItController _autoIt = new();
        private readonly ServicoCatalogo _catalogo;

        public event Action<string>? Log;
        public event Action<NoFluxo>? NoAlterado;
        public event Action? EstadoMudou;

        public ServicoExecucao(ServicoCatalogo catalogo)
        {
            _catalogo = catalogo;
            _motor.Log += m => Log?.Invoke(m);
            _motor.NoAlterado += n => NoAlterado?.Invoke(n);
            _motor.EstadoMudou += () => EstadoMudou?.Invoke();
        }

        public bool EmExecucao => _motor.EmExecucao;
        public bool Pausado => _motor.Pausado;

        /// <param name="inicioId">Null = desde o "Início". Informado = "Executar a partir daqui".</param>
        public void Iniciar(ModeloFluxo modelo, string? inicioId = null)
        {
            if (_motor.EmExecucao) throw new PonteException("Já existe uma execução em andamento.");
            if (modelo.Nos.Count == 0) throw new PonteException("O fluxo está vazio.");
            if (inicioId != null && modelo.Buscar(inicioId) == null) throw new PonteException("O nó escolhido para iniciar não existe mais no fluxo.");

            // Dispara e segue: o motor trata o proprio erro/cancelamento e avisa pelos eventos.
            _ = _motor.ExecutarAsync(modelo, _catalogo.Catalogo, _catalogo.Registro, _autoIt, inicioId);
        }

        public void Pausar() => _motor.Pausar();
        public void Retomar() => _motor.Retomar();
        public void Parar() => _motor.Parar();

        public void Dispose()
        {
            _motor.Parar();
            _autoIt.Dispose();
        }
    }
}