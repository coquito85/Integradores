using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text.Json.Nodes;
using Newtonsoft.Json.Linq;
using ExecutorService.GeneratorJs;
using ExecutorService.Processo;
using ReferenciaFactory.Layouts;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace ExecutorService.Controller
{
    /// <summary>
    /// Ponto único do DataAnalyzer. A tela (projeto DataAnalyzer) só hospeda o WebView2, abre as janelas
    /// nativas (<see cref="IDialogosGenerator"/>) e repassa as mensagens para <see cref="ProcessarAsync"/>:
    /// toda a regra passa por aqui (conexões, processos, licença, perfil, execução, histórico, arquivos).
    /// A tela nunca acessa banco, layout, licença ou disco diretamente.
    ///
    ///   tela -> C#:  { id, cmd, args }
    ///   C# -> tela:  { id, ok, data | error }        (resposta de ProcessarAsync)
    ///                { event, data }                  (evento <see cref="Mensagem"/>: "run.progress")
    /// </summary>
    public sealed class DataAnalyzerController
    {
        public static readonly string RaizDataAnalyzer = AppPaths.RaizDataAnalyzer;

        private readonly JsonList _processos = new("processos.json");
        private readonly JsonList _conexoes = new("conexoes.json");
        private readonly JsonList _historicoProcessos = new("historico.json");

        private readonly IDialogosGenerator _ui;
        private readonly ClienteStore _cliente;
        private readonly LicencasHistorico _licencas;
        private CancellationTokenSource? _cts;

        /// <summary>Mensagem pronta (JSON) para a tela. Pode vir de thread de trabalho: quem assina sincroniza com a UI.</summary>
        public event Action<string>? Mensagem;

        public bool EmExecucao { get; private set; }

        public DataAnalyzerController(IDialogosGenerator dialogos)
        {
            _ui = dialogos;
            Directory.CreateDirectory(AppPaths.GeneratorJs);
            _cliente = new ClienteStore(AppPaths.GeneratorJs);
            _licencas = new LicencasHistorico(AppPaths.GeneratorJs);
        }

        // ================================================================== mensagens
        /// <summary>Recebe a mensagem da tela, executa o comando e devolve a resposta (JSON) para a tela.</summary>
        public async Task<string> ProcessarAsync(string mensagemJson)
        {
            int id = 0;
            try
            {
                var comando = JsonHelper.LerComandoTela(mensagemJson);   // { id, cmd, args }
                id = comando.Id;

                var data = await DespacharAsync(comando.Cmd, comando.Args);
                // SerializarTela usa Newtonsoft, que não entende JsonNode (loop em "Parent"): envia o JSON já pronto.
                if (data is JsonNode no) data = new JRaw(no.ToJsonString());
                return JsonHelper.SerializarTela(new { id, ok = true, data });
            }
            catch (GeneratorException ex) { return Erro(id, ex.Message); }
            catch (OperationCanceledException) { return Erro(id, "Operação cancelada."); }
            // Erros de validação do pipeline: a mensagem já é própria para o usuário.
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FileNotFoundException)
            {
                return Erro(id, ex.Message);
            }
            catch (Exception ex) { return Erro(id, "Erro inesperado: " + ex.Message); }
        }

        private static string Erro(int id, string mensagem) => JsonHelper.SerializarTela(new { id, ok = false, error = mensagem });

        private void Emitir(string nome, object data) =>
            Mensagem?.Invoke(JsonHelper.SerializarTela(new { @event = nome, data }));

        private static bool LivreSemLicenca(string cmd) =>
            cmd is "app.info" or "license.get" or "license.import" or "license.request" or "license.saveRequest"
                or "license.history" or "profile.get" or "profile.save"
                or "processos.list" or "conexoes.list" or "janela.cores";   // a tela carrega antes de mostrar o bloqueio

        private static string VersaoApp() =>
            (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version?.ToString(3) ?? "";

        // Os argumentos são lidos com System.Text.Json: o Newtonsoft não monta JsonObject.
        private static JsonObject Objeto(ArgsTela a) =>
            JsonNode.Parse(a.Raiz.ToString()!) as JsonObject ?? throw new GeneratorException("Dados inválidos enviados pela tela.");

        private static JsonObject Processo(ArgsTela a) =>
            Objeto(a)["processo"] as JsonObject ?? throw new GeneratorException("Processo não informado.");

        // ================================================================== comandos
        private async Task<object?> DespacharAsync(string cmd, ArgsTela a)
        {
            if (!LivreSemLicenca(cmd) && !_cliente.Status.Valid)
                throw new GeneratorException("Aplicativo bloqueado: importe a licenca do cliente (.lic) para continuar.");

            switch (cmd)
            {
                case "app.info":
                    return new
                    {
                        versao = VersaoApp() is { Length: > 0 } v ? v : "1.0.0",
                        ambiente = Environment.GetEnvironmentVariable("GENERATORJS_DEV") == "1" ? "DESENVOLVIMENTO" : "PRODUÇÃO",
                        usuario = Environment.UserName,
                        mock = false,
                        arquitetura = Environment.Is64BitProcess ? "x64" : "x86",
                        sistema64 = Environment.Is64BitOperatingSystem,
                    };

                // ---- processos
                case "processos.list": return ListarProcessos();
                case "processos.save": return _processos.Salvar(Objeto(a));
                case "processos.delete":
                    _processos.Remover(JsonHelper.ArgTexto(a, "id"));
                    return null;

                // ---- conexões
                case "conexoes.list": return ListarConexoes();
                case "conexoes.save": return Publica(_conexoes.Salvar(PrepararConexao(Objeto(a))));
                case "conexoes.delete":
                    _conexoes.Remover(JsonHelper.ArgTexto(a, "id"));
                    return null;
                case "conexoes.test": return new { mensagem = await TestarConexaoAsync(Objeto(a)) };
                case "conexoes.tabelas": return await ListarTabelasAsync(JsonHelper.ArgTexto(a, "conexaoId"));
                case "conexoes.colunas":
                    return await ListarColunasAsync(JsonHelper.ArgTexto(a, "conexaoId"), JsonHelper.ArgTexto(a, "esquema"), JsonHelper.ArgTexto(a, "nome"));
                case "consulta.sql": return MontarSql(Processo(a));

                // ---- janelas nativas
                case "janela.cores":
                    {
                        var hex = JsonHelper.ArgTexto(a, "fundo", "#000000").TrimStart('#');
                        if (hex.Length == 6) _ui.AplicarTema(JsonHelper.ArgBool(a, "escuro"), Convert.ToInt32(hex, 16));
                        return null;
                    }
                case "dialog.arquivo":
                    return _ui.EscolherArquivo("Selecionar arquivo", JsonHelper.ArgTexto(a, "filtro", "Todos os arquivos|*.*"), null);
                case "dialog.salvar":
                    return _ui.SalvarArquivo("Salvar como", JsonHelper.ArgTexto(a, "filtro", "Todos os arquivos|*.*"), "");
                case "dialog.pasta": return _ui.EscolherPasta("Selecionar pasta", null);

                // ---- perfil do cliente
                case "profile.get":
                    return GeneratorJsDtos.Perfil(LerPerfil());

                case "profile.save":
                    {
                        var p = new PerfilUsuario
                        {
                            ClienteId = LerPerfil().ClienteId ?? "",   // preserva o identificador do cliente
                            Nome = JsonHelper.ArgTexto(a, "nome").Trim(),
                            Cns_cnpj = JsonHelper.ArgTexto(a, "cns").Trim(),
                            Responsavel = JsonHelper.ArgTexto(a, "responsavel").Trim(),
                            Cargo = (JsonHelper.ArgTexto(a, "cargo") ?? "").Trim(),
                            Contato = JsonHelper.ArgTexto(a, "contato").Trim(),
                            AtualizadoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (p.Nome.Length == 0) throw new GeneratorException("Informe o nome do cliente.");
                        GravarPerfil(p);
                        return GeneratorJsDtos.Perfil(p);
                    }

                // ---- licença
                case "license.get":
                    {
                        var st = _cliente.Status;
                        _licencas.Registrar(st);
                        return GeneratorJsDtos.Licenca(st);
                    }
                case "license.history":
                    {
                        var st = _cliente.Status;
                        _licencas.Registrar(st);
                        return _licencas.Listar(st);
                    }
                case "license.import": return ImportarLicenca();
                case "license.request":
                    return SolicitarLicenca(JsonHelper.ArgTexto(a, "nome"), JsonHelper.ArgTexto(a, "cns"),
                        JsonHelper.ArgTexto(a, "responsavel"), JsonHelper.ArgTexto(a, "email"));
                case "license.saveRequest":
                    return await SalvarSolicitacaoAsync(JsonHelper.ArgTexto(a, "name", "solicitacao-licenca.req"), JsonHelper.ArgTexto(a, "content"));

                // ---- execução
                case "run.preview": return await PreviaAsync(Processo(a), 200);
                case "cubo.dados":
                    {
                        int limite = Objeto(a)["limite"]?.GetValue<int>() ?? 1_000_000;
                        return await PreviaAsync(Processo(a), limite);
                    }
                case "run.execute": return await ExecutarAsync(Processo(a));
                case "run.cancel":
                    Cancelar();
                    return null;

                // ---- histórico
                case "historico.list": return ListarHistorico();
                case "historico.clear":
                    _historicoProcessos.Limpar();
                    return null;

                default:
                    throw new GeneratorException($"Comando desconhecido: {cmd}");
            }
        }

        // ================================================================== perfil do cliente
        private static string CaminhoPerfil() => Path.Combine(AppPaths.GeneratorJs, "perfil.json");

        private static PerfilUsuario LerPerfil() => JsonHelper.LerArquivo(CaminhoPerfil(), new PerfilUsuario());

        private static void GravarPerfil(PerfilUsuario p)
        {
            if (!JsonHelper.GravarArquivo(CaminhoPerfil(), p, out var erro))
                throw new GeneratorException("Nao foi possivel salvar o perfil: " + erro);
        }

        // ================================================================== licença
        // Identificador único do cadastro (64 bits aleatórios), ex.: CLI-7F3A-91C2-B8D4-0E55
        private static string NovoClienteId()
        {
            var hex = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
            return "CLI-" + string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
        }

        private object? ImportarLicenca()
        {
            var arquivo = _ui.EscolherArquivo("Importar licenca do cliente", "Licenca (*.lic)|*.lic|Todos os arquivos (*.*)|*.*", null);
            if (arquivo is null) return null;
            var importada = _cliente.Import(arquivo, LerPerfil().ClienteId);   // confere o identificador
            _licencas.Registrar(importada);
            return GeneratorJsDtos.Licenca(importada);
        }

        private object SolicitarLicenca(string? nome, string? cns, string? responsavel, string? email)
        {
            // O identificador do cliente nasce na primeira solicitação e nunca mais muda.
            var perfil = LerPerfil();
            if (string.IsNullOrWhiteSpace(perfil.ClienteId))
            {
                perfil.ClienteId = NovoClienteId();
                GravarPerfil(perfil);
            }

            var req = new LicenseRequest
            {
                ClienteId = perfil.ClienteId,
                Nome = (nome ?? "").Trim(),
                Cns_cnpj = (cns ?? "").Trim(),
                Responsavel = (responsavel ?? "").Trim(),
                Email = (email ?? "").Trim(),
                Maquina = LicenseRequest.MachineId(),
                Versao = VersaoApp(),
                GeradoEm = DateTime.Now.ToString("yyyy-MM-dd"),
            };
            if (req.Nome.Length == 0) throw new GeneratorException("Informe o nome do cliente.");
            var code = req.Encode();
            RequestLog.Register(code);
            return new { code, maquina = req.Maquina, clienteId = perfil.ClienteId };
        }

        private async Task<string?> SalvarSolicitacaoAsync(string nomeArquivo, string conteudo)
        {
            var destino = _ui.SalvarArquivo("Salvar solicitacao de licenca", "Solicitacao de licenca (*.req)|*.req", nomeArquivo);
            if (destino is null) return null;
            await File.WriteAllTextAsync(destino, conteudo, new System.Text.UTF8Encoding(false));
            return destino;
        }

        // ================================================================== Access (thread STA)
        // Mesma regra do GeneratorJsController: Access só em processo de 32 bits.
        private static readonly HashSet<string> ProvidersDesativados =
            Environment.Is64BitProcess
                ? new(StringComparer.OrdinalIgnoreCase) { "access" }
                : new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Para a ponte/tela desabilitar o provedor na lista.</summary>
        public static bool ProviderDisponivel(string chave) => !ProvidersDesativados.Contains(chave);

        private static bool UsaAccess(JsonObject? c) =>
            c is not null && SourceReader.S(c, "tipo") == "db" &&
            string.Equals(SourceReader.S(c, "provider"), "access", StringComparison.OrdinalIgnoreCase);

        private static void GarantirProvider(JsonObject c)
        {
            if (UsaAccess(c) && !ProviderDisponivel("access"))
                throw new GeneratorException("O Access só está disponível na versão x86 (32 bits) do aplicativo.");
        }

        // O Access fica sempre na mesma thread STA (uma própria, para a janela não travar).
        private static readonly Lazy<BlockingCollection<Action>> FilaAccess = new(() =>
        {
            var fila = new BlockingCollection<Action>();
            var thread = new Thread(() => { foreach (var acao in fila.GetConsumingEnumerable()) acao(); })
            {
                IsBackground = true,
                Name = "Access STA",
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return fila;
        });

        private static Task<T> Rodar<T>(bool access, Func<T> acao, CancellationToken ct = default)
        {
            if (!access) return Task.Run(acao, ct);

            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            FilaAccess.Value.Add(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    tcs.SetResult(acao());
                }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            return tcs.Task;
        }

        // ================================================================== processos, conexões e histórico
        private JsonArray ListarProcessos() => Lista(_processos.Todos());
        private JsonArray ListarConexoes() => Lista(_conexoes.Todos().Select(Publica));
        private JsonArray ListarHistorico() => Lista(_historicoProcessos.Todos().AsEnumerable().Reverse().Take(200));

        private static JsonArray Lista(IEnumerable<JsonObject> itens) => JsonHelper.ParaArray(itens);

        private Task<string> TestarConexaoAsync(JsonObject conexao)
        {
            var c = PrepararConexao(conexao);
            GarantirProvider(c);
            return Rodar(UsaAccess(c), () => TestarConexao(c));
        }

        private static string TestarConexao(JsonObject c)
        {
            var tipo = SourceReader.S(c, "tipo");
            if (tipo == "db")
            {
                using var db = SourceReader.Abrir(c);
                return $"Conectado · {db.Provider.DisplayName} {db.Connection.ServerVersion}";
            }

            var arq = SourceReader.S(c, "arquivo");
            if (string.IsNullOrWhiteSpace(arq)) throw new GeneratorException("Informe o arquivo.");
            if (!File.Exists(arq))
            {
                if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(arq))))
                    return "O arquivo ainda não existe e será criado na primeira gravação (serve como destino).";
                throw new GeneratorException("Arquivo não encontrado: " + arq);
            }
            var t = SourceReader.Ler(c, "", 5);
            return $"Arquivo ok · {t.Colunas.Count} colunas detectadas";
        }

        /// <summary>Senha nova é protegida; em branco, reaproveita a da conexão já salva.</summary>
        private JsonObject PrepararConexao(JsonObject c)
        {
            var antiga = _conexoes.Obter(JsonHelper.ObterId(c));
            var senha = JsonHelper.ObterTexto(c, "senha") ?? "";
            if (JsonHelper.ObterTexto(c, "senhaNova") is { Length: > 0 } nova) c["senha"] = Segredos.Proteger(nova);
            else c["senha"] = JsonHelper.ObterTexto(antiga, "senha") ?? senha;
            c.Remove("senhaNova"); c.Remove("temSenha");
            return c;
        }

        /// <summary>Versão da conexão que pode ir para a tela (sem a senha).</summary>
        private static JsonObject Publica(JsonObject c)
        {
            var o = JsonHelper.Clonar(c)!;
            o["temSenha"] = !string.IsNullOrEmpty(JsonHelper.ObterTexto(o, "senha"));
            o.Remove("senha");
            return o;
        }

        private JsonObject Conexao(string? id) =>
            _conexoes.Obter(id) ?? throw new GeneratorException("Selecione a conexão.");

        private Task<JsonArray> ListarTabelasAsync(string conexaoId)
        {
            var con = Conexao(conexaoId);
            GarantirProvider(con);
            return Rodar(UsaAccess(con), () => EsquemaBanco.Tabelas(con));
        }

        private Task<JsonArray> ListarColunasAsync(string conexaoId, string esquema, string nome)
        {
            var con = Conexao(conexaoId);
            GarantirProvider(con);
            return Rodar(UsaAccess(con), () => EsquemaBanco.Colunas(con, esquema, nome));
        }

        private string MontarSql(JsonObject processo)
        {
            var con = Conexao(JsonHelper.ObterTexto(processo, "origem", "conexaoId"));
            if (processo["consulta"] is not JsonObject consulta) throw new GeneratorException("Consulta não definida.");
            return ConsultaSql.Montar(consulta, SourceReader.S(con, "provider"));
        }

        // ================================================================== execução
        private Task<JsonObject> PreviaAsync(JsonObject processo, int limite)
            => Rodar(OrigemAccess(processo), () => Processar(processo, limite).ParaJson(limite));

        /// <summary>Pública para a tela poder interromper a execução ao fechar a janela.</summary>
        public void Cancelar() => _cts?.Cancel();

        private async Task<JsonObject> ExecutarAsync(JsonObject processo)
        {
            if (EmExecucao) throw new GeneratorException("Já existe uma execução em andamento.");
            EmExecucao = true;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            var inicio = DateTime.Now;
            var hist = new JsonObject
            {
                ["processoId"] = JsonHelper.ObterId(processo),
                ["nome"] = JsonHelper.ObterTexto(processo, "nome"),
                ["inicio"] = inicio.ToString("s"),
            };

            try
            {
                Notificar(5, "Lendo a origem…");
                var res = await Rodar(OrigemAccess(processo), () => Processar(processo, 0, ct), ct);
                Notificar(60, $"{res.Lidas:N0} linhas lidas · {res.Alteracoes:N0} células corrigidas · {res.Removidas:N0} duplicadas removidas");
                foreach (var a in res.Avisos) Notificar(65, a, "aviso");
                if (res.TemCubo) Notificar(80, $"Cubo gerado com {res.LinhasCubo.Count:N0} linhas.");

                var gravadas = await Rodar(DestinoAccess(processo), () => GravarDestino(processo, res, ct), ct);

                hist["status"] = "concluido"; hist["lidas"] = res.Lidas; hist["removidas"] = res.Removidas;
                hist["alteracoes"] = res.Alteracoes; hist["cuboLinhas"] = res.LinhasCubo.Count; hist["gravadas"] = gravadas;
                hist["mensagem"] = gravadas > 0
                    ? $"Concluído · {gravadas:N0} linha(s) gravada(s) no destino."
                    : "Leitura e correção concluídas (sem destino definido).";
                Notificar(100, "Concluído.", "ok");
                return res.ParaJson(200);
            }
            catch (OperationCanceledException) { hist["status"] = "cancelado"; hist["mensagem"] = "Cancelado pelo usuário."; throw; }
            catch (Exception ex) { hist["status"] = "erro"; hist["mensagem"] = ex.Message; throw; }
            finally
            {
                hist["fim"] = DateTime.Now.ToString("s");
                hist["duracaoMs"] = (long)(DateTime.Now - inicio).TotalMilliseconds;
                try { _historicoProcessos.Salvar(hist); } catch { /* histórico é opcional */ }
                EmExecucao = false;
            }
        }

        private bool OrigemAccess(JsonObject proc) =>
            UsaAccess(_conexoes.Obter(JsonHelper.ObterTexto(proc, "origem", "conexaoId")));

        private bool DestinoAccess(JsonObject proc) =>
            UsaAccess(_conexoes.Obter(JsonHelper.ObterTexto(proc["destino"] as JsonObject, "conexaoId")));

        private ResultadoPipeline Processar(JsonObject proc, int limite, CancellationToken ct = default)
        {
            var con = _conexoes.Obter(JsonHelper.ObterTexto(proc, "origem", "conexaoId"))
                      ?? throw new GeneratorException("Selecione a conexão de origem.");
            GarantirProvider(con);
            var objeto = SourceReader.S(con, "tipo") == "db" && ConsultaSql.Definida(proc)
                ? ConsultaSql.Montar((JsonObject)proc["consulta"]!, SourceReader.S(con, "provider"))
                : JsonHelper.ObterTexto(proc, "origem", "objeto") ?? "";
            var tabela = SourceReader.Ler(con, objeto, limite, ct);
            return Pipeline.Executar(tabela, proc);
        }

        private int GravarDestino(JsonObject proc, ResultadoPipeline res, CancellationToken ct)
        {
            var dest = proc["destino"] as JsonObject;
            var dcId = JsonHelper.ObterTexto(dest, "conexaoId");
            if (dest is null || string.IsNullOrEmpty(dcId))
            {
                Notificar(95, "Sem destino definido: os dados foram apenas lidos e corrigidos.", "aviso");
                return 0;
            }

            var con = _conexoes.Obter(dcId) ?? throw new GeneratorException("A conexão de destino não existe mais. Selecione outra.");
            GarantirProvider(con);
            var conteudo = SourceReader.S(dest, "conteudo") is { Length: > 0 } cont ? cont : "dados";
            var objeto = SourceReader.S(dest, "objeto").Trim();
            var modo = SourceReader.S(dest, "modo");
            var chave = SourceReader.S(dest, "chave");
            int lote = int.TryParse(SourceReader.S(dest, "lote"), out var lt) && lt > 0 ? lt : 1000;

            bool dados = conteudo is "dados" or "ambos", cubo = conteudo is "cubo" or "ambos";
            if (cubo && !res.TemCubo) throw new GeneratorException("O destino pede o cubo, mas o cubo está desligado ou sem dimensões/medidas.");

            int total = 0, feitas = 0;
            int alvo = (dados ? res.Corrigido.Count : 0) + (cubo ? res.LinhasCubo.Count : 0);

            void Grava(string rotulo, JsonObject c, string obj, IReadOnlyList<string> cols, IReadOnlyList<string?[]> linhas)
            {
                Notificar(85, $"Gravando {rotulo} ({linhas.Count:N0} linhas)…");
                int baseFeitas = feitas;
                var r = DestinationWriter.Gravar(c, obj, modo, chave, lote, cols, linhas,
                    n => Notificar(85 + (int)(10.0 * (baseFeitas + n) / Math.Max(1, alvo)), $"{baseFeitas + n:N0} de {alvo:N0} linhas gravadas…"), ct);
                feitas += linhas.Count;
                total += r.Inseridas + r.Atualizadas;
                foreach (var a in r.Avisos) Notificar(90, a, "aviso");
                Notificar(95, r.Atualizadas > 0
                    ? $"{rotulo}: {r.Inseridas:N0} inserida(s), {r.Atualizadas:N0} atualizada(s) → {r.Destino}"
                    : $"{rotulo}: {r.Inseridas:N0} linha(s) gravada(s) → {r.Destino}", "ok");
            }

            if (dados)
            {
                var (colunas, linhas) = Mapear(dest, res);
                Grava("dados corrigidos", con, objeto, colunas, linhas);
            }
            if (cubo)
            {
                var (c2, o2) = conteudo == "ambos" ? DestinoCubo(con, objeto) : (con, objeto);
                Grava("cubo", c2, o2, res.ColunasCubo, res.LinhasCubo);
            }
            return total;
        }

        private static (IReadOnlyList<string> Colunas, IReadOnlyList<string?[]> Linhas) Mapear(JsonObject destino, ResultadoPipeline res)
        {
            var mapa = (destino["mapa"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
            var chave = $"{SourceReader.S(destino, "conexaoId")}|{SourceReader.S(destino, "objeto")}";
            if (mapa.Count == 0 || SourceReader.S(destino, "mapaChave") != chave) return (res.Colunas, res.Corrigido);

            var indices = new List<int>();
            var nomes = new List<string>();
            foreach (var m in mapa)
            {
                var de = SourceReader.S(m, "de");
                var i = res.Colunas.FindIndex(c => string.Equals(c, de, StringComparison.OrdinalIgnoreCase));
                if (i < 0) throw new GeneratorException($"O campo de origem '{de}' do mapeamento não existe mais. Revise o mapeamento.");
                indices.Add(i);
                nomes.Add(SourceReader.S(m, "para"));
            }
            return (nomes, res.Corrigido.Select(l => indices.Select(i => l[i]).ToArray()).ToList());
        }

        private static (JsonObject con, string objeto) DestinoCubo(JsonObject con, string objeto)
        {
            var tipo = SourceReader.S(con, "tipo");
            if (tipo is "csv" or "txt" or "json" or "xml")
            {
                var c2 = JsonHelper.Clonar(con)!;
                var a = SourceReader.S(con, "arquivo");
                c2["arquivo"] = Path.Combine(Path.GetDirectoryName(a) ?? "", Path.GetFileNameWithoutExtension(a) + "_cubo" + Path.GetExtension(a));
                return (c2, objeto);
            }
            if (tipo == "xl") return (con, (objeto.Length == 0 ? "Dados" : objeto) + "_CUBO");
            return (con, objeto.Length == 0 ? objeto : objeto + "_CUBO");
        }

        private void Notificar(int pct, string msg, string nivel = "info")
            => Emitir("run.progress", new { pct, msg, nivel, hora = DateTime.Now.ToString("HH:mm:ss") });
    }
}