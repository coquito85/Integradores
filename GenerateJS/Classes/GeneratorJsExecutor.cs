using ReferenciaFactory.Classes;
using ReferenciaFactory.Gerador;
using ReferenciaFactory.Layouts;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace GenerateJS.Classes
{
    /// <summary>
    /// Ponto unico de entrada do GeneratorJS. A tela (GenerateJS) so conversa com esta classe: ela recebe a ordem,
    /// aciona o ReferenciaFactory (regras, bancos, geracao do JSON) e o ReferenciaStandard (arquivos, XML, caminhos)
    /// e devolve o resultado. A tela nunca acessa banco, layout ou disco diretamente.
    /// </summary>
    public sealed class GeneratorJsExecutor
    {
        private readonly ClienteStore _cartorio;
        private readonly LayoutCatalog _layouts;
        private readonly ProfileStore _profiles;
        private readonly GeneratorEngine _engine;
        private readonly HistoricoStore _historico;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CancellationTokenSource> _execucoes = new();

        public GeneratorJsExecutor()
        {
            Directory.CreateDirectory(AppPaths.GeneratorJs);
            _cartorio = new ClienteStore(AppPaths.GeneratorJs);
            _layouts = new LayoutCatalog(_cartorio);
            _profiles = new ProfileStore(AppPaths.GeneratorJs);
            _engine = new GeneratorEngine(_layouts, _profiles);
            _historico = new HistoricoStore(AppPaths.GeneratorJs);
        }

        // ------------------------------------------------------------------ informacoes
        public string PastaDados => AppPaths.GeneratorJs;
        public string PastaLayoutsUsuario => AppPaths.LayoutsUsuario;
        public string PastaSaidaPadrao => AppPaths.SaidaPadrao;
        public IReadOnlyList<string> ErrosDeLayout => _layouts.LoadErrors;

        // ------------------------------------------------------------------ bancos
        public IReadOnlyList<ProviderInfo> Provedores => ProviderCatalog.All;

        public bool EhCampoSecreto(string id) => ProviderCatalog.IsSecretField(id);

        public List<ConnectionProfile> ListarConexoes() => _profiles.LoadStored();

        public ConnectionProfile SalvarConexao(ConnectionProfile conexao) => _profiles.Save(conexao);

        public void ExcluirConexao(string id) => _profiles.Delete(id);

        /// <summary>Conexao padrao: ja vem selecionada na tela Gerar JSON.</summary>
        public string? ConexaoPadraoId => _profiles.GetDefaultId();

        public void DefinirConexaoPadrao(string? id) => _profiles.SetDefaultId(id);

        /// <summary>Testa a conexao do formulario; campos secretos em branco reaproveitam os da conexao ja salva.</summary>
        public Task<TestResult> TestarConexaoAsync(ConnectionProfile rascunho) =>
            DatabaseConnection.TestAsync(MesclarSegredos(rascunho));

        public async Task<List<string>> ListarTabelasAsync(string conexaoId)
        {
            using var s = await DatabaseConnection.OpenAsync(_profiles.GetDecrypted(conexaoId));
            var tabelas = await s.ListTablesAsync();
            return tabelas.Select(t => t.FullName).ToList();
        }

        public async Task<List<ColumnRef>> ListarColunasAsync(string conexaoId, string tabela)
        {
            using var s = await DatabaseConnection.OpenAsync(_profiles.GetDecrypted(conexaoId));
            var tabelas = await s.ListTablesAsync();
            var t = tabelas.FirstOrDefault(x => x.FullName.Equals(tabela, StringComparison.OrdinalIgnoreCase))
                    ?? throw new GeneratorException($"Tabela '{tabela}' nao encontrada.");
            return await s.ListColumnsAsync(t);
        }

        private ConnectionProfile MesclarSegredos(ConnectionProfile rascunho)
        {
            var salva = _profiles.LoadStored().FirstOrDefault(x => x.Id == rascunho.Id);
            if (salva is null) return rascunho;

            var dec = ProfileStore.Decrypt(salva);
            if (dec.ProviderKey == rascunho.ProviderKey)
            {
                foreach (var chave in dec.Fields.Keys.Where(ProviderCatalog.IsSecretField))
                    if (!rascunho.Fields.TryGetValue(chave, out var v) || string.IsNullOrEmpty(v))
                        rascunho.Fields[chave] = dec.Fields[chave];
                if (rascunho.Mode == "raw" && string.IsNullOrEmpty(rascunho.RawConnectionString))
                    rascunho.RawConnectionString = dec.RawConnectionString;
            }
            return rascunho;
        }

        // ------------------------------------------------------------------ licenca do cartorio
        public LicenseStatus Licenca() => _cartorio.Status;

        /// <summary>Confere a assinatura e, se valida, passa a usar esta licenca (define quais layouts aparecem).</summary>
  
        public LicenseStatus ImportarLicenca(string arquivo, string? clienteIdEsperado = null) =>
    _cartorio.Import(arquivo, clienteIdEsperado);
        // ------------------------------------------------------------------ layouts (XML vem do ReferenciaStandard)
        public IReadOnlyList<LayoutDefinition> ListarLayouts() => _layouts.All;

        public LayoutDefinition ObterLayout(string id) => _layouts.Get(id);

        public IReadOnlyList<LayoutDefinition> RecarregarLayouts()
        {
            _layouts.Reload();
            return _layouts.All;
        }

        public LayoutDefinition ImportarLayout(string arquivoXml)
        {
            return _layouts.Import(arquivoXml);
        }

        // ------------------------------------------------------------------ geracao
        public Task<PreviewResult> PreviaAsync(GenerateRequest pedido, CancellationToken ct = default) =>
     _engine.PreviewAsync(pedido, null, ct, ChavesParaIgnorar(pedido));


        private HashSet<string>? ChavesParaIgnorar(GenerateRequest pedido)
        {
            var a = pedido.After;
            if (a is null || !string.Equals(a.Source, "mark", StringComparison.OrdinalIgnoreCase)) return null;
            return LerMarcados(pedido.ProfileId, pedido.LayoutId);
        }


        /// <summary>
        /// Inicia a geracao em segundo plano e devolve o id da execucao. <paramref name="aoLogar"/> e
        /// <paramref name="aoConcluir"/> voltam na thread de quem chamou (a da tela) quando ela tem SynchronizationContext.
        /// </summary>
        public string Iniciar(GenerateRequest pedido, Action<string, LogEntry> aoLogar, Action<string, GenerateResult> aoConcluir)
        {
            var runId = Guid.NewGuid().ToString("N");
            var cts = new CancellationTokenSource();
            _execucoes[runId] = cts;

            var layout = _layouts.Find(pedido.LayoutId);
            var conexao = _profiles.LoadStored().FirstOrDefault(p => p.Id == pedido.ProfileId);
            var registro = new RunRecord
            {
                LayoutId = pedido.LayoutId,
                LayoutName = layout?.Name ?? pedido.LayoutId,
                ProfileName = conexao?.Name ?? "?",
                Mode = pedido.Mode
            };

            // Progress<T> criado na thread da tela: os callbacks voltam para ela.
            var progresso = new Progress<LogEntry>(entrada => aoLogar(runId, entrada));


            _ = Task.Run(async () =>
            {
                var ignorar = ChavesParaIgnorar(pedido);
                var novasChaves = ignorar is null ? null : new List<string>();

                var resultado = await _engine.RunAsync(pedido, progresso, cts.Token, ignorar, novasChaves);
                registro.Status = resultado.Success ? "ok" : resultado.Cancelled ? "cancelled" : "error";
                registro.Rows = resultado.Rows;
                registro.ElapsedMs = resultado.ElapsedMs;
                registro.Message = resultado.Error;
                registro.Files = resultado.Files;
                try { _historico.Adicionar(registro); } catch { /* historico e opcional */ }

                // Marca como gerados somente quando os arquivos foram gravados com sucesso (modo Arquivos).
                if (resultado.Success && pedido.Mode == "files" && novasChaves is { Count: > 0 })
                {
                    try { AdicionarMarcados(pedido.ProfileId, pedido.LayoutId, novasChaves); }
                    catch (Exception ex) { ((IProgress<LogEntry>)progresso).Report(LogEntry.Warn("Nao foi possivel anotar os registros gerados: " + ex.Message)); }
                }

                if (resultado.Success && pedido.Mode == "files")
                {
                    try { PosGeracaoArquivos(pedido, resultado); } catch { /* nunca derruba a geracao */ }
                }

                _execucoes.TryRemove(runId, out _);
                cts.Dispose();
                aoConcluir(runId, resultado);
            });

            return runId;
        }
        // ------------------------------------------------------------------ depois de gerar
        private void PosGeracaoArquivos(GenerateRequest pedido, GenerateResult resultado)
        {
            var opcoes = pedido.After ?? new AfterGenerateOptions();
            var gerados = resultado.Files?.Select(f => f.Path).ToList() ?? new List<string>();

            switch ((opcoes.Files ?? "keep").ToLowerInvariant())
            {
                case "open":
                    AbrirPasta(gerados.FirstOrDefault(), pedido.OutputFolder);
                    break;
                case "purge":
                    ApagarArquivosAntigos(Math.Max(1, opcoes.Days), gerados);
                    break;
            }
        }

        private static void AbrirPasta(string? arquivo, string? pasta)
        {
            if (!string.IsNullOrEmpty(arquivo) && File.Exists(arquivo))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", arquivo } });
            else if (!string.IsNullOrEmpty(pasta) && Directory.Exists(pasta))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { pasta } });
        }

        /// <summary>Apaga apenas .json que constam no Historico (gerados por este aplicativo) e sao mais antigos que o limite.</summary>
        private void ApagarArquivosAntigos(int dias, ICollection<string> preservar)
        {
            var limite = DateTime.Now.AddDays(-dias);
            foreach (var caminho in _historico.Listar()
                         .SelectMany(r => r.Files ?? new())
                         .Select(f => f.Path)
                         .Where(p => !string.IsNullOrEmpty(p))
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (preservar.Contains(caminho, StringComparer.OrdinalIgnoreCase)) continue;
                if (!caminho.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !File.Exists(caminho)) continue;
                if (File.GetLastWriteTime(caminho) >= limite) continue;
                try { File.Delete(caminho); } catch { }
            }
        }

        // ------------------------------------------------------------------ registros ja gerados (modo "marcar")
        private string ArquivoMarcados(string conexaoId, string layoutId)
        {
            var pasta = Path.Combine(AppPaths.GeneratorJs, "gerados");
            Directory.CreateDirectory(pasta);
            var nome = string.Concat($"{conexaoId}_{layoutId}".Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            return Path.Combine(pasta, nome + ".json");
        }

        public HashSet<string> LerMarcados(string conexaoId, string layoutId) =>
            new(JsonHelper.LerArquivo(ArquivoMarcados(conexaoId, layoutId), new List<string>()) ?? new List<string>(), StringComparer.Ordinal);

        public void AdicionarMarcados(string conexaoId, string layoutId, IEnumerable<string> chaves)
        {
            var atuais = LerMarcados(conexaoId, layoutId);
            atuais.UnionWith(chaves.Where(k => !string.IsNullOrEmpty(k)));
            JsonHelper.GravarArquivo(ArquivoMarcados(conexaoId, layoutId), atuais.ToList(), out _);
        }

        public void LimparMarcados(string conexaoId, string layoutId)
        {
            var arq = ArquivoMarcados(conexaoId, layoutId);
            if (File.Exists(arq)) File.Delete(arq);
        }
        public void Cancelar(string runId)
        {
            if (_execucoes.TryGetValue(runId, out var cts)) cts.Cancel();
        }

        // ------------------------------------------------------------------ historico
        public List<RunRecord> Historico() => _historico.Listar();

        public void LimparHistorico() => _historico.Limpar();
    }
}