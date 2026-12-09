using ExecutorService.GeneratorJs;
using ReferenciaFactory.Classes;
using ReferenciaFactory.Gerador;
using ReferenciaFactory.Layouts;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace ExecutorService.Controller
{
    /// <summary>
    /// Ponto único do GeneratorJS (JSON do DOI). A tela (projeto GenerateJS) só hospeda o WebView2, abre as janelas
    /// nativas (<see cref="IDialogosGenerator"/>) e repassa as mensagens para <see cref="ProcessarAsync"/>:
    /// toda a regra passa por aqui (conexões, bancos, layouts, licença, perfil, geração, histórico, arquivos).
    /// O controller aciona o ReferenciaFactory (regras, bancos, geração) e o ReferenciaStandard (JsonHelper, XmlHelper, caminhos);
    /// a tela nunca acessa banco, layout ou disco diretamente.
    ///
    ///   tela -> C#:  { id, cmd, args }
    ///   C# -> tela:  { id, ok, data | error }        (resposta de ProcessarAsync)
    ///                { event, data }                  (evento <see cref="Mensagem"/>: "log" e "done" da geração)
    /// </summary>
    public sealed class GeneratorJsController
    {
        /// <summary>Pasta de dados do WebView2 (a tela precisa dela antes de criar o controller).</summary>
        public static string PastaWebView => Path.Combine(AppPaths.GeneratorJs, "WebView2");

        private readonly IDialogosGenerator _ui;
        private readonly ClienteStore _cartorio;
        private readonly LayoutCatalog _layouts;
        private readonly ProfileStore _profiles;
        private readonly GeneratorEngine _engine;
        private readonly HistoricoStore _historico;
        private readonly LicencasHistorico _licencas;
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _execucoes = new();

        /// <summary>Mensagem pronta (JSON) para a tela. Pode vir de thread de trabalho: quem assina sincroniza com a UI.</summary>
        public event Action<string>? Mensagem;

        public GeneratorJsController(IDialogosGenerator dialogos)
        {
            _ui = dialogos;
            Directory.CreateDirectory(AppPaths.GeneratorJs);
            _cartorio = new ClienteStore(AppPaths.GeneratorJs);
            _layouts = new LayoutCatalog(_cartorio);
            _profiles = new ProfileStore(AppPaths.GeneratorJs);
            _engine = new GeneratorEngine(_layouts, _profiles);
            _historico = new HistoricoStore(AppPaths.GeneratorJs);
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
                return JsonHelper.SerializarTela(new { id, ok = true, data });
            }
            catch (GeneratorException ex) { return Erro(id, ex.Message); }
            catch (OperationCanceledException) { return Erro(id, "Operacao cancelada."); }
            catch (Exception ex) { return Erro(id, "Erro inesperado: " + ex.Message); }
        }

        private static string Erro(int id, string mensagem) => JsonHelper.SerializarTela(new { id, ok = false, error = mensagem });

        private void Emitir(string nome, object data) =>
            Mensagem?.Invoke(JsonHelper.SerializarTela(new { @event = nome, data }));

        private static bool LivreSemLicenca(string cmd) =>
            cmd is "app.info" or "providers.list" or "license.get" or "license.import" or "license.request" or "license.saveRequest"
                or "profile.get" or "profile.save" or "license.history";

        private static readonly HashSet<string> ProvidersDesativados =
            Environment.Is64BitProcess
                ? new(StringComparer.OrdinalIgnoreCase) { "access" }
                : new(StringComparer.OrdinalIgnoreCase);

        private static string VersaoApp() =>
            (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version?.ToString(3) ?? "";

        // ================================================================== comandos
        private async Task<object?> DespacharAsync(string cmd, ArgsTela a)
        {
            if (!LivreSemLicenca(cmd) && !_cartorio.Status.Valid)
                throw new GeneratorException("Aplicativo bloqueado: importe a licenca do cliente (.lic) para continuar.");

            switch (cmd)
            {
                case "app.info":
                    return new
                    {
                        version = VersaoApp() is { Length: > 0 } v ? v : "2.0.0",
                        arquitetura = Environment.Is64BitProcess ? "x64" : "x86",
                        devMode = Environment.GetEnvironmentVariable("GENERATORJS_DEV") == "1",
                        sistema64 = Environment.Is64BitOperatingSystem,
                        dataFolder = AppPaths.GeneratorJs,
                        userLayouts = AppPaths.LayoutsUsuario,
                        defaultOutput = AppPaths.SaidaPadrao,
                        layoutErrors = _layouts.LoadErrors
                    };

                // ---- janelas nativas (a tela abre; a decisão do que fazer com o arquivo é daqui)
                case "ui.theme":
                    {
                        var hex = JsonHelper.ArgTexto(a, "caption", "#000000").TrimStart('#');
                        var dark = JsonHelper.ArgBool(a, "dark");
                        if (hex.Length == 6) _ui.AplicarTema(dark, Convert.ToInt32(hex, 16));
                        return null;
                    }
                case "dialog.file":
                    return _ui.EscolherArquivo("Selecionar arquivo", JsonHelper.ArgTexto(a, "filter", "Todos os arquivos (*.*)|*.*"), JsonHelper.ArgTexto(a, "path"));

                case "dialog.folder":
                    return _ui.EscolherPasta("Pasta de destino", JsonHelper.ArgTexto(a, "path"));

                case "file.save":
                    {
                        var destino = _ui.SalvarArquivo("Salvar JSON", "JSON (*.json)|*.json", JsonHelper.ArgTexto(a, "name", "saida.json"));
                        if (destino is null) return null;
                        await File.WriteAllTextAsync(destino, JsonHelper.ArgTexto(a, "content"), new System.Text.UTF8Encoding(false));
                        return destino;
                    }

                case "shell.open":
                    {
                        var path = JsonHelper.ArgTexto(a, "path");
                        if (File.Exists(path))
                            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", path }, UseShellExecute = false });
                        else if (Directory.Exists(path))
                            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
                        else throw new GeneratorException("O caminho nao existe mais.");
                        return null;
                    }

                // ---- bancos
                case "providers.list":
                    return ProviderCatalog.All.Select(p => GeneratorJsDtos.Provedor(p, !ProvidersDesativados.Contains(p.Key))).ToList();

                case "profiles.list":
                    return _profiles.LoadStored().Select(p => GeneratorJsDtos.Conexao(p, _profiles.GetDefaultId())).ToList();

                case "profiles.save":
                    return GeneratorJsDtos.Conexao(_profiles.Save(JsonHelper.ArgObrigatorio<ConnectionProfile>(a, "profile")), _profiles.GetDefaultId());

                case "profiles.delete":
                    _profiles.Delete(JsonHelper.ArgTexto(a, "id"));
                    return null;

                case "profiles.setDefault":
                    _profiles.SetDefaultId(JsonHelper.ArgTexto(a, "id"));
                    return null;

                case "profiles.test":
                    return await DatabaseConnection.TestAsync(MesclarSegredos(JsonHelper.ArgObrigatorio<ConnectionProfile>(a, "profile")));

                case "profiles.toRaw":
                    {
                        var prof = JsonHelper.ArgObrigatorio<ConnectionProfile>(a, "profile");
                        var stored = ConexaoSalva(prof.Id);
                        if (stored is not null && stored.ProviderKey == prof.ProviderKey)
                            foreach (var kv in stored.Fields.Where(k => ProviderCatalog.IsSecretField(k.Key) && !string.IsNullOrEmpty(k.Value)))
                                if (!prof.Fields.TryGetValue(kv.Key, out var cur) || string.IsNullOrEmpty(cur))
                                    prof.Fields[kv.Key] = kv.Value;
                        return ProviderCatalog.ToConnectionString(prof);
                    }

                case "profiles.fromRaw":
                    {
                        var key = JsonHelper.ArgTexto(a, "providerKey");
                        var raw = JsonHelper.ArgTexto(a, "raw");
                        if (string.IsNullOrWhiteSpace(raw))
                        {
                            var stored = ConexaoSalva(JsonHelper.ArgTexto(a, "profileId"));
                            if (stored is not null && stored.ProviderKey == key && !string.IsNullOrEmpty(stored.RawConnectionString))
                                raw = stored.RawConnectionString;
                        }
                        return ProviderCatalog.ParseConnectionString(key, raw);
                    }

                case "profiles.getRaw":
                    return ConexaoSalva(JsonHelper.ArgTexto(a, "id"))?.RawConnectionString ?? "";

                case "schema.tables":
                    return await ListarTabelasAsync(JsonHelper.ArgTexto(a, "profileId"));

                case "schema.columns":
                    {
                        var cols = await ListarColunasAsync(JsonHelper.ArgTexto(a, "profileId"), JsonHelper.ArgTexto(a, "table"));
                        return cols.Select(c => new { name = c.Name, type = c.Type }).ToList();
                    }

                // ---- perfil e licença do cartório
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
                        if (!JsonHelper.GravarArquivo(CaminhoPerfil(), p, out var erro))
                            throw new GeneratorException("Nao foi possivel salvar o perfil: " + erro);
                        return GeneratorJsDtos.Perfil(p);
                    }

                case "license.get":
                    {
                        var st = _cartorio.Status;
                        _licencas.Registrar(st);
                        return GeneratorJsDtos.Licenca(st);
                    }

                case "license.history":
                    {
                        var st = _cartorio.Status;
                        _licencas.Registrar(st);
                        return _licencas.Listar(st);
                    }

                case "license.request":
                    {
                        // O identificador do cliente nasce aqui, na primeira solicitação, e nunca mais muda.
                        var perfil = LerPerfil();
                        if (string.IsNullOrWhiteSpace(perfil.ClienteId))
                        {
                            perfil.ClienteId = NovoClienteId();
                            if (!JsonHelper.GravarArquivo(CaminhoPerfil(), perfil, out var erroPerfil))
                                throw new GeneratorException("Nao foi possivel gravar o identificador do cliente: " + erroPerfil);
                        }

                        var req = new LicenseRequest
                        {
                            ClienteId = perfil.ClienteId,
                            Nome = (JsonHelper.ArgTexto(a, "nome") ?? "").Trim(),
                            Cns_cnpj = (JsonHelper.ArgTexto(a, "cns") ?? "").Trim(),
                            Responsavel = (JsonHelper.ArgTexto(a, "responsavel") ?? "").Trim(),
                            Email = (JsonHelper.ArgTexto(a, "email") ?? "").Trim(),
                            Maquina = LicenseRequest.MachineId(),
                            Versao = VersaoApp(),
                            GeradoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (req.Nome.Length == 0) throw new GeneratorException("Informe o nome do cliente.");
                        var code = req.Encode();
                        RequestLog.Register(code);
                        return new { code, maquina = req.Maquina, clienteId = perfil.ClienteId };
                    }

                case "license.saveRequest":
                    {
                        var destino = _ui.SalvarArquivo("Salvar solicitacao de licenca", "Solicitacao de licenca (*.req)|*.req",
                            JsonHelper.ArgTexto(a, "name", "solicitacao-licenca.req"));
                        if (destino is null) return null;
                        await File.WriteAllTextAsync(destino, JsonHelper.ArgTexto(a, "content"), new System.Text.UTF8Encoding(false));
                        return destino;
                    }

                case "license.import":
                    {
                        var arquivo = _ui.EscolherArquivo("Importar licenca do cliente", "Licenca (*.lic)|*.lic|Todos os arquivos (*.*)|*.*", null);
                        if (arquivo is null) return null;
                        var importada = _cartorio.Import(arquivo, LerPerfil().ClienteId);   // confere o identificador
                        _licencas.Registrar(importada);
                        return GeneratorJsDtos.Licenca(importada);
                    }

                // ---- layouts (o XML é lido pelo XmlHelper, dentro do LayoutCatalog)
                case "layouts.list":
                    return _layouts.All.Select(GeneratorJsDtos.LayoutResumo).ToList();

                case "layouts.get":
                    return GeneratorJsDtos.LayoutDetalhe(_layouts.Get(JsonHelper.ArgTexto(a, "id")));

                case "layouts.reload":
                    _layouts.Reload();
                    return _layouts.All.Select(GeneratorJsDtos.LayoutResumo).ToList();

                case "layouts.import":
                    {
                        var arquivo = _ui.EscolherArquivo("Importar layout XML", "Layout XML (*.xml)|*.xml", null);
                        if (arquivo is null) return null;
                        return GeneratorJsDtos.LayoutResumo(_layouts.Import(arquivo));
                    }

                // ---- geração
                case "generate.preview":
                    {
                        var pedido = JsonHelper.ArgObrigatorio<GenerateRequest>(a, "request");
                        return await _engine.PreviewAsync(pedido, null, default, ChavesParaIgnorar(pedido));
                    }

                case "generate.start":
                    {
                        var runId = Iniciar(JsonHelper.ArgObrigatorio<GenerateRequest>(a, "request"));
                        return new { runId };
                    }

                case "generate.cancel":
                    Cancelar(JsonHelper.ArgTexto(a, "runId"));
                    return null;

                // ---- histórico e registros já gerados
                case "history.list":
                    return _historico.Listar();

                case "history.clear":
                    _historico.Limpar();
                    return null;

                case "generated.clear":
                    LimparMarcados(JsonHelper.ArgTexto(a, "profileId"), JsonHelper.ArgTexto(a, "layoutId"));
                    return null;

                default:
                    throw new GeneratorException($"Comando desconhecido: {cmd}");
            }
        }

        // ================================================================== bancos
        private ConnectionProfile? ConexaoSalva(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var p = _profiles.LoadStored().FirstOrDefault(x => x.Id == id);
            return p is null ? null : ProfileStore.Decrypt(p);
        }

        /// <summary>Campos secretos em branco no formulário reaproveitam os da conexão já salva.</summary>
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

        private async Task<List<string>> ListarTabelasAsync(string conexaoId)
        {
            using var s = await DatabaseConnection.OpenAsync(_profiles.GetDecrypted(conexaoId));
            var tabelas = await s.ListTablesAsync();
            return tabelas.Select(t => t.FullName).ToList();
        }

        private async Task<List<ColumnRef>> ListarColunasAsync(string conexaoId, string tabela)
        {
            using var s = await DatabaseConnection.OpenAsync(_profiles.GetDecrypted(conexaoId));
            var tabelas = await s.ListTablesAsync();
            var t = tabelas.FirstOrDefault(x => x.FullName.Equals(tabela, StringComparison.OrdinalIgnoreCase))
                    ?? throw new GeneratorException($"Tabela '{tabela}' nao encontrada.");
            return await s.ListColumnsAsync(t);
        }

        // ================================================================== perfil do cliente
        private static string CaminhoPerfil() => Path.Combine(AppPaths.GeneratorJs, "perfil.json");

        private static PerfilUsuario LerPerfil() => JsonHelper.LerArquivo(CaminhoPerfil(), new PerfilUsuario());

        // Identificador único do cadastro (64 bits aleatórios), ex.: CLI-7F3A-91C2-B8D4-0E55
        private static string NovoClienteId()
        {
            var hex = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
            return "CLI-" + string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
        }

        // ================================================================== geração
        private HashSet<string>? ChavesParaIgnorar(GenerateRequest pedido)
        {
            var a = pedido.After;
            if (a is null || !string.Equals(a.Source, "mark", StringComparison.OrdinalIgnoreCase)) return null;
            return LerMarcados(pedido.ProfileId, pedido.LayoutId);
        }

        /// <summary>Inicia a geração em segundo plano e devolve o id da execução; o andamento sai pelo evento <see cref="Mensagem"/>.</summary>
        private string Iniciar(GenerateRequest pedido)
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

            // Progress<T> criado na thread que chamou (a da tela): os callbacks voltam para ela.
            var progresso = new Progress<LogEntry>(entrada => Emitir("log", new { runId, entry = entrada }));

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
                try { _historico.Adicionar(registro); } catch { /* histórico é opcional */ }

                // Marca como gerados somente quando os arquivos foram gravados com sucesso (modo Arquivos).
                if (resultado.Success && pedido.Mode == "files" && novasChaves is { Count: > 0 })
                {
                    try { AdicionarMarcados(pedido.ProfileId, pedido.LayoutId, novasChaves); }
                    catch (Exception ex) { ((IProgress<LogEntry>)progresso).Report(LogEntry.Warn("Nao foi possivel anotar os registros gerados: " + ex.Message)); }
                }

                if (resultado.Success && pedido.Mode == "files")
                {
                    try { PosGeracaoArquivos(pedido, resultado); } catch { /* nunca derruba a geração */ }
                }

                _execucoes.TryRemove(runId, out _);
                cts.Dispose();
                Emitir("done", new { runId, result = resultado });
            });

            return runId;
        }

        private void Cancelar(string runId)
        {
            if (_execucoes.TryGetValue(runId, out var cts)) cts.Cancel();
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
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", arquivo } });
            else if (!string.IsNullOrEmpty(pasta) && Directory.Exists(pasta))
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { pasta } });
        }

        /// <summary>Apaga apenas .json que constam no Histórico (gerados por este aplicativo) e são mais antigos que o limite.</summary>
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

        // ------------------------------------------------------------------ registros já gerados (modo "marcar")
        private static string ArquivoMarcados(string conexaoId, string layoutId)
        {
            var pasta = Path.Combine(AppPaths.GeneratorJs, "gerados");
            Directory.CreateDirectory(pasta);
            var nome = string.Concat($"{conexaoId}_{layoutId}".Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            return Path.Combine(pasta, nome + ".json");
        }

        private static HashSet<string> LerMarcados(string conexaoId, string layoutId) =>
            new(JsonHelper.LerArquivo(ArquivoMarcados(conexaoId, layoutId), new List<string>()) ?? new List<string>(), StringComparer.Ordinal);

        private static void AdicionarMarcados(string conexaoId, string layoutId, IEnumerable<string> chaves)
        {
            var atuais = LerMarcados(conexaoId, layoutId);
            atuais.UnionWith(chaves.Where(k => !string.IsNullOrEmpty(k)));
            JsonHelper.GravarArquivo(ArquivoMarcados(conexaoId, layoutId), atuais.ToList(), out _);
        }

        private static void LimparMarcados(string conexaoId, string layoutId)
        {
            var arq = ArquivoMarcados(conexaoId, layoutId);
            if (File.Exists(arq)) File.Delete(arq);
        }
    }
}