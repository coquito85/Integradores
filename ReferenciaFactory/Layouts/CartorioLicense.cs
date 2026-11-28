using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReferenciaFactory.Layouts;

/// <summary>
/// Licença do cartório: quem é o cliente, o responsável e quais modelos (layouts) ele contratou.
/// Arquivo JSON assinado (RSA/SHA-256). O fornecedor assina com a chave PRIVADA (ferramenta LicenseTool);
/// o aplicativo só conhece a chave PÚBLICA e por isso consegue conferir, mas não consegue emitir.
/// Este arquivo é autocontido de propósito: o aplicativo e a LicenseTool compartilham exatamente o mesmo código.
/// </summary>
public sealed class CartorioLicense
{
    public int Versao { get; set; } = 1;

    public string CartorioId { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Cns { get; set; } = "";
    public string CodigoIbge { get; set; } = "";

    public string ResponsavelNome { get; set; } = "";
    public string ResponsavelCargo { get; set; } = "";
    public string ResponsavelEmail { get; set; } = "";

    /// <summary>yyyy-MM-dd. Data de criação (emissão) da licença.</summary>
    public string EmitidoEm { get; set; } = "";
    /// <summary>yyyy-MM-dd. Data em que o cartório gerou o código de solicitação (vem do próprio código).</summary>
    public string SolicitadoEm { get; set; } = "";
    /// <summary>yyyy-MM-dd. Início da vigência. Vazio = vale desde a emissão.</summary>
    public string ValidoDe { get; set; } = "";
    /// <summary>yyyy-MM-dd. Fim da vigência. Vazio = sem validade.</summary>
    public string Validade { get; set; } = "";

    /// <summary>yyyy-MM. Competência informada na emissão (usada no nome do arquivo). Informativa: não entra na assinatura.</summary>
    public string Competencia { get; set; } = "";

    /// <summary>Prestadora de serviço que emitiu a licença (preenchida pelo Emissor; não aparece na tela).</summary>
    public string PrestadoraNome { get; set; } = "";
    public string PrestadoraCnpj { get; set; } = "";
    public string PrestadoraResponsavel { get; set; } = "";

    /// <summary>Total de dias contratados, calculado pelo intervalo de datas na emissão (inclui o primeiro e o último dia). 0 = sem prazo definido.</summary>
    public int DiasContratados { get; set; }

    /// <summary>ID do código de solicitação (RequestLog.IdOf) para o qual esta licença foi emitida. Conferido na importação.</summary>
    public string SolicitacaoId { get; set; } = "";

    /// <summary>Chave pública do emissor, para consulta. NUNCA é usada para validar: quem valida é a chave embutida no aplicativo.</summary>
    public string ChavePublica { get; set; } = "";
    /// <summary>Impressão digital (KeyId) da chave que assinou. Permite avisar "outra chave" em vez de "assinatura inválida".</summary>
    public string ChaveId { get; set; } = "";

    /// <summary>Identificação da máquina (LicenseRequest.MachineId). Vazio = vale em qualquer máquina.</summary>
    public string Maquina { get; set; } = "";

    /// <summary>Ids dos layouts contratados (comparação sem diferenciar maiúsculas).</summary>
    public List<string> Layouts { get; set; } = new();

    /// <summary>Base64 da assinatura RSA sobre <see cref="Canonical"/>.</summary>
    public string Assinatura { get; set; } = "";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Texto fixo que é assinado: não depende de formatação do JSON nem da ordem dos layouts.</summary>
    public string Canonical()
    {
        var layouts = Layouts.Select(l => (l ?? "").Trim().ToUpperInvariant())
                             .Where(l => l.Length > 0).Distinct().OrderBy(l => l, StringComparer.Ordinal);
        var texto = string.Join("\n", new[]
        {
            "GJS-LIC-v" + Versao,
            CartorioId.Trim(), Nome.Trim(), Cns.Trim(), CodigoIbge.Trim(),
            ResponsavelNome.Trim(), ResponsavelCargo.Trim(), ResponsavelEmail.Trim(),
            EmitidoEm.Trim(), Validade.Trim(),
            string.Join(",", layouts),
        });
        // data inicial só entra no texto assinado quando existe: licenças antigas (sem ela) continuam válidas
        if (ValidoDe.Trim().Length > 0) texto += "\nDE:" + ValidoDe.Trim();
        if (Maquina.Trim().Length > 0) texto += "\nMAQ:" + Maquina.Trim().ToUpperInvariant();
        // idem: só entram quando existem, então licenças antigas continuam conferindo
        if (SolicitadoEm.Trim().Length > 0) texto += "\nSOL:" + SolicitadoEm.Trim();
        if (DiasContratados > 0) texto += "\nDIAS:" + DiasContratados;
        if (SolicitacaoId.Trim().Length > 0) texto += "\nSOLID:" + SolicitacaoId.Trim().ToUpperInvariant();
        if (ChaveId.Trim().Length > 0) texto += "\nKEY:" + ChaveId.Trim().ToUpperInvariant();
        if (PrestadoraNome.Trim().Length + PrestadoraCnpj.Trim().Length + PrestadoraResponsavel.Trim().Length > 0)
            texto += "\nPREST:" + PrestadoraNome.Trim() + "|" + PrestadoraCnpj.Trim() + "|" + PrestadoraResponsavel.Trim();
        return texto;
    }

    /// <summary>Impressão digital de uma chave pública RSA (hash de módulo + expoente). Vazio se a chave for ilegível.</summary>
    public static string KeyId(string publicKeyXml)
    {
        try
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(publicKeyXml);
            var p = rsa.ExportParameters(false);
            return Convert.ToHexString(SHA256.HashData(p.Modulus!.Concat(p.Exponent!).ToArray()))[..16];
        }
        catch (Exception) { return ""; }
    }

    public void Sign(string privateKeyXml)
    {
        using var rsa = RSA.Create();
        rsa.FromXmlString(privateKeyXml);
        var sig = rsa.SignData(Encoding.UTF8.GetBytes(Canonical()), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        Assinatura = Convert.ToBase64String(sig);
    }

    public bool Verify(string publicKeyXml)
    {
        if (string.IsNullOrWhiteSpace(Assinatura)) return false;
        try
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(publicKeyXml);
            return rsa.VerifyData(Encoding.UTF8.GetBytes(Canonical()), Convert.FromBase64String(Assinatura),
                                  HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception) { return false; }   // chave ou assinatura malformada = não confere
    }

    public bool TemLayout(string? id) =>
        !string.IsNullOrWhiteSpace(id) && Layouts.Any(l => string.Equals(l?.Trim(), id.Trim(), StringComparison.OrdinalIgnoreCase));

    public DateTime? ValidoDeData() =>
        DateTime.TryParseExact(ValidoDe, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    /// <summary>Dias entre o início e o fim da vigência, contando os dois extremos. 0 se faltar alguma das datas.</summary>
    public int CalcularDiasContratados() =>
        ValidoDeData() is { } de && ValidadeData() is { } fim && fim >= de ? (fim.Date - de.Date).Days + 1 : 0;

    public DateTime? ValidadeData() =>
        DateTime.TryParseExact(Validade, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    // ------------------------------------------------------------------ proteção do arquivo
    // O .lic é gravado cifrado (AES-256-CBC): aberto no bloco de notas só aparece texto ilegível; os dados só
    // surgem quando o aplicativo lê. Isso impede leitura e edição casuais. A integridade continua garantida pela
    // assinatura RSA. A chave de cifra é derivada do segredo abaixo, que precisa ser IGUAL no Emissor e no aplicativo
    // (troque por um valor seu antes de distribuir; mudar depois impede ler licenças já cifradas).
    private const string Segredo = "6f8d2dab7b9bd1751e20fcf3e00c8d47030d5c45e4c82164";
    internal const string PrefixoArquivo = "GJSLIC1.";

    private static byte[] ChaveArquivo() => SHA256.HashData(Encoding.UTF8.GetBytes("GJS-LIC-FILE|" + Segredo));

    internal static string Cifrar(string json)
    {
        using var aes = Aes.Create();
        aes.Key = ChaveArquivo();
        aes.GenerateIV();
        var cifrado = aes.EncryptCbc(Encoding.UTF8.GetBytes(json), aes.IV);
        var b64 = Convert.ToBase64String(aes.IV.Concat(cifrado).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return PrefixoArquivo + b64;
    }

    internal static string Decifrar(string texto)
    {
        try
        {
            var b64 = texto[PrefixoArquivo.Length..].Trim().Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var bytes = Convert.FromBase64String(b64);
            using var aes = Aes.Create();
            aes.Key = ChaveArquivo();
            return Encoding.UTF8.GetString(aes.DecryptCbc(bytes.AsSpan(16), bytes.AsSpan(0, 16)));
        }
        catch (Exception) { throw new InvalidDataException("Arquivo de licença corrompido ou de outra versão do aplicativo."); }
    }

    /// <summary>Lê o .lic cifrado; também aceita o formato antigo (JSON puro) para não invalidar licenças já emitidas.</summary>
    public static CartorioLicense Read(string path)
    {
        var texto = File.ReadAllText(path, Encoding.UTF8).Trim().TrimStart('\uFEFF');
        var json = texto.StartsWith(PrefixoArquivo, StringComparison.Ordinal) ? Decifrar(texto) : texto;
        return JsonSerializer.Deserialize<CartorioLicense>(json, Json)
            ?? throw new InvalidDataException("Arquivo de licença vazio.");
    }

    public void Write(string path) =>
        File.WriteAllText(path, Cifrar(JsonSerializer.Serialize(this, Json)), new UTF8Encoding(false));
}