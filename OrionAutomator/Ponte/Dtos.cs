namespace OrionAutomator.Ponte
{
    // Objetos que atravessam a ponte (serializados em JSON, camelCase). O dominio (NoFluxo, CatalogoAcoes...) nao
    // sabe nada de JSON; a conversao fica toda em Servicos\Conversor.cs.

    // ── Fluxo ───────────────────────────────────────────────────────────────
    /// <summary>
    /// Proximo = primeira saida (compatibilidade). Proximos = TODAS as saidas na ORDEM DE EXECUCAO (um card pode ter varias;
    /// a ordem e o numero mostrado na conexao). Se vier null/vazio, vale Proximo.
    /// </summary>
    public sealed record NoDto(string Id, string Acao, int X, int Y, string? Proximo, Dictionary<string, string>? Valores, List<string>? Proximos = null);

    /// <summary>
    /// Tipo = tipo do fluxo escolhido na interface (a interface JA envia este campo; antes ele era ignorado e perdido ao salvar).
    /// Opcional e no final: construcoes antigas new FluxoDto(nome, caminho, nos) continuam compilando.
    /// </summary>
    public sealed record FluxoDto(string Nome, string? Caminho, List<NoDto> Nos, string? Tipo = null);

    // ── Catalogo de acoes ───────────────────────────────────────────────────
    public sealed record PropriedadeDto(
        string Nome, string Rotulo, string Tipo, string Padrao, string[] Opcoes, double? Min, double? Max,
        string Categoria, string Descricao, string Filtro, bool Obrigatorio,
        string HabilitarSe = "", string Mascara = "");   // HabilitarSe: "a|b" = so habilita se alguma das propriedades bool estiver ligada; Mascara: "data" | "hora"

    public sealed record AcaoDto(
        string Id, string Rotulo, string Icone, string Executor, string Resumo, string Descricao, string Cor,
        string Categoria, bool Disponivel, List<PropriedadeDto> Propriedades);

    public sealed record ItemCatalogoDto(string? Grupo, AcaoDto? Acao);
    public sealed record CategoriaDto(string Nome, string Cor, List<ItemCatalogoDto> Itens);
    public sealed record CatalogoDto(List<CategoriaDto> Categorias, string? Erro);

    // ── Tema ────────────────────────────────────────────────────────────────
    public sealed record TemaItemDto(string Id, string Nome, bool Embutido, bool Ativo);
    public sealed record TemaDto(
        string Id, string Nome, bool Escuro, string FonteUi, string? Erro,
        Dictionary<string, string> Cores, Dictionary<string, int> Metricas, List<TemaItemDto> Temas);

    // ── Licenca / versao ────────────────────────────────────────────────────
    public sealed record PermissaoDto(bool Ok, string? Motivo);

    public sealed record RegrasDto(
        string? Titular, string VersaoAtual, string? VersaoUltima, string? Validade, int? DiasRestantes,
        bool LicencaValida, bool VersaoObrigatoriaPendente, bool AvisoLicenca, bool VersaoNovaDisponivel,
        string? MensagemBloqueio, string? MensagemAviso, string? MensagemVersaoNova, string? UrlDownload,
        string? Aviso, string Nivel, Dictionary<string, PermissaoDto> Permissoes);

    // ── Agendamento / historico ─────────────────────────────────────────────
    public sealed record AgendaDto(
        int Ordem, bool Agendado, string? DataExecucao, string? DataFim, string? UltimoInicio, string? UltimoFim,
        int DuracaoSegundos, string? UltimoStatus, bool UltimoErro, string? UltimoDetalhe, string? IgnoradoEm);

    public sealed record RecenteDto(string Caminho, string Nome, string Pasta, bool Existe, AgendaDto? Agenda);

    // ── Pedidos simples ─────────────────────────────────────────────────────
    /// <summary>Pedido do canal "catalogo.obter": Tipo = "assistida" (padrao) ou "automacaoTI".</summary>
    public sealed record CatalogoReq(string? Tipo = null);
    public sealed record CaminhoReq(string Caminho);
    public sealed record AbrirReq(string Caminho, string Intencao);
    public sealed record SalvarReq(FluxoDto Fluxo, string? Caminho, bool SalvarComo);
    public sealed record AgendaReq(string Caminho, string Data, string HoraIni, string HoraFim, bool Agendado);
    public sealed record IdReq(string Id);
    public sealed record FuncionalidadeReq(string Funcionalidade);
    public sealed record SujoReq(bool Sujo);
    public sealed record UrlReq(string Url);
    /// <summary>Pedido do canal "dados.previa": Valores = propriedades do card (nome → texto), Filtros = linhas Campo|operador|valor.</summary>
    public sealed record PreviaDadosReq(string Executor, Dictionary<string, string>? Valores, string? Filtros, int Limite = 100);
    public sealed record ArquivoReq(string? Filtro, string? Titulo);
    /// <summary>InicioId = "Executar a partir daqui" (null = desde o Início).</summary>
    public sealed record ExecucaoReq(FluxoDto Fluxo, string? InicioId = null);


}