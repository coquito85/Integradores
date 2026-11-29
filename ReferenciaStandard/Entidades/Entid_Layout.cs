using ReferenciaStandard.Repository;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ReferenciaStandard.Entidades
{
    public sealed class LayoutFinding
    {
        public LayoutFinding(IsFindingLevel level, string code, string message, string path = null)
        {
            Level = level;
            Code = code;
            Message = message;
            Path = path;
        }

        public IsFindingLevel Level { get; }
        public string Code { get; }
        public string Message { get; }
        public string Path { get; }
    }

    public sealed class LayoutColumn
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "string";
        public string Format { get; set; }
        public string Description { get; set; }
        public bool OrderBy { get; set; }
        public string TableAlias { get; set; }
    }

    public sealed class LayoutField
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "string";
        public string Value { get; set; }
        public string ColumnRef { get; set; }
        public string Format { get; set; }

        public string Source { get; set; }
        public string Filter { get; set; }
        public string Fk { get; set; }
        public string Ref { get; set; }
        public string Default { get; set; }
        public List<LayoutField> Children { get; } = new List<LayoutField>();
    }

    public sealed class PerfilUsuario
    {
        public string ClienteId { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Cns_cnpj { get; set; } = "";
        public string Responsavel { get; set; } = "";
        public string Contato { get; set; } = "";
        public string Cargo { get; set; } = "";
        public string AtualizadoEm { get; set; } = "";
    }

    public sealed class LayoutDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string GenerateName { get; set; }
        public string FilePath { get; set; } = "";
        public string Source { get; set; } = "padrao";
        public string TableName { get; set; } = "";
        public string TableAlias { get; set; } = "t";
        public List<LayoutColumn> Columns { get; } = new List<LayoutColumn>();
        public LayoutField RootField { get; set; }
        public List<LayoutFinding> Findings { get; } = new List<LayoutFinding>();

        public List<LayoutTable> Tables { get; } = new List<LayoutTable>();
        public string Xml { get; set; } = "";

        public LayoutColumn FindColumn(string name)
        {
            if (name == null) return null;
            return Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        public int ErrorCount { get { return Findings.Count(f => f.Level == IsFindingLevel.Error); } }
        public int WarningCount { get { return Findings.Count(f => f.Level == IsFindingLevel.Warning); } }
    }

    public sealed class LayoutArquivo
    {
        public string Nome { get; set; } = "";
        public string Caminho { get; set; } = "";
        public string Origem { get; set; } = "padrao";
        public string Xml { get; set; }
        public string Erro { get; set; }
    }

    public class LayoutTable
    {
        public string Name { get; set; } = "";
        public string Alias { get; set; } = "";
        public List<LayoutColumn> Columns { get; } = new List<LayoutColumn>();
    }
}