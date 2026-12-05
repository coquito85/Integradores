using ExecutorService.Model;
using ReferenciaFactory.Collections;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Vigia os agendamentos (AgendamentoStore) e dispara o fluxo quando chega o horario.
    /// Regras:
    ///  - roda quando  DataExecucao &lt;= agora &lt; DataFim  e o horario ainda nao foi processado;
    ///  - se o motor estiver ocupado, espera (ate o fim da janela);
    ///  - se a janela terminar sem executar, grava IgnoradoEm ("horario passou sem executar");
    ///  - um horario so e processado uma vez (UltimoInicio/IgnoradoEm &gt;= DataExecucao).
    /// O timer e o do WinForms (thread da interface), tick de 1 s porque a hora inicial tem segundos.
    /// </summary>
    public sealed class ServicoAgendador : IDisposable
    {
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
        private readonly Func<bool> _motorOcupado;
        private readonly Func<string, Task<(IsStatusExecute status, string? detalhe)>> _executar;
        private bool _verificando;

        /// <param name="motorOcupado">true enquanto ha uma execucao em andamento.</param>
        /// <param name="executar">executa o fluxo (caminho) e devolve o resultado quando TERMINAR.</param>
        public ServicoAgendador(Func<bool> motorOcupado, Func<string, Task<(IsStatusExecute, string?)>> executar)
        {
            _motorOcupado = motorOcupado;
            _executar = executar;
            _timer.Tick += async (_, _) => await VerificarAsync();
        }

        public void Iniciar() => _timer.Start();
        public void Dispose() { _timer.Stop(); _timer.Dispose(); }

        private static bool Processado(ModeloSchedule s) =>
            (s.UltimoInicio.HasValue && s.UltimoInicio >= s.DataExecucao) ||
            (s.IgnoradoEm.HasValue && s.IgnoradoEm >= s.DataExecucao);

        private async Task VerificarAsync()
        {
            if (_verificando) return;   // execucao anterior ainda em curso
            _verificando = true;
            try
            {
                var agora = DateTime.Now;
                var fila = AgendamentoStore.Instance.Snapshot().Values
                    .Where(s => s.Agendado && s.DataExecucao.HasValue && s.DataFim.HasValue && !Processado(s))
                    .OrderBy(s => s.DataExecucao).ThenBy(s => s.Ordem)
                    .ToList();

                foreach (var s in fila)
                {
                    if (agora >= s.DataFim)                     // janela acabou sem executar
                    {
                        AgendamentoStore.Instance.Atualizar(s.FilePath, x => x.IgnoradoEm = agora);
                        continue;
                    }
                    if (agora < s.DataExecucao) continue;       // ainda nao chegou

                    if (_motorOcupado()) return;                // espera o motor liberar (dentro da janela)

                    await DispararAsync(s);
                    return;                                     // um por vez; o proximo sai no proximo tick
                }
            }
            catch { /* nunca derruba a janela por causa do agendador */ }
            finally { _verificando = false; }
        }

        private async Task DispararAsync(ModeloSchedule s)
        {
            var inicio = DateTime.Now;
            // grava ANTES de executar: evita disparar de novo no tick seguinte
            AgendamentoStore.Instance.Atualizar(s.FilePath, x =>
            {
                x.UltimoInicio = inicio; x.UltimoFim = null;
                x.UltimoStatus = IsStatusExecute.Nenhum; x.UltimoDetalhe = null;
            });

            IsStatusExecute status; string? detalhe;
            try { (status, detalhe) = await _executar(s.FilePath); }
            catch (Exception ex) { status = IsStatusExecute.Erro; detalhe = ex.Message; }

            AgendamentoStore.Instance.Atualizar(s.FilePath, x =>
            {
                x.UltimoFim = DateTime.Now; x.UltimoStatus = status; x.UltimoDetalhe = detalhe;
            });
        }
    }
}
