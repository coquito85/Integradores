using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ReferenciaStandard.Helpers;

namespace ReferenciaFactory.Layouts;

public sealed record LicenseUso(int DiasContratados, int? DiasRestantes, int DiasDeUso, string PrimeiroAcesso, string UltimoAcesso);

public sealed class LicenseUsage
{
    public string LicencaId { get; set; } = "";
    public string PrimeiroAcesso { get; set; } = "";
    public string UltimoAcesso { get; set; } = "";
    public int DiasDeUso { get; set; }
}

public sealed record LicenseStatus(bool Valid, bool Bypass, string Message, ClienteLicense? License, LicenseUso? Uso = null)
{
    public bool Permite(string? layoutId) => Bypass || (Valid && License!.TemLayout(layoutId));
}

public sealed class ClienteStore
{
    private const string PublicKeyXml = "COLE_AQUI";

    private const string ChaveIdPermitido = "";

    public const string FileName = "cliente.lic";

    private readonly string _file;
    private readonly string _usageFile;
    private readonly object _lock = new();
    private LicenseStatus _status = new(false, false, "", null);

    public ClienteStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, FileName);
        _usageFile = Path.Combine(folder, "uso.dat");
        Reload();
    }

    public LicenseStatus Status
    {
        get
        {
            lock (_lock)
            {
                if (_status.Valid && _status.License?.ValidadeData() is { } fim && DateTime.Today > fim) Reload();
                else if (_status.Uso is { } u && string.CompareOrdinal(u.UltimoAcesso, DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) < 0) Reload();
                return _status;
            }
        }
    }

    public LicenseStatus Reload()
    {
        var s = Evaluate(_file);
        if (s.Valid && !s.Bypass) s = AplicarUso(s);
#if DEBUG
        if (!s.Valid && Environment.GetEnvironmentVariable("GENERATORJS_DEV") == "1")
            s = new LicenseStatus(true, true, "Modo desenvolvimento ativo (GENERATORJS_DEV=1): licença não exigida.", null);
#endif
        lock (_lock) _status = s;
        return s;
    }

    /// <param name="clienteIdEsperado">Identificador do cadastro deste computador (perfil.json). Vazio = ainda nao solicitou licenca.</param>
    public LicenseStatus Import(string sourceFile, string? clienteIdEsperado = null)
    {
        var s = Evaluate(sourceFile, conferirSolicitacao: true, clienteIdEsperado);
        if (!s.Valid) throw new GeneratorException(s.Message);
        File.Copy(sourceFile, _file, overwrite: true);
        return Reload();
    }

    private static string Fmt(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private LicenseUsage? LerUso()
    {
        try
        {
            if (!File.Exists(_usageFile)) return null;
            var texto = File.ReadAllText(_usageFile, Encoding.UTF8).Trim();
            return JsonHelper.Desserializar<LicenseUsage>(ClienteLicense.Decifrar(texto));
        }
        catch (Exception) { return null; }
    }

    private void GravarUso(LicenseUsage u)
    {
        try { File.WriteAllText(_usageFile, ClienteLicense.Cifrar(JsonHelper.Serializar(u)), new UTF8Encoding(false)); }
        catch (Exception) { }
    }

    private LicenseStatus AplicarUso(LicenseStatus s)
    {
        var lic = s.License!;
        var hoje = DateTime.Today;
        var licId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lic.Assinatura)))[..16];

        var uso = LerUso();
        var novo = uso is null || uso.LicencaId != licId;
        if (novo) uso = new LicenseUsage { LicencaId = licId, PrimeiroAcesso = Fmt(hoje) };

        DateTime? ultimo = DateTime.TryParseExact(uso!.UltimoAcesso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var u) ? u : null;
        if (ultimo is { } ult && ult > hoje.AddDays(1))
            return new LicenseStatus(false, false,
                $"A data deste computador ({hoje:dd/MM/yyyy}) é anterior ao último acesso ({ult:dd/MM/yyyy}). Corrija a data do Windows para continuar.", lic);

        if (ultimo is null || hoje > ultimo)
        {
            uso.DiasDeUso++;
            uso.UltimoAcesso = Fmt(hoje);
            GravarUso(uso);
        }
        else if (novo) GravarUso(uso);

        var contratados = lic.DiasContratados > 0 ? lic.DiasContratados : lic.CalcularDiasContratados();
        int? restantes = lic.ValidadeData() is { } fim ? Math.Max(0, (fim.Date - hoje).Days + 1) : null;
        return s with { Uso = new LicenseUso(contratados, restantes, uso.DiasDeUso, uso.PrimeiroAcesso, uso.UltimoAcesso) };
    }

    private static LicenseStatus Evaluate(string path, bool conferirSolicitacao = false, string? clienteIdEsperado = null)
    {
        if (!File.Exists(path))
            return new(false, false, "Nenhuma licença do cliente importada.", null);

        ClienteLicense lic;
        try { lic = ClienteLicense.Read(path); }
        catch (Exception ex) { return new(false, false, "Arquivo de licença ilegível: " + ex.Message, null); }

        var chave = PublicKeyXml;
        if (chave == "COLE_AQUI")
        {
            chave = lic.ChavePublica;
            if (string.IsNullOrWhiteSpace(chave))
                return new(false, false, "Licença inválida: o arquivo não traz a chave pública do emissor.", lic);

            var idDaChave = ClienteLicense.KeyId(chave);
            if (idDaChave.Length == 0)
                return new(false, false, "Licença inválida: a chave pública do arquivo está ilegível.", lic);
            if (lic.ChaveId.Length > 0 && !lic.ChaveId.Equals(idDaChave, StringComparison.OrdinalIgnoreCase))
                return new(false, false, "Licença inválida: a chave do arquivo não corresponde ao ID de chave informado.", lic);
            if (ChaveIdPermitido.Length > 0 && !idDaChave.Equals(ChaveIdPermitido, StringComparison.OrdinalIgnoreCase))
                return new(false, false, $"Licença emitida com outra chave do fornecedor (ID {idDaChave}); este aplicativo aceita a chave {ChaveIdPermitido}.", lic);
        }

        if (!lic.Verify(chave))
        {
            var esperado = ClienteLicense.KeyId(chave);
            if (lic.ChaveId.Length > 0 && esperado.Length > 0 && !lic.ChaveId.Equals(esperado, StringComparison.OrdinalIgnoreCase))
                return new(false, false, $"Licença emitida com outra chave do fornecedor (ID {lic.ChaveId}); este aplicativo usa a chave {esperado}. Atualize o aplicativo para a versão com a chave nova.", lic);
            return new(false, false, "Licença inválida: a assinatura não confere (arquivo alterado ou de outro emissor).", lic);
        }

        if (!string.IsNullOrWhiteSpace(lic.Maquina) &&
            !lic.Maquina.Trim().Equals(LicenseRequest.MachineId(), StringComparison.OrdinalIgnoreCase))
            return new(false, false, "Esta licença foi emitida para outro computador. Gere um código de solicitação neste computador e peça uma nova licença.", lic);

        if (conferirSolicitacao && !string.IsNullOrWhiteSpace(lic.SolicitacaoId) && !RequestLog.Contains(lic.SolicitacaoId.Trim()))
            return new(false, false, "Esta licença foi emitida para uma solicitação que não foi gerada neste computador. Gere um código de solicitação aqui e peça uma nova licença.", lic);

        // A licenca emitida a partir de uma solicitacao precisa carregar o identificador deste cadastro.
        // So vale quando ja existe ID local (cadastro que ja solicitou) e a licenca veio de uma solicitacao.
        if (conferirSolicitacao && !string.IsNullOrWhiteSpace(clienteIdEsperado) && !string.IsNullOrWhiteSpace(lic.SolicitacaoId)
            && !string.Equals(lic.ClienteId?.Trim(), clienteIdEsperado.Trim(), StringComparison.OrdinalIgnoreCase))
            return new(false, false, $"Esta licença pertence a outro cadastro (ID {lic.ClienteId}); o identificador deste cadastro é {clienteIdEsperado}. Peça uma nova licença.", lic);

        var inicio = lic.ValidoDeData();
        if (!string.IsNullOrWhiteSpace(lic.ValidoDe) && inicio is null)
            return new(false, false, "Licença inválida: data inicial ilegível.", lic);
        if (inicio is { } de && DateTime.Today < de)
            return new(false, false, $"Licença ainda não está em vigor: vale a partir de {de:dd/MM/yyyy}.", lic);

        var validade = lic.ValidadeData();
        if (!string.IsNullOrWhiteSpace(lic.Validade) && validade is null)
            return new(false, false, "Licença inválida: data de validade ilegível.", lic);
        if (validade is { } v && DateTime.Today > v)
            return new(false, false, $"Licença vencida em {v:dd/MM/yyyy}. Peça uma renovação ao fornecedor.", lic);

        return new(true, false, "Licença válida.", lic);
    }
}