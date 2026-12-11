using System.Text.Json.Nodes;

namespace ExecutorService.Controller
{
    /// <summary>O que só a tela sabe fazer: janelas nativas e o cadastro da conta.</summary>
    public interface IHostDataAnalyzer
    {
        string? EscolherArquivo(string filtro);
        string? SalvarArquivo(string filtro);
        string? EscolherPasta();
        JsonNode? ObterConta();
        JsonNode? SalvarConta(JsonNode? dados);
    }
}