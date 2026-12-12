using ExecutorService.Tema;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ExecutorService.Acoes
{
    public enum TipoPropriedade { Texto, TextoLongo, Int, Numero, Bool, Lista, Arquivo }

    public sealed class DefinicaoPropriedade
    {
        public string Nome { get; init; } = "";
        public string Rotulo { get; init; } = "";
        public TipoPropriedade Tipo { get; init; } = TipoPropriedade.Texto;
        public string Padrao { get; init; } = "";
        public string[] Opcoes { get; init; } = Array.Empty<string>();
        public double? Min { get; init; }
        public double? Max { get; init; }
        public string Categoria { get; init; } = "Geral";
        public string Descricao { get; init; } = "";
        public string Filtro { get; init; } = "Todos os arquivos (*.*)|*.*";
        public bool Obrigatorio { get; init; }

        public bool SomenteLeitura { get; init; }

        public string HabilitarSe { get; init; } = "";

        public string Mascara { get; init; } = "";

        public bool Habilitada(Func<string, string> texto)
        {
            if (HabilitarSe.Length == 0) return true;
            foreach (var nome in HabilitarSe.Split("|", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (string.Equals((texto(nome) ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public string Validar(string? valor)
        {
            valor ??= "";
            if (Obrigatorio && string.IsNullOrWhiteSpace(valor)) return $"'{Rotulo}' é obrigatório.";
            if (valor.Length == 0) return "";

            if (Mascara.Length > 0 && !valor.Contains("{{"))
            {
                string v = valor.Trim();
                if (Mascara == "data" && !DateTime.TryParseExact(v, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    return $"'{Rotulo}' deve estar no formato dd/MM/aaaa (ex.: 07/12/2026).";
                if (Mascara == "hora" && !DateTime.TryParseExact(v, new[] { "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    return $"'{Rotulo}' deve estar no formato HH:mm (ex.: 08:01).";
            }

            switch (Tipo)
            {
                case TipoPropriedade.Int:
                    if (!int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                        return $"'{Rotulo}' deve ser um número inteiro.";
                    if (Min.HasValue && i < Min.Value) return $"'{Rotulo}' deve ser ≥ {Min.Value}.";
                    if (Max.HasValue && i > Max.Value) return $"'{Rotulo}' deve ser ≤ {Max.Value}.";
                    break;
                case TipoPropriedade.Numero:
                    if (!double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                        return $"'{Rotulo}' deve ser um número.";
                    if (Min.HasValue && d < Min.Value) return $"'{Rotulo}' deve ser ≥ {Min.Value}.";
                    if (Max.HasValue && d > Max.Value) return $"'{Rotulo}' deve ser ≤ {Max.Value}.";
                    break;
                case TipoPropriedade.Lista:
                    if (Opcoes.Length > 0 && !Opcoes.Contains(valor, StringComparer.OrdinalIgnoreCase))
                        return $"'{Rotulo}': valor fora da lista ({string.Join(", ", Opcoes)}).";
                    break;
            }
            return "";
        }
    }

    public sealed class DefinicaoAcao
    {
        private static readonly Regex Token = new(@"\{([A-Za-z_]\w*)\}", RegexOptions.Compiled);

        public string Id { get; init; } = "";
        public string Rotulo { get; init; } = "";
        public string Icone { get; init; } = "";
        public string Executor { get; init; } = "";
        public string Resumo { get; init; } = "";
        public string Descricao { get; init; } = "";
        public Color Cor { get; init; } = Color.Gray;
        public string Categoria { get; init; } = "";
        public List<DefinicaoPropriedade> Propriedades { get; } = new();

        public DefinicaoPropriedade? Propriedade(string nome) =>
            Propriedades.FirstOrDefault(p => string.Equals(p.Nome, nome, StringComparison.OrdinalIgnoreCase));

        public IReadOnlyList<ParCaptura> ParesCaptura
        {
            get
            {
                var lista = new List<ParCaptura>();
                foreach (var (x, y, rotulo) in new[]
                {
                    ("X", "Y", "Capturar posição"), ("DeX", "DeY", "Capturar origem"),
                    ("ParaX", "ParaY", "Capturar destino"), ("AteX", "AteY", "Capturar fim")
                })
                    if (Propriedade(x) != null && Propriedade(y) != null) lista.Add(new ParCaptura(x, y, rotulo));
                return lista;
            }
        }

        public string LinhaDescricao(NoFluxo no) => no.Descricao.Length > 0 ? no.Descricao : FormatarResumo(no);

        public string FormatarResumo(NoFluxo no)
        {
            if (string.IsNullOrEmpty(Resumo)) return "";
            return Token.Replace(Resumo, m =>
            {
                var p = Propriedade(m.Groups[1].Value);
                string v = no.Texto(m.Groups[1].Value);
                if (p?.Tipo == TipoPropriedade.Bool)
                    return v.Equals("true", StringComparison.OrdinalIgnoreCase) ? p.Rotulo + "+" : "";
                return v;
            }).Trim();
        }
    }

    public sealed record ParCaptura(string CampoX, string CampoY, string Rotulo);

    public sealed class ItemCatalogo
    {
        public string? Grupo { get; init; }
        public DefinicaoAcao? Acao { get; init; }
    }

    public sealed class CategoriaAcao
    {
        public string Nome { get; init; } = "";
        public Color Cor { get; init; } = Color.Gray;
        public List<ItemCatalogo> Itens { get; } = new();
    }

    public sealed class CatalogoAcoes
    {
        public const string NomeArquivo = "Acoes";
        public const string NomeArquivoTI = "AcoesTI";
        public const string TipoAssistida = "assistida", TipoAutomacaoTI = "automacaoTI";

        public static bool EhAutomacaoTI(string? tipo) =>
            string.Equals(tipo, TipoAutomacaoTI, StringComparison.OrdinalIgnoreCase);

        private static readonly HashSet<string> CategoriasNeutras = new(StringComparer.OrdinalIgnoreCase)
            { "Fluxo", "Variável", "Variáveis", "Condições", "Laços de Repetição" };

        private static readonly HashSet<string> ExecutoresSomenteRpa = new(StringComparer.OrdinalIgnoreCase)
            { "fluxo.pausaManual", "variavel.posicao" };

        public List<CategoriaAcao> Categorias { get; } = new();
        public string? Erro { get; private set; }

        private readonly Dictionary<string, DefinicaoAcao> _porId = new(StringComparer.OrdinalIgnoreCase);

        public DefinicaoAcao? Buscar(string? id) =>
            id != null && _porId.TryGetValue(id, out var a) ? a : null;

        public IEnumerable<DefinicaoAcao> Todas => _porId.Values;

        public static CatalogoAcoes Carregar(UiConfig ui, string? tipo = TipoAssistida)
        {
            var cat = new CatalogoAcoes();
            var erros = new List<string>();
            var dados = new Entid_AcoesDados();

            if (!EhAutomacaoTI(tipo))
            {
                Mesclar(dados, FilesRepository.LerEmbutido(NomeArquivo), "Acoes.xml embutido", erros);
                Mesclar(dados, FilesRepository.LerExterno(NomeArquivo), "Config\\Acoes.xml", erros);
            }
            else
            {
                Mesclar(dados, FilesRepository.LerEmbutido(NomeArquivoTI), "AcoesTI.xml embutido", erros);
                Mesclar(dados, FilesRepository.LerExterno(NomeArquivoTI), "Config\\AcoesTI.xml", erros);

                var neutro = new Entid_AcoesDados();
                Mesclar(neutro, FilesRepository.LerEmbutido(NomeArquivo), "Acoes.xml embutido", erros);
                Mesclar(neutro, FilesRepository.LerExterno(NomeArquivo), "Config\\Acoes.xml", erros);
                neutro.Categorias.RemoveAll(c => !CategoriasNeutras.Contains(c.Nome ?? ""));
                foreach (var c in neutro.Categorias)
                    c.Itens.RemoveAll(i => i.Tag == "Acao" && ExecutoresSomenteRpa.Contains(i.Texto("executor") ?? ""));
                MesclarDados(dados, neutro);
            }

            foreach (var c in dados.Categorias)
            {
                var cor = ui.ResolverCor(c.Texto("cor")) ?? ui.Cor("Primaria");
                var categoria = new CategoriaAcao { Nome = c.Nome ?? "", Cor = cor };

                foreach (var i in c.Itens)
                {
                    if (i.Tag == "Grupo")
                    {
                        categoria.Itens.Add(new ItemCatalogo { Grupo = i.Texto("texto") ?? "" });
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(i.Nome)) continue;
                    var acao = Converter(i, categoria, ui);
                    if (cat._porId.ContainsKey(acao.Id))
                    {
                        erros.Add($"Acoes.xml: id duplicado '{acao.Id}' (ignorado).");
                        continue;
                    }
                    cat._porId[acao.Id] = acao;
                    categoria.Itens.Add(new ItemCatalogo { Acao = acao });
                }

                cat.Categorias.Add(categoria);
            }

            cat.Erro = erros.Count == 0 ? null : string.Join(" | ", erros);
            return cat;
        }

        private static DefinicaoAcao Converter(Entid_AcaoDados a, CategoriaAcao cat, UiConfig ui)
        {
            var def = new DefinicaoAcao
            {
                Id = a.Nome!,
                Rotulo = a.Texto("rotulo") ?? a.Nome!,
                Icone = a.Texto("icone") ?? "•",
                Executor = a.Texto("executor") ?? "",
                Resumo = a.Texto("resumo") ?? "",
                Descricao = a.Texto("descricao") ?? "",
                Cor = ui.ResolverCor(a.Texto("cor")) ?? cat.Cor,
                Categoria = cat.Nome
            };

            def.Propriedades.Add(new DefinicaoPropriedade
            {
                Nome = "titulo",
                Rotulo = "Nome do card",
                Tipo = TipoPropriedade.Texto,
                Padrao = def.Rotulo,
                Categoria = "Geral",
                Descricao = "Título mostrado no cartão do fluxo."
            });

            def.Propriedades.Add(new DefinicaoPropriedade
            {
                Nome = "descricao",
                Rotulo = "Descrição do card",
                Tipo = TipoPropriedade.Texto,
                Padrao = "",
                Categoria = "Geral",
                Descricao = "O que este cartão faz (ex.: clicar no botão Enter). Aparece abaixo do nome no cartão."
            });

            foreach (var p in a.Propriedades)
            {
                if (string.IsNullOrWhiteSpace(p.Nome)) continue;
                var nova = ConverterPropriedade(p);
                int existente = def.Propriedades.FindIndex(x => string.Equals(x.Nome, nova.Nome, StringComparison.OrdinalIgnoreCase));
                if (existente >= 0) def.Propriedades[existente] = nova; else def.Propriedades.Add(nova);
            }

            if (def.Propriedade("emErro") == null && def.Executor.Length > 0)
                def.Propriedades.Add(new DefinicaoPropriedade
                {
                    Nome = "emErro",
                    Rotulo = "Em caso de erro",
                    Tipo = TipoPropriedade.Lista,
                    Opcoes = new[] { "Stop", "Continue", "Retry" },
                    Padrao = "Stop",
                    Categoria = "Geral",
                    Descricao = "Stop interrompe o fluxo; Continue segue para o próximo; Retry tenta até 3 vezes."
                });

            return def;
        }

        private static DefinicaoPropriedade ConverterPropriedade(Entid_Atributos p)
        {
            var tipo = (p.Texto("tipo") ?? "texto").Trim().ToLowerInvariant() switch
            {
                "textolongo" => TipoPropriedade.TextoLongo,
                "int" => TipoPropriedade.Int,
                "numero" or "número" => TipoPropriedade.Numero,
                "bool" => TipoPropriedade.Bool,
                "lista" => TipoPropriedade.Lista,
                "arquivo" => TipoPropriedade.Arquivo,
                _ => TipoPropriedade.Texto
            };

            return new DefinicaoPropriedade
            {
                Nome = p.Nome!,
                Rotulo = p.Texto("rotulo") ?? p.Nome!,
                Tipo = tipo,
                Padrao = p.Texto("padrao") ?? "",
                Opcoes = (p.Texto("opcoes") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries),
                Min = p.Numero("min"),
                Max = p.Numero("max"),
                Categoria = p.Texto("categoria") ?? "Geral",
                Descricao = p.Texto("descricao") ?? "",
                Filtro = p.Texto("filtro") ?? "Todos os arquivos (*.*)|*.*",
                Obrigatorio = p.Bool("obrigatorio") ?? false,
                SomenteLeitura = p.Bool("somenteLeitura") ?? false,
                HabilitarSe = p.Texto("habilitarSe") ?? "",
                Mascara = (p.Texto("mascara") ?? "").Trim().ToLowerInvariant()
            };
        }

        private static void Mesclar(Entid_AcoesDados destino, string? xml, string origem, List<string> erros)
        {
            if (string.IsNullOrWhiteSpace(xml))
            {
                if (origem.Contains("embutido")) erros.Add($"{origem}: não encontrado ({FilesRepository.UltimoErro})");
                return;
            }

            Entid_AcoesDados novo;
            try { novo = XmlHelper.LerAcoes(xml); }
            catch (Exception ex) { erros.Add($"{origem}: {ex.Message}"); return; }

            MesclarDados(destino, novo);
        }

        private static void MesclarDados(Entid_AcoesDados destino, Entid_AcoesDados novo)
        {
            foreach (var c in novo.Categorias)
            {
                var existente = destino.Categorias.FirstOrDefault(x => string.Equals(x.Nome, c.Nome, StringComparison.OrdinalIgnoreCase));
                if (existente == null) { destino.Categorias.Add(c); continue; }

                existente.Mesclar(c);
                foreach (var item in c.Itens)
                {
                    if (item.Tag == "Grupo")
                    {
                        if (!existente.Itens.Any(x => x.Tag == "Grupo" && x.Texto("texto") == item.Texto("texto")))
                            existente.Itens.Add(item);
                        continue;
                    }

                    var ja = existente.Itens.FirstOrDefault(x => x.Tag == "Acao" &&
                        string.Equals(x.Nome, item.Nome, StringComparison.OrdinalIgnoreCase));
                    if (ja == null) { existente.Itens.Add(item); continue; }

                    ja.Mesclar(item);
                    foreach (var p in item.Propriedades)
                    {
                        int idx = ja.Propriedades.FindIndex(x => string.Equals(x.Nome, p.Nome, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0) ja.Propriedades[idx].Mesclar(p); else ja.Propriedades.Add(p);
                    }
                }
            }
        }
    }
}