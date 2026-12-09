using ExecutorService.GeneratorJs;
using GenerateJS.Gerenciador;
using System.IO;

namespace GenerateJS.Classes
{
    /// <summary>Janelas nativas do Windows Forms que o controller (ExecutorService) pede à tela.</summary>
    internal sealed class DialogosWinForms : IDialogosGenerator
    {
        private readonly frmTelaGeneratorJS _janela;

        public DialogosWinForms(frmTelaGeneratorJS janela) => _janela = janela;

        public string? EscolherArquivo(string titulo, string filtro, string? caminhoInicial)
        {
            using var dlg = new OpenFileDialog { Title = titulo, Filter = filtro, CheckFileExists = true };
            if (!string.IsNullOrEmpty(caminhoInicial) && File.Exists(caminhoInicial)) dlg.FileName = caminhoInicial;
            return dlg.ShowDialog(_janela) == DialogResult.OK ? dlg.FileName : null;
        }

        public string? SalvarArquivo(string titulo, string filtro, string nomePadrao)
        {
            using var dlg = new SaveFileDialog { Title = titulo, Filter = filtro, FileName = nomePadrao };
            return dlg.ShowDialog(_janela) == DialogResult.OK ? dlg.FileName : null;
        }

        public string? EscolherPasta(string descricao, string? caminhoInicial)
        {
            using var dlg = new FolderBrowserDialog { Description = descricao };
            if (!string.IsNullOrEmpty(caminhoInicial) && Directory.Exists(caminhoInicial)) dlg.SelectedPath = caminhoInicial;
            return dlg.ShowDialog(_janela) == DialogResult.OK ? dlg.SelectedPath : null;
        }

        public void AplicarTema(bool escuro, int corRgb) =>
            _janela.SetTitleBar(escuro, Color.FromArgb(corRgb | unchecked((int)0xFF000000)));
    }
}
