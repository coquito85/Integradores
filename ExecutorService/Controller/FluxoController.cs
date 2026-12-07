using ExecutorService.Acoes;
using ExecutorService.Engine;
using ExecutorService.Executores;
using ExecutorService.Model;

namespace ExecutorService.Controller
{
    public sealed class FluxoController
    {
        private CancellationTokenSource? _cts;
        private volatile bool _pausado;
        private int _lacosAbertos;

        private sealed record Corrida(ModeloFluxo Modelo, CatalogoAcoes Catalogo, RegistroExecutores Registro, ContextoExecucao Ctx, string? InicioId, CancellationToken Ct);

        public bool EmExecucao { get; private set; }
        public bool Pausado => _pausado;

        public event Action<NoFluxo>? NoAlterado;
        public event Action<string>? Log;
        public event Action? EstadoMudou;
        /// <summary>Detalhes tecnicos (stack trace) para o diagnostico.log; nao vai para a tela do usuario.</summary>
        public event Action<string>? Diagnostico;

        public void Pausar() { if (EmExecucao && !_pausado) { _pausado = true; Log?.Invoke("⏸ Execução pausada."); EstadoMudou?.Invoke(); } }
        public void Retomar() { if (EmExecucao && _pausado) { _pausado = false; Log?.Invoke("▶ Execução retomada."); EstadoMudou?.Invoke(); } }
        public void Parar() { if (EmExecucao) { try { _cts?.Cancel(); } catch (Exception ex) { Diagnostico?.Invoke("Parar: " + ex); } _pausado = false; } }

        public async Task ExecutarAsync(ModeloFluxo modelo, CatalogoAcoes catalogo, RegistroExecutores registro, AutoItController autoIt, string? inicioId = null)
        {
            if (EmExecucao) return;
            EmExecucao = true;
            _pausado = false;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            Action pausarOuRetomar = () => { try { if (_pausado) Retomar(); else Pausar(); } catch (Exception ex) { Diagnostico?.Invoke("pausarOuRetomar: " + ex); } };
            Action parar = () => { try { Parar(); } catch (Exception ex) { Diagnostico?.Invoke("parar: " + ex); } };
            bool hookInstalado = false;

            // Tudo que pode falhar fica DENTRO do try: o chamador descarta a Task (fire-and-forget), entao uma
            // excecao fora daqui sumiria e deixaria EmExecucao = true para sempre.
            try
            {
                var ctx = new ContextoExecucao(autoIt, m => Log?.Invoke(m));

                GlobalHook.StopRequested += parar;
                GlobalHook.PauseRequested += pausarOuRetomar;
                try
                {
                    GlobalHook.Install();
                    hookInstalado = true;
                }
                catch (Exception ex)
                {
                    // Sem os atalhos globais o fluxo ainda roda; so nao da para parar/pausar pelo teclado.
                    Log?.Invoke("  ⚠ Atalhos globais (F6 pausa, F7/Esc para) indisponíveis: " + ex.Message);
                    Diagnostico?.Invoke("GlobalHook.Install falhou: " + ex);
                }

                foreach (var n in modelo.Nos) { n.Estado = EstadoNo.Normal; NoAlterado?.Invoke(n); }
                EstadoMudou?.Invoke();
                Log?.Invoke("▶ Executando fluxo...");

                NoFluxo? atual;
                if (inicioId != null)
                {
                    atual = modelo.Buscar(inicioId) ?? throw new Exception("O nó escolhido para iniciar não existe mais no fluxo.");
                    Log?.Invoke($"▶ A partir de '{atual.Titulo(catalogo.Buscar(atual.AcaoId))}'");
                }
                else
                {
                    atual = EncontrarInicio(modelo, catalogo);
                    if (atual == null) throw new Exception("O fluxo não tem nó de Início.");
                }

                _lacosAbertos = 0;
                await ExecutarCadeiaAsync(atual, new Corrida(modelo, catalogo, registro, ctx, inicioId, ct));
                Log?.Invoke("✓ Execução concluída com sucesso.");
            }
            catch (OperationCanceledException) { Log?.Invoke("⛔ Execução interrompida pelo usuário."); }
            catch (ObjectDisposedException) { Log?.Invoke("⛔ Execução encerrada."); }
            catch (Exception ex)
            {
                Diagnostico?.Invoke("Erro na execução: " + ex);
                Log?.Invoke($"❌ Erro: {ex.Message}");
            }
            finally
            {
                try
                {
                    GlobalHook.StopRequested -= parar;
                    GlobalHook.PauseRequested -= pausarOuRetomar;
                    if (hookInstalado) GlobalHook.Uninstall();
                }
                catch (Exception ex) { Diagnostico?.Invoke("Falha ao remover o hook: " + ex); }

                EmExecucao = false;
                _pausado = false;
                _cts = null;
                try { EstadoMudou?.Invoke(); } catch (Exception ex) { Diagnostico?.Invoke("EstadoMudou: " + ex); }
            }
        }

        private static NoFluxo? ProximoDe(NoFluxo atual, DefinicaoAcao def, ModeloFluxo modelo)
        {
            if (!Laco.EhRepeticao(def.Executor) && !Condicao.EhCondicao(def.Executor))
                return modelo.Buscar(atual.ProximoId);
            var saidas = atual.Saidas();
            return saidas.Count > 1 ? modelo.Buscar(saidas[1]) : null;
        }

        private static bool EhTesteImagem(string executor) =>
            executor.Equals("imagem.existe", StringComparison.OrdinalIgnoreCase);

        private static NoFluxo? EscolherSaidaPorResultado(NoFluxo no, Corrida c)
        {
            var saidas = no.Saidas();
            string variavel = VisaoExecutor.NomeVar(no.Texto("variavel"));
            bool existe = variavel.Length > 0
                && c.Ctx.Variaveis.TryGetValue(variavel, out var valor)
                && valor.Equals("True", StringComparison.OrdinalIgnoreCase);

            if (saidas.Count > 2)
                c.Ctx.Log("  ⚠ Este card usa só 2 saídas (✓ Existe e ✗ Não existe); as outras são ignoradas.");

            c.Ctx.Log($"  ➜ '{no.Titulo(c.Catalogo.Buscar(no.AcaoId))}' → {(existe ? "EXISTE (1ª saída)" : "NÃO EXISTE (2ª saída)")}");

            var destino = c.Modelo.Buscar(saidas[existe ? 0 : 1]);
            if (destino == null)
                c.Ctx.Log($"  ℹ Sem ligação na saída {(existe ? "1" : "2")}: o fluxo termina aqui.");
            return destino;
        }

        private static void ValidarPropriedades(NoFluxo no, DefinicaoAcao def)
        {
            foreach (var p in def.Propriedades)
            {
                if (!p.Habilitada(n => no.Texto(n))) continue;
                string motivo = p.Validar(no.Texto(p.Nome));
                if (motivo.Length > 0) throw new Exception(motivo);
            }
        }

        private void Marcar(NoFluxo no, EstadoNo estado) { no.Estado = estado; NoAlterado?.Invoke(no); }

        private async Task<bool> ExecutarCadeiaAsync(NoFluxo? atual, Corrida c)
        {
            var ct = c.Ct;
            var visitados = new HashSet<string>();
            var avisados = new HashSet<string>();
            int passos = 0;

            while (atual != null)
            {
                ct.ThrowIfCancellationRequested();
                // Cede a thread de vez em quando: sem isso, um fluxo que so tem passos sincronos (ou que volta a um no
                // anterior) roda sem parar na thread da UI, congela a janela e inunda o WebView2 de mensagens.
                if ((++passos & 31) == 0) await Task.Yield();
                while (_pausado) await Task.Delay(100, ct);

                if (!visitados.Add(atual.Id) && avisados.Add(atual.Id))
                    Log?.Invoke($"↺ Retorno a '{c.Catalogo.Buscar(atual.AcaoId)?.Rotulo ?? atual.AcaoId}': o fluxo repete este trecho até um Fim, um card sem saída ou Parar. Para repetir um número definido de vezes, use um laço.");

                var def = c.Catalogo.Buscar(atual.AcaoId)
                    ?? throw new Exception($"Ação '{atual.AcaoId}' não existe no catálogo (Acoes.xml).");

                if (atual.Ignorado)
                {
                    Log?.Invoke($"⊘ {atual.Titulo(def)} (ignorado)");
                    atual = ProximoDe(atual, def, c.Modelo);
                    continue;
                }

                if (atual.PontoPausa && atual.Id != c.InicioId)
                {
                    _pausado = true;
                    Log?.Invoke($"⏸ Ponto de pausa em '{atual.Titulo(def)}'. Use Retomar para continuar.");
                    EstadoMudou?.Invoke();
                    while (_pausado) await Task.Delay(100, ct);
                }

                if (Laco.EhRepeticao(def.Executor))
                {
                    Log?.Invoke($"▶ {atual.Titulo(def)}");
                    if (await ExecutarLacoAsync(atual, def, c)) return true;
                    atual = ProximoDe(atual, def, c.Modelo);
                    continue;
                }

                if (Condicao.EhCondicao(def.Executor))
                {
                    Log?.Invoke($"▶ {atual.Titulo(def)}");
                    Marcar(atual, EstadoNo.Executando);
                    NoFluxo? destino;
                    try
                    {
                        ValidarPropriedades(atual, def);

                        var saidas = atual.Saidas();
                        c.Ctx.Log($"  🔎 Saídas de '{atual.Titulo(def)}': {saidas.Count} → [{string.Join(", ", saidas)}]");
                        if (saidas.Count == 0)
                            throw new Exception($"A condição '{atual.Titulo(def)}' não tem saída: ligue a 1ª saída (✓ Sim).");
                        if (saidas.Count > 2)
                            c.Ctx.Log("  ⚠ Uma condição usa só 2 saídas (✓ Sim e ✗ Não); as outras são ignoradas.");

                        bool verdadeiro = Condicao.Avaliar(atual, c.Ctx);
                        c.Ctx.Log($"  ➜ '{atual.Titulo(def)}' → {(verdadeiro ? "VERDADEIRO (✓ Sim)" : "FALSO (✗ Não)")}");

                        int indice = verdadeiro ? 0 : 1;
                        destino = indice < saidas.Count ? c.Modelo.Buscar(saidas[indice]) : null;
                        if (destino == null)
                            c.Ctx.Log($"  ℹ Sem ligação na saída {(verdadeiro ? "✓ Sim" : "✗ Não")}: o fluxo termina aqui.");
                        Marcar(atual, EstadoNo.Sucesso);
                    }
                    catch (Exception ex) when (ex is not SinalLaco and not OperationCanceledException)
                    {
                        Marcar(atual, EstadoNo.Erro);
                        throw;
                    }
                    atual = destino;
                    continue;
                }

                if (Laco.EhSinal(def.Executor))
                {
                    Log?.Invoke($"▶ {atual.Titulo(def)}");
                    Marcar(atual, EstadoNo.Executando);
                    try
                    {
                        ValidarPropriedades(atual, def);
                        if (_lacosAbertos == 0)
                            throw new Exception($"'{atual.Titulo(def)}' só funciona dentro de um laço: ligue-o ao corpo (↻) de um For, While ou ForEach.");

                        bool dispara = AvaliadorCondicao.Avaliar(c.Ctx.Resolver(atual.Texto("valorA")), atual.Texto("operador", "sempre"), c.Ctx.Resolver(atual.Texto("valorB")));
                        Marcar(atual, EstadoNo.Sucesso);
                        if (dispara)
                            throw def.Executor.Equals("laco.sair", StringComparison.OrdinalIgnoreCase) ? (SinalLaco)new SairLacoSinal() : new ProximoLacoSinal();

                        c.Ctx.Log("  ↪ Condição não atendida: o fluxo segue.");
                    }
                    catch (Exception ex) when (ex is not SinalLaco and not OperationCanceledException)
                    {
                        Marcar(atual, EstadoNo.Erro);
                        throw;
                    }
                    atual = c.Modelo.Buscar(atual.ProximoId);
                    continue;
                }

                if (def.Executor.Equals("fluxo.pausaManual", StringComparison.OrdinalIgnoreCase))
                {
                    Log?.Invoke($"▶ {atual.Titulo(def)}");
                    Marcar(atual, EstadoNo.Executando);
                    string msg = atual.Texto("mensagem", "Execute a ação manualmente e clique em Retomar.");
                    Log?.Invoke($"  ✋ Aguardando ação manual: {msg}");
                    _pausado = true;
                    EstadoMudou?.Invoke();
                    while (_pausado) await Task.Delay(100, ct);
                    Marcar(atual, EstadoNo.Sucesso);
                    atual = c.Modelo.Buscar(atual.ProximoId);
                    continue;
                }

                var executor = c.Registro.Buscar(def.Executor)
                    ?? throw new Exception($"'{def.Rotulo}': executor '{def.Executor}' não está registrado.");

                Log?.Invoke($"▶ {atual.Titulo(def)}");

                if (def.Executor.Equals("variavel.datahora", StringComparison.OrdinalIgnoreCase))
                {
                    AgendaDataHora agenda;
                    try { agenda = AgendaDataHora.Ler(atual, c.Ctx); }
                    catch (Exception ex) when (ex is not OperationCanceledException) { Marcar(atual, EstadoNo.Erro); throw; }

                    if (agenda.Ativa)
                    {
                        Marcar(atual, EstadoNo.Executando);
                        try { if (!await EsperarJanelaAsync(atual, agenda, c)) { Marcar(atual, EstadoNo.Sucesso); return false; } }
                        catch (Exception ex) when (ex is not OperationCanceledException) { Marcar(atual, EstadoNo.Erro); throw; }

                        if (agenda.Repetir) return await ExecutarRepeticaoAsync(atual, def, executor, agenda, c);
                    }
                }

                bool continuar = await ExecutarNoAsync(atual, def, executor, c.Ctx, ct);
                if (!continuar) return true;

                if (def.Executor.Equals("fluxo.fim", StringComparison.OrdinalIgnoreCase)) return true;

                if (EhTesteImagem(def.Executor) && atual.Saidas().Count > 1)
                {
                    atual = EscolherSaidaPorResultado(atual, c);
                    continue;
                }

                atual = c.Modelo.Buscar(atual.ProximoId);
            }
            return false;
        }

        private async Task<bool> ExecutarLacoAsync(NoFluxo no, DefinicaoAcao def, Corrida c)
        {
            var ct = c.Ct;
            var ctx = c.Ctx;
            string titulo = no.Titulo(def);
            Marcar(no, EstadoNo.Executando);

            try
            {
                ValidarPropriedades(no, def);

                var saidas = no.Saidas();
                var corpo = saidas.Count > 0 ? c.Modelo.Buscar(saidas[0]) : null;
                if (corpo == null)
                    throw new Exception($"O laço '{titulo}' não tem corpo: ligue a 1ª saída (↻) ao que deve se repetir.");
                if (saidas.Count == 1)
                    ctx.Log("  ℹ Este laço não tem a 2ª saída (➜ depois): o fluxo termina quando ele acabar.");
                else if (saidas.Count > 2)
                    ctx.Log("  ⚠ Um laço usa só 2 saídas (↻ corpo e ➜ depois); as outras são ignoradas.");

                IEnumerable<Volta> voltas = def.Executor.ToLowerInvariant() switch
                {
                    "laco.for" => Voltas.For(no, ctx),
                    "laco.while" => Voltas.While(no, ctx),
                    "laco.foreach" => Voltas.ForEach(no, ctx),
                    _ => throw new NotSupportedException($"Laço '{def.Executor}' não reconhecido.")
                };

                int max = Math.Max(0, no.Int("maxIteracoes", 0));
                int intervalo = Math.Max(0, no.Int("intervaloMs", 0));
                int n = 0;

                _lacosAbertos++;
                try
                {
                    foreach (var volta in voltas)
                    {
                        ct.ThrowIfCancellationRequested();
                        while (_pausado) await Task.Delay(100, ct);

                        if (max > 0 && n >= max)
                            throw new Exception($"O laço '{titulo}' atingiu o limite de {max} repetições (propriedade \"Máximo de repetições\"; 0 = sem limite).");

                        n++;
                        if ((n & 31) == 0) await Task.Yield();
                        foreach (var (nome, valor) in volta.Atribuicoes) ctx.Variaveis[nome] = valor;
                        ctx.Log($"  🔁 {volta.Log}");

                        try { if (await ExecutarCadeiaAsync(corpo, c)) return true; }
                        catch (ProximoLacoSinal) { ctx.Log("  ⏭ Próximo loop"); }
                        catch (SairLacoSinal) { ctx.Log("  ✕ Sair do loop"); break; }

                        if (intervalo > 0) await Task.Delay(intervalo, ct);
                    }
                }
                finally { _lacosAbertos--; }

                ctx.Log($"  ✔ Laço '{titulo}' terminou após {n} repetição(ões).");
                Marcar(no, EstadoNo.Sucesso);
                return false;
            }
            catch (Exception ex) when (ex is not SinalLaco and not OperationCanceledException)
            {
                Marcar(no, EstadoNo.Erro);
                throw;
            }
        }

        private async Task<bool> EsperarJanelaAsync(NoFluxo no, AgendaDataHora ag, Corrida c)
        {
            var agora = DateTime.Now;
            if (ag.EstaAtiva(agora)) return true;

            var proxima = ag.ProximaAbertura(agora);
            if (proxima == null)
            {
                if (ag.Repetir)
                {
                    c.Ctx.Log($"  🕒 Período {ag.DescricaoPeriodo} já encerrado. Nada a executar.");
                    return false;
                }
                throw new Exception($"O período {ag.DescricaoPeriodo} já terminou.");
            }

            c.Ctx.Log($"  🕒 Fora da janela. Aguardando até {proxima.Value:dd/MM/yyyy HH:mm:ss}...");
            await EsperarAteAsync(proxima.Value, c.Ct);
            return true;
        }

        private async Task EsperarAteAsync(DateTime alvo, CancellationToken ct)
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                while (_pausado) await Task.Delay(100, ct);
                var falta = alvo - DateTime.Now;
                if (falta <= TimeSpan.Zero) return;
                await Task.Delay(falta > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : falta, ct);
            }
        }

        private async Task<bool> ExecutarRepeticaoAsync(NoFluxo no, DefinicaoAcao def, IExecutorAcao executor, AgendaDataHora ag, Corrida c)
        {
            var ct = c.Ct;
            var ctx = c.Ctx;
            var proximo = c.Modelo.Buscar(no.ProximoId);
            if (proximo == null) ctx.Log("  ℹ Nenhum card ligado depois deste: só a variável será atualizada a cada intervalo.");

            int tick = 0;
            _lacosAbertos++;
            try
            {
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    while (_pausado) await Task.Delay(100, ct);

                    var inicio = DateTime.Now;
                    if (!ag.EstaAtiva(inicio)) break;

                    tick++;
                    ctx.Log($"  🕒 Execução #{tick} em {inicio:dd/MM/yyyy HH:mm:ss}");
                    await ExecutarNoAsync(no, def, executor, ctx, ct);

                    try { if (proximo != null && await ExecutarCadeiaAsync(proximo, c)) return true; }
                    catch (ProximoLacoSinal) { ctx.Log("  ⏭ Próximo loop"); }
                    catch (SairLacoSinal) { ctx.Log("  ✕ Sair do loop"); break; }

                    var proxima = inicio + ag.Intervalo;
                    if (proxima > ag.FimDaJanela(inicio)) break;
                    await EsperarAteAsync(proxima, ct);
                }
            }
            finally { _lacosAbertos--; }

            ctx.Log($"  🕒 Janela encerrada após {tick} execução(ões).");
            Marcar(no, EstadoNo.Sucesso);
            return false;
        }

        private async Task<bool> ExecutarNoAsync(NoFluxo no, DefinicaoAcao def, IExecutorAcao executor, ContextoExecucao ctx, CancellationToken ct)
        {
            string politica = no.Texto("emErro", "Stop");
            int tentativas = politica.Equals("Retry", StringComparison.OrdinalIgnoreCase) ? 3 : 1;

            no.Estado = EstadoNo.Executando;
            NoAlterado?.Invoke(no);

            for (int t = 1; t <= tentativas; t++)
            {
                try
                {
                    foreach (var p in def.Propriedades)
                    {
                        if (!p.Habilitada(n => no.Texto(n))) continue;
                        string motivo = p.Validar(no.Texto(p.Nome));
                        if (motivo.Length > 0) throw new Exception(motivo);
                    }

                    await ComCancelamento(executor.ExecutarAsync(def.Executor, no, ctx, ct), ct);
                    no.Estado = EstadoNo.Sucesso;
                    NoAlterado?.Invoke(no);
                    return true;
                }
                catch (OperationCanceledException) { throw; }
                catch (ObjectDisposedException) { throw new OperationCanceledException(ct); }
                catch (Exception ex)
                {
                    Diagnostico?.Invoke($"Falha em '{def.Rotulo}' (tentativa {t}/{tentativas}): {ex}");
                    Log?.Invoke($"  ❌ {def.Rotulo}: {ex.Message}" + (t < tentativas ? $"  (tentativa {t}/{tentativas})" : ""));
                    if (t < tentativas) await Task.Delay(500, ct);
                }
            }

            no.Estado = EstadoNo.Erro;
            NoAlterado?.Invoke(no);

            if (politica.Equals("Continue", StringComparison.OrdinalIgnoreCase))
            {
                Log?.Invoke("  ⊘ Erro ignorado (Em caso de erro = Continue).");
                return true;
            }
            throw new Exception($"Fluxo interrompido em '{no.Titulo(def)}'.");
        }

        private static async Task ComCancelamento(Task tarefa, CancellationToken ct)
        {
            var cancelado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var reg = ct.Register(() => cancelado.TrySetResult());
            if (await Task.WhenAny(tarefa, cancelado.Task) == tarefa) { await tarefa; return; }

            _ = tarefa.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            throw new OperationCanceledException(ct);
        }

        private static NoFluxo? EncontrarInicio(ModeloFluxo modelo, CatalogoAcoes catalogo)
        {
            var inicio = modelo.Nos.FirstOrDefault(n => catalogo.Buscar(n.AcaoId)?.Executor == "fluxo.inicio");
            if (inicio != null) return inicio;

            var alvos = modelo.Nos.Where(n => n.ProximoId != null).Select(n => n.ProximoId!).ToHashSet();
            return modelo.Nos.FirstOrDefault(n => !alvos.Contains(n.Id));
        }
    }
}