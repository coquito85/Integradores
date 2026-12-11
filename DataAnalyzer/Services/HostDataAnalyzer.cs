using ExecutorService.GeneratorJs;

namespace DataAnalyzer.Services;

/// <summary>Janelas nativas que os controllers pedem à tela.</summary>
internal sealed class HostDataAnalyzer : IDialogosGenerator
{
    private readonly IWin32Window _dono;

    public HostDataAnalyzer(IWin32Window dono) => _dono = dono;

    public string? EscolherArquivo(string titulo, string filtro, string? caminhoInicial)
    {
        using var d = new OpenFileDialog { Title = titulo, Filter = filtro, CheckFileExists = true };
        if (!string.IsNullOrEmpty(caminhoInicial)) d.FileName = caminhoInicial;
        return d.ShowDialog(_dono) == DialogResult.OK ? d.FileName : null;
    }

    public string? SalvarArquivo(string titulo, string filtro, string nomePadrao)
    {
        // Sem nome padrão = só escolher o destino de uma gravação, sem perguntar sobre substituir.
        using var d = new SaveFileDialog { Title = titulo, Filter = filtro, FileName = nomePadrao, OverwritePrompt = nomePadrao.Length > 0 };
        return d.ShowDialog(_dono) == DialogResult.OK ? d.FileName : null;
    }

    public string? EscolherPasta(string descricao, string? caminhoInicial)
    {
        using var d = new FolderBrowserDialog { Description = descricao };
        if (!string.IsNullOrEmpty(caminhoInicial)) d.SelectedPath = caminhoInicial;
        return d.ShowDialog(_dono) == DialogResult.OK ? d.SelectedPath : null;
    }

    public void AplicarTema(bool escuro, int corRgb) { }   // o DataAnalyzer não muda a barra de título
}