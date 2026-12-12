using ExecutorService.Acoes;
using ExecutorService.Controller;
using ExecutorService.Model;
using OrionAutomator.Ponte;
using System.IO;

namespace OrionAutomator.Servicos
{
    public sealed class ServicoExecucao : IDisposable
    {
        private readonly OrionAutomatorController _motor = new();
        private readonly AutoItController _autoIt = new();
        private readonly ServicoCatalogo _catalogo;

        public event Action<string>? Log;
        public event Action<NoFluxo>? NoAlterado;
        public event Action? EstadoMudou;
        public event Action<string>? Diagnostico;
        public static readonly string StrPasteName = "OrionAutomator";
        public static readonly string ArquivoPip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), StrPasteName, "pip.json");
        public ServicoExecucao(ServicoCatalogo catalogo)
        {
            _catalogo = catalogo;
            _motor.Log += m => Log?.Invoke(m);
            _motor.NoAlterado += n => NoAlterado?.Invoke(n);
            _motor.EstadoMudou += () =>
            {
                if (!_motor.EmExecucao) ArquivoLogExecucao.EncerrarExecucao();   // fim da execução: fecha o arquivo dela
                EstadoMudou?.Invoke();
            };
            _motor.Diagnostico += m => Diagnostico?.Invoke(m);
        }

        public bool EmExecucao => _motor.EmExecucao;
        public bool Pausado => _motor.Pausado;

        public void Iniciar(ModeloFluxo modelo, string? inicioId = null, string? tipo = null)
        {
            if (_motor.EmExecucao) throw new PonteException("Já existe uma execução em andamento.");
            if (modelo.Nos.Count == 0) throw new PonteException("O fluxo está vazio.");
            if (inicioId != null && modelo.Buscar(inicioId) == null) throw new PonteException("O nó escolhido para iniciar não existe mais no fluxo.");

            ArquivoLogExecucao.NovaExecucao(modelo.Nome);   // logs\execucao\AAAA-MM-DD\HH-mm-ss_NomeDoFluxo.log
            var (_, falhas) = ImagensEmbutidas.Restaurar(modelo);
            foreach (var f in falhas) Log?.Invoke("  ⚠ " + f);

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