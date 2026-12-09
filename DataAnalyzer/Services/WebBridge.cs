using System.Text.Json.Nodes;
using ExecutorService.Controller;
using Microsoft.Web.WebView2.Core;

namespace DataAnalyzer.Services;

/// <summary>
/// Ponte JS &lt;-&gt; C#: só traduz mensagens. Toda a regra do processo está no ProcessoController (ExecutorService).
///   JS  -> C#: { id, action, payload }
///   C#  -> JS: { id, ok, data | error }          (resposta)
///              { event, data }                   (eventos, ex.: run.progress)
/// </summary>
public sealed class WebBridge
{
    private readonly CoreWebView2 _wv;
    private readonly SynchronizationContext? _ui;
    private readonly DataAnalyzerController _processo = new();

    /// <summary>Criar na thread de UI: guarda o contexto para postar eventos vindos de threads de trabalho.</summary>
    public WebBridge(CoreWebView2 wv)
    {
        _wv = wv;
        _ui = SynchronizationContext.Current;
        _processo.Progresso += p => Evento("run.progress", new JsonObject
        {
            ["pct"] = p.Pct, ["msg"] = p.Msg, ["nivel"] = p.Nivel, ["hora"] = p.Hora,
        });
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
            case "processos.list": return _processo.ListarProcessos();
            case "processos.save": return _processo.SalvarProcesso((JsonObject)p!);
            case "processos.delete": _processo.ExcluirProcesso(p!["id"]!.ToString()); return null;

            // ---- conexões
            case "conexoes.list": return _processo.ListarConexoes();
            case "conexoes.save": return _processo.SalvarConexao((JsonObject)p!);
            case "conexoes.delete": _processo.ExcluirConexao(p!["id"]!.ToString()); return null;
            case "conexoes.test":
                return new JsonObject { ["mensagem"] = await _processo.TestarConexaoAsync((JsonObject)p!) };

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
            case "run.preview": return await _processo.PreviaAsync((JsonObject)p!["processo"]!, 200);
            case "run.execute": return await _processo.ExecutarAsync((JsonObject)p!["processo"]!);
            case "run.cancel": _processo.Cancelar(); return null;

            // ---- histórico
            case "historico.list": return _processo.ListarHistorico();
            case "historico.clear": _processo.LimparHistorico(); return null;

            default: throw new NotSupportedException("Ação desconhecida: " + acao);
        }
    }

    // ------------------------------------------------------------------ mensagens
    private void Responder(string? id, bool ok, JsonNode? dados, string? erro)
    {
        var o = new JsonObject { ["id"] = id, ["ok"] = ok };
        if (ok) o["data"] = dados; else o["error"] = erro;
        _wv.PostWebMessageAsJson(o.ToJsonString());
    }

    private void Evento(string nome, JsonObject dados)
    {
        var json = new JsonObject { ["event"] = nome, ["data"] = dados }.ToJsonString();
        // PostWebMessage só funciona na thread de UI; o controller dispara de threads de trabalho
        if (_ui is not null) _ui.Post(_ => _wv.PostWebMessageAsJson(json), null);
        else _wv.PostWebMessageAsJson(json);
    }
}
