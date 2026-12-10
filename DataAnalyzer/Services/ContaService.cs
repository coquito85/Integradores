using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExecutorService.Controller;

namespace DataAnalyzer.Services;

/// <summary>
/// Cadastro do cliente (tela "Minha conta"): identificador, dados cadastrais e controle de dias de uso.
/// Tudo é salvo em <c>conta.json</c>, dentro de <see cref="DataAnalyzerController.RaizDataAnalyzer"/>.
/// Contrato com o front: ações <c>conta.get</c> e <c>conta.save</c> (ver bridge.js, bloco MOCK).
/// </summary>
public sealed class ContaService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _lock = new();
    private readonly string _arquivo;

    /// <summary>
    /// Fornece a licença atual. Enquanto não for ligado ao mecanismo real de licença,
    /// devolve uma licença vazia (a tela mostra "Sem licença").
    /// </summary>
    public Func<LicencaDto> ProvedorLicenca { get; set; } = () => new LicencaDto();

    public ContaService() : this(DataAnalyzerController.RaizDataAnalyzer) { }

    public ContaService(string pasta)
    {
        Directory.CreateDirectory(pasta);
        _arquivo = Path.Combine(pasta, "conta.json");
    }

    /// <summary>conta.get — devolve o cadastro, a licença e o uso. Registra o acesso de hoje.</summary>
    public ContaDto Obter()
    {
        lock (_lock)
        {
            var d = Carregar();
            var hoje = DateTime.Today.ToString("yyyy-MM-dd");

            var alterou = false;
            if (string.IsNullOrWhiteSpace(d.ClienteId)) { d.ClienteId = GerarClienteId(); alterou = true; }
            if (!d.Dias.Contains(hoje)) { d.Dias.Add(hoje); alterou = true; }
            if (alterou) Gravar(d);

            var dias = d.Dias.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            return new ContaDto
            {
                ClienteId = d.ClienteId,
                Cadastro = d.Cadastro,
                Licenca = ProvedorLicenca(),
                Uso = new UsoDto { PrimeiroAcesso = dias.First(), UltimoAcesso = hoje, Dias = dias.Count }
            };
        }
    }

    /// <summary>conta.save — valida, normaliza e grava o cadastro. Devolve o cadastro gravado.</summary>
    public CadastroDto Salvar(CadastroDto? novo)
    {
        if (novo is null) throw new InvalidOperationException("Cadastro não informado.");

        var c = new CadastroDto
        {
            Nome = (novo.Nome ?? "").Trim(),
            Documento = (novo.Documento ?? "").Trim(),
            Responsavel = (novo.Responsavel ?? "").Trim(),
            Cargo = (novo.Cargo ?? "").Trim(),
            Contato = (novo.Contato ?? "").Trim()
        };
        if (c.Nome.Length == 0) throw new InvalidOperationException("Informe o nome do cliente.");

        lock (_lock)
        {
            var d = Carregar();
            if (string.IsNullOrWhiteSpace(d.ClienteId)) d.ClienteId = GerarClienteId();
            d.Cadastro = c;
            Gravar(d);
        }
        return c;
    }

    // ------------------------------------------------------------------ persistência

    private ArquivoConta Carregar()
    {
        try
        {
            if (File.Exists(_arquivo))
                return JsonSerializer.Deserialize<ArquivoConta>(File.ReadAllText(_arquivo), Json) ?? new ArquivoConta();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Arquivo corrompido: guarda uma cópia e recomeça, para o app continuar abrindo.
            try { File.Copy(_arquivo, _arquivo + ".corrompido", true); } catch { /* melhor esforço */ }
        }
        return new ArquivoConta();
    }

    private void Gravar(ArquivoConta d)
    {
        // Grava num temporário e troca, para não deixar o arquivo pela metade se o app fechar no meio.
        var tmp = _arquivo + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(d, Json));
        File.Move(tmp, _arquivo, true);
    }

    /// <summary>Formato CLI-XXXX-XXXX-XXXX-XXXX (4 grupos hexadecimais).</summary>
    private static string GerarClienteId()
    {
        var b = RandomNumberGenerator.GetBytes(8);
        return "CLI-" + string.Join("-", Enumerable.Range(0, 4).Select(i => Convert.ToHexString(b, i * 2, 2)));
    }

    private sealed class ArquivoConta
    {
        public string ClienteId { get; set; } = "";
        public CadastroDto Cadastro { get; set; } = new();
        public List<string> Dias { get; set; } = new();
    }
}

// ---------------------------------------------------------------------- DTOs (nomes em camelCase para o front)

public sealed class ContaDto
{
    [JsonPropertyName("clienteId")] public string ClienteId { get; set; } = "";
    [JsonPropertyName("cadastro")] public CadastroDto Cadastro { get; set; } = new();
    [JsonPropertyName("licenca")] public LicencaDto Licenca { get; set; } = new();
    [JsonPropertyName("uso")] public UsoDto Uso { get; set; } = new();
}

public sealed class CadastroDto
{
    [JsonPropertyName("nome")] public string Nome { get; set; } = "";
    [JsonPropertyName("documento")] public string Documento { get; set; } = "";
    [JsonPropertyName("responsavel")] public string Responsavel { get; set; } = "";
    [JsonPropertyName("cargo")] public string Cargo { get; set; } = "";
    [JsonPropertyName("contato")] public string Contato { get; set; } = "";
}

public sealed class LicencaDto
{
    [JsonPropertyName("chave")] public string Chave { get; set; } = "";
    /// <summary>yyyy-MM-dd</summary>
    [JsonPropertyName("inicio")] public string Inicio { get; set; } = "";
    /// <summary>yyyy-MM-dd</summary>
    [JsonPropertyName("fim")] public string Fim { get; set; } = "";
    [JsonPropertyName("modelos")] public List<string> Modelos { get; set; } = new();
    /// <summary>Dados do titular na licença (alimenta o botão "Usar dados da licença"). Null = desabilitado.</summary>
    [JsonPropertyName("titular")] public CadastroDto? Titular { get; set; }
}

public sealed class UsoDto
{
    [JsonPropertyName("primeiroAcesso")] public string PrimeiroAcesso { get; set; } = "";
    [JsonPropertyName("ultimoAcesso")] public string UltimoAcesso { get; set; } = "";
    [JsonPropertyName("dias")] public int Dias { get; set; }
}