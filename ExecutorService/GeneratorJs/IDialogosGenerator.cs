namespace ExecutorService.GeneratorJs;

/// <summary>
/// O que o GeneratorJS precisa da interface (janelas nativas e barra de título). A regra fica no
/// <see cref="Controller.GeneratorJsController"/> (ExecutorService); a tela só implementa estes quatro gestos.
/// Todos são chamados na thread de UI (a mesma que recebeu a mensagem do WebView2).
/// </summary>
public interface IDialogosGenerator
{
    /// <summary>Abrir arquivo. Devolve o caminho escolhido ou null se cancelou.</summary>
    string? EscolherArquivo(string titulo, string filtro, string? caminhoInicial);

    /// <summary>Salvar arquivo. Devolve o caminho escolhido ou null se cancelou.</summary>
    string? SalvarArquivo(string titulo, string filtro, string nomePadrao);

    /// <summary>Escolher pasta. Devolve o caminho escolhido ou null se cancelou.</summary>
    string? EscolherPasta(string descricao, string? caminhoInicial);

    /// <summary>Barra de título acompanha o tema da tela. <paramref name="corRgb"/> = 0xRRGGBB.</summary>
    void AplicarTema(bool escuro, int corRgb);
}
