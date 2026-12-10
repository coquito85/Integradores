using System.IO;
using System.Text.Json.Nodes;
using ExecutorService.Processo;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace ExecutorService.Controller
{
    /// <summary>Andamento de uma execução (vira o evento "run.progress" na interface).</summary>
    public sealed record ProgressoProcesso(int Pct, string Msg, string Nivel, string Hora);

    /// <summary>
    /// Ponto único do processo de dados (Origem → Correções → Cubo → Destino).
    /// A interface (ponte WebView2) só traduz JSON e chama este controller; toda a regra passa por aqui:
    /// cadastros (processos, conexões, histórico), teste de conexão, prévia, execução, gravação no destino e cancelamento.
    ///
    /// Não depende de interface: o evento <see cref="Progresso"/> é disparado da thread que executa
    /// (quem assina é quem sincroniza com a thread de UI). Os dados trafegam como JSON (JsonObject),
    /// sem classes de modelo, para a interface evoluir sem recompilar o contrato.
    /// </summary>
    public sealed class DataAnalyzerController
    {
        private readonly JsonList _processos = new("processos.json");
        private readonly JsonList _conexoes = new("conexoes.json");
        private readonly JsonList _historico = new("historico.json");
        public readonly static string RaizDataAnalyzer = AppPaths.RaizDataAnalyzer;
        private CancellationTokenSource? _cts;

        public event Action<ProgressoProcesso>? Progresso;

        public bool EmExecucao { get; private set; }

        // ================================================================== cadastros
        public JsonArray ListarProcessos() => Lista(_processos.Todos());
        public JsonObject SalvarProcesso(JsonObject processo) => _processos.Salvar(processo);
        public void ExcluirProcesso(string id) => _processos.Remover(id);

        public JsonArray ListarConexoes() => Lista(_conexoes.Todos().Select(Publica));
        public JsonObject SalvarConexao(JsonObject conexao) => Publica(_conexoes.Salvar(PrepararConexao(conexao)));
        public void ExcluirConexao(string id) => _conexoes.Remover(id);

        public JsonArray ListarHistorico() => Lista(_historico.Todos().AsEnumerable().Reverse().Take(200));
        public void LimparHistorico() => _historico.Limpar();

        private static JsonArray Lista(IEnumerable<JsonObject> itens) => JsonHelper.ParaArray(itens);

        // ================================================================== conexões
        /// <summary>Testa uma conexão (banco: abre e lê a versão; arquivo: confere que existe e detecta colunas).</summary>
        public Task<string> TestarConexaoAsync(JsonObject conexao)
        {
            var c = PrepararConexao(conexao);
            return Task.Run(() => TestarConexao(c));
        }

        private static string TestarConexao(JsonObject c)
        {
            var tipo = SourceReader.S(c, "tipo");
            if (tipo == "db")
            {
                using var cn = FabricaConexao.Criar(c);
                cn.Open();
                return $"Conectado · {cn.GetType().Name.Replace("Connection", "")} {cn.ServerVersion}";
            }

            var arq = SourceReader.S(c, "arquivo");
            if (string.IsNullOrWhiteSpace(arq)) throw new ArgumentException("Informe o arquivo.");
            if (!File.Exists(arq))
            {
                // destino novo: o arquivo é criado na primeira gravação
                if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(arq))))
                    return "O arquivo ainda não existe e será criado na primeira gravação (serve como destino).";
                throw new FileNotFoundException("Arquivo não encontrado: " + arq);
            }
            var t = SourceReader.Ler(c, "", 5);
            return $"Arquivo ok · {t.Colunas.Count} colunas detectadas";
        }

        private JsonObject PrepararConexao(JsonObject c)
        {
            // senha nova -> criptografa; vazia -> mantém a já gravada; já protegida passa direto
            var antiga = _conexoes.Obter(JsonHelper.ObterId(c));
            var senha = JsonHelper.ObterTexto(c, "senha") ?? "";
            if (JsonHelper.ObterTexto(c, "senhaNova") is { Length: > 0 } nova) c["senha"] = Segredos.Proteger(nova);
            else c["senha"] = JsonHelper.ObterTexto(antiga, "senha") ?? senha;
            c.Remove("senhaNova"); c.Remove("temSenha");
            return c;
        }

        /// <summary>Versão da conexão que vai para a interface: nunca leva a senha.</summary>
        private static JsonObject Publica(JsonObject c)
        {
            var o = JsonHelper.Clonar(c)!;
            o["temSenha"] = !string.IsNullOrEmpty(JsonHelper.ObterTexto(o, "senha"));
            o.Remove("senha");
            return o;
        }

        // ================================================================== esquema e consulta
        public Task<JsonArray> ListarTabelasAsync(string conexaoId)
        {
            var con = Conexao(conexaoId);
            return Task.Run(() => EsquemaBanco.Tabelas(con));
        }

        public Task<JsonArray> ListarColunasAsync(string conexaoId, string esquema, string nome)
        {
            var con = Conexao(conexaoId);
            return Task.Run(() => EsquemaBanco.Colunas(con, esquema, nome));
        }

        public string MontarSql(JsonObject processo)
        {
            var con = Conexao(JsonHelper.ObterTexto(processo, "origem", "conexaoId"));
            if (processo["consulta"] is not JsonObject consulta) throw new InvalidOperationException("Consulta não definida.");
            return ConsultaSql.Montar(consulta, SourceReader.S(con, "provider"));
        }

        private JsonObject Conexao(string? id) =>
            _conexoes.Obter(id) ?? throw new InvalidOperationException("Selecione a conexão.");

        // ================================================================== execução
        /// <summary>Lê (até <paramref name="limite"/> linhas), corrige e monta o cubo, sem gravar nada.</summary>
        public Task<JsonObject> PreviaAsync(JsonObject processo, int limite = 200)
            => Task.Run(() => Processar(processo, limite).ParaJson(limite));

        public void Cancelar() => _cts?.Cancel();

        /// <summary>Processo completo: lê a origem, corrige, monta o cubo, grava no destino e registra no histórico.</summary>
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
                var res = await Task.Run(() => Processar(processo, 0, ct), ct);
                Notificar(60, $"{res.Lidas:N0} linhas lidas · {res.Alteracoes:N0} células corrigidas · {res.Removidas:N0} duplicadas removidas");
                foreach (var a in res.Avisos) Notificar(65, a, "aviso");
                if (res.TemCubo) Notificar(80, $"Cubo gerado com {res.LinhasCubo.Count:N0} linhas.");

                var gravadas = await Task.Run(() => GravarDestino(processo, res, ct), ct);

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

        /// <summary>Origem + correções + cubo (em memória). Usado pela prévia e pela execução.</summary>
        private ResultadoPipeline Processar(JsonObject proc, int limite, CancellationToken ct = default)
        {
            var con = _conexoes.Obter(JsonHelper.ObterTexto(proc, "origem", "conexaoId"))
                      ?? throw new InvalidOperationException("Selecione a conexão de origem.");
            var objeto = SourceReader.S(con, "tipo") == "db" && ConsultaSql.Definida(proc)
                ? ConsultaSql.Montar((JsonObject)proc["consulta"]!, SourceReader.S(con, "provider"))
                : JsonHelper.ObterTexto(proc, "origem", "objeto") ?? "";
            var tabela = SourceReader.Ler(con, objeto, limite, ct);
            return Pipeline.Executar(tabela, proc);
        }

        // ================================================================== destino
        /// <summary>Grava dados e/ou cubo no destino do processo. Devolve o total de linhas gravadas (0 = sem destino).</summary>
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

        /// <summary>Quando grava dados e cubo no mesmo destino, o cubo vai para "tabela_CUBO" / "arquivo_cubo.ext".</summary>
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
            => Progresso?.Invoke(new ProgressoProcesso(pct, msg, nivel, DateTime.Now.ToString("HH:mm:ss")));
    }
}