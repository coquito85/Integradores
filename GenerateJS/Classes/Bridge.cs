using Microsoft.Web.WebView2.Core;

using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.Diagnostics;
using System.Reflection;
using Newtonsoft.Json.Linq;
using ReferenciaFactory.Classes;
using GenerateJS.Gerenciador;

namespace GenerateJS.Classes
{
    internal sealed class Bridge
    {
        private readonly CoreWebView2 _core;
        private readonly frmTelaGeneratorJS _ui;
        private readonly GeneratorJsExecutor _exec;

        public Bridge(CoreWebView2 core, frmTelaGeneratorJS ui, GeneratorJsExecutor exec)
        {
            _core = core;
            _ui = ui;
            _exec = exec;
        }

        public async Task HandleAsync(string message)
        {
            int id = 0;
            try
            {
                var root = JObject.Parse(message);
                id = root.Value<int>("id");
                var cmd = root.Value<string>("cmd") ?? "";
                var args = root["args"] as JObject ?? new JObject();

                var data = await DispatchAsync(cmd, args);
                Send(new { id, ok = true, data });
            }
            catch (GeneratorException ex) { Send(new { id, ok = false, error = ex.Message }); }
            catch (OperationCanceledException) { Send(new { id, ok = false, error = "Operacao cancelada." }); }
            catch (Exception ex) { Send(new { id, ok = false, error = "Erro inesperado: " + ex.Message }); }
        }

        private void Send(object payload)
        {
            var text = JsonHelper.SerializarTela(payload);
            if (_ui.InvokeRequired) _ui.BeginInvoke(new Action(() => _core.PostWebMessageAsJson(text)));
            else _core.PostWebMessageAsJson(text);
        }

        private void Emit(string name, object data) => Send(new { @event = name, data });

        private static T Arg<T>(JObject args, string name)
        {
            var v = args[name];
            if (v == null || v.Type == JTokenType.Null)
                throw new GeneratorException($"Parametro '{name}' ausente.");
            var valor = JsonHelper.DesserializarTela<T>(v.ToString(Newtonsoft.Json.Formatting.None));
            return valor ?? throw new GeneratorException($"Parametro '{name}' invalido.");
        }

        private static string Str(JObject args, string name, string def = "")
        {
            var v = args[name];
            return v != null && v.Type == JTokenType.String ? (string?)v ?? def : def;
        }

        private static bool LivreSemLicenca(string cmd) =>
            cmd is "app.info" or "providers.list" or "license.get" or "license.import" or "license.request" or "license.saveRequest"
                or "profile.get" or "profile.save" or "license.history";

        private async Task<object?> DispatchAsync(string cmd, JObject a)
        {
            if (!LivreSemLicenca(cmd) && !_exec.Licenca().Valid)
                throw new GeneratorException("Aplicativo bloqueado: importe a licenca do cliente (.lic) para continuar.");

            switch (cmd)
            {
                case "app.info":
                    return new
                    {
                        version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.0.0",
                        arquitetura = Environment.Is64BitProcess ? "x64" : "x86",
                        devMode = Environment.GetEnvironmentVariable("GENERATORJS_DEV") == "1",
                        sistema64 = Environment.Is64BitOperatingSystem,
                        dataFolder = _exec.PastaDados,
                        userLayouts = _exec.PastaLayoutsUsuario,
                        defaultOutput = _exec.PastaSaidaPadrao,
                        layoutErrors = _exec.ErrosDeLayout
                    };

                case "ui.theme":
                    {
                        var hex = Str(a, "caption", "#000000").TrimStart('#');
                        var dark = a.Value<bool?>("dark") == true;
                        if (hex.Length == 6)
                            _ui.SetTitleBar(dark, System.Drawing.Color.FromArgb(Convert.ToInt32(hex, 16) | unchecked((int)0xFF000000)));
                        return null;
                    }
                case "dialog.file":
                    {
                        using var dlg = new OpenFileDialog
                        {
                            Title = "Selecionar arquivo",
                            Filter = Str(a, "filter", "Todos os arquivos (*.*)|*.*"),
                            CheckFileExists = true
                        };
                        var start = Str(a, "path");
                        if (start.Length > 0 && File.Exists(start)) dlg.FileName = start;
                        return dlg.ShowDialog(_ui) == DialogResult.OK ? dlg.FileName : null;
                    }

                case "providers.list":
                    return _exec.Provedores.Select(p => new
                    {
                        key = p.Key,
                        name = p.DisplayName,
                        category = p.Category,
                        abbr = p.Abbr,
                        supportsRaw = p.SupportsRaw,
                        enabled = !ProvidersDesativados.Contains(p.Key),
                        fields = p.Fields.Select(f => new
                        {
                            id = f.Id,
                            label = f.Label,
                            kind = f.Kind,
                            required = f.Required,
                            placeholder = f.Placeholder,
                            @default = f.Default,
                            group = f.Group,
                            filter = f.Filter,
                            hint = f.HintSource?.Invoke() ?? f.Hint,
                            options = f.OptionsSource?.Invoke().Select(o => new { value = o.Value, label = o.Label, installed = o.Installed }),
                            secret = _exec.EhCampoSecreto(f.Id)
                        })
                    }).ToList();

                case "profiles.list":
                    return _exec.ListarConexoes().Select(MaskProfile).ToList();

                case "profiles.save":
                    return MaskProfile(_exec.SalvarConexao(Arg<ConnectionProfile>(a, "profile")));

                case "profiles.delete":
                    _exec.ExcluirConexao(Str(a, "id"));
                    return null;

                case "profiles.setDefault":
                    _exec.DefinirConexaoPadrao(Str(a, "id"));
                    return null;

                case "profiles.test":
                    return await _exec.TestarConexaoAsync(Arg<ConnectionProfile>(a, "profile"));

                case "profiles.toRaw":
                    {
                        var prof = Arg<ConnectionProfile>(a, "profile");
                        var stored = FindStored(prof.Id);
                        if (stored is not null && stored.ProviderKey == prof.ProviderKey)
                            foreach (var kv in stored.Fields.Where(k => _exec.EhCampoSecreto(k.Key) && !string.IsNullOrEmpty(k.Value)))
                                if (!prof.Fields.TryGetValue(kv.Key, out var cur) || string.IsNullOrEmpty(cur))
                                    prof.Fields[kv.Key] = kv.Value;
                        return ProviderCatalog.ToConnectionString(prof);
                    }

                case "profiles.fromRaw":
                    {
                        var key = Str(a, "providerKey");
                        var raw = Str(a, "raw");
                        if (string.IsNullOrWhiteSpace(raw))
                        {
                            var stored = FindStored(Str(a, "profileId"));
                            if (stored is not null && stored.ProviderKey == key && !string.IsNullOrEmpty(stored.RawConnectionString))
                                raw = stored.RawConnectionString;
                        }
                        return ProviderCatalog.ParseConnectionString(key, raw);
                    }

                case "profiles.getRaw":
                    {
                        var stored = FindStored(Str(a, "id"));
                        return stored?.RawConnectionString ?? "";
                    }

                case "schema.tables":
                    return await _exec.ListarTabelasAsync(Str(a, "profileId"));

                case "schema.columns":
                    {
                        var cols = await _exec.ListarColunasAsync(Str(a, "profileId"), Str(a, "table"));
                        return cols.Select(c => new { name = c.Name, type = c.Type }).ToList();
                    }

                case "profile.get":
                    return PerfilInfo(LerPerfil());

                case "profile.save":
                    {
                        var p = new PerfilUsuario
                        {
                            ClienteId = LerPerfil().ClienteId ?? "",   // preserva o identificador do cliente
                            Nome = Str(a, "nome").Trim(),
                            Cns_cnpj = Str(a, "cns").Trim(),
                            Responsavel = Str(a, "responsavel").Trim(),
                            Cargo = (Str(a, "cargo") ?? "").Trim(),
                            Contato = Str(a, "contato").Trim(),
                            AtualizadoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (p.Nome.Length == 0) throw new GeneratorException("Informe o nome do cliente.");
                        if (!JsonHelper.GravarArquivo(CaminhoPerfil(), p, out var erro))
                            throw new GeneratorException("Nao foi possivel salvar o perfil: " + erro);
                        return PerfilInfo(p);
                    }

                case "license.get":
                    {
                        var st = _exec.Licenca();
                        RegistrarLicencaNoHistorico(st);
                        return LicenseInfo(st);
                    }

                case "license.history":
                    {
                        var st = _exec.Licenca();
                        RegistrarLicencaNoHistorico(st);
                        return ListarHistoricoLicencas(st);
                    }

                case "license.request":
                    {
                        // O identificador do cliente nasce aqui, na primeira solicitacao, e nunca mais muda.
                        var perfil = LerPerfil();
                        if (string.IsNullOrWhiteSpace(perfil.ClienteId))
                        {
                            perfil.ClienteId = NovoClienteId();
                            if (!JsonHelper.GravarArquivo(CaminhoPerfil(), perfil, out var erroPerfil))
                                throw new GeneratorException("Nao foi possivel gravar o identificador do cliente: " + erroPerfil);
                        }

                        var req = new ReferenciaFactory.Layouts.LicenseRequest
                        {
                            ClienteId = perfil.ClienteId,
                            Nome = (Str(a, "nome") ?? "").Trim(),
                            Cns_cnpj = (Str(a, "cns") ?? "").Trim(),
                            Responsavel = (Str(a, "responsavel") ?? "").Trim(),
                            Email = (Str(a, "email") ?? "").Trim(),
                            Maquina = ReferenciaFactory.Layouts.LicenseRequest.MachineId(),
                            Versao = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "",
                            GeradoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (req.Nome.Length == 0) throw new GeneratorException("Informe o nome do cliente.");
                        var code = req.Encode();
                        ReferenciaFactory.Layouts.RequestLog.Register(code);
                        return new { code, maquina = req.Maquina, clienteId = perfil.ClienteId };
                    }

                case "license.saveRequest":
                    {
                        using var dlg = new SaveFileDialog { Title = "Salvar solicitacao de licenca", Filter = "Solicitacao de licenca (*.req)|*.req", FileName = Str(a, "name", "solicitacao-licenca.req") };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        await File.WriteAllTextAsync(dlg.FileName, Str(a, "content"), new System.Text.UTF8Encoding(false));
                        return dlg.FileName;
                    }

                case "license.import":
                    {
                        using var dlg = new OpenFileDialog { Title = "Importar licenca do cliente", Filter = "Licenca (*.lic)|*.lic|Todos os arquivos (*.*)|*.*", CheckFileExists = true };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        var importada = _exec.ImportarLicenca(dlg.FileName, LerPerfil().ClienteId);   // confere o identificador
                        RegistrarLicencaNoHistorico(importada);
                        return LicenseInfo(importada);
                    }

                case "layouts.list":
                    return _exec.ListarLayouts().Select(LayoutSummary).ToList();

                case "layouts.get":
                    return LayoutDetail(_exec.ObterLayout(Str(a, "id")));

                case "layouts.reload":
                    return _exec.RecarregarLayouts().Select(LayoutSummary).ToList();

                case "layouts.import":
                    {
                        using var dlg = new OpenFileDialog { Title = "Importar layout XML", Filter = "Layout XML (*.xml)|*.xml", CheckFileExists = true };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        return LayoutSummary(_exec.ImportarLayout(dlg.FileName));
                    }

                case "generate.preview":
                    return await _exec.PreviaAsync(Arg<GenerateRequest>(a, "request"));

                case "generate.start":
                    {
                        var runId = _exec.Iniciar(Arg<GenerateRequest>(a, "request"),
                            (id, entry) => Emit("log", new { runId = id, entry }),
                            (id, result) => Emit("done", new { runId = id, result }));
                        return new { runId };
                    }

                case "generate.cancel":
                    _exec.Cancelar(Str(a, "runId"));
                    return null;

                case "history.list":
                    return _exec.Historico();

                case "history.clear":
                    _exec.LimparHistorico();
                    return null;
                case "generated.clear":
                    _exec.LimparMarcados(Str(a, "profileId"), Str(a, "layoutId"));
                    return null;
                case "dialog.folder":
                    {
                        var start = Str(a, "path");
                        using var dlg = new FolderBrowserDialog { Description = "Pasta de destino" };

                        if (start.Length > 0 && Directory.Exists(start))
                            dlg.SelectedPath = start;

                        return dlg.ShowDialog(_ui) == DialogResult.OK ? dlg.SelectedPath : null;
                    }

                case "file.save":
                    {
                        using var dlg = new SaveFileDialog { Title = "Salvar JSON", Filter = "JSON (*.json)|*.json", FileName = Str(a, "name", "saida.json") };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        await File.WriteAllTextAsync(dlg.FileName, Str(a, "content"), new System.Text.UTF8Encoding(false));
                        return dlg.FileName;
                    }

                case "shell.open":
                    {
                        var path = Str(a, "path");
                        if (File.Exists(path))
                            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select,", path }, UseShellExecute = false });
                        else if (Directory.Exists(path))
                            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
                        else throw new GeneratorException("O caminho nao existe mais.");
                        return null;
                    }

                default:
                    throw new GeneratorException($"Comando desconhecido: {cmd}");
            }
        }

        private static readonly HashSet<string> ProvidersDesativados =
            Environment.Is64BitProcess
                ? new(StringComparer.OrdinalIgnoreCase) { "access" }
                : new(StringComparer.OrdinalIgnoreCase);

        private ConnectionProfile? FindStored(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var p = _exec.ListarConexoes().FirstOrDefault(x => x.Id == id);
            return p is null ? null : ProfileStore.Decrypt(p);
        }

        private object MaskProfile(ConnectionProfile p)
        {
            var fields = p.Fields.ToDictionary(kv => kv.Key, kv => _exec.EhCampoSecreto(kv.Key) ? "" : kv.Value);
            var hasSecret = p.Fields.Any(kv => _exec.EhCampoSecreto(kv.Key) && !string.IsNullOrEmpty(kv.Value));
            string summary;
            if (p.Mode == "raw") summary = "string de conexao personalizada";
            else if (p.Fields.TryGetValue("file", out var file) && file.Length > 0) summary = Path.GetFileName(file);
            else if (p.Fields.TryGetValue("folder", out var folder) && folder.Length > 0) summary = folder;
            else
            {
                p.Fields.TryGetValue("server", out var server);
                p.Fields.TryGetValue("database", out var db);
                summary = string.Join(" / ", new[] { server, db }.Where(x => !string.IsNullOrEmpty(x)));
            }
            return new
            {
                id = p.Id,
                name = p.Name,
                isDefault = p.Id == _exec.ConexaoPadraoId,
                providerKey = p.ProviderKey,
                mode = p.Mode,
                fields,
                hasSecret,
                hasRaw = !string.IsNullOrEmpty(p.RawConnectionString),
                summary
            };
        }

        private static object LicenseInfo(ReferenciaFactory.Layouts.LicenseStatus st) => new
        {
            valid = st.Valid,
            bypass = st.Bypass,
            message = st.Message,
            clienteId = st.License?.ClienteId,
            nome = st.License?.Nome,
            cns = st.License?.Cns_Cnpj,
            codigoIbge = st.License?.CodigoIbge,
            responsavel = st.License is null ? null : new { nome = st.License.ResponsavelNome, cargo = st.License.ResponsavelCargo, email = st.License.ResponsavelEmail },
            emitidoEm = st.License?.EmitidoEm,
            solicitadoEm = st.License?.SolicitadoEm,
            diasContratados = st.Uso?.DiasContratados,
            diasRestantes = st.Uso?.DiasRestantes,
            diasDeUso = st.Uso?.DiasDeUso,
            primeiroAcesso = st.Uso?.PrimeiroAcesso,
            ultimoAcesso = st.Uso?.UltimoAcesso,
            competencia = st.License?.Competencia,
            tipoServico = st.License is null ? null : PropOpcional(st.License, "TipoServico") as string,
            prestadora = st.License is null ? null : new { nome = st.License.PrestadoraNome, cnpj = st.License.PrestadoraCnpj, responsavel = st.License.PrestadoraResponsavel },
            validoDe = st.License?.ValidoDe,
            validade = st.License?.Validade,
            layouts = st.License?.Layouts ?? new List<string>()
        };

        private sealed class LicencaHistoricoItem
        {
            public string Id { get; set; } = "";
            public string ImportadoEm { get; set; } = "";
            public string ClienteId { get; set; } = "";
            public string Nome { get; set; } = "";
            public string Cns { get; set; } = "";
            public string Competencia { get; set; } = "";
            public string SolicitadoEm { get; set; } = "";
            public string EmitidoEm { get; set; } = "";
            public string ValidoDe { get; set; } = "";
            public string Validade { get; set; } = "";
            public string PrestadoraNome { get; set; } = "";
            public string PrestadoraCnpj { get; set; } = "";
            public string PrestadoraResponsavel { get; set; } = "";
            public List<string> Layouts { get; set; } = new();
            public string TipoServico { get; set; } = "";
            public decimal? ValorMensal { get; set; }
            public decimal? ValorMensalFuturo { get; set; }
            public string SituacaoPagamento { get; set; } = "";
            public string VencimentoPagamento { get; set; } = "";
            public string PagoEm { get; set; } = "";
        }

        private string CaminhoHistoricoLicencas() => Path.Combine(_exec.PastaDados, "licencas-historico.json");

        private List<LicencaHistoricoItem> LerHistoricoLicencas() =>
            JsonHelper.LerArquivo(CaminhoHistoricoLicencas(), new List<LicencaHistoricoItem>()) ?? new List<LicencaHistoricoItem>();

        private static string IdDaLicenca(string? clienteId, string? emitidoEm, string? validoDe, string? validade, string? competencia)
        {
            var chave = string.Join("|", clienteId, emitidoEm, validoDe, validade, competencia).ToLowerInvariant();
            var hash = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(chave));
            return Convert.ToHexString(hash).Substring(0, 12).ToLowerInvariant();
        }

        private static string? IdDaLicenca(ReferenciaFactory.Layouts.LicenseStatus st) =>
            st.License is null ? null : IdDaLicenca(st.License.ClienteId, st.License.EmitidoEm, st.License.ValidoDe, st.License.Validade, st.License.Competencia);

        private static object? PropOpcional(object o, string nome) => o.GetType().GetProperty(nome)?.GetValue(o);

        private static decimal? DecimalOpcional(object? v)
        {
            if (v is null) return null;
            if (v is decimal d) return d;
            return decimal.TryParse(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture),
                System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var r) ? r : null;
        }

        // Guarda cada licenca vista no computador (uma linha por licenca distinta). Nunca derruba a importacao.
        private void RegistrarLicencaNoHistorico(ReferenciaFactory.Layouts.LicenseStatus st)
        {
            try
            {
                var l = st.License;
                if (l is null) return;
                var id = IdDaLicenca(st)!;
                var lista = LerHistoricoLicencas();
                var existente = lista.FirstOrDefault(x => x.Id == id);
                var item = new LicencaHistoricoItem
                {
                    Id = id,
                    ImportadoEm = existente?.ImportadoEm ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    ClienteId = l.ClienteId ?? "",
                    Nome = l.Nome ?? "",
                    Cns = l.Cns_Cnpj ?? "",
                    Competencia = l.Competencia ?? "",
                    SolicitadoEm = l.SolicitadoEm ?? "",
                    EmitidoEm = l.EmitidoEm ?? "",
                    ValidoDe = l.ValidoDe ?? "",
                    Validade = l.Validade ?? "",
                    PrestadoraNome = l.PrestadoraNome ?? "",
                    PrestadoraCnpj = l.PrestadoraCnpj ?? "",
                    PrestadoraResponsavel = l.PrestadoraResponsavel ?? "",
                    Layouts = l.Layouts?.ToList() ?? new List<string>(),
                    // Campos opcionais: so aparecem se a licenca (.lic) trouxer essas informacoes.
                    TipoServico = (PropOpcional(l, "TipoServico") as string ?? "").Trim(),
                    ValorMensal = DecimalOpcional(PropOpcional(l, "ValorMensal")),
                    ValorMensalFuturo = DecimalOpcional(PropOpcional(l, "ValorMensalFuturo")),
                    SituacaoPagamento = (PropOpcional(l, "SituacaoPagamento") as string ?? "").Trim(),
                    VencimentoPagamento = (PropOpcional(l, "VencimentoPagamento") as string ?? "").Trim(),
                    PagoEm = (PropOpcional(l, "PagoEm") as string ?? "").Trim(),
                };
                if (existente is not null)
                {
                    // Mesma licenca reemitida/reimportada: atualiza o registro (ex.: tipo de servico e valores preenchidos depois).
                    if (Newtonsoft.Json.JsonConvert.SerializeObject(existente) == Newtonsoft.Json.JsonConvert.SerializeObject(item)) return;
                    lista[lista.IndexOf(existente)] = item;
                }
                else
                {
                    lista.Add(item);
                }
                JsonHelper.GravarArquivo(CaminhoHistoricoLicencas(), lista, out _);
            }
            catch
            {
            }
        }

        private object ListarHistoricoLicencas(ReferenciaFactory.Layouts.LicenseStatus st)
        {
            var hoje = DateTime.Today;
            var atualId = st.Valid ? IdDaLicenca(st) : null;

            static DateTime? Data(string? s) =>
                DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var d) ? d : null;

            return LerHistoricoLicencas()
                .OrderByDescending(x => x.ValidoDe, StringComparer.Ordinal)
                .ThenByDescending(x => x.ImportadoEm, StringComparer.Ordinal)
                .Select(x =>
                {
                    var de = Data(x.ValidoDe);
                    var ate = Data(x.Validade);
                    var status = x.Id == atualId ? "ativa"
                        : ate is not null && ate < hoje ? "expirada"
                        : de is not null && de > hoje ? "futura"
                        : "substituida";
                    var tipo = (x.TipoServico ?? "").Trim();
                    string pagamento;
                    if (tipo.Equals("Gratuito", StringComparison.OrdinalIgnoreCase) || (tipo.Length > 0 && (x.ValorMensal ?? 0m) == 0m))
                        pagamento = "isento";
                    else if (string.Equals(x.SituacaoPagamento, "pago", StringComparison.OrdinalIgnoreCase))
                        pagamento = "pago";
                    else if (string.Equals(x.SituacaoPagamento, "pendente", StringComparison.OrdinalIgnoreCase))
                        pagamento = Data(x.VencimentoPagamento) is { } venc && venc < hoje ? "atraso" : "pendente";
                    else
                        pagamento = "";
                    return new
                    {
                        id = x.Id,
                        importadoEm = x.ImportadoEm,
                        clienteId = x.ClienteId,
                        nome = x.Nome,
                        cns = x.Cns,
                        competencia = x.Competencia,
                        solicitadoEm = x.SolicitadoEm,
                        emitidoEm = x.EmitidoEm,
                        validoDe = x.ValidoDe,
                        validade = x.Validade,
                        dias = de is not null && ate is not null ? (int?)((ate.Value - de.Value).Days + 1) : null,
                        prestadora = new { nome = x.PrestadoraNome, cnpj = x.PrestadoraCnpj, responsavel = x.PrestadoraResponsavel },
                        layouts = x.Layouts,
                        tipoServico = x.TipoServico,
                        valorMensal = x.ValorMensal,
                        valorMensalFuturo = x.ValorMensalFuturo,
                        pagamento,
                        vencimentoPagamento = x.VencimentoPagamento,
                        pagoEm = x.PagoEm,
                        status
                    };
                })
                .ToList();
        }

        private string CaminhoPerfil() => Path.Combine(_exec.PastaDados, "perfil.json");

        // Identificador unico do cadastro (64 bits aleatorios), ex.: CLI-7F3A-91C2-B8D4-0E55
        private static string NovoClienteId()
        {
            var hex = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
            return "CLI-" + string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
        }

        private PerfilUsuario LerPerfil() => JsonHelper.LerArquivo(CaminhoPerfil(), new PerfilUsuario());

        private static object PerfilInfo(PerfilUsuario p) => new
        {
            clienteId = p.ClienteId,
            nome = p.Nome,
            cns = p.Cns_cnpj,
            responsavel = p.Responsavel,
            cargo = p.Cargo,
            contato = p.Contato,
            atualizadoEm = p.AtualizadoEm,
            completo = !string.IsNullOrWhiteSpace(p.Nome),
            maquina = ReferenciaFactory.Layouts.LicenseRequest.MachineId()
        };

        private static object LayoutSummary(LayoutDefinition l) => new
        {
            id = l.Id,
            name = l.Name,
            source = l.Source,
            table = l.TableName,
            alias = l.TableAlias,
            rootName = l.RootField?.Name,
            columns = l.Columns.Count,
            errors = l.ErrorCount,
            warnings = l.WarningCount,
            infos = l.Findings.Count(f => f.Level == IsFindingLevel.Info)
        };

        private static object LayoutDetail(LayoutDefinition l) => new
        {
            id = l.Id,
            name = l.Name,
            source = l.Source,
            file = l.FilePath,
            table = l.TableName,
            alias = l.TableAlias,
            rootName = l.RootField?.Name,
            columns = l.Columns.Select(c => new { name = c.Name, type = c.Type, format = c.Format, description = c.Description, orderBy = c.OrderBy }),
            tree = l.RootField is null ? null : FieldDto(l.RootField),
            findings = l.Findings.Select(f => new { level = f.Level, code = f.Code, message = f.Message, path = f.Path }),
            xml = l.Xml
        };

        private static object FieldDto(LayoutField f) => new
        {
            name = f.Name,
            type = f.Type,
            value = f.Value,
            columnRef = f.ColumnRef,
            format = f.Format,
            children = f.Children.Select(FieldDto).ToList()
        };
    }
}