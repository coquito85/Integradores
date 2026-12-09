using System.Text.Json.Nodes;

namespace DataAnalyzer.Services;

/// <summary>
/// Lista de objetos JSON (cada um com "id") persistida em %AppData%.
/// Deliberadamente sem classes de modelo: a UI evolui sem exigir recompilar o contrato.
/// </summary>
public sealed class JsonList
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly List<JsonObject> _itens;

    public JsonList(string arquivo)
    {
        _path = AppPaths.Arquivo(arquivo);
        _itens = Carregar();
    }

    public List<JsonObject> Todos()
    {
        lock (_lock) return _itens.Select(i => (JsonObject)i.DeepClone()).ToList();
    }

    public JsonObject? Obter(string? id)
    {
        lock (_lock)
            return _itens.FirstOrDefault(i => i["id"]?.ToString() == id) is { } o ? (JsonObject)o.DeepClone() : null;
    }

    public JsonObject Salvar(JsonObject obj)
    {
        lock (_lock)
        {
            var id = obj["id"]?.ToString();
            if (string.IsNullOrWhiteSpace(id))
            {
                id = Guid.NewGuid().ToString("N")[..8];
                obj["id"] = id;
            }
            var i = _itens.FindIndex(x => x["id"]?.ToString() == id);
            if (i >= 0) _itens[i] = obj; else _itens.Add(obj);
            Gravar();
            return (JsonObject)obj.DeepClone();
        }
    }

    public void Remover(string id)
    {
        lock (_lock) { _itens.RemoveAll(x => x["id"]?.ToString() == id); Gravar(); }
    }

    public void Limpar() { lock (_lock) { _itens.Clear(); Gravar(); } }

    private List<JsonObject> Carregar()
    {
        try
        {
            if (File.Exists(_path) && JsonNode.Parse(File.ReadAllText(_path)) is JsonArray arr)
                return arr.OfType<JsonObject>().Select(o => (JsonObject)o.DeepClone()).ToList();
        }
        catch
        {
            // arquivo corrompido: começa vazio e preserva o antigo como .bad
            try { File.Move(_path, _path + ".bad", true); } catch { }
        }
        return new();
    }

    private void Gravar()
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, new JsonArray(_itens.Select(i => (JsonNode)i.DeepClone()).ToArray()).ToJsonString());
        File.Move(tmp, _path, true);
    }
}
