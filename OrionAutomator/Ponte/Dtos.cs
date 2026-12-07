namespace OrionAutomator.Ponte
{
    public sealed record NoDto(string Id, string Acao, int X, int Y, string? Proximo, Dictionary<string, string>? Valores, List<string>? Proximos = null);

    public sealed record FluxoDto(string Nome, string? Caminho, List<NoDto> Nos, string? Tipo = null);

    public sealed record PropriedadeDto(
        string Nome, string Rotulo, string Tipo, string Padrao, string[] Opcoes, double? Min, double? Max,
        string Categoria, string Descricao, string Filtro, bool Obrigatorio,
        string HabilitarSe = "", string Mascara = "");

    public sealed record AcaoDto(
        string Id, string Rotulo, string Icone, string Executor, string Resumo, string Descricao, string Cor,
        string Categoria, bool Disponivel, List<PropriedadeDto> Propriedades);

    public sealed record ItemCatalogoDto(string? Grupo, AcaoDto? Acao);
    public sealed record CategoriaDto(string Nome, string Cor, List<ItemCatalogoDto> Itens);
    public sealed record CatalogoDto(List<CategoriaDto> Categorias, string? Erro);

    public sealed record TemaItemDto(string Id, string Nome, bool Embutido, bool Ativo, Dictionary<string, string>? Cores = null);
    public sealed record TemaDto(
        string Id, string Nome, bool Escuro, string FonteUi, string? Erro,
        Dictionary<string, string> Cores, Dictionary<string, int> Metricas, List<TemaItemDto> Temas);

    public sealed record PermissaoDto(bool Ok, string? Motivo);

    public sealed record RegrasDto(
        string? Titular, string VersaoAtual, string? VersaoUltima, string? Validade, int? DiasRestantes,
        bool LicencaValida, bool VersaoObrigatoriaPendente, bool AvisoLicenca, bool VersaoNovaDisponivel,
        string? MensagemBloqueio, string? MensagemAviso, string? MensagemVersaoNova, string? UrlDownload,
        string? Aviso, string Nivel, Dictionary<string, PermissaoDto> Permissoes);

    public sealed record AgendaDto(
        int Ordem, bool Agendado, string? DataExecucao, string? DataFim, string? UltimoInicio, string? UltimoFim,
        int DuracaoSegundos, string? UltimoStatus, bool UltimoErro, string? UltimoDetalhe, string? IgnoradoEm);

    public sealed record RecenteDto(string Caminho, string Nome, string Pasta, bool Existe, AgendaDto? Agenda);

    public sealed record CatalogoReq(string? Tipo = null);
    public sealed record CaminhoReq(string Caminho);
    public sealed record AbrirReq(string Caminho, string Intencao);
    public sealed record SalvarReq(FluxoDto Fluxo, string? Caminho, bool SalvarComo);
    public sealed record AgendaReq(string Caminho, string Data, string HoraIni, string HoraFim, bool Agendado);
    public sealed record IdReq(string Id);
    public sealed record FuncionalidadeReq(string Funcionalidade);
    public sealed record SujoReq(bool Sujo);
    public sealed record UrlReq(string Url);

    public sealed record PreviaDadosReq(string Executor, Dictionary<string, string>? Valores, string? Filtros, int Limite = 100);
    public sealed record ArquivoReq(string? Filtro, string? Titulo);

    public sealed record ExecucaoReq(FluxoDto Fluxo, string? InicioId = null);
}