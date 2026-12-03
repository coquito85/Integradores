using ExecutorService.Acoes;
using ExecutorService.Engine;
using ExecutorService.Executores;
using ExecutorService.Model;


namespace ExecutorService.Controller
{

    // ══ Motor ═════════════════════════════════════════════════════════════════
    /// <summary>
    /// Percorre a cadeia de nos a partir do "Início", valida as propriedades pelas regras do XML (tipo/min/max/lista)
    /// e chama o executor registrado. Eventos sao disparados na thread de quem chamou ExecutarAsync (a da tela).
    /// </summary>
    public sealed class FluxoController
    {
        private CancellationTokenSource? _cts;
        private volatile bool _pausado;
        private int _lacosAbertos;   // quantos laços estão rodando agora (Próximo/Sair só valem dentro de um)

        /// <summary>Tudo o que a cadeia (e os laços, que a chamam de novo para o corpo) precisa para andar.</summary>
        private sealed record Corrida(ModeloFluxo Modelo, CatalogoAcoes Catalogo, RegistroExecutores Registro, ContextoExecucao Ctx, string? InicioId, CancellationToken Ct);

        public bool EmExecucao { get; private set; }
        public bool Pausado => _pausado;

        public event Action<NoFluxo>? NoAlterado;
        public event Action<string>? Log;
        public event Action? EstadoMudou;   // iniciou, pausou, retomou, terminou

        public void Pausar() { if (EmExecucao && !_pausado) { _pausado = true; Log?.Invoke("⏸ Execução pausada."); EstadoMudou?.Invoke(); } }
        public void Retomar() { if (EmExecucao && _pausado) { _pausado = false; Log?.Invoke("▶ Execução retomada."); EstadoMudou?.Invoke(); } }
        public void Parar() { if (EmExecucao) { _cts?.Cancel(); _pausado = false; } }

        /// <param name="inicioId">Null = comeca no "Início". Informado = "Executar a partir daqui" (comeca neste no).</param>
        public async Task ExecutarAsync(ModeloFluxo modelo, CatalogoAcoes catalogo, RegistroExecutores registro, AutoItController autoIt, string? inicioId = null)
        {
            if (EmExecucao) return;
            EmExecucao = true;
            _pausado = false;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            var ctx = new ContextoExecucao(autoIt, m => Log?.Invoke(m));

            // Atalhos globais durante a execucao (como no original): Esc/F7 = parar, F6 = pausar/retomar.
            Action pausarOuRetomar = () => { if (_pausado) Retomar(); else Pausar(); };
            GlobalHook.StopRequested += Parar;
            GlobalHook.PauseRequested += pausarOuRetomar;
            GlobalHook.Install();

            foreach (var n in modelo.Nos) { n.Estado = EstadoNo.Normal; NoAlterado?.Invoke(n); }
            EstadoMudou?.Invoke();
            Log?.Invoke("▶ Executando fluxo...");

            try
            {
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
            catch (Exception ex) { Log?.Invoke($"❌ Erro: {ex.Message}"); }
            finally
            {
                GlobalHook.StopRequested -= Parar;
                GlobalHook.PauseRequested -= pausarOuRetomar;
                GlobalHook.Uninstall();
                EmExecucao = false;
                _pausado = false;
                _cts?.Dispose();
                _cts = null;
                EstadoMudou?.Invoke();
            }
        }

        /// <summary>Próximo nó depois de "atual": num laço a 1ª saída é o corpo, então o caminho normal é a 2ª ("depois").</summary>

    
        private static NoFluxo? ProximoDe(NoFluxo atual, DefinicaoAcao def, ModeloFluxo modelo)
        {
            if (!Laco.EhRepeticao(def.Executor) && !Condicao.EhCondicao(def.Executor))
                return modelo.Buscar(atual.ProximoId);
            var saidas = atual.Saidas();
            return saidas.Count > 1 ? modelo.Buscar(saidas[1]) : null;
        }
        private static void ValidarPropriedades(NoFluxo no, DefinicaoAcao def)
        {
            foreach (var p in def.Propriedades)
            {
                string motivo = p.Validar(no.Texto(p.Nome));
                if (motivo.Length > 0) throw new Exception(motivo);
            }
        }

        private void Marcar(NoFluxo no, EstadoNo estado) { no.Estado = estado; NoAlterado?.Invoke(no); }

        /// <summary>Anda pela cadeia a partir de "atual". Devolve true se chegou no nó Fim (encerra o fluxo todo, mesmo de dentro de um laço).</summary>
        private async Task<bool> ExecutarCadeiaAsync(NoFluxo? atual, Corrida c)
        {
            var ct = c.Ct;
            var visitados = new HashSet<string>();   // por cadeia: o corpo de um laço começa limpo a cada volta

            while (atual != null)
            {
                ct.ThrowIfCancellationRequested();
                while (_pausado) await Task.Delay(100, ct);

                if (!visitados.Add(atual.Id))
                    throw new Exception("Ciclo detectado: um nó foi alcançado duas vezes. Para repetir passos use um card de laço (For, While, ForEach).");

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

                // ── laços: o motor roda o corpo (1ª saída) e depois segue pela 2ª saída ──
                if (Laco.EhRepeticao(def.Executor))
                {
                    Log?.Invoke($"▶ {atual.Titulo(def)}");
                    if (await ExecutarLacoAsync(atual, def, c)) return true;
                    atual = ProximoDe(atual, def, c.Modelo);
                    continue;
                }
                // ── condições: 1ª saída = ✓ Sim, 2ª saída = ✗ Não (Else If = outra condição ligada na 2ª) ──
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

                        string a = c.Ctx.Resolver(atual.Texto("valorA"));
                        string b = c.Ctx.Resolver(atual.Texto("valorB"));
                        bool verdadeiro = AvaliadorCondicao.Avaliar(a, atual.Texto("operador", "igual a"), b);
                        c.Ctx.Log($"  ❓ '{a}' {atual.Texto("operador", "igual a")} '{b}' → {(verdadeiro ? "VERDADEIRO (✓ Sim)" : "FALSO (✗ Não)")}");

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
                    atual = destino;   // segue pelo ramo escolhido (mesma cadeia: a detecção de ciclo continua valendo)
                    continue;
                }
                // ── Próximo loop / Sair do loop (com condição opcional) ──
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

                // ── Aguardar ação manual: pausa o motor até o usuário clicar em Retomar (ou F6) ──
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
                bool continuar = await ExecutarNoAsync(atual, def, executor, c.Ctx, ct);
                if (!continuar) return true;

                if (def.Executor.Equals("fluxo.fim", StringComparison.OrdinalIgnoreCase)) return true;
                atual = c.Modelo.Buscar(atual.ProximoId);
            }
            return false;
        }

        /// <summary>
        /// Roda um laço: 1ª saída = corpo (repetido), 2ª saída = depois (o chamador segue por ela). Respeita pausa e Esc a cada volta,
        /// o limite "Máximo de repetições" e o intervalo. Devolve true se o corpo chegou no nó Fim.
        /// </summary>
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

        /// <summary>false = interromper o fluxo (erro com emErro=Stop).</summary>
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
                        string motivo = p.Validar(no.Texto(p.Nome));
                        if (motivo.Length > 0) throw new Exception(motivo);
                    }

                    await ComCancelamento(executor.ExecutarAsync(def.Executor, no, ctx, ct), ct);
                    no.Estado = EstadoNo.Sucesso;
                    NoAlterado?.Invoke(no);
                    return true;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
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

        /// <summary>
        /// Espera a acao, mas devolve OperationCanceledException assim que o usuario cancela (Esc/Parar), sem esperar
        /// terminar passos do AutoIt que nao aceitam token (clicar, arrastar, digitar). A acao em curso e so abandonada.
        /// </summary>
        private static async Task ComCancelamento(Task tarefa, CancellationToken ct)
        {
            var cancelado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var reg = ct.Register(() => cancelado.TrySetResult());
            if (await Task.WhenAny(tarefa, cancelado.Task) == tarefa) { await tarefa; return; }

            _ = tarefa.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);   // observa o erro da acao abandonada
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