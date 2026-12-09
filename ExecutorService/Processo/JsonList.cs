using ReferenciaStandard.Helpers;
using ReferenciaStandard.Repository;
using System.IO;
using System.Text.Json.Nodes;

namespace ExecutorService.Processo;

/// <summary>
/// Gerenciador (ExecutorService) da lista de objetos JSON (cada um com "id") persistida em %AppData%.
/// Cuida do cache em memória, do lock e das regras de salvar/remover; a leitura/gravação do arquivo
/// e o tratamento do "id" ficam no <see cref="JsonHelper"/> (ReferenciaStandard.Helpers).
/// Deliberadamente sem classes de modelo: a UI evolui sem exigir recompilar o contrato.
/// </summary>
public sealed class JsonList
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly List<JsonObject> _itens;

    public JsonList(string arquivo)
    {
        _path = AppPaths.ArquivoDataAnalyzer(arquivo);
        _itens = JsonHelper.LerListaObjetos(_path);
    }

    public List<JsonObject> Todos()
    {
        lock (_lock) return _itens.Select(i => (JsonObject)i.DeepClone()).ToList();
    }

    public JsonObject? Obter(string? id)
    {
        lock (_lock)
            return _itens.FirstOrDefault(i => JsonHelper.ObterId(i) == id) is { } o ? (JsonObject)o.DeepClone() : null;
    }

    public JsonObject Salvar(JsonObject obj)
    {
        lock (_lock)
        {
            var id = JsonHelper.GarantirId(obj);
            var i = _itens.FindIndex(x => JsonHelper.ObterId(x) == id);
            if (i >= 0) _itens[i] = obj; else _itens.Add(obj);
            Gravar();
            return (JsonObject)obj.DeepClone();
        }
    }

    public void Remover(string id)
    {
        lock (_lock) { _itens.RemoveAll(x => JsonHelper.ObterId(x) == id); Gravar(); }
    }

    public void Limpar() { lock (_lock) { _itens.Clear(); Gravar(); } }

    private void Gravar()
    {
        if (!JsonHelper.GravarListaObjetos(_path, _itens, out var erro))
            throw new IOException($"Não foi possível gravar '{Path.GetFileName(_path)}': {erro}");
    }
}