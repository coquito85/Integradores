using ExecutorService.Acoes;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Executor da categoria "Variável" do Acoes.xml. Atende:
    ///   variavel.definir | variavel.aleatorio | variavel.datahora | variavel.calcular
    ///   variavel.texto   | variavel.posicao   | variavel.remover  | variavel.log
    /// Todas as variáveis são gravadas como TEXTO (números em cultura invariante, "." decimal), que é o que
    /// {{nome}}, While, ForEach e os cards de mouse (posVar = "X,Y") já sabem ler.
    /// </summary>
    public sealed class VariavelExecutor : IExecutorAcao
    {
        /// <summary>Ids de executor que este executor atende (use no registro).</summary>
        public IEnumerable<string> Chaves { get; } = new[]
        {
            "variavel.definir", "variavel.aleatorio", "variavel.datahora", "variavel.calcular",
            "variavel.texto", "variavel.posicao", "variavel.remover", "variavel.log"
        };

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly CultureInfo PtBr = new("pt-BR");
        private static readonly Regex NomeValido = new(@"^\w+$", RegexOptions.Compiled);

        public Task ExecutarAsync(string executor, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            switch (executor.ToLowerInvariant())
            {
                case "variavel.definir": Definir(no, ctx); break;
                case "variavel.aleatorio": Aleatorio(no, ctx); break;
                case "variavel.datahora": DataHora(no, ctx); break;
                case "variavel.calcular": Calcular(no, ctx); break;
                case "variavel.texto": ManipularTexto(no, ctx); break;
                case "variavel.posicao": Posicao(no, ctx); break;
                case "variavel.remover": Remover(no, ctx); break;
                case "variavel.log": RegistrarLog(no, ctx); break;
                default: throw new NotSupportedException($"Executor '{executor}' não reconhecido.");
            }
            return Task.CompletedTask;
        }

        // ── Definir variável ────────────────────────────────────────────────
        private static void Definir(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            string valor = ctx.Resolver(no.Texto("valor"));
            Gravar(ctx, nome, valor);
        }

        // ── Número aleatório ────────────────────────────────────────────────
        private static void Aleatorio(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            int min = no.Int("min", 0), max = no.Int("max", 100);
            if (min > max) (min, max) = (max, min);
            int n = Random.Shared.Next(min, max + 1);
            Gravar(ctx, nome, n.ToString(Inv));
        }

        // ── Data e hora ─────────────────────────────────────────────────────
        private static void DataHora(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            string formato = no.Texto("formato", "dd/MM/yyyy HH:mm:ss");
            if (formato.Trim().Length == 0) formato = "dd/MM/yyyy HH:mm:ss";
            int qtd = no.Int("quantidade", 0);

            var data = DateTime.Now;
            if (qtd != 0)
            {
                data = no.Texto("unidade", "Dias").Trim().ToLowerInvariant() switch
                {
                    "segundos" => data.AddSeconds(qtd),
                    "minutos" => data.AddMinutes(qtd),
                    "horas" => data.AddHours(qtd),
                    "dias" => data.AddDays(qtd),
                    "meses" => data.AddMonths(qtd),
                    "anos" => data.AddYears(qtd),
                    var u => throw new Exception($"Unidade '{u}' inválida.")
                };
            }

            string texto;
            try { texto = data.ToString(formato, PtBr); }
            catch (FormatException) { throw new Exception($"Formato de data inválido: '{formato}'."); }
            Gravar(ctx, nome, texto);
        }

        // ── Calcular ────────────────────────────────────────────────────────
        private static void Calcular(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            double a = Numero(ctx.Resolver(no.Texto("valorA")), "Valor A");
            double b = Numero(ctx.Resolver(no.Texto("valorB")), "Valor B");

            double r;
            switch (no.Texto("operacao", "Somar").Trim().ToLowerInvariant())
            {
                case "somar": r = a + b; break;
                case "subtrair": r = a - b; break;
                case "multiplicar": r = a * b; break;
                case "dividir":
                    if (b == 0) throw new Exception("Divisão por zero.");
                    r = a / b; break;
                case "resto":
                    if (b == 0) throw new Exception("Resto da divisão por zero.");
                    r = a % b; break;
                case "potência":
                case "potencia": r = Math.Pow(a, b); break;
                default: throw new Exception($"Operação '{no.Texto("operacao")}' inválida.");
            }
            if (double.IsNaN(r) || double.IsInfinity(r)) throw new Exception("O resultado não é um número válido.");

            int casas = no.Int("casas", -1);
            string saida;
            if (casas >= 0)
            {
                r = Math.Round(r, Math.Min(casas, 10), MidpointRounding.AwayFromZero);
                saida = r.ToString("F" + Math.Min(casas, 10), Inv);
            }
            else
            {
                // G15 evita 0.1+0.2 = 0.30000000000000004; sem notação científica para números grandes/pequenos
                saida = r.ToString("G15", Inv);
                if (saida.Contains('E')) saida = r.ToString("0.###############", Inv);
            }
            if (saida == "-0") saida = "0";
            Gravar(ctx, nome, saida);
        }

        // ── Manipular texto ─────────────────────────────────────────────────
        private static void ManipularTexto(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            string origem = ctx.Resolver(no.Texto("origem"));
            string a = ctx.Resolver(no.Texto("valorA"));
            string b = ctx.Resolver(no.Texto("valorB"));

            string r;
            switch (no.Texto("operacao", "Maiúsculas").Trim().ToLowerInvariant())
            {
                case "maiúsculas": r = origem.ToUpper(PtBr); break;
                case "minúsculas": r = origem.ToLower(PtBr); break;
                case "remover espaços": r = origem.Trim(); break;
                case "tamanho": r = origem.Length.ToString(Inv); break;
                case "substituir":
                    if (a.Length == 0) throw new Exception("Substituir: informe o texto a procurar em 'Parâmetro 1'.");
                    r = origem.Replace(a, b, StringComparison.Ordinal); break;
                case "extrair trecho":
                    {
                        if (!int.TryParse(a.Trim(), NumberStyles.Integer, Inv, out int ini) || ini < 0)
                            throw new Exception("Extrair trecho: 'Parâmetro 1' (posição inicial) deve ser um inteiro ≥ 0.");
                        if (ini >= origem.Length) { r = ""; break; }

                        if (b.Trim().Length == 0) { r = origem[ini..]; break; }
                        if (!int.TryParse(b.Trim(), NumberStyles.Integer, Inv, out int qtd) || qtd < 0)
                            throw new Exception("Extrair trecho: 'Parâmetro 2' (quantidade) deve ser um inteiro ≥ 0 ou vazio.");
                        r = origem.Substring(ini, Math.Min(qtd, origem.Length - ini));
                        break;
                    }
                default: throw new Exception($"Operação '{no.Texto("operacao")}' inválida.");
            }
            Gravar(ctx, nome, r);
        }

        // ── Posição do mouse ────────────────────────────────────────────────
        private static void Posicao(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            var p = Cursor.Position;   // System.Windows.Forms; coordenadas de tela
            Gravar(ctx, nome, $"{p.X},{p.Y}");
        }

        // ── Remover variável ────────────────────────────────────────────────
        private static void Remover(NoFluxo no, ContextoExecucao ctx)
        {
            string nome = NomeDe(no, "variavel");
            if (ctx.Variaveis.Remove(nome)) ctx.Log($"  🗑 {nome} removida");
            else ctx.Log($"  ℹ {nome} não existia (nada a remover)");
        }

        // ── Registrar no log ────────────────────────────────────────────────
        private static void RegistrarLog(NoFluxo no, ContextoExecucao ctx) =>
            ctx.Log($"  💬 {ctx.Resolver(no.Texto("mensagem"))}");

        // ── Auxiliares ──────────────────────────────────────────────────────
        /// <summary>Lê o nome da variável: aceita "{{x}}" ou "x" e exige letras/números/_ (é o que {{nome}} consegue ler).</summary>
        private static string NomeDe(NoFluxo no, string chave)
        {
            string n = no.Texto(chave).Trim();
            if (n.StartsWith("{{") && n.EndsWith("}}")) n = n[2..^2].Trim();
            if (n.Length == 0) throw new Exception("Informe o nome da variável.");
            if (!NomeValido.IsMatch(n))
                throw new Exception($"Nome de variável inválido: '{n}'. Use só letras, números e _ (sem espaços).");
            return n;
        }

        private static void Gravar(ContextoExecucao ctx, string nome, string valor)
        {
            ctx.Variaveis[nome] = valor;
            ctx.Log($"  📦 {nome} = \"{valor}\"");
        }

        /// <summary>Aceita 1234.5, 1234,5 e 1.234,5 / 1,234.5 (o último separador é o decimal).</summary>
        private static double Numero(string texto, string campo)
        {
            string s = texto.Trim().Replace(" ", "");
            int vir = s.LastIndexOf(','), pto = s.LastIndexOf('.');
            if (vir >= 0 && pto >= 0) s = vir > pto ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
            else if (vir >= 0) s = s.Replace(',', '.');

            if (double.TryParse(s, NumberStyles.Float, Inv, out double v) && !double.IsNaN(v) && !double.IsInfinity(v))
                return v;
            throw new Exception($"{campo} não é um número: '{texto}'.");
        }
    }
}
