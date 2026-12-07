using ExecutorService.Model;
using ReferenciaFactory.Collections;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace OrionAutomator.Servicos
{
    public sealed class ServicoAgendador : IDisposable
    {
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
        private readonly Func<bool> _motorOcupado;
        private readonly Func<string, Task<(IsStatusExecute status, string? detalhe)>> _executar;
        private bool _verificando;
        private readonly Action<string>? _log;
        private string? _ultimoErro;

        public ServicoAgendador(Func<bool> motorOcupado, Func<string, Task<(IsStatusExecute, string?)>> executar, Action<string>? log = null)
        {
            _motorOcupado = motorOcupado;
            _executar = executar;
            _log = log;
            _timer.Tick += async (_, _) =>
            {
                try { await VerificarAsync(); }
                catch (Exception ex) { Falhou("Tick", ex); }
            };
        }

        public void Iniciar() => _timer.Start();
        public void Dispose() { _timer.Stop(); _timer.Dispose(); }

        private void Falhou(string onde, Exception ex)
        {
            string chave = onde + ex.GetType().Name + ex.Message;
            if (chave == _ultimoErro) return;
            _ultimoErro = chave;
            try { _log?.Invoke($"{onde}: {ex}"); } catch { }
        }

        private static bool Processado(ModeloSchedule s) =>
            (s.UltimoInicio.HasValue && s.UltimoInicio >= s.DataExecucao) ||
            (s.IgnoradoEm.HasValue && s.IgnoradoEm >= s.DataExecucao);

        private async Task VerificarAsync()
        {
            if (_verificando) return;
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
                    if (agora >= s.DataFim)
                    {
                        AgendamentoStore.Instance.Atualizar(s.FilePath, x => x.IgnoradoEm = agora);
                        continue;
                    }
                    if (agora < s.DataExecucao) continue;

                    if (_motorOcupado()) return;

                    await DispararAsync(s);
                    return;
                }
            }
            catch (Exception ex) { Falhou("Verificação", ex); }
            finally { _verificando = false; }
        }

        private async Task DispararAsync(ModeloSchedule s)
        {
            var inicio = DateTime.Now;
            AgendamentoStore.Instance.Atualizar(s.FilePath, x =>
            {
                x.UltimoInicio = inicio; x.UltimoFim = null;
                x.UltimoStatus = IsStatusExecute.Nenhum; x.UltimoDetalhe = null;
            });

            IsStatusExecute status; string? detalhe;
            try { (status, detalhe) = await _executar(s.FilePath); }
            catch (Exception ex) { Falhou("Execução", ex); status = IsStatusExecute.Erro; detalhe = ex.Message; }

            AgendamentoStore.Instance.Atualizar(s.FilePath, x =>
            {
                x.UltimoFim = DateTime.Now; x.UltimoStatus = status; x.UltimoDetalhe = detalhe;
            });
        }
    }
}