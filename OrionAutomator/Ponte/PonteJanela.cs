using System.Runtime.InteropServices;

namespace OrionAutomator.Ponte
{
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ComVisible(true)]
    public sealed class PonteJanela
    {
        private readonly Action<bool> _definirPip;

        public PonteJanela(Action<bool> definirPip) { _definirPip = definirPip; }

        public void DefinirPip(bool ativo) => _definirPip(ativo);
    }
}
