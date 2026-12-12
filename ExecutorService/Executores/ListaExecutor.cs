using ExecutorService.Acoes;
using System.Globalization;


namespace ExecutorService.Executores
{
    public sealed class ListaExecutor : IExecutorAcao
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly CultureInfo Br = new("pt-BR");

        public IEnumerable<string> Chaves => new[] { "variavel.lista", "variavel.listaop", "variavel.listaadd", "variavel.listaexiste" };

        public Task ExecutarAsync(string executor, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            switch (executor.ToLowerInvariant())
            {
                case "variavel.lista": Criar(no, ctx); break;
                case "variavel.listaop": Operar(no, ctx); break;
                case "variavel.listaadd": Adicionar(no, ctx); break;
                case "variavel.listaexiste": Existe(no, ctx); break;
                default: throw new NotSupportedException($"Executor de lista desconhecido: {executor}");
            }
            return Task.CompletedTask;
        }

        private static void Criar(NoFluxo no, ContextoExecucao ctx)
        {
            string destino = NomeVar(no.Texto("variavel"));
            List<string> itens;

            if (Bool(no, "daTabela", false))
            {
                string nomeTabela = ctx.Resolver(no.Texto("tabela")).Trim().Trim('{', '}').Trim();
                string campo = ctx.Resolver(no.Texto("campo")).Trim();
                if (!ctx.Tabelas.TryGetValue(nomeTabela, out var tabela))
                    throw new Exception($"Tabela '{nomeTabela}' não encontrada. Execute antes o card de Extração de Dados.");
                if (campo.Length == 0) throw new Exception("Informe o campo (coluna) da tabela.");

                var valores = tabela.Linhas.Select(l => tabela.Valor(l, campo) ?? "");
                itens = Limpar(valores, Bool(no, "aparar", true), Bool(no, "ignorarVazios", true));
            }
            else
            {
                string texto = ctx.Resolver(no.Texto("itens"));
                itens = Limpar(texto.Split(Separador(no), StringSplitOptions.None), Bool(no, "aparar", true), Bool(no, "ignorarVazios", true));
            }

            ctx.Variaveis[destino] = string.Join("\n", itens);
            ctx.Log($"  ☰ Lista '{destino}' criada com {itens.Count} item(ns).");
        }

        private static string[] Separador(NoFluxo no)
        {
            string s = no.Texto("separador", "Vírgula");
            return s switch
            {
                "Ponto e vírgula" => new[] { ";" },
                "Quebra de linha" => new[] { "\r\n", "\n" },
                "Barra vertical" => new[] { "|" },
                "Tabulação" => new[] { "\t" },
                "Espaço" => new[] { " " },
                "Personalizado" => new[] { Desescapar(no.Texto("separadorTexto")) is { Length: > 0 } p ? p : "," },
                _ => new[] { "," }
            };
        }

        private static void Operar(NoFluxo no, ContextoExecucao ctx)
        {
            string destino = NomeVar(no.Texto("variavel"));
            string op = no.Texto("operacao", "Distinct (remover repetidos)");
            string a = ctx.Resolver(no.Texto("valorA"));
            string b = ctx.Resolver(no.Texto("valorB"));
            bool ci = Bool(no, "ignorarMaiusculas", false), num = Bool(no, "numerica", false);
            var cmp = ci ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            var cmpTexto = ci ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            var lista = LerOrigem(ctx, no.Texto("origem"));
            object resultado;

            switch (op)
            {
                case "Distinct (remover repetidos)": resultado = lista.Distinct(cmp).ToList(); break;

                case "Agrupar e contar":
                    resultado = lista.GroupBy(x => x, cmp).Select(g => $"{g.Key}|{g.Count()}").ToList();
                    break;

                case "Ordenar crescente": resultado = Ordenar(lista, num, ci, false); break;
                case "Ordenar decrescente": resultado = Ordenar(lista, num, ci, true); break;
                case "Inverter": resultado = Enumerable.Reverse(lista).ToList(); break;
                case "Embaralhar": resultado = lista.OrderBy(_ => Random.Shared.Next()).ToList(); break;
                case "Remover vazios": resultado = lista.Where(x => x.Length > 0).ToList(); break;

                case "Filtrar (contém)": resultado = lista.Where(x => x.Contains(a, cmpTexto)).ToList(); break;
                case "Filtrar (não contém)": resultado = lista.Where(x => !x.Contains(a, cmpTexto)).ToList(); break;

                case "Adicionar item":
                    {
                        var r = new List<string>(lista);
                        if (string.IsNullOrWhiteSpace(b)) r.Add(a);
                        else r.Insert(Math.Clamp(Int(b, "Parâmetro 2"), 0, r.Count), a);
                        resultado = r; break;
                    }
                case "Remover item": resultado = lista.Where(x => !cmp.Equals(x, a)).ToList(); break;

                case "Fatia (trecho)":
                    {
                        int ini = Math.Clamp(string.IsNullOrWhiteSpace(a) ? 0 : Int(a, "Parâmetro 1"), 0, lista.Count);
                        var r = lista.Skip(ini);
                        if (!string.IsNullOrWhiteSpace(b)) r = r.Take(Math.Max(0, Int(b, "Parâmetro 2")));
                        resultado = r.ToList(); break;
                    }

                case "União": resultado = lista.Concat(LerOrigem(ctx, no.Texto("valorA"))).Distinct(cmp).ToList(); break;
                case "Interseção": { var o = LerOrigem(ctx, no.Texto("valorA")).ToHashSet(cmp); resultado = lista.Where(o.Contains).Distinct(cmp).ToList(); break; }
                case "Diferença": { var o = LerOrigem(ctx, no.Texto("valorA")).ToHashSet(cmp); resultado = lista.Where(x => !o.Contains(x)).Distinct(cmp).ToList(); break; }

                case "Contar itens": resultado = lista.Count.ToString(Inv); break;
                case "Primeiro item": resultado = lista.Count > 0 ? lista[0] : ""; break;
                case "Último item": resultado = lista.Count > 0 ? lista[^1] : ""; break;
                case "Item na posição":
                    {
                        int i = Int(a, "Parâmetro 1");
                        if (i < 0 || i >= lista.Count) throw new Exception($"Posição {i} fora da lista (0 a {lista.Count - 1}).");
                        resultado = lista[i]; break;
                    }
                case "Posição do item": resultado = lista.FindIndex(x => cmp.Equals(x, a)).ToString(Inv); break;
                case "Contém item": resultado = lista.Any(x => cmp.Equals(x, a)) ? "True" : "False"; break;
                case "Juntar em texto": resultado = string.Join(a.Length > 0 ? Desescapar(a) : ", ", lista); break;

                case "Somar": resultado = Fmt(Numeros(lista).Sum()); break;
                case "Média": { var n = Numeros(lista); resultado = Fmt(n.Count == 0 ? 0 : n.Average()); break; }
                case "Mínimo": { var n = Numeros(lista); resultado = n.Count == 0 ? "" : Fmt(n.Min()); break; }
                case "Máximo": { var n = Numeros(lista); resultado = n.Count == 0 ? "" : Fmt(n.Max()); break; }

                default: throw new Exception($"Operação de lista desconhecida: {op}");
            }

            if (resultado is List<string> saida)
            {
                ctx.Variaveis[destino] = string.Join("\n", saida);
                ctx.Log($"  ⇅ {op}: {lista.Count} → {saida.Count} item(ns) em '{destino}'.");
            }
            else
            {
                ctx.Variaveis[destino] = (string)resultado;
                ctx.Log($"  ⇅ {op}: '{destino}' = {(string)resultado}");
            }
        }

        private static void Adicionar(NoFluxo no, ContextoExecucao ctx)
        {
            string destino = NomeVar(no.Texto("variavel"));
            string item = ctx.Resolver(no.Texto("item")).Trim();
            var cmp = Bool(no, "ignorarMaiusculas", false) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

            var lista = ctx.Variaveis.TryGetValue(destino, out var atual) ? Ler(atual) : new List<string>();

            if (Bool(no, "semDuplicar", false) && lista.Contains(item, cmp))
            {
                ctx.Log($"  ＋ '{item}' já está em '{destino}': não adicionado.");
                return;
            }

            lista.Add(item);
            ctx.Variaveis[destino] = string.Join("\n", lista);
            ctx.Log($"  ＋ '{item}' adicionado a '{destino}' ({lista.Count} item(ns)).");
        }

        private static void Existe(NoFluxo no, ContextoExecucao ctx)
        {
            string destino = NomeVar(no.Texto("variavel"));
            string item = ctx.Resolver(no.Texto("item")).Trim();
            var cmp = Bool(no, "ignorarMaiusculas", false) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

            bool existe = LerOrigem(ctx, no.Texto("origem")).Contains(item, cmp);
            ctx.Variaveis[destino] = existe ? "True" : "False";
            ctx.Log($"  ∈ '{item}' {(existe ? "existe" : "não existe")} na lista → '{destino}' = {ctx.Variaveis[destino]}");
        }

        internal static List<string> LerOrigem(ContextoExecucao ctx, string bruto)
        {
            string t = (bruto ?? "").Trim();
            if (t.Length > 0 && !t.Contains("{{") && !t.Contains('\n') && ctx.Variaveis.TryGetValue(t.Trim('{', '}').Trim(), out var valor))
                return Ler(valor);
            return Ler(ctx.Resolver(bruto ?? ""));
        }

        private static List<string> Ler(string texto) =>
            Limpar(texto.Split('\n'), aparar: true, ignorarVazios: true);

        private static List<string> Limpar(IEnumerable<string> partes, bool aparar, bool ignorarVazios)
        {
            var r = partes.Select(p => p.Replace("\r", "")).Select(p => aparar ? p.Trim() : p);
            if (ignorarVazios) r = r.Where(p => p.Length > 0);
            return r.ToList();
        }

        private static List<string> Ordenar(List<string> l, bool numerica, bool ci, bool desc)
        {
            IEnumerable<string> r = numerica
                ? l.OrderBy(x => Numero(x) ?? double.MaxValue)
                : l.OrderBy(x => x, ci ? StringComparer.CurrentCultureIgnoreCase : StringComparer.CurrentCulture);
            return (desc ? r.Reverse() : r).ToList();
        }

        private static double? Numero(string s) =>
            double.TryParse(s.Trim(), NumberStyles.Float, Inv, out var d) ? d :
            double.TryParse(s.Trim(), NumberStyles.Float, Br, out d) ? d : null;

        private static List<double> Numeros(List<string> l) =>
            l.Select(x => Numero(x) ?? throw new Exception($"'{x}' não é um número.")).ToList();

        private static string Fmt(double d) => d.ToString("0.##########", Inv);

        private static int Int(string s, string campo) =>
            int.TryParse(s.Trim(), NumberStyles.Integer, Inv, out var i) ? i : throw new Exception($"{campo}: '{s}' não é um número inteiro.");

        private static bool Bool(NoFluxo no, string nome, bool padrao) =>
            no.Texto(nome, padrao ? "True" : "False").Equals("True", StringComparison.OrdinalIgnoreCase);

        private static string Desescapar(string s) => s.Replace("\\n", "\n").Replace("\\t", "\t");

        private static string NomeVar(string n)
        {
            n = (n ?? "").Trim().Trim('{', '}').Trim();
            if (n.Length == 0) throw new Exception("Informe o nome da variável de destino.");
            return n;
        }
    }
}