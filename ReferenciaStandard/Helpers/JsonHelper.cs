using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using ReferenciaStandard.Entidades;
using System.Text.Json.Nodes;

namespace ReferenciaStandard.Helpers
{
    public class JsonHelper
    {

        private static readonly Dictionary<string, string> Coletor = new Dictionary<string, string>()
        {
            { "Todososregistros", "Todos os registros" },
            { "ValorAtual", "Valor Atual" },
             { "ValorNovo", "Valor Novo" },
            { "Localizarem", "Localizar em" },
            { "Substituirem", "Substituir em" },
            { "Operador", "Operador" }
        };

        public static string EscapeSqlLiteral(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            //  trata aspa simples: ' -> ''
            value = value.Replace("'", "''");

            value = Regex.Replace(value, @"\\+", m =>
            {
                int len = m.Value.Length;

                if (len == 2)
                    return "\\\\\\\\";   // vira 4

                if (len > 4)
                    return "\\\\\\" + "\\"; // normaliza para 4

                return m.Value; // se já for 4, mantém
            });

            return value;
        }
        public static string AtualizarJsonEtapa(string jsonStr, string nomeEtapa, bool valor)
        {
            JObject json = string.IsNullOrWhiteSpace(jsonStr) ? new JObject() : JObject.Parse(jsonStr);

            // Garante que existe a secao Etapas
            JObject etapas = json["Etapas"] as JObject;
            if (etapas == null)
            {
                etapas = new JObject();
                json["Etapas"] = etapas;
            }

            etapas[nomeEtapa] = valor;

            return json.ToString(Newtonsoft.Json.Formatting.Indented);
        }

        public static bool LeituraJsonEtapa(string jsonStr, string nomeEtapa)
        {
            if (string.IsNullOrWhiteSpace(jsonStr))
                return false;

            JObject etapas = JObject.Parse(jsonStr)["Etapas"] as JObject;
            JToken valor = etapas?[nomeEtapa];

            return valor != null && valor.Type == JTokenType.Boolean && valor.Value<bool>();
        }



        public static string HeaderValuesColletionJson(string verificador)
        {
            if (string.IsNullOrWhiteSpace(verificador))
                return string.Empty;

            return Coletor.TryGetValue(verificador, out var value) ? value : string.Empty;
        }


        public static bool IsHeaderValueJsonExiste(string verificador)
        {
            if (string.IsNullOrWhiteSpace(verificador))
                return false;

            return Coletor.Any(p => string.Equals(p.Key, verificador, StringComparison.OrdinalIgnoreCase));
        }



        public static string HeaderValuesRemoveSpaceColletionJson(string verificador)
        {
            if (string.IsNullOrWhiteSpace(verificador))
                return string.Empty;

            return Coletor.TryGetValue(verificador, out var value) ? value : string.Empty;
        }
        public static string HeaderKeysColletionJson(string verificador)
        {
            if (string.IsNullOrWhiteSpace(verificador))
                return string.Empty;

            //Usa LINQ para inverter a busca
            return Coletor.FirstOrDefault(p => string.Equals(p.Value, verificador, StringComparison.OrdinalIgnoreCase)).Key ?? string.Empty;
        }


        // ── Configuracao central de JSON (um unico lugar para mudar o comportamento de todo o sistema) ──
        private static JsonSerializerSettings CriarConfiguracao()
        {
            return new JsonSerializerSettings
            {
                Formatting = Newtonsoft.Json.Formatting.Indented,
                NullValueHandling = NullValueHandling.Ignore,
                DateParseHandling = DateParseHandling.DateTime,
                Converters = { new StringEnumConverter() }
            };
        }

        // ── Configuracao da ponte com a tela (JavaScript/WebView2) ──
        // Nomes em camelCase, enums em camelCase, nulos mantidos, uma linha so. Chaves de dicionario NAO mudam
        // (nomes de coluna e ids de campo precisam chegar na tela exatamente como estao).
        private static readonly JsonSerializerSettings ConfiguracaoTela = new JsonSerializerSettings
        {
            Formatting = Newtonsoft.Json.Formatting.None,
            NullValueHandling = NullValueHandling.Include,
            DateParseHandling = DateParseHandling.None,
            ContractResolver = new DefaultContractResolver
            {
                NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false, OverrideSpecifiedNames = true }
            },
            Converters = { new StringEnumConverter(new CamelCaseNamingStrategy()) }
        };

        /// <summary>Objeto -> JSON para enviar a tela (camelCase).</summary>
        public static string SerializarTela<T>(T obj)
        {
            return JsonConvert.SerializeObject(obj, ConfiguracaoTela);
        }

        /// <summary>JSON recebido da tela -> objeto (nomes sem diferenciar maiusculas/minusculas).</summary>
        public static T DesserializarTela<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return default(T);

            return JsonConvert.DeserializeObject<T>(json, ConfiguracaoTela);
        }

        // ---- mensagens da tela: { id, cmd, args } (o controller do ExecutorService nao precisa conhecer o JObject)

        /// <summary>Le a mensagem { id, cmd, args } enviada pela tela. JSON invalido lanca excecao.</summary>
        public static ComandoTela LerComandoTela(string json)
        {
            JObject raiz = JObject.Parse(json);
            return new ComandoTela
            {
                Id = raiz.Value<int>("id"),
                Cmd = raiz.Value<string>("cmd") ?? "",
                Args = new ArgsTela { Raiz = raiz["args"] as JObject ?? new JObject() }
            };
        }

        /// <summary>Parametro de texto do comando; ausente ou nao-texto devolve "padrao".</summary>
        public static string ArgTexto(ArgsTela args, string nome, string padrao = "")
        {
            JToken v = args.Raiz[nome];
            if (v == null || v.Type != JTokenType.String) return padrao;
            return (string)v ?? padrao;
        }

        /// <summary>Parametro booleano do comando; ausente ou diferente de true devolve false.</summary>
        public static bool ArgBool(ArgsTela args, string nome)
        {
            return args.Raiz.Value<bool?>(nome) == true;
        }

        /// <summary>Parametro obrigatorio convertido para T (nomes sem diferenciar maiusculas/minusculas). Ausente/invalido lanca GeneratorException.</summary>
        public static T ArgObrigatorio<T>(ArgsTela args, string nome)
        {
            JToken v = args.Raiz[nome];
            if (v == null || v.Type == JTokenType.Null)
                throw new GeneratorException("Parametro '" + nome + "' ausente.");

            T valor = DesserializarTela<T>(v.ToString(Newtonsoft.Json.Formatting.None));
            if (valor == null)
                throw new GeneratorException("Parametro '" + nome + "' invalido.");
            return valor;
        }

        public static string Serializar<T>(T obj)
        {
            return JsonConvert.SerializeObject(obj, CriarConfiguracao());
        }

        public static T Desserializar<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return default(T);

            return JsonConvert.DeserializeObject<T>(json, CriarConfiguracao());
        }

        public static string IsSerializeJson<T>(T obj)
        {
            return Serializar(obj);
        }

        public static T IsDeserializeObjectJson<T>(string json)
        {
            return Desserializar<T>(json);
        }

        /// <summary>
        /// Le um arquivo JSON para o tipo T. Arquivo inexistente, vazio ou corrompido devolve "padrao"
        /// (nunca lanca excecao: quem chama decide o que fazer com o valor padrao).
        /// </summary>
        public static T LerArquivo<T>(string caminho, T padrao = default(T))
        {
            try
            {
                if (string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho))
                    return padrao;

                string conteudo = File.ReadAllText(caminho);
                if (string.IsNullOrWhiteSpace(conteudo))
                    return padrao;

                T resultado = Desserializar<T>(conteudo);
                return resultado == null ? padrao : resultado;
            }
            catch
            {
                return padrao;
            }
        }

        /// <summary>
        /// Grava o objeto em JSON de forma atomica (escreve num arquivo temporario e troca no final),
        /// assim uma queda de energia no meio da gravacao nao corrompe o arquivo existente.
        /// </summary>
        public static bool GravarArquivo<T>(string caminho, T obj, out string erro)
        {
            string texto;
            try
            {
                texto = Serializar(obj);
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return false;
            }

            return GravarTextoAtomico(caminho, texto, out erro);
        }

        /// <summary>Grava texto (UTF-8 sem BOM) de forma atomica: arquivo temporario + troca no final.</summary>
        private static bool GravarTextoAtomico(string caminho, string texto, out string erro)
        {
            erro = null;
            string temporario = null;
            try
            {
                string pasta = Path.GetDirectoryName(caminho);
                if (!string.IsNullOrEmpty(pasta))
                    Directory.CreateDirectory(pasta);

                temporario = caminho + ".tmp";
                File.WriteAllText(temporario, texto, new UTF8Encoding(false));

                if (File.Exists(caminho))
                    File.Replace(temporario, caminho, null);
                else
                    File.Move(temporario, caminho);

                return true;
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                try { if (temporario != null && File.Exists(temporario)) File.Delete(temporario); } catch { }
                return false;
            }
        }

        // =====================================================================================
        //  Lista de objetos JSON em arquivo (cadastros do DataAnalyzer: processos, conexoes, historico).
        //  Sem classes de modelo: a tela evolui sem exigir recompilar o contrato. Cada objeto tem "id".
        //  Quem GERENCIA a lista (cache em memoria, lock, regra de salvar/remover) e o ExecutorService
        //  (ExecutorService.Processo.JsonList); aqui ficam so a leitura, a gravacao e o tratamento do "id".
        // =====================================================================================

        /// <summary>
        /// Le um arquivo que contem um array JSON de objetos. Inexistente devolve lista vazia.
        /// Arquivo corrompido: devolve lista vazia e preserva o original como ".bad" (nunca lanca excecao).
        /// </summary>
        public static List<JsonObject> LerListaObjetos(string caminho)
        {
            var lista = new List<JsonObject>();
            try
            {
                if (string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho))
                    return lista;

                var arr = JsonNode.Parse(File.ReadAllText(caminho)) as JsonArray;
                if (arr == null)
                    return lista;

                foreach (var o in arr.OfType<JsonObject>())
                    lista.Add((JsonObject)o.DeepClone());
            }
            catch
            {
                lista.Clear();
                try
                {
                    string bad = caminho + ".bad";
                    if (File.Exists(bad)) File.Delete(bad);
                    File.Move(caminho, bad);
                }
                catch { }
            }
            return lista;
        }

        /// <summary>Grava a lista de objetos como array JSON, de forma atomica (mesmo cuidado do GravarArquivo).</summary>
        public static bool GravarListaObjetos(string caminho, IEnumerable<JsonObject> itens, out string erro)
        {
            string texto;
            try
            {
                texto = new JsonArray(itens.Select(i => (JsonNode)i.DeepClone()).ToArray()).ToJsonString();
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return false;
            }

            return GravarTextoAtomico(caminho, texto, out erro);
        }

        /// <summary>Valor do campo "id" do objeto (null quando nao existe).</summary>
        public static string ObterId(JsonObject obj)
        {
            return obj == null ? null : obj["id"]?.ToString();
        }

        /// <summary>Garante o campo "id" (gera um de 8 caracteres quando vazio) e devolve o id.</summary>
        public static string GarantirId(JsonObject obj)
        {
            string id = ObterId(obj);
            if (string.IsNullOrWhiteSpace(id))
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 8);
                obj["id"] = id;
            }
            return id;
        }

        /// <summary>
        /// Texto de um valor aninhado: ObterTexto(proc, "origem", "conexaoId") = proc["origem"]["conexaoId"].
        /// Devolve null quando qualquer parte do caminho nao existe (nunca lanca excecao).
        /// </summary>
        public static string ObterTexto(JsonNode no, params string[] caminho)
        {
            JsonNode atual = no;
            foreach (string chave in caminho)
            {
                var obj = atual as JsonObject;
                if (obj == null)
                    return null;
                atual = obj[chave];
            }
            return atual == null ? null : atual.ToString();
        }

        /// <summary>Copia profunda do objeto (null continua null).</summary>
        public static JsonObject Clonar(JsonObject obj)
        {
            return obj == null ? null : (JsonObject)obj.DeepClone();
        }

        /// <summary>Lista de objetos -> array JSON (para devolver a tela).</summary>
        public static JsonArray ParaArray(IEnumerable<JsonObject> itens)
        {
            return new JsonArray(itens.Select(x => (JsonNode)x).ToArray());
        }

        // =====================================================================================
        //  Arquivos JSON de dados (origem/destino do processo do DataAnalyzer).
        //  O ExecutorService (SourceReader / DestinationWriter) so decide QUANDO ler/gravar;
        //  o formato do arquivo fica aqui.
        // =====================================================================================

        /// <summary>
        /// Le os registros de um arquivo JSON: a raiz pode ser uma lista de objetos ou um objeto que contenha uma.
        /// Diferente de LerListaObjetos, aqui o arquivo e dado do usuario: erro de formato lanca excecao com mensagem clara.
        /// </summary>
        public static List<JsonObject> LerRegistros(string caminho)
        {
            JsonNode raiz = JsonNode.Parse(File.ReadAllText(caminho));
            JsonArray arr = raiz as JsonArray;
            if (arr == null)
            {
                JsonObject obj = raiz as JsonObject;
                if (obj != null)
                    arr = obj.Select(p => p.Value).OfType<JsonArray>().FirstOrDefault();
            }
            if (arr == null)
                throw new InvalidDataException("O JSON precisa ser uma lista de objetos (ou conter uma).");

            return arr.OfType<JsonObject>().ToList();
        }

        /// <summary>Valor de um campo como texto: null continua null; valor simples vira texto; objeto/array vira JSON.</summary>
        public static string NoParaTexto(JsonNode no)
        {
            if (no == null) return null;
            if (no is JsonValue) return no.ToString();
            return no.ToJsonString();
        }

        /// <summary>
        /// Grava (ou acrescenta a) uma lista de registros num arquivo JSON, de forma atomica.
        /// "colunas" vira o nome das propriedades; valor null vira null no JSON. Acentos ficam legiveis.
        /// Anexar com arquivo existente que nao e uma lista lanca InvalidDataException.
        /// </summary>
        public static void GravarRegistros(string caminho, IReadOnlyList<string> colunas, IReadOnlyList<string[]> linhas,
            bool anexar, System.Threading.CancellationToken ct = default(System.Threading.CancellationToken))
        {
            JsonArray arr = new JsonArray();
            if (anexar && File.Exists(caminho) && new FileInfo(caminho).Length > 0)
            {
                arr = JsonNode.Parse(File.ReadAllText(caminho)) as JsonArray;
                if (arr == null)
                    throw new InvalidDataException("O arquivo JSON de destino não é uma lista; não é possível adicionar registros.");
            }

            foreach (string[] l in linhas)
            {
                ct.ThrowIfCancellationRequested();
                JsonObject o = new JsonObject();
                for (int i = 0; i < colunas.Count; i++)
                    o[colunas[i]] = l[i] == null ? null : JsonValue.Create(l[i]);
                arr.Add(o);
            }

            string texto = arr.ToJsonString(new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // mantem acentos legiveis
            });

            string erro;
            if (!GravarTextoAtomico(caminho, texto, out erro))
                throw new IOException("Não foi possível gravar '" + Path.GetFileName(caminho) + "': " + erro);
        }

        public static async Task<string> ObterGeneroAsync(string nome)
        {
            using (var client = new HttpClient())
            {
                var resultResponse = await client.GetStringAsync($"https://api.genderize.io/?name={nome}");
                //   var resultResponse = JsonConvert.DeserializeObject(response);
                var response = JObject.Parse(resultResponse);

                var GenderStr = response["gender"]?.ToString() ?? "unknown";
                return GenderStr;
            }
            ;
        }



        public static JToken ProcessarFieldEstrutura(XmlNode field, DataRow row)
        {
            string type = field.Attributes["type"]?.Value;
            string valueAttr = field.Attributes["value"]?.Value;
            string columnRef = field.Attributes["Columnrefe"]?.Value;
            string format = field.Attributes["formate"]?.Value;

            XmlNodeList children = field.SelectNodes("field");

            // 👉 Se tem filhos (array ou objeto)
            if (children.Count > 0)
            {
                if (type == "array")
                {
                    JArray arr = new JArray();
                    JObject obj = new JObject();

                    foreach (XmlNode child in children)
                    {
                        string childName = child.Attributes["name"]?.Value;
                        obj[childName] = ProcessarFieldEstrutura(child, row);
                    }

                    arr.Add(obj);
                    return arr;
                }
                else
                {
                    JObject obj = new JObject();

                    foreach (XmlNode child in children)
                    {
                        string childName = child.Attributes["name"]?.Value;
                        obj[childName] = ProcessarFieldEstrutura(child, row);
                    }

                    return obj;
                }
            }

            // 👉 Campo simples
            object valor = null;

            // 1️⃣ se tem Columnrefe → pega do DataRow
            if (!string.IsNullOrEmpty(columnRef))
            {
                if (row.Table.Columns.Contains(columnRef))
                    valor = row[columnRef];
            }
            // 2️⃣ se tem value fixo
            else if (!string.IsNullOrEmpty(valueAttr))
            {
                valor = valueAttr;
            }

            return ConverterValue(type, valor, format);
        }
        public static JToken ConverterValue(string type, object value, string format = null)
        {
            if (value == null || value == DBNull.Value)
                return JValue.CreateNull();

            switch (type)
            {
                case "string":
                    return new JValue(value.ToString());

                case "bool":
                    return new JValue(bool.Parse(value.ToString()));

                case "decimal":
                    return new JValue(Convert.ToDecimal(value));

                case "datetime":
                    DateTime dt = Convert.ToDateTime(value);
                    if (!string.IsNullOrEmpty(format))
                        return new JValue(dt.ToString(format));
                    return new JValue(dt);

                default:
                    return new JValue(value.ToString());
            }
        }


        // =====================================================================================
        //  Mapeamento linha do banco -> JSON de saida (antes em ReferenciaFactory.JsonMapper).
        //  Percorre a arvore de campos do layout e monta o JSON de cada linha:
        //   - campo com filhos: objeto (ou array com UM objeto, quando type="array");
        //   - Columnrefe: valor da coluna na linha;  value: valor fixo;  ambos convertidos pelo type/formate.
        //  A conversao do valor (type/formate) e recebida em "conversor": o ReferenciaStandard nao
        //  conhece o ValueConverter (ele fica no ReferenciaFactory). Quem chama informa qual usar.
        // =====================================================================================

        public static JsonObject MapRow(LayoutDefinition layout, IReadOnlyDictionary<string, object> row,
            MapOptions options, MapStats stats, long rowNumber,
            Func<string, object, string, JsonNode> conversor)
        {
            var obj = new JsonObject();
            foreach (var child in layout.RootField.Children)
                obj[child.Name] = MapField(layout, child, row, options, stats, rowNumber, conversor);
            return obj;
        }

        private static JsonNode MapField(LayoutDefinition layout, LayoutField field, IReadOnlyDictionary<string, object> row,
            MapOptions options, MapStats stats, long rowNumber,
            Func<string, object, string, JsonNode> conversor)
        {
            if (field.Children.Count > 0)
            {
                var obj = new JsonObject();
                foreach (var c in field.Children)
                    obj[c.Name] = MapField(layout, c, row, options, stats, rowNumber, conversor);

                if (field.Type == "array")
                    return new JsonArray(obj);
                return obj;
            }

            if (field.Type == "array")
                return options.EmptyArrayAsNull ? null : new JsonArray();

            object raw = null;
            string format = field.Format;

            if (field.ColumnRef != null)
            {
                row.TryGetValue(field.ColumnRef, out raw);

                if (format == null)
                {
                    var coluna = layout.FindColumn(field.ColumnRef);
                    format = coluna == null ? null : coluna.Format;
                }

                if (raw == null || raw is DBNull || (raw is string s && s.Length == 0))
                    stats.Empty(field.ColumnRef);
            }
            else if (field.Value != null)
            {
                raw = field.Value;
            }

            // default="..." : valor usado quando a coluna veio vazia/nula
            if (field.Default != null && (raw == null || raw is DBNull || (raw is string vazio && vazio.Length == 0)))
                raw = field.Default;

            try
            {
                return conversor(field.Type, raw, format);
            }
            catch (FormatException ex)
            {
                var origin = field.ColumnRef == null ? "valor fixo" : "coluna " + field.ColumnRef;
                stats.Issue($"Linha {rowNumber}, campo '{field.Name}' ({origin}): {ex.Message}");
                return null;
            }
        }
    }
}