using OrionAutomator.Ponte;
using ReferenciaFactory.Regras;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Licenca e versao (RegrasService). Mesma regra de antes, agora consumida pela interface web:
    /// o JS usa "permissoes" para habilitar/desabilitar botoes, mas QUEM DECIDE e o C# (Exigir) no momento da acao.
    /// </summary>
    public sealed class ServicoConta
    {
        // funcionalidades que o RegrasService conhece (mesmos nomes usados no frmGerenciadorFluxos original)
        public static readonly string[] Funcionalidades =
        {
            "NovoFluxo", "AbrirArquivo", "Chat", "AbrirRecente", "AbrirNoEditor", "Pip", "Remover", "Agendar", "Nuvem"
        };

        private readonly RegrasService _regras = RegrasService.Carregar();

        public int IntervaloVerificacaoSegundos => Math.Max(5, _regras.IntervaloVerificacaoSegundos);

        public RegrasDto Estado()
        {
            var r = _regras.Avaliar();

            string nivel; string? aviso;
            if (!r.LicencaValida || r.VersaoObrigatoriaPendente) { nivel = "perigo"; aviso = r.MensagemBloqueio; }
            else if (r.AvisoLicenca) { nivel = "aviso"; aviso = r.MensagemAviso; }
            else if (r.VersaoNovaDisponivel) { nivel = "info"; aviso = r.MensagemVersaoNova; }
            else { nivel = "ok"; aviso = null; }

            var permissoes = Funcionalidades.ToDictionary(
                f => f,
                f => new PermissaoDto(_regras.Permite(r, f, out var motivo), motivo));

            return new RegrasDto(
                string.IsNullOrWhiteSpace(r.Titular) ? null : r.Titular,
                r.VersaoAtual.ToString(3),
                r.VersaoUltima?.ToString(3),
                r.Validade?.ToString("yyyy-MM-dd"),
                r.DiasRestantes is int d ? (int?)d : null,
                r.LicencaValida, r.VersaoObrigatoriaPendente, r.AvisoLicenca, r.VersaoNovaDisponivel,
                r.MensagemBloqueio, r.MensagemAviso, r.MensagemVersaoNova, r.UrlDownload,
                string.IsNullOrWhiteSpace(aviso) ? null : aviso, nivel, permissoes);
        }

        public PermissaoDto Permite(string funcionalidade)
        {
            var r = _regras.Avaliar();
            bool ok = _regras.Permite(r, funcionalidade, out var motivo);
            return new PermissaoDto(ok, motivo);
        }

        /// <summary>Verificacao no momento da acao (cobre prazo vencendo com o app aberto). Lanca com o motivo se negado.</summary>
        public void Exigir(string funcionalidade)
        {
            var r = _regras.Avaliar();
            if (!_regras.Permite(r, funcionalidade, out var motivo))
                throw new PonteException(string.IsNullOrWhiteSpace(motivo) ? "Recurso indisponível na sua licença." : motivo);
        }
    }
}
