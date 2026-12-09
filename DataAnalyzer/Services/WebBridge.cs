using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using DataAnalyzer.Engine;

namespace DataAnalyzer.Services;

/// <summary>
/// Ponte JS &lt;-&gt; C#.
///   JS  -> C#: { id, action, payload }
///   C#  -> JS: { id, ok, data | error }          (resposta)
///              { event, data }                   (eventos, ex.: run.progress)
/// </summary>
public sealed class WebBridge
{
    private readonly CoreWebView2 _wv;
    private readonly JsonList _processos = new("processos.json");
    private readonly JsonList _conexoes = new("conexoes.json");
    private readonly JsonList _historico = new("historico.json");
    private readonly SynchronizationContext? _ui;
    private CancellationTokenSource? _cts;

    /// <summary>Criar na thread de UI: guarda o contexto para postar eventos vindos de threads de trabalho.</summary>
    public WebBridge(CoreWebView2 wv)
    {
        _wv = wv;
        _ui = SynchronizationContext.Current;
    }

    public async Task ReceberAsync(string json)
    {
        string? id = null;
        try
        {
            var msg = JsonNode.Parse(json)!;
            id = msg["id"]?.ToString();
            var dados = await DespacharAsync(msg["action"]?.ToString() ?? "", msg["payload"]);
            Responder(id, true, dados, null);
        }
        catch (OperationCanceledException) { Responder(id, false, null, "Operação cancelada."); }
        catch (Exception ex) { Responder(id, false, null, ex.Message); }
    }

    private async Task<JsonNode?> DespacharAsync(string acao, JsonNode? p)
    {
        switch (acao)
        {
            case "app.info":
                return new JsonObject
                {
                    ["versao"] = typeof(WebBridge).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
                    ["ambiente"] = "DESENVOLVIMENTO",
                    ["usuario"] = Environment.UserName,
                    ["mock"] = false,
                };

            // ---- processos
            case "processos.list": return new JsonArray(_processos.Todos().Select(x => (JsonNode)x).ToArray());
            case "processos.save": return _processos.Salvar((JsonObject)p!);
            case "processos.delete": _processos.Remover(p!["id"]!.ToString()); return null;

            // ---- conexões
            case "conexoes.list":
                return new JsonArray(_conexoes.Todos().Select(c => (JsonNode)Publica(c)).ToArray());
            case "conexoes.save": return Publica(_conexoes.Salvar(PrepararConexao((JsonObject)p!)));
            case "conexoes.delete": _conexoes.Remover(p!["id"]!.ToString()); return null;
            case "conexoes.test":
            {
                var c = PrepararConexao((JsonObject)p!);
                var msg = await Task.Run(() => TestarConexao(c));
                return new JsonObject { ["mensagem"] = msg };
            }

            // ---- diálogos nativos (rodam na thread de UI)
            case "dialog.arquivo":
            {
                using var d = new OpenFileDialog { Filter = p?["filtro"]?.ToString() ?? "Todos os arquivos|*.*", CheckFileExists = true };
                return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
            }
            case "dialog.salvar":
            {
                // arquivo de destino: pode ainda não existir (o motor cria na gravação)
                using var d = new SaveFileDialog { Filter = p?["filtro"]?.ToString() ?? "Todos os arquivos|*.*", OverwritePrompt = false };
                return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
            }
            case "dialog.pasta":
            {
                using var d = new FolderBrowserDialog();
                return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
            }

            // ---- execução
            case "run.preview":
            {
                var proc = (JsonObject)p!["processo"]!;
                var r = await Task.Run(() => Executar(proc, 200));
                return r.ParaJson(200);
            }
            case "run.execute": return await ExecutarCompletoAsync((JsonObject)p!["processo"]!);
            case "run.cancel": _cts?.Cancel(); return null;

            // ---- histórico
            case "historico.list":
                return new JsonArray(_historico.Todos().AsEnumerable().Reverse().Take(200).Select(x => (JsonNode)x).ToArray());
            case "historico.clear": _historico.Limpar(); return null;

            default: throw new NotSupportedException("Ação desconhecida: " + acao);
        }
    }

    // ------------------------------------------------------------------ execução
    private ResultadoPipeline Executar(JsonObject proc, int limite, CancellationToken ct = default)
    {
        var con = _conexoes.Obter(proc["origem"]?["conexaoId"]?.ToString())
                  ?? throw new InvalidOperationException("Selecione a conexão de origem.");
        var tabela = SourceReader.Ler(con, proc["origem"]?["objeto"]?.ToString() ?? "", limite, ct);
        return Pipeline.Executar(tabela, proc);
    }

    private async Task<JsonNode?> ExecutarCompletoAsync(JsonObject proc)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var inicio = DateTime.Now;
        var hist = new JsonObject
        {
            ["processoId"] = proc["id"]?.ToString(), ["nome"] = proc["nome"]?.ToString(),
            ["inicio"] = inicio.ToString("s"),
        };

        try
        {
            Evento("run.progress", 5, "Lendo a origem…");
            var res = await Task.Run(() => Executar(proc, 0, ct), ct);
            Evento("run.progress", 60, $"{res.Lidas:N0} linhas lidas · {res.Alteracoes:N0} células corrigidas · {res.Removidas:N0} duplicadas removidas");
            foreach (var a in res.Avisos) Evento("run.progress", 65, a, "aviso");

            if (res.TemCubo) Evento("run.progress", 80, $"Cubo gerado com {res.LinhasCubo.Count:N0} linhas.");

            var gravadas = await Task.Run(() => GravarDestino(proc, res, ct), ct);
            hist["gravadas"] = gravadas;

            hist["status"] = "concluido"; hist["lidas"] = res.Lidas; hist["removidas"] = res.Removidas;
            hist["alteracoes"] = res.Alteracoes; hist["cuboLinhas"] = res.LinhasCubo.Count;
            hist["mensagem"] = gravadas > 0 ? $"Concluído · {gravadas:N0} linha(s) gravada(s) no destino." : "Leitura e correção concluídas (sem destino definido).";
            Evento("run.progress", 100, "Concluído.", "ok");
            return res.ParaJson(200);
        }
        catch (OperationCanceledException) { hist["status"] = "cancelado"; hist["mensagem"] = "Cancelado pelo usuário."; throw; }
        catch (Exception ex) { hist["status"] = "erro"; hist["mensagem"] = ex.Message; throw; }
        finally
        {
            hist["fim"] = DateTime.Now.ToString("s");
            hist["duracaoMs"] = (long)(DateTime.Now - inicio).TotalMilliseconds;
            _historico.Salvar(hist);
        }
    }

    /// <summary>Grava dados e/ou cubo no destino do processo. Devolve o total de linhas gravadas (0 = sem destino).</summary>
    private int GravarDestino(JsonObject proc, ResultadoPipeline res, CancellationToken ct)
    {
        var dest = proc["destino"] as JsonObject;
        var dcId = dest?["conexaoId"]?.ToString();
        if (dest is null || string.IsNullOrEmpty(dcId))
        {
            Evento("run.progress", 95, "Sem destino definido: os dados foram apenas lidos e corrigidos.", "aviso");
            return 0;
        }

        var con = _conexoes.Obter(dcId) ?? throw new InvalidOperationException("A conexão de destino não existe mais. Selecione outra.");
        var conteudo = SourceReader.S(dest, "conteudo") is { Length: > 0 } cont ? cont : "dados";
        var objeto = SourceReader.S(dest, "objeto").Trim();
        var modo = SourceReader.S(dest, "modo");
        var chave = SourceReader.S(dest, "chave");
        int lote = int.TryParse(SourceReader.S(dest, "lote"), out var lt) && lt > 0 ? lt : 1000;

        bool dados = conteudo is "dados" or "ambos", cubo = conteudo is "cubo" or "ambos";
        if (cubo && !res.TemCubo) throw new InvalidOperationException("O destino pede o cubo, mas o cubo está desligado ou sem dimensões/medidas.");

        int total = 0;
        int feitas = 0, alvo = (dados ? res.Corrigido.Count : 0) + (cubo ? res.LinhasCubo.Count : 0);

        void Grava(string rotulo, JsonObject c, string obj, IReadOnlyList<string> cols, IReadOnlyList<string?[]> linhas)
        {
            Evento("run.progress", 85, $"Gravando {rotulo} ({linhas.Count:N0} linhas)…");
            int baseFeitas = feitas;
            var r = DestinationWriter.Gravar(c, obj, modo, chave, lote, cols, linhas,
                n => Evento("run.progress", 85 + (int)(10.0 * (baseFeitas + n) / Math.Max(1, alvo)), $"{baseFeitas + n:N0} de {alvo:N0} linhas gravadas…"), ct);
            feitas += linhas.Count;
            total += r.Inseridas + r.Atualizadas;
            foreach (var a in r.Avisos) Evento("run.progress", 90, a, "aviso");
            Evento("run.progress", 95, r.Atualizadas > 0
                ? $"{rotulo}: {r.Inseridas:N0} inserida(s), {r.Atualizadas:N0} atualizada(s) → {r.Destino}"
                : $"{rotulo}: {r.Inseridas:N0} linha(s) gravada(s) → {r.Destino}", "ok");
        }

        if (dados) Grava("dados corrigidos", con, objeto, res.Colunas, res.Corrigido);
        if (cubo)
        {
            var (c2, o2) = conteudo == "ambos" ? DestinoCubo(con, objeto) : (con, objeto);
            Grava("cubo", c2, o2, res.ColunasCubo, res.LinhasCubo);
        }
        return total;
    }

    /// <summary>Quando grava dados e cubo no mesmo destino, o cubo vai para "tabela_CUBO" / "arquivo_cubo.ext".</summary>
    private static (JsonObject con, string objeto) DestinoCubo(JsonObject con, string objeto)
    {
        if (SourceReader.S(con, "tipo") is "csv" or "txt" or "json" or "xml")
        {
            var c2 = (JsonObject)con.DeepClone();
            var a = SourceReader.S(con, "arquivo");
            c2["arquivo"] = Path.Combine(Path.GetDirectoryName(a) ?? "", Path.GetFileNameWithoutExtension(a) + "_cubo" + Path.GetExtension(a));
            return (c2, objeto);
        }
        if (SourceReader.S(con, "tipo") == "xl") return (con, (objeto.Length == 0 ? "Dados" : objeto) + "_CUBO");
        return (con, objeto.Length == 0 ? objeto : objeto + "_CUBO");
    }

    // ------------------------------------------------------------------ conexões
    private JsonObject PrepararConexao(JsonObject c)
    {
        // senha nova -> criptografa; vazia -> mantém a já gravada; "enc" já protegida passa direto
        var antiga = _conexoes.Obter(c["id"]?.ToString());
        var senha = c["senha"]?.ToString() ?? "";
        if (c["senhaNova"]?.ToString() is { Length: > 0 } nova) c["senha"] = Segredos.Proteger(nova);
        else c["senha"] = antiga?["senha"]?.ToString() ?? senha;
        c.Remove("senhaNova"); c.Remove("temSenha");
        return c;
    }

    private static JsonObject Publica(JsonObject c)
    {
        var o = (JsonObject)c.DeepClone();
        o["temSenha"] = !string.IsNullOrEmpty(o["senha"]?.ToString());
        o.Remove("senha");
        return o;
    }

    private static string TestarConexao(JsonObject c)
    {
        var tipo = SourceReader.S(c, "tipo");
        if (tipo == "db")
        {
            using var cn = FabricaConexao.Criar(c);
            cn.Open();
            return $"Conectado · {cn.GetType().Name.Replace("Connection", "")} {cn.ServerVersion}";
        }
        var arq = SourceReader.S(c, "arquivo");
        if (string.IsNullOrWhiteSpace(arq)) throw new ArgumentException("Informe o arquivo.");
        if (!File.Exists(arq))
        {
            // destino novo: o arquivo é criado na primeira gravação
            if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(arq))))
                return "O arquivo ainda não existe e será criado na primeira gravação (serve como destino).";
            throw new FileNotFoundException("Arquivo não encontrado: " + arq);
        }
        var t = SourceReader.Ler(c, "", 5);
        return $"Arquivo ok · {t.Colunas.Count} colunas detectadas";
    }

    // ------------------------------------------------------------------ mensagens
    private void Responder(string? id, bool ok, JsonNode? dados, string? erro)
    {
        var o = new JsonObject { ["id"] = id, ["ok"] = ok };
        if (ok) o["data"] = dados; else o["error"] = erro;
        _wv.PostWebMessageAsJson(o.ToJsonString());
    }

    private void Evento(string nome, int pct, string msg, string nivel = "info")
    {
        var o = new JsonObject
        {
            ["event"] = nome,
            ["data"] = new JsonObject { ["pct"] = pct, ["msg"] = msg, ["nivel"] = nivel, ["hora"] = DateTime.Now.ToString("HH:mm:ss") },
        };
        // PostWebMessage só funciona na thread de UI; eventos podem vir de threads de trabalho
        if (_ui is not null) _ui.Post(_ => _wv.PostWebMessageAsJson(o.ToJsonString()), null);
        else _wv.PostWebMessageAsJson(o.ToJsonString());
    }
}
