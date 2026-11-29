using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;

namespace ReferenciaFactory.Layouts
{

    public sealed class LayoutCatalog
    {
        private readonly object _lock = new();
        private readonly ClienteStore? _cliente;
        private List<LayoutDefinition> _items = new();

        public List<string> LoadErrors { get; private set; } = new();

        public LayoutCatalog(ClienteStore? cliente = null)
        {
            _cliente = cliente;
            Reload();
        }

        private bool Permitido(string? id) => _cliente is null || _cliente.Status.Permite(id);

        public IReadOnlyList<LayoutDefinition> All
        {
            get { lock (_lock) return _items.Where(l => Permitido(l.Id)).ToList(); }
        }

        public LayoutDefinition? Find(string? id)
        {
            if (string.IsNullOrWhiteSpace(id) || !Permitido(id)) return null;
            lock (_lock) return _items.FirstOrDefault(l => l.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        }

        public LayoutDefinition Get(string? id) =>
            Find(id) ?? throw new GeneratorException(
                Permitido(id) ? $"Layout '{id}' nao encontrado." : $"O layout '{id}' nao consta na licenca deste cliente.");

        public void Reload()
        {
            var found = new Dictionary<string, LayoutDefinition>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();

            foreach (var arquivo in LayoutsRepository.ListarPadrao().Concat(LayoutsRepository.ListarUsuario()))
            {
                if (arquivo.Xml is null)
                {
                    errors.Add($"{arquivo.Nome}: {arquivo.Erro ?? "arquivo vazio"}");
                    continue;
                }

                try
                {
                    var layout = Interpretar(arquivo.Xml, arquivo.Caminho, arquivo.Origem);
                    found[layout.Id] = layout;
                }
                catch (Exception ex)
                {
                    errors.Add($"{arquivo.Nome}: {ex.Message}");
                }
            }

            lock (_lock)
            {
                _items = found.Values.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
                LoadErrors = errors;
            }
        }

        public LayoutDefinition Import(string sourceFile)
        {
            var xml = LayoutsRepository.LerArquivo(sourceFile);
            var parsed = Interpretar(xml, sourceFile, LayoutsRepository.OrigemImportado);
            if (!Permitido(parsed.Id))
                throw new GeneratorException($"O layout '{parsed.Id}' nao consta na licenca deste cliente. Peca ao fornecedor uma licenca atualizada.");
            LayoutsRepository.SalvarImportado(parsed.Id, xml);
            Reload();
            return Get(parsed.Id);
        }

        private static LayoutDefinition Interpretar(string xml, string caminho, string origem)
        {
            var layout = XmlHelper.LerLayout(xml, caminho, origem);
            layout.Findings.AddRange(LayoutValidator.Validate(layout));
            return layout;
        }
    }
}