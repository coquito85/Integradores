using System.Runtime.InteropServices;

namespace OrionAutomator.Ponte
{
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ComVisible(true)]
    public sealed class PonteJanela
    {
        private readonly Action<bool> _definirPip;
        private readonly Action<bool, string, string, string>? _aplicarCores;

        public PonteJanela(Action<bool> definirPip, Action<bool, string, string, string>? aplicarCores = null)
        {
            _definirPip = definirPip;
            _aplicarCores = aplicarCores;
        }

        public void DefinirPip(bool ativo) => _definirPip(ativo);

        /// <summary>Cores da interface (#rrggbb) para a parte nativa da janela: barra de titulo e borda.</summary>
        public void AplicarCores(bool escuro, string fundo, string texto, string borda) =>
            _aplicarCores?.Invoke(escuro, fundo, texto, borda);
    }
}