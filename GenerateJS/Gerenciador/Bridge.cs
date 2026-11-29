using Microsoft.Web.WebView2.Core;

using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.Diagnostics;
using System.Reflection;
using Newtonsoft.Json.Linq;
using ReferenciaFactory.Classes;
 

namespace GenerateJS.Gerenciador
{

    /// <summary>
    /// Ponte JS &lt;-&gt; C#. A tela envia {id, cmd, args}; recebe {id, ok, data|error}.
    /// Eventos do servidor (log, fim de execucao) chegam como {event, data}.
    /// Esta classe so traduz mensagens da tela em chamadas ao <see cref="GeneratorJsExecutor"/> (ExecutorService)
    /// e formata a resposta; nao acessa banco, layout nem disco por conta propria.
    /// </summary>
    internal sealed class Bridge
    {
        private readonly CoreWebView2 _core;
        private readonly frmTelaGeneratorJS _ui;
        private readonly GeneratorJs.GeneratorJsExecutor _exec;

        public Bridge(CoreWebView2 core, frmTelaGeneratorJS ui, GeneratorJs.GeneratorJsExecutor exec)
        {
            _core = core;
            _ui = ui;
            _exec = exec;
        }

        // ------------------------------------------------------------------ transporte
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
            var text = JsonHelper.SerializarTela(payload);   // serializacao central: ReferenciaStandard.Helpers.JsonHelper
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

        // ------------------------------------------------------------------ comandos
        /// <summary>Comandos liberados mesmo sem licença válida (para mostrar o bloqueio e permitir importar a licença).</summary>
        private static bool LivreSemLicenca(string cmd) =>
            cmd is "app.info" or "providers.list" or "license.get" or "license.import" or "license.request" or "license.saveRequest"
                or "profile.get" or "profile.save";

        private async Task<object?> DispatchAsync(string cmd, JObject a)
        {
            // Sem licença válida do cartório o aplicativo fica bloqueado: nada é lido, editado ou gerado.
            if (!LivreSemLicenca(cmd) && !_exec.Licenca().Valid)
                throw new GeneratorException("Aplicativo bloqueado: importe a licenca do cartorio (.lic) para continuar.");

            switch (cmd)
            {
                case "app.info":
                    return new
                    {
                        version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.0.0",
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
                // ---- bancos
                case "providers.list":
                    return _exec.Provedores.Select(p => new
                    {
                        key = p.Key,
                        name = p.DisplayName,
                        category = p.Category,
                        abbr = p.Abbr,                    // "CSV", "TXT", "XLS"...
                        supportsRaw = p.SupportsRaw,      // false para arquivos
                        enabled = !ProvidersDesativados.Contains(p.Key),   // false = botao desativado na tela
                        fields = p.Fields.Select(f => new
                        {
                            id = f.Id,
                            label = f.Label,
                            kind = f.Kind,
                            required = f.Required,
                            placeholder = f.Placeholder,
                            @default = f.Default,
                            group = f.Group,              // null = grupo principal; "Avançado" = recolhido
                            filter = f.Filter,            // filtro do OpenFileDialog (kind = "file")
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

                // Marca a conexao padrao (id vazio = remove a marcacao).
                case "profiles.setDefault":
                    _exec.DefinirConexaoPadrao(Str(a, "id"));
                    return null;

                case "profiles.test":
                    return await _exec.TestarConexaoAsync(Arg<ConnectionProfile>(a, "profile"));

                // Campos -> string de conexao (ao marcar "Usar string de conexao completa").
                // Segredos em branco no formulario (ja salvos) sao completados a partir do perfil gravado.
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

                // String de conexao -> campos (ao desmarcar). String em branco = usa a string ja salva do perfil.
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

                // Devolve a string de conexao salva (descriptografada) para exibir ao editar.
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

                // ---- perfil do usuario/cartorio (cadastro que alimenta o codigo de solicitacao; funciona mesmo bloqueado)
                case "profile.get":
                    return PerfilInfo(LerPerfil());

                case "profile.save":
                    {
                        var p = new PerfilUsuario
                        {
                            Nome = Str(a, "nome").Trim(),
                            Cns = Str(a, "cns").Trim(),
                            Responsavel = Str(a, "responsavel").Trim(),
                            Contato = Str(a, "contato").Trim(),
                            AtualizadoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (p.Nome.Length == 0) throw new GeneratorException("Informe o nome do cartorio.");
                        if (!JsonHelper.GravarArquivo(CaminhoPerfil(), p, out var erro))
                            throw new GeneratorException("Nao foi possivel salvar o perfil: " + erro);
                        return PerfilInfo(p);
                    }

                // ---- licenca do cartorio
                case "license.get":
                    return LicenseInfo(_exec.Licenca());

                // Código para o cartório pedir uma licença ao fornecedor (funciona mesmo bloqueado).
                case "license.request":
                    {
                        var req = new ReferenciaFactory.Layouts.LicenseRequest
                        {
                            Nome = (Str(a, "nome") ?? "").Trim(),
                            Cns = (Str(a, "cns") ?? "").Trim(),
                            Responsavel = (Str(a, "responsavel") ?? "").Trim(),
                            Email = (Str(a, "email") ?? "").Trim(),
                            Maquina = ReferenciaFactory.Layouts.LicenseRequest.MachineId(),
                            Versao = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "",
                            GeradoEm = DateTime.Now.ToString("yyyy-MM-dd"),
                        };
                        if (req.Nome.Length == 0) throw new GeneratorException("Informe o nome do cartorio.");
                        var code = req.Encode();
                        ReferenciaFactory.Layouts.RequestLog.Register(code);   // a importação confere se a licença é desta solicitação
                        return new { code, maquina = req.Maquina };
                    }

                // Salva o código de solicitação num arquivo .req para enviar ao fornecedor (funciona mesmo bloqueado).
                case "license.saveRequest":
                    {
                        using var dlg = new SaveFileDialog { Title = "Salvar solicitacao de licenca", Filter = "Solicitacao de licenca (*.req)|*.req", FileName = Str(a, "name", "solicitacao-licenca.req") };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        await File.WriteAllTextAsync(dlg.FileName, Str(a, "content"), new System.Text.UTF8Encoding(false));
                        return dlg.FileName;
                    }

                case "license.import":
                    {
                        using var dlg = new OpenFileDialog { Title = "Importar licenca do cartorio", Filter = "Licenca (*.lic)|*.lic|Todos os arquivos (*.*)|*.*", CheckFileExists = true };
                        if (dlg.ShowDialog(_ui) != DialogResult.OK) return null;
                        return LicenseInfo(_exec.ImportarLicenca(dlg.FileName));
                    }

                // ---- layouts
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

                // ---- geracao
                case "generate.preview":
                    return await _exec.PreviaAsync(Arg<GenerateRequest>(a, "request"));

                case "generate.start":
                    {
                        // O ExecutorService cria o Progress<T> aqui, na thread da tela: os callbacks voltam para ela.
                        var runId = _exec.Iniciar(Arg<GenerateRequest>(a, "request"),
                            (id, entry) => Emit("log", new { runId = id, entry }),
                            (id, result) => Emit("done", new { runId = id, result }));
                        return new { runId };
                    }

                case "generate.cancel":
                    _exec.Cancelar(Str(a, "runId"));
                    return null;

                // ---- historico
                case "history.list":
                    return _exec.Historico();

                case "history.clear":
                    _exec.LimparHistorico();
                    return null;

                // ---- sistema de arquivos
                case "dialog.folder":
                    {
                        var start = Str(a, "path");
                        // Usa o FolderBrowserDialog do Windows Forms
                        using var dlg = new FolderBrowserDialog { Description = "Pasta de destino" };

                        if (start.Length > 0 && Directory.Exists(start))
                            dlg.SelectedPath = start; // No FolderBrowserDialog, a propriedade é SelectedPath

                        // ShowDialog retorna DialogResult (e não bool? como no WPF)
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

        /// <summary>Perfil gravado (segredos ja descriptografados) ou null se ainda nao foi salvo.</summary>
        /// <summary>Providers que aparecem desativados na tela de conexao (para reativar, remova a chave daqui).</summary>
        private static readonly HashSet<string> ProvidersDesativados = new(StringComparer.OrdinalIgnoreCase) { "access" };

        private ConnectionProfile? FindStored(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var p = _exec.ListarConexoes().FirstOrDefault(x => x.Id == id);
            return p is null ? null : ProfileStore.Decrypt(p);
        }

        // ------------------------------------------------------------------ DTOs
        /// <summary>Nunca envia senha/string de conexao para a tela.</summary>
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
            cartorioId = st.License?.CartorioId,
            nome = st.License?.Nome,
            cns = st.License?.Cns,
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
            prestadora = st.License is null ? null : new { nome = st.License.PrestadoraNome, cnpj = st.License.PrestadoraCnpj, responsavel = st.License.PrestadoraResponsavel },
            validoDe = st.License?.ValidoDe,
            validade = st.License?.Validade,
            layouts = st.License?.Layouts ?? new List<string>()
        };

        // ------------------------------------------------------------------ perfil do usuario
        private string CaminhoPerfil() => Path.Combine(_exec.PastaDados, "perfil.json");

        private PerfilUsuario LerPerfil() => JsonHelper.LerArquivo(CaminhoPerfil(), new PerfilUsuario());

        private static object PerfilInfo(PerfilUsuario p) => new
        {
            nome = p.Nome,
            cns = p.Cns,
            responsavel = p.Responsavel,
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