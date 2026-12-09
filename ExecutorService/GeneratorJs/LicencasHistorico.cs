using System.Globalization;
using System.IO;
using ReferenciaFactory.Layouts;
using ReferenciaStandard.Helpers;

namespace ExecutorService.GeneratorJs;

/// <summary>
/// Guarda cada licença vista neste computador (uma linha por licença distinta) em licencas-historico.json
/// e monta a lista para a tela (status ativa/expirada/futura/substituída e situação do pagamento).
/// </summary>
internal sealed class LicencasHistorico
{
    private sealed class Item
    {
        public string Id { get; set; } = "";
        public string ImportadoEm { get; set; } = "";
        public string ClienteId { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Cns { get; set; } = "";
        public string Competencia { get; set; } = "";
        public string SolicitadoEm { get; set; } = "";
        public string EmitidoEm { get; set; } = "";
        public string ValidoDe { get; set; } = "";
        public string Validade { get; set; } = "";
        public string PrestadoraNome { get; set; } = "";
        public string PrestadoraCnpj { get; set; } = "";
        public string PrestadoraResponsavel { get; set; } = "";
        public List<string> Layouts { get; set; } = new();
        public string TipoServico { get; set; } = "";
        public decimal? ValorMensal { get; set; }
        public decimal? ValorMensalFuturo { get; set; }
        public string SituacaoPagamento { get; set; } = "";
        public string VencimentoPagamento { get; set; } = "";
        public string PagoEm { get; set; } = "";
    }

    private readonly string _arquivo;

    public LicencasHistorico(string pasta) => _arquivo = Path.Combine(pasta, "licencas-historico.json");

    private List<Item> Ler() => JsonHelper.LerArquivo(_arquivo, new List<Item>()) ?? new List<Item>();

    private static string IdDaLicenca(string? clienteId, string? emitidoEm, string? validoDe, string? validade, string? competencia)
    {
        var chave = string.Join("|", clienteId, emitidoEm, validoDe, validade, competencia).ToLowerInvariant();
        var hash = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(chave));
        return Convert.ToHexString(hash).Substring(0, 12).ToLowerInvariant();
    }

    internal static string? IdDaLicenca(LicenseStatus st) =>
        st.License is null ? null : IdDaLicenca(st.License.ClienteId, st.License.EmitidoEm, st.License.ValidoDe, st.License.Validade, st.License.Competencia);

    internal static object? PropOpcional(object o, string nome) => o.GetType().GetProperty(nome)?.GetValue(o);

    private static decimal? DecimalOpcional(object? v)
    {
        if (v is null) return null;
        if (v is decimal d) return d;
        return decimal.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture),
            NumberStyles.Number, CultureInfo.InvariantCulture, out var r) ? r : null;
    }

    /// <summary>Registra a licença (uma linha por licença distinta). Nunca derruba a importação.</summary>
    public void Registrar(LicenseStatus st)
    {
        try
        {
            var l = st.License;
            if (l is null) return;
            var id = IdDaLicenca(st)!;
            var lista = Ler();
            var existente = lista.FirstOrDefault(x => x.Id == id);
            var item = new Item
            {
                Id = id,
                ImportadoEm = existente?.ImportadoEm ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                ClienteId = l.ClienteId ?? "",
                Nome = l.Nome ?? "",
                Cns = l.Cns_Cnpj ?? "",
                Competencia = l.Competencia ?? "",
                SolicitadoEm = l.SolicitadoEm ?? "",
                EmitidoEm = l.EmitidoEm ?? "",
                ValidoDe = l.ValidoDe ?? "",
                Validade = l.Validade ?? "",
                PrestadoraNome = l.PrestadoraNome ?? "",
                PrestadoraCnpj = l.PrestadoraCnpj ?? "",
                PrestadoraResponsavel = l.PrestadoraResponsavel ?? "",
                Layouts = l.Layouts?.ToList() ?? new List<string>(),
                // Campos opcionais: só aparecem se a licença (.lic) trouxer essas informações.
                TipoServico = (PropOpcional(l, "TipoServico") as string ?? "").Trim(),
                ValorMensal = DecimalOpcional(PropOpcional(l, "ValorMensal")),
                ValorMensalFuturo = DecimalOpcional(PropOpcional(l, "ValorMensalFuturo")),
                SituacaoPagamento = (PropOpcional(l, "SituacaoPagamento") as string ?? "").Trim(),
                VencimentoPagamento = (PropOpcional(l, "VencimentoPagamento") as string ?? "").Trim(),
                PagoEm = (PropOpcional(l, "PagoEm") as string ?? "").Trim(),
            };
            if (existente is not null)
            {
                // Mesma licença reemitida/reimportada: atualiza o registro (ex.: tipo de serviço e valores preenchidos depois).
                if (Newtonsoft.Json.JsonConvert.SerializeObject(existente) == Newtonsoft.Json.JsonConvert.SerializeObject(item)) return;
                lista[lista.IndexOf(existente)] = item;
            }
            else
            {
                lista.Add(item);
            }
            JsonHelper.GravarArquivo(_arquivo, lista, out _);
        }
        catch
        {
            // o histórico é opcional
        }
    }

    public object Listar(LicenseStatus st)
    {
        var hoje = DateTime.Today;
        var atualId = st.Valid ? IdDaLicenca(st) : null;

        static DateTime? Data(string? s) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

        return Ler()
            .OrderByDescending(x => x.ValidoDe, StringComparer.Ordinal)
            .ThenByDescending(x => x.ImportadoEm, StringComparer.Ordinal)
            .Select(x =>
            {
                var de = Data(x.ValidoDe);
                var ate = Data(x.Validade);
                var status = x.Id == atualId ? "ativa"
                    : ate is not null && ate < hoje ? "expirada"
                    : de is not null && de > hoje ? "futura"
                    : "substituida";
                var tipo = (x.TipoServico ?? "").Trim();
                string pagamento;
                if (tipo.Equals("Gratuito", StringComparison.OrdinalIgnoreCase) || (tipo.Length > 0 && (x.ValorMensal ?? 0m) == 0m))
                    pagamento = "isento";
                else if (string.Equals(x.SituacaoPagamento, "pago", StringComparison.OrdinalIgnoreCase))
                    pagamento = "pago";
                else if (string.Equals(x.SituacaoPagamento, "pendente", StringComparison.OrdinalIgnoreCase))
                    pagamento = Data(x.VencimentoPagamento) is { } venc && venc < hoje ? "atraso" : "pendente";
                else
                    pagamento = "";
                return new
                {
                    id = x.Id,
                    importadoEm = x.ImportadoEm,
                    clienteId = x.ClienteId,
                    nome = x.Nome,
                    cns = x.Cns,
                    competencia = x.Competencia,
                    solicitadoEm = x.SolicitadoEm,
                    emitidoEm = x.EmitidoEm,
                    validoDe = x.ValidoDe,
                    validade = x.Validade,
                    dias = de is not null && ate is not null ? (int?)((ate.Value - de.Value).Days + 1) : null,
                    prestadora = new { nome = x.PrestadoraNome, cnpj = x.PrestadoraCnpj, responsavel = x.PrestadoraResponsavel },
                    layouts = x.Layouts,
                    tipoServico = x.TipoServico,
                    valorMensal = x.ValorMensal,
                    valorMensalFuturo = x.ValorMensalFuturo,
                    pagamento,
                    vencimentoPagamento = x.VencimentoPagamento,
                    pagoEm = x.PagoEm,
                    status
                };
            })
            .ToList();
    }
}
