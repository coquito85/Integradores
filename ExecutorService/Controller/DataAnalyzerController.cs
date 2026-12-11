using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text.Json.Nodes;
using ExecutorService.Processo;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace ExecutorService.Controller
{
    /// <summary>
    /// Ponto único do DataAnalyzer. A tela só hospeda o WebView2 e repassa as mensagens para <see cref="ProcessarAsync"/>.
    ///   tela -> C#:  { id, action, payload }
    ///   C# -> tela:  { id, ok, data | error }  ou  { event, data }
    /// </summary>
    public sealed class DataAnalyzerController
    {
        private readonly JsonList _processos = new("processos.json");
        private readonly JsonList _conexoes = new("conexoes.json");
        private readonly JsonList _historico = new("historico.json");
        public readonly static string RaizDataAnalyzer = AppPaths.RaizDataAnalyzer;
        private CancellationTokenSource? _cts;
        private readonly IHostDataAnalyzer _host;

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
                throw new InvalidOperationException("O Access só está disponível na versão x86 (32 bits) do aplicativo.");
        }

        // Como no GeneratorJS, o Access fica sempre na mesma thread STA (lá é a da tela;
        // aqui é uma própria, para a janela não travar).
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

        /// <summary>Mensagem pronta (JSON) para a tela. Pode vir de thread de trabalho.</summary>
        public event Action<string>? Mensagem;

        public DataAnalyzerController(IHostDataAnalyzer host) => _host = host;

        public bool EmExecucao { get; private set; }

        // ================================================================== mensagens
        public async Task<string> ProcessarAsync(string mensagemJson)
        {
            string? id = null;
            try
            {
                var msg = JsonNode.Parse(mensagemJson)!;
                id = msg["id"]?.ToString();
                var dados = await DespacharAsync(msg["action"]?.ToString() ?? "", msg["payload"]);
                return new JsonObject { ["id"] = id, ["ok"] = true, ["data"] = dados }.ToJsonString();
            }
            catch (OperationCanceledException) { return Erro(id, "Operação cancelada."); }
            catch (Exception ex) { return Erro(id, ex.Message); }
        }

        private static string Erro(string? id, string mensagem) =>
            new JsonObject { ["id"] = id, ["ok"] = false, ["error"] = mensagem }.ToJsonString();

        private async Task<JsonNode?> DespacharAsync(string acao, JsonNode? p)
        {
            switch (acao)
            {
                case "app.info":
                    return new JsonObject
                    {
                        ["versao"] = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0",
                        ["ambiente"] = "DESENVOLVIMENTO",
                        ["usuario"] = Environment.UserName,
                        ["mock"] = false,
                        ["arquitetura"] = Environment.Is64BitProcess ? "x64" : "x86",
                        ["sistema64"] = Environment.Is64BitOperatingSystem,
                    };

                case "processos.list": return ListarProcessos();
                case "processos.save": return SalvarProcesso((JsonObject)p!);
                case "processos.delete": ExcluirProcesso(p!["id"]!.ToString()); return null;

                case "conexoes.list": return ListarConexoes();
                case "conexoes.save": return SalvarConexao((JsonObject)p!);
                case "conexoes.delete": ExcluirConexao(p!["id"]!.ToString()); return null;
                case "conexoes.test":
                    return new JsonObject { ["mensagem"] = await TestarConexaoAsync((JsonObject)p!) };

                case "conexoes.tabelas": return await ListarTabelasAsync(p!["conexaoId"]!.ToString());
                case "conexoes.colunas":
                    return await ListarColunasAsync(p!["conexaoId"]!.ToString(), p["esquema"]?.ToString() ?? "", p["nome"]?.ToString() ?? "");
                case "consulta.sql": return MontarSql((JsonObject)p!["processo"]!);

                case "dialog.arquivo": return _host.EscolherArquivo(p?["filtro"]?.ToString() ?? "Todos os arquivos|*.*");
                case "dialog.salvar": return _host.SalvarArquivo(p?["filtro"]?.ToString() ?? "Todos os arquivos|*.*");
                case "dialog.pasta": return _host.EscolherPasta();

                case "conta.get":
                case "profile.get": return _host.ObterConta();
                case "conta.save":
                case "profile.save": return _host.SalvarConta(p);

                case "license.get":
                    return new JsonObject
                    {
                        ["valid"] = true,
                        ["bypass"] = true,
                        ["message"] = "Modo desenvolvimento: licença não verificada.",
                        ["layouts"] = new JsonArray(),
                    };
                case "license.history": return new JsonArray();
                case "license.import":
                case "license.request":
                case "license.saveRequest":
                    throw new NotSupportedException("Licença ainda não implementada no DataAnalyzer.");

                case "run.preview": return await PreviaAsync((JsonObject)p!["processo"]!, 200);
                case "cubo.dados":
                    {
                        int limite = p!["limite"]?.GetValue<int>() ?? 1_000_000;
                        return await PreviaAsync((JsonObject)p["processo"]!, limite);
                    }
                case "run.execute": return await ExecutarAsync((JsonObject)p!["processo"]!);
                case "run.cancel": Cancelar(); return null;

                case "historico.list": return ListarHistorico();
                case "historico.clear": LimparHistorico(); return null;

                default: throw new NotSupportedException("Ação desconhecida: " + acao);
            }
        }

        // ================================================================== processos e conexões
        public JsonArray ListarProcessos() => Lista(_processos.Todos());
        public JsonObject SalvarProcesso(JsonObject processo) => _processos.Salvar(processo);
        public void ExcluirProcesso(string id) => _processos.Remover(id);

        public JsonArray ListarConexoes() => Lista(_conexoes.Todos().Select(Publica));
        public JsonObject SalvarConexao(JsonObject conexao) => Publica(_conexoes.Salvar(PrepararConexao(conexao)));
        public void ExcluirConexao(string id) => _conexoes.Remover(id);

        public JsonArray ListarHistorico() => Lista(_historico.Todos().AsEnumerable().Reverse().Take(200));
        public void LimparHistorico() => _historico.Limpar();

        private static JsonArray Lista(IEnumerable<JsonObject> itens) => JsonHelper.ParaArray(itens);

        public Task<string> TestarConexaoAsync(JsonObject conexao)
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
            if (string.IsNullOrWhiteSpace(arq)) throw new ArgumentException("Informe o arquivo.");
            if (!File.Exists(arq))
            {
                if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(arq))))
                    return "O arquivo ainda não existe e será criado na primeira gravação (serve como destino).";
                throw new FileNotFoundException("Arquivo não encontrado: " + arq);
            }
            var t = SourceReader.Ler(c, "", 5);
            return $"Arquivo ok · {t.Colunas.Count} colunas detectadas";
        }

        private JsonObject PrepararConexao(JsonObject c)
        {
            var antiga = _conexoes.Obter(JsonHelper.ObterId(c));
            var senha = JsonHelper.ObterTexto(c, "senha") ?? "";
            if (JsonHelper.ObterTexto(c, "senhaNova") is { Length: > 0 } nova) c["senha"] = Segredos.Proteger(nova);
            else c["senha"] = JsonHelper.ObterTexto(antiga, "senha") ?? senha;
            c.Remove("senhaNova"); c.Remove("temSenha");
            return c;
        }

        private static JsonObject Publica(JsonObject c)
        {
            var o = JsonHelper.Clonar(c)!;
            o["temSenha"] = !string.IsNullOrEmpty(JsonHelper.ObterTexto(o, "senha"));
            o.Remove("senha");
            return o;
        }

        public Task<JsonArray> ListarTabelasAsync(string conexaoId)
        {
            var con = Conexao(conexaoId);
            GarantirProvider(con);
            return Rodar(UsaAccess(con), () => EsquemaBanco.Tabelas(con));
        }

        public Task<JsonArray> ListarColunasAsync(string conexaoId, string esquema, string nome)
        {
            var con = Conexao(conexaoId);
            GarantirProvider(con);
            return Rodar(UsaAccess(con), () => EsquemaBanco.Colunas(con, esquema, nome));
        }

        public string MontarSql(JsonObject processo)
        {
            var con = Conexao(JsonHelper.ObterTexto(processo, "origem", "conexaoId"));
            if (processo["consulta"] is not JsonObject consulta) throw new InvalidOperationException("Consulta não definida.");
            return ConsultaSql.Montar(consulta, SourceReader.S(con, "provider"));
        }

        private JsonObject Conexao(string? id) =>
            _conexoes.Obter(id) ?? throw new InvalidOperationException("Selecione a conexão.");

        public Task<JsonObject> PreviaAsync(JsonObject processo, int limite = 200)
            => Rodar(OrigemAccess(processo), () => Processar(processo, limite).ParaJson(limite));

        public void Cancelar() => _cts?.Cancel();

        public async Task<JsonObject> ExecutarAsync(JsonObject processo)
        {
            if (EmExecucao) throw new InvalidOperationException("Já existe uma execução em andamento.");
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
                _historico.Salvar(hist);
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
                      ?? throw new InvalidOperationException("Selecione a conexão de origem.");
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

            var con = _conexoes.Obter(dcId) ?? throw new InvalidOperationException("A conexão de destino não existe mais. Selecione outra.");
            GarantirProvider(con);
            var conteudo = SourceReader.S(dest, "conteudo") is { Length: > 0 } cont ? cont : "dados";
            var objeto = SourceReader.S(dest, "objeto").Trim();
            var modo = SourceReader.S(dest, "modo");
            var chave = SourceReader.S(dest, "chave");
            int lote = int.TryParse(SourceReader.S(dest, "lote"), out var lt) && lt > 0 ? lt : 1000;

            bool dados = conteudo is "dados" or "ambos", cubo = conteudo is "cubo" or "ambos";
            if (cubo && !res.TemCubo) throw new InvalidOperationException("O destino pede o cubo, mas o cubo está desligado ou sem dimensões/medidas.");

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
                if (i < 0) throw new InvalidOperationException($"O campo de origem '{de}' do mapeamento não existe mais. Revise o mapeamento.");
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
            => Mensagem?.Invoke(new JsonObject
            {
                ["event"] = "run.progress",
                ["data"] = new JsonObject
                {
                    ["pct"] = pct,
                    ["msg"] = msg,
                    ["nivel"] = nivel,
                    ["hora"] = DateTime.Now.ToString("HH:mm:ss"),
                },
            }.ToJsonString());
    }
}