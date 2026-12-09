namespace DataAnalyzer.Services;

public static class AppPaths
{
    public const string NomeApp = "BetaAnalytics\\DataAnalyzer";

    /// <summary>%AppData%\BetaAnalytics\DataAnalyzer</summary>
    public static string Raiz { get; } = Directory.CreateDirectory(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), NomeApp)).FullName;

    public static string Arquivo(string nome) => Path.Combine(Raiz, nome);
}
