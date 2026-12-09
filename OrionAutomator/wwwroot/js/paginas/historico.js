// Pagina "Histórico": ultima execucao de cada fluxo conhecido (dados do AgendamentoStore).
import { chamar, ouvir, emWebView } from "../bridge.js";
import { h, trocar, fmtDataHora, fmtDuracao, paraData } from "../util.js";
import { icone } from "../icones.js";
import { falhou, toast, confirmar } from "../ui.js";
import { app } from "../estado.js";

const hostLogs = () => window.chrome?.webview?.hostObjects?.orionLogs ?? null;

async function ponteLogs(metodo, ...args) {
    const p = hostLogs();
    if (!p) {
        if (emWebView) throw new Error("A pasta de logs não está registrada no C# (orionLogs).");
        return null;
    }
    const r = JSON.parse(await p[metodo](...args));
    if (r.erro) throw new Error(r.erro);
    return r;
}

async function copiarTexto(texto) {
    try { await navigator.clipboard.writeText(texto); }
    catch {
        const t = h("textarea", { style: { position: "fixed", opacity: "0" } }, texto);
        document.body.append(t); t.select(); document.execCommand("copy"); t.remove();
    }
    toast("Endereço copiado.", "ok", 1800);
}

export default {
    id: "historico",

    montar(el) {
        const corpo = h("div", { class: "pagina-corpo" });
        const subtitulo = h("p", { class: "sub" }, "Última execução e resultado de cada fluxo.");
        el.append(
            h("header", { class: "pagina-topo" },
                h("div", null, h("h1", null, "Histórico"), subtitulo),
                h("div", { class: "acoes" },
                    h("button", { class: "btn", onclick: () => abrirLogs("execucao") }, icone("pasta", 16), "Pasta de logs"),
                    h("button", { class: "btn", onclick: carregar }, icone("atualizar", 16), "Atualizar"))),
            corpo);

        async function carregar() {
            let lista = [];
            try { lista = await chamar("fluxos.recentes"); } catch (e) { return falhou(e); }

            const execs = lista.filter((f) => f.agenda?.ultimoInicio)
                .sort((a, b) => (paraData(b.agenda.ultimoInicio) ?? 0) - (paraData(a.agenda.ultimoInicio) ?? 0));
            const ignorados = lista.filter((f) => f.agenda?.ignoradoEm).length;
            const erros = execs.filter((f) => f.agenda.ultimoErro).length;

            const estat = (valor, rotulo, nota, cls = "") =>
                h("div", { class: `card estat ${cls}` }, h("div", { class: "valor" }, valor), h("div", { class: "rotulo" }, rotulo), h("div", { class: "nota" }, nota));

            trocar(corpo,
                h("div", { class: "estatisticas" },
                    estat(lista.length, "Fluxos conhecidos", "na lista de recentes"),
                    estat(execs.length, "Com execução", "pelo menos uma vez"),
                    estat(erros, "Terminaram com erro", "na última execução", erros ? "perigo" : ""),
                    estat(ignorados, "Ignorados", "horário passou sem executar", ignorados ? "aviso" : "")),
                barraLogs(),
                execs.length ? tabela(execs) : h("div", { class: "card vazio" }, icone("historico", 40), h("b", null, "Nenhuma execução registrada"),
                    h("span", null, "Quando um fluxo executar (manual ou agendado), o resultado aparece aqui.")));
        }

        function tabela(execs) {
            return h("div", { class: "card tabela-wrap" }, h("table", { class: "tabela" },
                h("thead", null, h("tr", null, ["Fluxo", "Início", "Duração", "Resultado", "Detalhe", ""].map((t) => h("th", null, t)))),
                h("tbody", null, execs.map((f) => {
                    const a = f.agenda;
                    return h("tr", null,
                        h("td", { class: "nome-col", title: f.caminho }, f.nome),
                        h("td", { class: "num" }, fmtDataHora(a.ultimoInicio)),
                        h("td", { class: "num" }, fmtDuracao(a.duracaoSegundos)),
                        h("td", null, h("span", { class: `selo ${a.ultimoErro ? "erro" : "ok"}` }, a.ultimoStatus)),
                        h("td", { class: "mudo" }, a.ultimoDetalhe || "—"),
                        h("td", null, h("div", { class: "hist-acoes" },
                            h("button", { class: "btn pequeno fantasma", title: "Abrir o log desta execução", onclick: () => abrirLogDoFluxo(f) }, icone("arquivo", 16), "Log"),
                            h("button", { class: "btn pequeno fantasma hist-apagar", title: "Apagar o log desta execução", "aria-label": `Apagar o log de ${f.nome}`, onclick: () => apagarLogDoFluxo(f) }, icone("lixeira", 16)),
                            f.existe ? h("button", { class: "btn pequeno fantasma", onclick: () => abrir(f) }, "Abrir") : null)));
                }))));
        }

        function barraLogs() {
            const caminho = h("code", { class: "hist-logs-caminho" }, "…");
            const btnCopiar = h("button", { class: "btn pequeno fantasma", title: "Copiar endereço", "aria-label": "Copiar endereço da pasta de logs", disabled: true }, icone("copiar", 16));
            const barra = h("div", { class: "hist-logs" },
                h("div", { class: "hist-logs-info" }, h("div", { class: "hist-logs-rotulo" }, "Pasta de logs", h("small", null, "um arquivo por execução, guardado por 30 dias")), caminho),
                h("div", { class: "hist-logs-acoes" },
                    btnCopiar,
                    h("button", { class: "btn pequeno", onclick: () => abrirLogs("ultimo") }, icone("arquivo", 16), "Última execução"),
                    h("button", { class: "btn pequeno", onclick: () => abrirLogs("diagnostico") }, icone("engrenagem", 16), "Diagnóstico"),
                    h("button", { class: "btn pequeno", title: "Prints da tela salvos quando um card deu erro", onclick: () => abrirLogs("capturas") }, icone("alerta", 16), "Prints de erro"),
                    h("button", { class: "btn pequeno perigo", onclick: limparLogs }, icone("lixeira", 16), "Limpar logs")));

            (async () => {
                try {
                    const i = await ponteLogs("Info") ?? { execucao: "C:\\OrionAutomator\\logs\\execucao" };
                    caminho.textContent = i.execucao;
                    caminho.title = i.execucao;
                    btnCopiar.disabled = false;
                    btnCopiar.onclick = () => copiarTexto(i.execucao);
                } catch (e) { caminho.textContent = e.message ?? String(e); }
            })();
            return barra;
        }

        async function abrirLogs(alvo) {
            try { if (!(await ponteLogs("Abrir", alvo))) toast("Disponível apenas no aplicativo.", "aviso", 2500); }
            catch (e) { falhou(e); }
        }

        async function abrirLogDoFluxo(f) {
            try { if (!(await ponteLogs("AbrirDoFluxo", f.nome ?? "", f.agenda?.ultimoInicio ?? ""))) toast("Disponível apenas no aplicativo.", "aviso", 2500); }
            catch (e) { falhou(e); }
        }

        async function apagarLogDoFluxo(f) {
            const ok = await confirmar({ titulo: "Apagar log", mensagem: `Apagar o log da execução de "${f.nome}" (${fmtDataHora(f.agenda?.ultimoInicio)})? O histórico continua; só o arquivo de log é removido.`, ok: "Apagar", perigo: true });
            if (!ok) return;
            try {
                const r = await ponteLogs("ApagarDoFluxo", f.nome ?? "", f.agenda?.ultimoInicio ?? "");
                toast(r ? "Log apagado." : "Disponível apenas no aplicativo.", r ? "ok" : "aviso", 2500);
            } catch (e) { falhou(e); }
        }

        async function limparLogs() {
            const ok = await confirmar({ titulo: "Limpar logs", mensagem: "Apagar todos os logs de execução, de diagnóstico e os prints de erro? O log de uma execução em andamento é mantido. Essa ação não pode ser desfeita.", ok: "Apagar tudo", perigo: true });
            if (!ok) return;
            try {
                const r = await ponteLogs("Limpar", "tudo");
                toast(r ? `${r.total} arquivo(s) de log apagado(s).` : "Disponível apenas no aplicativo.", r ? "ok" : "aviso", 3000);
            } catch (e) { falhou(e); }
        }

        async function abrir(f) {
            try {
                const fluxo = await chamar("fluxos.abrir", { caminho: f.caminho, intencao: "AbrirNoEditor" });
                await app.editor.abrir(fluxo);
            } catch (e) { falhou(e); }
        }

        const sair = ouvir("agenda.atualizada", carregar);
        carregar();
        return sair;
    },
};