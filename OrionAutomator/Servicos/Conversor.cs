using ExecutorService.Acoes;
using ExecutorService.Executores;
using ExecutorService.Model;
using OrionAutomator.Ponte;
using ReferenciaFactory.Collections;
using System.Globalization;

namespace OrionAutomator.Servicos
{
    /// <summary>Converte dominio ↔ DTOs da ponte. E o unico lugar que conhece os dois lados.</summary>
    internal static class Conversor
    {
        public const int MaximoNos = 5000;

        // ── Cores ───────────────────────────────────────────────────────────
        public static string Hex(Color c) =>
            c.A == 255
                ? $"#{c.R:X2}{c.G:X2}{c.B:X2}"
                : $"rgba({c.R},{c.G},{c.B},{(c.A / 255.0).ToString("0.###", CultureInfo.InvariantCulture)})";

        // ── Datas (ISO local, sem fuso: o JS le como horario local) ─────────
        public static string? Iso(DateTime? d) => d?.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

        // ── Catalogo ────────────────────────────────────────────────────────
        private static string TipoJs(TipoPropriedade t) => t switch
        {
            TipoPropriedade.TextoLongo => "textoLongo",
            TipoPropriedade.Int => "int",
            TipoPropriedade.Numero => "numero",
            TipoPropriedade.Bool => "bool",
            TipoPropriedade.Lista => "lista",
            TipoPropriedade.Arquivo => "arquivo",
            _ => "texto"
        };

        public static CatalogoDto Catalogo(CatalogoAcoes cat, RegistroExecutores registro)
        {
            var categorias = cat.Categorias.Select(c => new CategoriaDto(
                c.Nome,
                Hex(c.Cor),
                c.Itens.Select(i => i.Acao == null
                    ? new ItemCatalogoDto(i.Grupo ?? "", null)
                    : new ItemCatalogoDto(null, Acao(i.Acao, registro))).ToList())).ToList();

            return new CatalogoDto(categorias, cat.Erro);
        }

        private static AcaoDto Acao(DefinicaoAcao a, RegistroExecutores registro) => new(
            a.Id, a.Rotulo, a.Icone, a.Executor, a.Resumo, a.Descricao, Hex(a.Cor), a.Categoria,
            registro.Tem(a.Executor),
            a.Propriedades.Select(p => new PropriedadeDto(
                p.Nome, p.Rotulo, TipoJs(p.Tipo), p.Padrao, p.Opcoes, p.Min, p.Max,
                p.Categoria, p.Descricao, p.Filtro, p.Obrigatorio)).ToList());

        // ── Fluxo ───────────────────────────────────────────────────────────
        public static FluxoDto Fluxo(ModeloFluxo m, string? caminho) => new(
            m.Nome, caminho,
            m.Nos.Select(n => new NoDto(
                n.Id, n.AcaoId, n.Posicao.X, n.Posicao.Y, n.ProximoId,
                new Dictionary<string, string>(n.Valores))).ToList());

        /// <summary>DTO (vindo do JS, nao confiavel) → modelo. Valida o minimo para o motor nao receber lixo.</summary>
        public static ModeloFluxo Modelo(FluxoDto dto)
        {
            if (dto.Nos == null) throw new PonteException("Fluxo inválido: sem nós.");
            if (dto.Nos.Count > MaximoNos) throw new PonteException($"Fluxo grande demais (máximo {MaximoNos} nós).");

            var modelo = new ModeloFluxo { Nome = string.IsNullOrWhiteSpace(dto.Nome) ? "Novo fluxo" : dto.Nome.Trim() };
            var ids = new HashSet<string>(StringComparer.Ordinal);

            foreach (var n in dto.Nos)
            {
                if (string.IsNullOrWhiteSpace(n.Id) || !ids.Add(n.Id))
                    throw new PonteException("Fluxo inválido: nó sem id ou com id repetido.");

                var no = new NoFluxo
                {
                    Id = n.Id,
                    AcaoId = n.Acao ?? "",
                    Posicao = new Point(n.X, n.Y),
                    ProximoId = string.IsNullOrWhiteSpace(n.Proximo) ? null : n.Proximo
                };
                if (n.Valores != null)
                    foreach (var (k, v) in n.Valores)
                        if (!string.IsNullOrEmpty(k)) no.Valores[k] = v ?? "";

                modelo.Nos.Add(no);
            }
            return modelo;
        }

        // ── Agendamento ─────────────────────────────────────────────────────
        public static AgendaDto? Agenda(ModeloSchedule? s) => s == null ? null : new AgendaDto(
            s.Ordem, s.Agendado, Iso(s.DataExecucao), Iso(s.DataFim), Iso(s.UltimoInicio), Iso(s.UltimoFim),
            s.DuracaoUltimaSegundos, s.UltimoStatus.ToString(), s.UltimoStatus == IsStatusExecute.Erro,
            s.UltimoDetalhe, Iso(s.IgnoradoEm));
    }
}
