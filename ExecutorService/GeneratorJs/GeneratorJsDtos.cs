using ReferenciaFactory.Classes;
using ReferenciaFactory.Layouts;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Repository;
using System.IO;

namespace ExecutorService.GeneratorJs;

/// <summary>Monta os objetos que vão para a tela (camelCase na serialização). Só leitura: não tem regra.</summary>
internal static class GeneratorJsDtos
{
    public static object Provedor(ProviderInfo p, bool habilitado) => new
    {
        key = p.Key,
        name = p.DisplayName,
        category = p.Category,
        abbr = p.Abbr,
        supportsRaw = p.SupportsRaw,
        enabled = habilitado,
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
            secret = ProviderCatalog.IsSecretField(f.Id)
        })
    };

    /// <summary>Conexão sem segredos (a senha nunca vai para a tela).</summary>
    public static object Conexao(ConnectionProfile p, string? padraoId)
    {
        var fields = p.Fields.ToDictionary(kv => kv.Key, kv => ProviderCatalog.IsSecretField(kv.Key) ? "" : kv.Value);
        var hasSecret = p.Fields.Any(kv => ProviderCatalog.IsSecretField(kv.Key) && !string.IsNullOrEmpty(kv.Value));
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
            isDefault = p.Id == padraoId,
            providerKey = p.ProviderKey,
            mode = p.Mode,
            fields,
            hasSecret,
            hasRaw = !string.IsNullOrEmpty(p.RawConnectionString),
            summary
        };
    }

    public static object Licenca(LicenseStatus st) => new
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
        tipoServico = st.License is null ? null : LicencasHistorico.PropOpcional(st.License, "TipoServico") as string,
        prestadora = st.License is null ? null : new { nome = st.License.PrestadoraNome, cnpj = st.License.PrestadoraCnpj, responsavel = st.License.PrestadoraResponsavel },
        validoDe = st.License?.ValidoDe,
        validade = st.License?.Validade,
        layouts = st.License?.Layouts ?? new List<string>()
    };

    public static object Perfil(PerfilUsuario p) => new
    {
        clienteId = p.ClienteId,
        nome = p.Nome,
        cns = p.Cns_cnpj,
        responsavel = p.Responsavel,
        cargo = p.Cargo,
        contato = p.Contato,
        atualizadoEm = p.AtualizadoEm,
        completo = !string.IsNullOrWhiteSpace(p.Nome),
        maquina = LicenseRequest.MachineId()
    };

    public static object LayoutResumo(LayoutDefinition l) => new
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

    public static object LayoutDetalhe(LayoutDefinition l) => new
    {
        id = l.Id,
        name = l.Name,
        source = l.Source,
        file = l.FilePath,
        table = l.TableName,
        alias = l.TableAlias,
        rootName = l.RootField?.Name,
        columns = l.Columns.Select(c => new { name = c.Name, type = c.Type, format = c.Format, description = c.Description, orderBy = c.OrderBy }),
        tree = l.RootField is null ? null : Campo(l.RootField),
        findings = l.Findings.Select(f => new { level = f.Level, code = f.Code, message = f.Message, path = f.Path }),
        xml = l.Xml
    };

    private static object Campo(LayoutField f) => new
    {
        name = f.Name,
        type = f.Type,
        value = f.Value,
        columnRef = f.ColumnRef,
        format = f.Format,
        children = f.Children.Select(Campo).ToList()
    };
}
