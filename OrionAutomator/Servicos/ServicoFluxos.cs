using ExecutorService.Acoes;
using ExecutorService.Controller;
using ExecutorService.Model;
using OrionAutomator.Ponte;


namespace OrionAutomator.Servicos
{

    public sealed class ServicoExecucao : IDisposable
    {
        private readonly FluxoController _motor = new();
        private readonly AutoItController _autoIt = new();
        private readonly ServicoCatalogo _catalogo;

        public event Action<string>? Log;
        public event Action<NoFluxo>? NoAlterado;
        public event Action? EstadoMudou;
        public event Action<string>? Diagnostico;

        public ServicoExecucao(ServicoCatalogo catalogo)
        {
            _catalogo = catalogo;
            _motor.Log += m => Log?.Invoke(m);
            _motor.NoAlterado += n => NoAlterado?.Invoke(n);
            _motor.EstadoMudou += () => EstadoMudou?.Invoke();
            _motor.Diagnostico += m => Diagnostico?.Invoke(m);
        }

        public bool EmExecucao => _motor.EmExecucao;
        public bool Pausado => _motor.Pausado;

        /// <param name="inicioId">Null = desde o "Início". Informado = "Executar a partir daqui".</param>
        /// <param name="tipo">Tipo do fluxo ("assistida" / "automacaoTI"). Null (ex.: agendador) = deduzido pelas acoes do fluxo.</param>
        public void Iniciar(ModeloFluxo modelo, string? inicioId = null, string? tipo = null)
        {
            if (_motor.EmExecucao) throw new PonteException("Já existe uma execução em andamento.");
            if (modelo.Nos.Count == 0) throw new PonteException("O fluxo está vazio.");
            if (inicioId != null && modelo.Buscar(inicioId) == null) throw new PonteException("O nó escolhido para iniciar não existe mais no fluxo.");

            // Recria imagens ausentes neste PC (fluxo vindo de outra máquina / pasta apagada). Cobre também o agendador.
            var (_, falhas) = ImagensEmbutidas.Restaurar(modelo);
            foreach (var f in falhas) Log?.Invoke("  ⚠ " + f);

            // Dispara e segue: o motor trata o proprio erro/cancelamento e avisa pelos eventos.
            var tarefa = _motor.ExecutarAsync(modelo, _catalogo.Para(modelo, tipo), _catalogo.Registro, _autoIt, inicioId);
            _ = tarefa.ContinueWith(t => Diagnostico?.Invoke("ExecutarAsync terminou com falha: " + t.Exception),
                                    TaskContinuationOptions.OnlyOnFaulted);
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