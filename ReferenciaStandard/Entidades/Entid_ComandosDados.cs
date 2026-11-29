using System.Collections.Generic;

namespace ReferenciaStandard.Entidades
{
 
    public class Entid_No : Entid_Atributos
    {
        public string Tag { get; set; }
        public List<Entid_No> Filhos { get; } = new List<Entid_No>();
    }

      public class Entid_ComandosDados
    {
        public string Versao { get; set; }
        public List<Entid_No> Menus { get; } = new List<Entid_No>();
        public List<Entid_No> Barra { get; } = new List<Entid_No>();
    }

      public class Entid_AcaoDados : Entid_Atributos
    {
        public string Tag { get; set; }
        public List<Entid_Atributos> Propriedades { get; } = new List<Entid_Atributos>();
    }

    public class Entid_CategoriaAcaoDados : Entid_Atributos
    {
        public List<Entid_AcaoDados> Itens { get; } = new List<Entid_AcaoDados>();
    }

    /// <summary>Conteudo bruto de Acoes.xml.</summary>
    public class Entid_AcoesDados
    {
        public string Versao { get; set; }
        public List<Entid_CategoriaAcaoDados> Categorias { get; } = new List<Entid_CategoriaAcaoDados>();
    }
}