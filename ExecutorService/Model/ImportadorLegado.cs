using ExecutorService.Acoes;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExecutorService.Model
{
    /// <summary>
    /// Converte um fluxo no formato JSON do Studio original ("UIAutomator.Models.FlowProject") para o ModeloFluxo atual.
    /// A imagem de cada card (TemplatePath + TemplateImageBase64) vira "imagem" + "_imagemBase64"; ao abrir,
    /// ImagensEmbutidas.Restaurar recria os arquivos que faltarem a partir desses bytes.
    ///
    /// Para ensinar um tipo novo: acrescente um "case" em Converter() e devolva o id da ação (o "id" do Acoes.xml) com os valores.
    /// Tipos que não têm equivalente viram um card "comentario" com os dados originais, para o fluxo não perder as ligações.
    /// </summary>
    internal static class ImportadorLegado
    {
        private const int MaxDescricao = 20;   // mesmo limite do editor (MAX_DESCRICAO)

        public static ModeloFluxo Importar(string json, string caminho)
        {
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json.TrimStart('\uFEFF'), new JsonDocumentOptions { AllowTrailingCommas = true }); }
            catch (JsonException ex) { throw new InvalidDataException("JSON inválido: " + ex.Message); }

            using (doc)
            {
                if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                    !doc.RootElement.TryGetProperty("Nodes", out var nos) || nos.ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("Arquivo JSON não é um fluxo do Studio original (falta a lista \"Nodes\").");

                var modelo = new ModeloFluxo { Nome = Path.GetFileNameWithoutExtension(caminho) };
                var contagemPlaceholders = new Dictionary<string, int>();

                foreach (var e in nos.EnumerateArray())
                    modelo.Nos.Add(ConverterNo(e, modelo.AvisosImportacao, contagemPlaceholders));

                foreach (var (tipo, qtd) in contagemPlaceholders)
                    modelo.AvisosImportacao.Add($"{qtd} card(s) do tipo {tipo} não têm equivalente conhecido e viraram \"Comentário\" com os dados originais.");
                return modelo;
            }
        }

        // ── leitura tolerante ───────────────────────────────────────────────
        private static string S(JsonElement e, string n, string pad = "") =>
            e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? pad : pad;

        private static int I(JsonElement e, string n, int pad = 0) =>
            e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? (int)Math.Round(d) : pad;

        private static bool B(JsonElement e, string n, bool pad = false) =>
            e.TryGetProperty(n, out var v) ? v.ValueKind == JsonValueKind.True || (v.ValueKind != JsonValueKind.False && pad) : pad;

        private static string Bool(bool b) => b ? "True" : "False";
        private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>Id de outro nó ("" se nulo/ausente).</summary>
        private static string Ref(JsonElement e, string n) =>
            e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        private static List<string> SaidasLista(JsonElement e) =>
            e.TryGetProperty("OutputConnections", out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? "").ToList()
                : new List<string>();

        private static Point Posicao(string? txt)
        {
            var p = (txt ?? "").Split(',');
            if (p.Length == 2 &&
                int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
                int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
                return new Point(x, y);
            return new Point(0, 0);
        }

        // ── conversão de um nó ──────────────────────────────────────────────
        private static NoFluxo ConverterNo(JsonElement e, List<string> avisos, Dictionary<string, int> placeholders)
        {
            string tipoCompleto = S(e, "$type");
            string tipo = tipoCompleto.Split(',')[0].Split('.').Last().Trim();
            string titulo = S(e, "Title");

            var v = new Dictionary<string, string>();
            List<string> saidas = SaidasLista(e);
            string acao = Converter(tipo, e, v, ref saidas, avisos, placeholders);

            var no = new NoFluxo
            {
                Id = S(e, "Id") is { Length: > 0 } id ? id : Guid.NewGuid().ToString("N"),
                AcaoId = acao,
                Posicao = Posicao(S(e, "Position"))
            };

            // valores comuns a todos os cards
            no.Valores["titulo"] = titulo;
            string comentario = S(e, "Comment").Trim();
            no.Valores["descricao"] = comentario.Length > MaxDescricao ? comentario[..MaxDescricao] : comentario;
            no.Valores["emErro"] = S(e, "OnError", "Stop") is { Length: > 0 } oe ? oe : "Stop";
            foreach (var (k, val) in v) no.Valores[k] = val;           // específicos do tipo (podem sobrescrever os comuns)

            if (B(e, "IsDisabled")) no.Valores["_ignorado"] = "True";   // mesmas marcas do menu de contexto do editor
            if (B(e, "IsBreakpoint")) no.Valores["_pausa"] = "True";

            no.DefinirSaidas(saidas);
            return no;
        }

        /// <summary>Preenche "v" com os valores do cartão e devolve o id da ação nova. "saidas" pode ser trocada (If/For).</summary>
        private static string Converter(string tipo, JsonElement e, Dictionary<string, string> v, ref List<string> saidas,
                                        List<string> avisos, Dictionary<string, int> placeholders)
        {
            switch (tipo)
            {
                case "StartNode":
                    return "inicio";

                case "WaitNode":
                    v["tempoMs"] = Num(I(e, "Milliseconds", 1000));
                    return "aguardar";

                case "TypeTextNode":
                    string texto = S(e, "TextValue");
                    v["texto"] = texto;
                    v["atraso"] = Num(I(e, "DelayBetweenKeysMs", 20));
                    // O Studio antigo trocava {{variavel}} mesmo com a opção desligada; no editor novo só troca com "Interpretar variáveis" ligado.
                    // Por isso, texto que tem {{...}} sempre vem com a opção ligada (senão o card digitaria "{{NumeroSala}}" literalmente).
                    v["interpretar"] = Bool(B(e, "InterpolateVariables") || texto.Contains("{{"));
                    if (B(e, "ClearFirst")) avisos.Add($"\"{S(e, "Title")}\": a opção \"limpar antes\" não existe no editor novo.");
                    return "digitar";

                case "HotKeyNode":
                    ConverterTecla(e, v, avisos);
                    return "tecla";

                case "IfNode":
                    ConverterCondicao(S(e, "Condition"), v, avisos);
                    saidas = new List<string> { Ref(e, "ConditionTrueOutput"), Ref(e, "ConditionFalseOutput") };   // 1ª = ✓ Sim, 2ª = ✗ Não
                    return "if";

                case "ForLoopNode":
                    {
                        int ini = I(e, "Start"), cont = I(e, "Count"), passo = I(e, "Step", 1);
                        v["variavel"] = S(e, "Iterator", "i");
                        v["de"] = Num(ini);
                        v["ate"] = Num(cont > 0 ? ini + (cont - 1) * passo : ini - passo);   // o antigo repetia "Count" vezes; o novo tem fim inclusivo
                        v["passo"] = Num(passo);
                        v["intervaloMs"] = Num(I(e, "IntervalMs"));
                        string depois = Ref(e, "ConditionTrueOutput");
                        if (depois.Length == 0) depois = saidas.FirstOrDefault() ?? "";
                        saidas = new List<string> { Ref(e, "LoopBodyNodeId"), depois };      // 1ª = ↻ corpo, 2ª = ➜ depois
                        return "for";
                    }

                case "SelectBrowserWindowNode":
                    v["indiceJanela"] = S(e, "WindowIndexExpr") is { Length: > 0 } je ? je : Num(I(e, "WindowIndex", 1));
                    v["indiceAba"] = S(e, "TabIndexExpr") is { Length: > 0 } te ? te : Num(I(e, "TabIndex"));
                    v["erroSeNaoEncontrar"] = Bool(B(e, "ThrowIfNotFound"));
                    return "selecionarJanela";

                case "ClickImageNode":
                    {
                        string origem = S(e, "ImageSourceVar");
                        v["imagem"] = S(e, "TemplatePath");
                        string b64 = S(e, "TemplateImageBase64");
                        if (b64.Length > 0) v["_imagemBase64"] = b64;
                        v["confianca"] = Num(I(e, "Confidence", 80));
                        v["timeoutMs"] = Num(I(e, "TimeoutMs", 5000));
                        v["origemVar"] = origem;

                        if (S(e, "Acao") == "Nada")        // só procurava a imagem e guardava True/False na variável → "Imagem Existe?"
                        {
                            v["variavel"] = S(e, "PosVarName");
                            return "imgExiste";
                        }

                        v["acao"] = S(e, "Acao", "Clicar") is { Length: > 0 } ac ? ac : "Clicar";
                        v["botao"] = S(e, "Button") switch { "Right" => "Direito", "Middle" => "Meio", _ => "Esquerdo" };
                        v["cliques"] = B(e, "DoubleClick") ? "2" : "1";
                        v["deslocX"] = Num(I(e, "ClickOffsetX"));
                        v["deslocY"] = Num(I(e, "ClickOffsetY"));
                        v["velocidade"] = Num(Math.Clamp(I(e, "Speed", 20), 0, 100));
                        v["erroSeNaoEncontrar"] = Bool(B(e, "ThrowIfNotFound"));
                        v["encontradoVar"] = S(e, "PosVarName");
                        return "imgClicar";
                    }

                case "ClickButtonByTextNode":
                    {
                        bool exato = B(e, "ExactMatch") || S(e, "ModoBusca").Contains("exato", StringComparison.OrdinalIgnoreCase);
                        v["modo"] = "Texto";
                        v["texto"] = S(e, "ButtonText");
                        v["exato"] = Bool(exato);
                        v["ignorarCaixa"] = Bool(B(e, "IgnoreCase", true));
                        v["confianca"] = Num(I(e, "Confidence", 60));
                        v["timeoutMs"] = Num(I(e, "TimeoutMs", 3000));
                        v["origemVar"] = S(e, "ImageSourceVar");
                        v["encontradoVar"] = S(e, "PosVarName");
                        v["erroSeNaoEncontrar"] = Bool(B(e, "ThrowIfNotFound"));
                        if (S(e, "Acao") == "Clicar") avisos.Add($"\"{S(e, "Title")}\": o antigo clicava no texto achado; o novo só localiza. Acrescente um clique depois.");
                        return "ocrLocalizar";
                    }

                case "RandomNumberNode":
                    v["min"] = Num(I(e, "MinValue", 0));
                    v["max"] = Num(I(e, "MaxValue", 100));
                    v["variavel"] = S(e, "VarName", "numeroAleatorio");
                    if (B(e, "GerarVarios") || I(e, "Quantidade", 1) > 1)
                        avisos.Add($"\"{S(e, "Title")}\": o antigo gerava vários números; o card novo sorteia um só.");
                    return "aleatorio";

                case "OpenAppNode":
                    v["caminho"] = S(e, "PathValue");
                    v["argumentos"] = S(e, "Arguments");
                    v["aguardarCarregamento"] = Bool(B(e, "WaitForIdle", true));
                    return "abrirApp";

                case "FocusWindowNode":
                    v["tituloJanela"] = S(e, "WindowTitle");
                    if (!B(e, "PartialMatch", true)) avisos.Add($"\"{S(e, "Title")}\": o antigo exigia título exato; o novo aceita parte do título.");
                    return "focarJanela";

                default:
                    return Placeholder(tipo, e, v, avisos, placeholders);
            }
        }

        // ── detalhes ────────────────────────────────────────────────────────
        /// <summary>"{DELETE}", "Ctrl+L", "{ENTER}" → tecla + ctrl/shift/alt.</summary>
        private static void ConverterTecla(JsonElement e, Dictionary<string, string> v, List<string> avisos)
        {
            string bruto = S(e, "KeyValue").Trim();
            bool ctrl = false, shift = false, alt = false;
            string tecla = bruto;

            if (bruto.Length > 1 && bruto.Contains('+') && !bruto.EndsWith('+'))
            {
                var partes = bruto.Split('+').Select(p => p.Trim()).ToList();
                tecla = partes[^1];
                foreach (var m in partes.Take(partes.Count - 1))
                {
                    if (m.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || m.Equals("Control", StringComparison.OrdinalIgnoreCase)) ctrl = true;
                    else if (m.Equals("Shift", StringComparison.OrdinalIgnoreCase)) shift = true;
                    else if (m.Equals("Alt", StringComparison.OrdinalIgnoreCase)) alt = true;
                }
            }

            tecla = tecla.Trim('{', '}');
            if (tecla.Length > 1) tecla = char.ToUpperInvariant(tecla[0]) + tecla[1..].ToLowerInvariant();   // DELETE → Delete
            v["tecla"] = tecla;
            v["ctrl"] = Bool(ctrl);
            v["shift"] = Bool(shift);
            v["alt"] = Bool(alt);

            int vezes = I(e, "RepeatCount", 1);
            if (vezes > 1)
            {
                v["descricao"] = $"repetir {vezes}x";   // o card novo não repete: fica avisado no próprio cartão
                avisos.Add($"\"{S(e, "Title")}\": repetia {vezes} vezes; o card novo aperta uma vez (use um laço For para repetir).");
            }
        }

        private static readonly Regex Condicao = new(@"^\s*(?<a>.+?)\s*(?<op>==|!=|>=|<=|>|<)\s*(?<b>.+?)\s*$", RegexOptions.Compiled);

        /// <summary>'"true" == {{x}}' → valorA={{x}}, operador "igual a", valorB=true (a variável sempre do lado A).</summary>
        private static void ConverterCondicao(string cond, Dictionary<string, string> v, List<string> avisos)
        {
            var m = Condicao.Match(cond);
            if (!m.Success)
            {
                v["valorA"] = cond;
                v["operador"] = "não está vazio";
                avisos.Add($"Condição não reconhecida: {cond}");
                return;
            }

            string a = Sem(m.Groups["a"].Value), b = Sem(m.Groups["b"].Value), op = m.Groups["op"].Value;
            if (!a.Contains("{{") && b.Contains("{{"))     // literal à esquerda: troca os lados (e inverte < >)
            {
                (a, b) = (b, a);
                op = op switch { ">" => "<", "<" => ">", ">=" => "<=", "<=" => ">=", _ => op };
            }

            v["valorA"] = a;
            v["valorB"] = b;
            v["operador"] = op switch
            {
                "==" => "igual a",
                "!=" => "diferente de",
                ">" => "maior que",
                ">=" => "maior ou igual a",
                "<" => "menor que",
                _ => "menor ou igual a"
            };

            static string Sem(string s) { s = s.Trim(); return s.Length >= 2 && s[0] == '"' && s[^1] == '"' ? s[1..^1] : s; }
        }

        /// <summary>Tipo sem equivalente: vira "comentario" com todas as propriedades originais, para ninguém perder a configuração.</summary>
        private static string Placeholder(string tipo, JsonElement e, Dictionary<string, string> v, List<string> avisos, Dictionary<string, int> contagem)
        {
            contagem[tipo] = contagem.GetValueOrDefault(tipo) + 1;

            string[] ignorar = { "$type", "Id", "Title", "Category", "Position", "NodeSize", "State", "Comment", "EventLabel", "Acao", "OnError",
                                 "OutputConnections", "ConditionTrueOutput", "ConditionFalseOutput", "LoopBodyNodeId", "IsDisabled", "IsBreakpoint" };
            var sb = new StringBuilder($"[Importado do Studio antigo: {tipo}] Recrie este card.");
            foreach (var p in e.EnumerateObject())
            {
                if (ignorar.Contains(p.Name) || p.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Object or JsonValueKind.Array) continue;
                sb.Append('\n').Append(p.Name).Append(" = ").Append(p.Value.ToString());
            }
            v["texto"] = sb.ToString();
            return "comentario";
        }
    }
}