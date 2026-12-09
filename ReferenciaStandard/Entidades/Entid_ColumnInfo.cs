

using Newtonsoft.Json.Linq;

namespace ReferenciaStandard.Entidades
{
    public class Entid_ColumnInfo
    {
        public string Nome { get; set; }
        public string Alias { get; set; }
        public bool GroupBy { get; set; }
        public bool OrderBy { get; set; }
        public int Ordinate { get; set; }
    }

    /// <summary>Mensagem recebida da tela: { id, cmd, args }. Quem le/monta e o JsonHelper (LerComandoTela, ArgTexto, ArgBool, ArgObrigatorio).</summary>
    public sealed class ComandoTela
    {
        public int Id { get; set; }
        public string Cmd { get; set; } = "";
        public ArgsTela Args { get; set; } = new ArgsTela();
    }

    /// <summary>Parametros (args) de um comando da tela. Guarda o JSON bruto; o acesso tipado fica no JsonHelper.</summary>
    public sealed class ArgsTela
    {
        public JObject Raiz { get; set; } = new JObject();
    }
}


