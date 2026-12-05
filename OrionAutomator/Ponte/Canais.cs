using ExecutorService.Acoes;
using ExecutorService.Dados;
using ExecutorService.Tema;
using OrionAutomator.Servicos;
using System.Diagnostics;
using System.IO;

namespace OrionAutomator.Ponte
{
    /// <summary>Tudo o que os canais precisam (montado pelo ShellForm).</summary>
    public sealed class ContextoCanais
    {
        public required PonteJs Ponte { get; init; }
        public required ServicoTema Tema { get; init; }
        public required ServicoConta Conta { get; init; }
        public required ServicoCatalogo Catalogo { get; init; }
        public required ServicoFluxos Fluxos { get; init; }
        public required ServicoExecucao Execucao { get; init; }
        public required Action<bool> DefinirSujo { get; init; }
        public required ServicoCaptura Captura { get; init; }
        public required Form Janela { get; init; }
    }

    /// <summary>
    /// LISTA UNICA de tudo o que a interface web pode pedir ao C#. Para expor algo novo: registre o canal aqui
    /// e chame com `chamar("grupo.nome", dados)` no JS (wwwroot\js\bridge.js).
    /// </summary>
    public static class Canais
    {
        public static void Registrar(ContextoCanais c)
        {
            var p = c.Ponte;

            // ── Sistema ─────────────────────────────────────────────────────
            // Primeira chamada da interface: traz tudo o que ela precisa para desenhar a tela inicial.
            p.Sincrono("sistema.iniciar", () => new
            {
                tema = c.Tema.Dto(),
                regras = c.Conta.Estado(),
                catalogo = c.Catalogo.Dto(),
                catalogoTI = c.Catalogo.Dto(CatalogoAcoes.TipoAutomacaoTI)
            });

            p.Sincrono<SujoReq>("sistema.sujo", r => { c.DefinirSujo(r.Sujo); return null; });

            p.Sincrono<UrlReq>("sistema.abrirUrl", r =>
            {
                // so http/https: a interface nunca pode pedir para abrir outro tipo de alvo
                if (!Uri.TryCreate(r.Url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                    throw new PonteException("Endereço inválido.");

                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                return null;
            });

            // pre-visualizacao de imagem no painel de propriedades (ver PreviaImagem.cs)
            p.Sincrono<CaminhoReq>("sistema.lerImagem", r => PreviaImagem.Ler(r.Caminho));

            p.Sincrono<ArquivoReq>("sistema.escolherArquivo", r => new { caminho = c.Fluxos.EscolherArquivo(r.Titulo, r.Filtro) });

            // "Capturar Posição": minimiza a janela, mostra X/Y em tempo real junto ao cursor e devolve o ponto clicado.
            p.Registrar("captura.posicao", async () =>
            {
                var ponto = await c.Captura.CapturarAsync(c.Janela);
                return ponto is { } v
                    ? (object?)new { x = v.X, y = v.Y, cancelado = false }
                    : new { x = 0, y = 0, cancelado = true };
            });

            // Pre-visualizacao da extracao de dados (botao "Pré-visualizar e escolher campos"). Le o arquivo fora da thread de UI.
            p.Registrar<PreviaDadosReq>("dados.previa", async r => await Task.Run(() =>
                (object?)ServicoPreviaDados.Gerar(r.Executor, r.Valores ?? new Dictionary<string, string>(), r.Filtros ?? "", r.Limite <= 0 ? 100 : r.Limite)));

            // ── Tema ────────────────────────────────────────────────────────
            p.Sincrono("tema.obter", () => c.Tema.Dto());
            p.Sincrono<IdReq>("tema.definir", r => { c.Tema.Definir(r.Id); return null; });          // dispara tema.alterado
            p.Sincrono("tema.recarregar", () => { TemaManager.Recarregar(); return null; });
            p.Sincrono<IdReq>("tema.criarPersonalizado", r => new { caminho = c.Tema.CriarPersonalizado(r.Id) });
            p.Sincrono("tema.abrirPasta", () => { TemaManager.AbrirPastaUsuario(); return null; });

            // ── Conta / licenca ─────────────────────────────────────────────
            p.Sincrono("conta.obter", () => c.Conta.Estado());
            p.Sincrono<FuncionalidadeReq>("conta.permite", r => c.Conta.Permite(r.Funcionalidade));

            // ── Catalogo de acoes ───────────────────────────────────────────
            p.Sincrono<CatalogoReq>("catalogo.obter", r => c.Catalogo.Dto(r.Tipo));   // um catalogo por tipo de fluxo

            // ── Fluxos ──────────────────────────────────────────────────────
            p.Sincrono("fluxos.recentes", () => c.Fluxos.Recentes());
            p.Sincrono("fluxos.novo", () => { c.Conta.Exigir("NovoFluxo"); return null; });
            p.Sincrono("fluxos.escolher", () => new { caminho = c.Fluxos.EscolherFluxo() });
            p.Sincrono<AbrirReq>("fluxos.abrir", r => c.Fluxos.Abrir(r.Caminho, r.Intencao));
            p.Sincrono<SalvarReq>("fluxos.salvar", r =>
            {
                // Qualquer falha (permissao, disco, caminho invalido, conversao do DTO) vira mensagem na interface, nunca queda do app.
                try
                {
                    var res = c.Fluxos.Salvar(r);
                    return res == null ? new { caminho = (string?)null, nome = (string?)null } : new { caminho = (string?)res.Value.Caminho, nome = (string?)res.Value.Nome };
                }
                catch (PonteException) { throw; }
                catch (UnauthorizedAccessException) { throw new PonteException("Sem permissão para gravar neste local. Escolha outra pasta."); }
                catch (IOException ex) { throw new PonteException("Não foi possível gravar o arquivo: " + ex.Message); }
                catch (Exception ex)
                {
                    PonteJs.Registrar_Log("fluxos.salvar", ex);
                    throw new PonteException("Falha ao salvar o fluxo: " + ex.Message);
                }
            });
            p.Sincrono<CaminhoReq>("fluxos.remover", r => { c.Fluxos.Remover(r.Caminho); return null; });
            p.Sincrono<CaminhoReq>("fluxos.agenda.obter", r => c.Fluxos.AgendaObter(r.Caminho));
            p.Sincrono<AgendaReq>("fluxos.agenda.salvar", r => { c.Fluxos.AgendaSalvar(r); return null; });

            // ganchos que ainda nao tem implementacao (mesmo comportamento do gerenciador original)
            p.Sincrono("chat.abrir", () =>
            {
                c.Conta.Exigir("Chat");
                return new { mensagem = "O assistente de IA ainda não foi conectado nesta versão." };
            });
            p.Sincrono<CaminhoReq>("nuvem.acao", _ =>
            {
                c.Conta.Exigir("Nuvem");
                return new { mensagem = "Integração de nuvem ainda não configurada neste projeto." };
            });
            p.Sincrono<CaminhoReq>("fluxos.pip", _ =>
            {
                c.Conta.Exigir("Pip");
                return new { mensagem = "Execução em Picture in Picture ainda não foi implementada." };
            });

            // ── Execucao ────────────────────────────────────────────────────
            p.Sincrono<ExecucaoReq>("execucao.iniciar", r =>
            {
                c.Execucao.Iniciar(Conversor.Modelo(r.Fluxo), r.InicioId, r.Fluxo.Tipo);
                return null;
            });
            p.Sincrono("execucao.pausar", () => { c.Execucao.Pausar(); return null; });
            p.Sincrono("execucao.retomar", () => { c.Execucao.Retomar(); return null; });
            p.Sincrono("execucao.parar", () => { c.Execucao.Parar(); return null; });
            p.Sincrono("execucao.estado", () => new { emExecucao = c.Execucao.EmExecucao, pausado = c.Execucao.Pausado });
        }
    }
}