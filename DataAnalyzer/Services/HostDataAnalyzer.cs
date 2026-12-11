using System.Text.Json;
using System.Text.Json.Nodes;
using ExecutorService.Controller;

namespace DataAnalyzer.Services;

internal sealed class HostDataAnalyzer : IHostDataAnalyzer
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly ContaService _conta = new();

    public string? EscolherArquivo(string filtro)
    {
        using var d = new OpenFileDialog { Filter = filtro, CheckFileExists = true };
        return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
    }

    public string? SalvarArquivo(string filtro)
    {
        using var d = new SaveFileDialog { Filter = filtro, OverwritePrompt = false };
        return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
    }

    public string? EscolherPasta()
    {
        using var d = new FolderBrowserDialog();
        return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
    }

    public JsonNode? ObterConta() => JsonSerializer.SerializeToNode(_conta.Obter(), _json);

    public JsonNode? SalvarConta(JsonNode? dados) =>
        JsonSerializer.SerializeToNode(_conta.Salvar(dados.Deserialize<CadastroDto>(_json)!), _json);
}