using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReferenciaStandard.Helpers;

namespace ReferenciaFactory.Layouts;

/// <summary>Resultado da conferência da licença do cartório.</summary>
/// <summary>Contadores de uso da licença (guardados à parte, cifrados, na pasta de dados: o .lic é assinado e não muda).</summary>
public sealed record LicenseUso(int DiasContratados, int? DiasRestantes, int DiasDeUso, string PrimeiroAcesso, string UltimoAcesso);

/// <summary>Estado gravado em uso.dat.</summary>
public sealed class LicenseUsage
{
    public string LicencaId { get; set; } = "";
    public string PrimeiroAcesso { get; set; } = "";
    public string UltimoAcesso { get; set; } = "";
    /// <summary>Quantidade de dias diferentes em que o aplicativo foi aberto com esta licença.</summary>
    public int DiasDeUso { get; set; }
}

public sealed record LicenseStatus(bool Valid, bool Bypass, string Message, CartorioLicense? License, LicenseUso? Uso = null)
{
    /// <summary>Layouts liberados para uso: os da licença válida (ou todos, só em modo de desenvolvimento).</summary>
    public bool Permite(string? layoutId) => Bypass || (Valid && License!.TemLayout(layoutId));
}

/// <summary>
/// Guarda e confere a licença do cartório (cartorio.lic) na pasta de dados do aplicativo.
/// Hoje a fonte é o arquivo; quando o banco do aplicativo existir, troque só esta classe
/// (ex.: DbCartorioStore) e mantenha o contrato (Status / Reload / Import).
/// </summary>
public sealed class CartorioStore
{
    /// <summary>
    /// Chave PÚBLICA do fornecedor. Deixe "COLE_AQUI" para usar a chave que vem DENTRO do arquivo .lic (campo chavePublica).
    /// Se preencher com o conteúdo de public.xml, essa chave embutida passa a ser a única aceita.
    /// </summary>
    private const string PublicKeyXml = "COLE_AQUI";

    /// <summary>
    /// Trava opcional para o modo "chave do arquivo": ID (KeyId) da chave aceita, ex.: "64F227C8E90587A1".
    /// Vazio = aceita a chave de qualquer licença (QUALQUER pessoa que gere um par de chaves consegue criar licença válida).
    /// Preenchido = só aceita licenças assinadas pela chave com esse ID, sem precisar colar a chave inteira.
    /// </summary>
    private const string ChaveIdPermitido = "";

    public const string FileName = "cartorio.lic";

    private readonly string _file;
    private readonly string _usageFile;
    private readonly object _lock = new();
    private LicenseStatus _status = new(false, false, "", null);

    public CartorioStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, FileName);
        _usageFile = Path.Combine(folder, "uso.dat");
        Reload();
    }

    /// <summary>Estado atual. Se a licença venceu com o aplicativo aberto, é reavaliada na hora.</summary>
    public LicenseStatus Status
    {
        get
        {
            lock (_lock)
            {
                if (_status.Valid && _status.License?.ValidadeData() is { } fim && DateTime.Today > fim) Reload();
                else if (_status.Uso is { } u && string.CompareOrdinal(u.UltimoAcesso, DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) < 0) Reload(); // virou o dia
                return _status;
            }
        }
    }

    public LicenseStatus Reload()
    {
        var s = Evaluate(_file);
        if (s.Valid && !s.Bypass) s = AplicarUso(s);
#if DEBUG
        // MODO DESENVOLVIMENTO: só existe em build Debug (não é compilado no Release) e só liga com a variável
        // de ambiente GENERATORJS_DEV=1. Sem ela, mesmo no Debug o aplicativo exige licença.
        if (!s.Valid && Environment.GetEnvironmentVariable("GENERATORJS_DEV") == "1")
            s = new LicenseStatus(true, true, "Modo desenvolvimento ativo (GENERATORJS_DEV=1): licença não exigida.", null);
#endif
        lock (_lock) _status = s;
        return s;
    }

    /// <summary>Confere o arquivo escolhido e só então o copia para a pasta de dados.</summary>
    public LicenseStatus Import(string sourceFile)
    {
        var s = Evaluate(sourceFile, conferirSolicitacao: true);
        if (!s.Valid) throw new GeneratorException(s.Message);
        File.Copy(sourceFile, _file, overwrite: true);
        return Reload();
    }

    // ------------------------------------------------------------------ uso (último acesso, dias de uso, dias restantes)
    private static string Fmt(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private LicenseUsage? LerUso()
    {
        try
        {
            if (!File.Exists(_usageFile)) return null;
            var texto = File.ReadAllText(_usageFile, Encoding.UTF8).Trim();
            return JsonSerializer.Deserialize<LicenseUsage>(CartorioLicense.Decifrar(texto));
        }
        catch (Exception) { return null; }
    }

    private void GravarUso(LicenseUsage u)
    {
        try { File.WriteAllText(_usageFile, CartorioLicense.Cifrar(JsonSerializer.Serialize(u)), new UTF8Encoding(false)); }
        catch (Exception) { /* sem gravar, só não conta o dia */ }
    }

    /// <summary>
    /// Atualiza o último acesso e o contador de dias de uso e calcula os dias restantes.
    /// Se a data do computador voltou para antes do último acesso, bloqueia (relógio retroagido).
    /// </summary>
    private LicenseStatus AplicarUso(LicenseStatus s)
    {
        var lic = s.License!;
        var hoje = DateTime.Today;
        var licId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lic.Assinatura)))[..16];

        var uso = LerUso();
        var novo = uso is null || uso.LicencaId != licId;     // licença nova (ou arquivo apagado): zera os contadores
        if (novo) uso = new LicenseUsage { LicencaId = licId, PrimeiroAcesso = Fmt(hoje) };

        DateTime? ultimo = DateTime.TryParseExact(uso!.UltimoAcesso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var u) ? u : null;
        if (ultimo is { } ult && ult > hoje.AddDays(1))        // 1 dia de folga para fuso horário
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
        int? restantes = lic.ValidadeData() is { } fim ? Math.Max(0, (fim.Date - hoje).Days + 1) : null;   // conta o dia de hoje
        return s with { Uso = new LicenseUso(contratados, restantes, uso.DiasDeUso, uso.PrimeiroAcesso, uso.UltimoAcesso) };
    }

    private static LicenseStatus Evaluate(string path, bool conferirSolicitacao = false)
    {
        if (!File.Exists(path))
            return new(false, false, "Nenhuma licença do cartório importada.", null);

        CartorioLicense lic;
        try { lic = CartorioLicense.Read(path); }
        catch (Exception ex) { return new(false, false, "Arquivo de licença ilegível: " + ex.Message, null); }

        // chave de verificação: a embutida no app, se houver; senão a que vem no arquivo .lic
        var chave = PublicKeyXml;
        if (chave == "COLE_AQUI")
        {
            chave = lic.ChavePublica;
            if (string.IsNullOrWhiteSpace(chave))
                return new(false, false, "Licença inválida: o arquivo não traz a chave pública do emissor.", lic);

            var idDaChave = CartorioLicense.KeyId(chave);
            if (idDaChave.Length == 0)
                return new(false, false, "Licença inválida: a chave pública do arquivo está ilegível.", lic);
            // a chave e o ChaveId vão dentro do texto assinado; se não baterem, o arquivo foi adulterado
            if (lic.ChaveId.Length > 0 && !lic.ChaveId.Equals(idDaChave, StringComparison.OrdinalIgnoreCase))
                return new(false, false, "Licença inválida: a chave do arquivo não corresponde ao ID de chave informado.", lic);
            if (ChaveIdPermitido.Length > 0 && !idDaChave.Equals(ChaveIdPermitido, StringComparison.OrdinalIgnoreCase))
                return new(false, false, $"Licença emitida com outra chave do fornecedor (ID {idDaChave}); este aplicativo aceita a chave {ChaveIdPermitido}.", lic);
        }

        if (!lic.Verify(chave))
        {
            // aviso mais claro quando a licença foi feita com outra chave
            var esperado = CartorioLicense.KeyId(chave);
            if (lic.ChaveId.Length > 0 && esperado.Length > 0 && !lic.ChaveId.Equals(esperado, StringComparison.OrdinalIgnoreCase))
                return new(false, false, $"Licença emitida com outra chave do fornecedor (ID {lic.ChaveId}); este aplicativo usa a chave {esperado}. Atualize o aplicativo para a versão com a chave nova.", lic);
            return new(false, false, "Licença inválida: a assinatura não confere (arquivo alterado ou de outro emissor).", lic);
        }

        if (!string.IsNullOrWhiteSpace(lic.Maquina) &&
            !lic.Maquina.Trim().Equals(LicenseRequest.MachineId(), StringComparison.OrdinalIgnoreCase))
            return new(false, false, "Esta licença foi emitida para outro computador. Gere um código de solicitação neste computador e peça uma nova licença.", lic);

        if (conferirSolicitacao && !string.IsNullOrWhiteSpace(lic.SolicitacaoId) && !RequestLog.Contains(lic.SolicitacaoId.Trim()))
            return new(false, false, "Esta licença foi emitida para uma solicitação que não foi gerada neste computador. Gere um código de solicitação aqui e peça uma nova licença.", lic);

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