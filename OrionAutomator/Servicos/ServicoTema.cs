using ExecutorService.Tema;
using OrionAutomator.Ponte;

namespace OrionAutomator.Servicos
{
    /// <summary>
    /// Tema para a interface web. A fonte da verdade continua sendo o UiConfig (padroes + UiConfig.xml + Tema_*.xml +
    /// Config\UiConfig.xml): aqui so se traduz Cores/Metricas para um dicionario que o JS vira variaveis CSS
    /// (Primaria → --primaria, PrimariaSuave → --primaria-suave, RaioCard → --m-raio-card).
    /// Temas e arquivos XML existentes continuam valendo, sem nenhuma duplicacao em CSS.
    /// </summary>
    public sealed class ServicoTema
    {
        public UiConfig Ui { get; private set; } = UiConfig.Carregar();

        /// <summary>Relê tema + XMLs. Chame na thread de UI (o evento do TemaManager pode vir de outra).</summary>
        public void Recarregar() => Ui = UiConfig.Carregar();

        public TemaDto Dto()
        {
            var ui = Ui;
            var atual = TemaManager.Atual;

            var cores = ui.Cores.ToDictionary(c => c.Key, c => Conversor.Hex(c.Value), StringComparer.OrdinalIgnoreCase);
            var metricas = new Dictionary<string, int>(ui.Metricas, StringComparer.OrdinalIgnoreCase);
            string fonte = ui.Fontes.TryGetValue("Normal", out var f) ? f.Familia : "Segoe UI";

            var temas = TemaManager.Listar()
                .Select(t => new TemaItemDto(t.Id, t.Nome, t.Embutido, string.Equals(t.Id, atual.Id, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return new TemaDto(atual.Id, atual.Nome, ui.Escuro, fonte, ui.Erro, cores, metricas, temas);
        }

        public void Definir(string id)
        {
            if (!TemaManager.Definir(id)) throw new PonteException($"Tema '{id}' não encontrado.");
        }

        public string CriarPersonalizado(string idOrigem)
        {
            var origem = TemaManager.Listar().FirstOrDefault(t => string.Equals(t.Id, idOrigem, StringComparison.OrdinalIgnoreCase))
                ?? throw new PonteException($"Tema '{idOrigem}' não encontrado.");

            return TemaManager.CriarPersonalizado(origem)
                ?? throw new PonteException("Não foi possível criar o tema: " + (TemaManager.UltimoErro ?? "erro desconhecido"));
        }
    }
}
