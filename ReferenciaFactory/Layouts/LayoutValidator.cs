using ReferenciaStandard.Entidades;
using ReferenciaStandard.Repository;
using System.Text.RegularExpressions;


namespace ReferenciaFactory.Layouts
{

 
    public static class LayoutValidator
    {
        private static readonly HashSet<string> KnownTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "string", "text", "varchar", "bool", "boolean", "decimal", "money", "currency",
        "int", "integer", "long", "double", "float", "datetime", "date", "array", "object"
    };

        private static readonly HashSet<string> SqlWords = new(StringComparer.OrdinalIgnoreCase)
            { "AND", "OR", "NOT", "IN", "IS", "NULL", "LIKE", "BETWEEN", "TRUE", "FALSE" };

        private static readonly Regex Quoted = new(@"'(?:[^']|'')*'", RegexOptions.Compiled);
        private static readonly Regex Ident = new(@"\b[A-Za-z_][A-Za-z0-9_]*\b", RegexOptions.Compiled);

        public static List<LayoutFinding> Validate(LayoutDefinition l)
        {
            var f = new List<LayoutFinding>();

            if (string.IsNullOrWhiteSpace(l.TableName))
                f.Add(new(IsFindingLevel.Error, "SEM_TABELA", "A <table> do layout nao tem o atributo name."));
            if (l.Columns.Count == 0)
                f.Add(new(IsFindingLevel.Error, "SEM_COLUNAS", "Nenhuma <Column> em <selection>."));

            // ---- tabelas do <generate> (a primeira e a principal)
            var tabelas = l.Tables.Count > 0 ? l.Tables.ToList() : new List<LayoutTable>();
            if (tabelas.Count == 0)
            {
                var unica = new LayoutTable { Name = l.TableName, Alias = l.TableAlias };
                unica.Columns.AddRange(l.Columns);
                tabelas.Add(unica);
            }
            var varias = tabelas.Count > 1;
            var principal = tabelas[0].Alias;

            foreach (var dupAlias in tabelas.GroupBy(t => t.Alias, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                f.Add(new(IsFindingLevel.Error, "ALIAS_DUPLICADO", $"O alias '{dupAlias.Key}' esta em {dupAlias.Count()} <table> do <generate>."));

            var colunas = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tabelas)
            {
                var onde = varias ? $" da tabela {t.Alias}" : "";
                colunas[t.Alias] = new HashSet<string>(t.Columns.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);

                if (varias && t.Columns.Count == 0)
                    f.Add(new(IsFindingLevel.Error, "SEM_COLUNAS", $"A tabela {t.Alias} nao tem nenhuma <Column> em <selection>."));

                foreach (var dup in t.Columns.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                    f.Add(new(IsFindingLevel.Error, "COLUNA_DUPLICADA", $"A coluna '{dup.Key}' aparece {dup.Count()}x em <selection>{onde}."));

                foreach (var c in t.Columns.Where(c => !KnownTypes.Contains(c.Type)))
                    f.Add(new(IsFindingLevel.Warning, "TIPO_DESCONHECIDO", $"Coluna '{c.Name}'{onde}: tipo '{c.Type}' desconhecido (sera tratado como string).", c.Name));
            }

            if (l.RootField is null)
            {
                f.Add(new(IsFindingLevel.Error, "SEM_RAIZ_JSON", "Nao ha <Jsonfields><Refealias><field> com a estrutura do JSON (ou o alias nao confere com o da tabela)."));
                return f;
            }

            var usadas = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);   // "ALIAS.COLUNA" -> caminhos
            var tabelasUsadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { principal };

            void Marcar(string alias, string coluna, string caminho)
            {
                var chave = alias + "." + coluna;
                if (!usadas.TryGetValue(chave, out var lista)) usadas[chave] = lista = new();
                lista.Add(caminho);
            }

            void ConferirRelacao(LayoutField field, string aqui, string alias, string? pai)
            {
                var cols = colunas[alias];
                var temFiltro = !string.IsNullOrWhiteSpace(field.Filter);
                var temFk = !string.IsNullOrWhiteSpace(field.Fk);
                var temRef = !string.IsNullOrWhiteSpace(field.Ref);

                if (!alias.Equals(principal, StringComparison.OrdinalIgnoreCase) && !temFiltro && !temFk && !temRef)
                    f.Add(new(IsFindingLevel.Warning, "SEM_RELACAO",
                        $"Campo '{aqui}' le da tabela {alias} sem fk/ref nem filter: todas as linhas dela entrariam em cada registro.", aqui));

                if (temFk != temRef)
                    f.Add(new(IsFindingLevel.Error, "RELACAO_INCOMPLETA",
                        $"Campo '{aqui}': fk e ref precisam andar juntos (fk = coluna de {alias}, ref = coluna da tabela pai).", aqui));

                if (temFk)
                {
                    if (!cols.Contains(field.Fk!)) f.Add(new(IsFindingLevel.Error, "FK_INEXISTENTE", $"Campo '{aqui}': fk=\"{field.Fk}\" nao existe na tabela {alias}.", aqui));
                    else Marcar(alias, field.Fk!, aqui);
                }
                if (temRef && pai is not null)
                {
                    if (!colunas[pai].Contains(field.Ref!)) f.Add(new(IsFindingLevel.Error, "REF_INEXISTENTE", $"Campo '{aqui}': ref=\"{field.Ref}\" nao existe na tabela pai {pai}.", aqui));
                    else Marcar(pai, field.Ref!, aqui);
                }
                if (temFiltro)
                {
                    foreach (Match m in Ident.Matches(Quoted.Replace(field.Filter!, "''")))
                    {
                        if (SqlWords.Contains(m.Value)) continue;
                        if (!cols.Contains(m.Value)) f.Add(new(IsFindingLevel.Error, "FILTRO_COLUNA_INEXISTENTE", $"Campo '{aqui}': o filter usa '{m.Value}', que nao existe na tabela {alias}.", aqui));
                        else Marcar(alias, m.Value, aqui);
                    }
                }
            }

            void Walk(LayoutField field, string path, string? ctx)
            {
                var here = path.Length == 0 ? field.Name : path + " → " + field.Name;
                string? tabela = ctx;   // tabela de onde este campo (e os filhos) le; null = fonte invalida (ja reportada)

                if (!string.IsNullOrWhiteSpace(field.Source))
                {
                    var alias = field.Source.Trim();
                    if (!colunas.ContainsKey(alias))
                    {
                        f.Add(new(IsFindingLevel.Error, "FONTE_INEXISTENTE", $"Campo '{here}': source=\"{alias}\" nao e o alias de nenhuma <table> do <generate>.", here));
                        tabela = null;
                    }
                    else
                    {
                        ConferirRelacao(field, here, alias, ctx);
                        tabela = alias;
                        tabelasUsadas.Add(alias);
                    }
                }

                if (!KnownTypes.Contains(field.Type))
                    f.Add(new(IsFindingLevel.Warning, "TIPO_DESCONHECIDO", $"Campo '{here}': tipo '{field.Type}' desconhecido (sera tratado como string).", here));

                var nomes = tabela is not null ? colunas[tabela] : null;
                var onde = varias && tabela is not null ? $" da tabela {tabela}" : "";

                if (field.ColumnRef is not null)
                {
                    if (tabela is null) { /* fonte invalida: nada a conferir aqui */ }
                    else if (!nomes!.Contains(field.ColumnRef))
                    {
                        var outras = tabelas.Where(t => !t.Alias.Equals(tabela, StringComparison.OrdinalIgnoreCase) && colunas[t.Alias].Contains(field.ColumnRef))
                                            .Select(t => t.Alias).ToList();
                        var dica = outras.Count > 0 ? $" Ela existe em {string.Join(", ", outras)}: use source=\"{outras[0]}\" neste campo ou no array pai." : "";
                        f.Add(new(IsFindingLevel.Error, "COLUNA_INEXISTENTE", $"Campo '{here}' aponta para a coluna '{field.ColumnRef}', que nao existe em <selection>{onde}.{dica}", here));
                    }
                    else Marcar(tabela, field.ColumnRef, here);
                }
                else if (field.Children.Count == 0 && field.Value is not null &&
                         (nomes ?? new HashSet<string>(colunas.Values.SelectMany(c => c), StringComparer.OrdinalIgnoreCase)).Contains(field.Value))
                {
                    f.Add(new(IsFindingLevel.Warning, "VALOR_PARECE_COLUNA",
                        $"Campo '{here}' tem value=\"{field.Value}\" (texto fixo), mas '{field.Value}' e uma coluna da selecao. Se a intencao era ler do banco, use Columnrefe=\"{field.Value}\".", here));
                }
                else if (field.Children.Count == 0 && field.Value is null && !field.Type.Equals("array", StringComparison.OrdinalIgnoreCase))
                {
                    f.Add(new(IsFindingLevel.Info, "CAMPO_SEM_ORIGEM", $"Campo '{here}' nao tem Columnrefe nem value: sera sempre null.", here));
                }

                if (field.Type == "datetime" && field.Format is { } fmt && fmt.Contains("mm") && !fmt.Contains("MM") && !fmt.Contains('h', StringComparison.OrdinalIgnoreCase))
                    f.Add(new(IsFindingLevel.Info, "FORMATO_MES", $"Campo '{here}': formato \"{fmt}\" interpretado com mm = MES (sem hora no formato).", here));

                foreach (var c in field.Children) Walk(c, here, tabela);
            }

            Walk(l.RootField, "", principal);

            // coluna da tabela principal alimentando varios campos (nas tabelas de detalhe isso e normal: adquirentes e alienantes)
            foreach (var kv in usadas.Where(k => k.Value.Count > 1 && k.Key.StartsWith(principal + ".", StringComparison.OrdinalIgnoreCase)))
                f.Add(new(IsFindingLevel.Warning, "COLUNA_EM_VARIOS_CAMINHOS", $"A coluna '{kv.Key[(principal.Length + 1)..]}' alimenta {kv.Value.Count} campos: {string.Join("; ", kv.Value)}."));

            foreach (var t in tabelas.Skip(1).Where(t => !tabelasUsadas.Contains(t.Alias)))
                f.Add(new(IsFindingLevel.Warning, "TABELA_NAO_USADA", $"A tabela {t.Alias} esta no <generate>, mas nenhum campo do <Jsonfields> usa source=\"{t.Alias}\"."));

            foreach (var t in tabelas)
            {
                var notUsed = t.Columns.Where(c => !usadas.ContainsKey(t.Alias + "." + c.Name)).Select(c => c.Name).ToList();
                if (notUsed.Count > 0)
                    f.Add(new(IsFindingLevel.Info, "COLUNA_NAO_USADA", $"{notUsed.Count} coluna(s) da selecao{(varias ? " da tabela " + t.Alias : "")} nao alimentam nenhum campo do JSON: {string.Join(", ", notUsed)}."));
            }

            return f;
        }
    }
}