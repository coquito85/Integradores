// Ponto de entrada: sobe a ponte, busca tema/licenca/catalogo no C#, monta a casca e o roteador.
import { iniciar, chamar, ouvir } from "./bridge.js";
import { app, emitApp, onApp, indexarCatalogo } from "./estado.js";
import { aplicarTema } from "./tema.js";
import { h, trocar, iniciais } from "./util.js";
import { icone } from "./icones.js";
import { falhou, toast } from "./ui.js";
import { iniciarPip } from "./pip.js";

import fluxos from "./paginas/fluxos.js";
import editor from "./paginas/editor.js";
import historico from "./paginas/historico.js";
import conta from "./paginas/conta.js";
import ajuda from "./paginas/ajuda.js";

const paginas = { fluxos, editor, historico, conta, ajuda };
const rotulos = { fluxos: ["Fluxos", "fluxo"], editor: ["Editor", "editor"], historico: ["Histórico", "historico"], ajuda: ["Ajuda", "info"] };

const secoes = {};      // rota -> <section>
const limpezas = {};    // rota -> funcao de limpeza

// ── Roteador ────────────────────────────────────────────────────────────────────
function navegar(rota) {
    if (!paginas[rota]) rota = "fluxos";
    const anterior = app.rotaAtual;
    app.rotaAtual = rota;
    if (location.hash !== "#/" + rota) history.replaceState(null, "", "#/" + rota);

    for (const [id, sec] of Object.entries(secoes)) if (id !== rota) {
        sec.hidden = true;
        if (!paginas[id].persistente) { limpezas[id]?.(); sec.remove(); delete secoes[id]; delete limpezas[id]; }
    }

    let sec = secoes[rota];
    if (!sec) {
        sec = h("section", { class: "pagina-wrap", style: { position: "absolute", inset: 0 }, dataset: { rota } });
        secoes[rota] = sec;
        document.getElementById("view").append(sec);
        const pag = h("div", { class: "pagina" });
        sec.append(pag);
        limpezas[rota] = paginas[rota].montar(pag);
    }
    sec.hidden = false;
    paginas[rota].mostrar?.();
    marcarNav();
    if (anterior !== rota) document.getElementById("view").dispatchEvent(new CustomEvent("rota", { detail: rota }));
}
app.navegar = navegar;

// ── Casca ───────────────────────────────────────────────────────────────────────
let totalRecentes = 0, editorSujo = false;

function desenharNav() {
    const nav = document.getElementById("nav");
    trocar(nav, Object.entries(rotulos).map(([id, [texto, ic]]) =>
        h("button", { class: "nav-item", dataset: { rota: id }, title: texto, onclick: () => navegar(id) }, icone(ic, 19), h("span", { class: "nav-texto" }, texto),
            id === "fluxos" && totalRecentes ? h("span", { class: "contador" }, totalRecentes) : null,
            id === "editor" && editorSujo ? h("span", { class: "ponto", title: "Alterações não salvas" }) : null)));
    marcarNav();
}

function marcarNav() {
    document.querySelectorAll(".nav-item").forEach((b) =>
        b.dataset.rota === app.rotaAtual ? b.setAttribute("aria-current", "page") : b.removeAttribute("aria-current"));
    const c = document.getElementById("conta-card");
    app.rotaAtual === "conta" ? c.setAttribute("aria-current", "page") : c.removeAttribute("aria-current");
}

function desenharConta() {
    const r = app.regras;
    const titular = r.titular || "Sem titular";
    trocar(document.getElementById("conta-card"),
        h("div", { class: "avatar" }, iniciais(r.titular)),
        h("div", { class: "conta-textos" }, h("div", { class: "conta-nome" }, "Minha conta"), h("div", { class: "conta-sub", title: titular }, titular)));
    document.getElementById("versao").textContent = r.versaoAtual;
}

function desenharAviso() {
    const r = app.regras, raiz = document.getElementById("aviso-global");
    if (!r.aviso) return trocar(raiz);
    const cls = r.nivel === "perigo" ? "perigo" : r.nivel === "aviso" ? "aviso-n" : "info";
    trocar(raiz, h("div", { class: `aviso ${cls}`, role: "status" },
        icone(r.nivel === "info" ? "info" : "alerta", 18), h("div", { class: "texto" }, r.aviso),
        r.nivel === "info" && r.urlDownload ? h("button", { onclick: () => chamar("sistema.abrirUrl", { url: r.urlDownload }).catch(falhou) }, "Baixar") : null));
}

// ── Barra lateral: expandir / recolher (so icones). Lembrada entre execucoes. ──────
const CHAVE_LATERAL = "orion.lateral";
const lateralRecolhida = () => { try { return localStorage.getItem(CHAVE_LATERAL) === "recolhida"; } catch { return false; } };

function aplicarLateral(recolhida, gravar = true) {
    document.getElementById("app").classList.toggle("lateral-recolhida", recolhida);
    const b = document.getElementById("lateral-alterna");
    b.setAttribute("aria-expanded", String(!recolhida));
    b.title = recolhida ? "Expandir menu (Ctrl+B)" : "Recolher menu (Ctrl+B)";
    b.setAttribute("aria-label", b.title);
    if (gravar) { try { localStorage.setItem(CHAVE_LATERAL, recolhida ? "recolhida" : "expandida"); } catch { /* sem storage */ } }
}

function iniciarLateral() {
    if (!document.getElementById("lateral-alterna")) { console.warn("#lateral-alterna ausente no index.html"); app.lateral = { recolher() { }, expandir() { }, alternar() { } }; return; }
    document.getElementById("lateral-alterna").append(icone("painelEsq", 19));
    aplicarLateral(lateralRecolhida(), false);
    const alternar = () => aplicarLateral(!document.getElementById("app").classList.contains("lateral-recolhida"));
    document.getElementById("lateral-alterna").addEventListener("click", alternar);
    document.addEventListener("keydown", (e) => {
        if (!(e.ctrlKey || e.metaKey) || e.shiftKey || e.altKey || e.key.toLowerCase() !== "b") return;
        if (document.querySelector(".veu")) return;
        e.preventDefault(); alternar();
    });
    app.lateral = { recolher: () => aplicarLateral(true), expandir: () => aplicarLateral(false), alternar };
}

/** Um catalogo por tipo de fluxo. O do RPA assistido e obrigatorio; o de Automacao de TI e opcional (versoes antigas do C# nao o enviam). */
async function recarregarCatalogos(inicial, pedidoTI) {
    pedidoTI ??= chamar("catalogo.obter", { tipo: "automacaoTI" });
    app.catalogo = indexarCatalogo(inicial ?? await chamar("catalogo.obter", { tipo: "assistida" }));
    app.catalogos = { assistida: app.catalogo };
    try { app.catalogos.automacaoTI = indexarCatalogo(await pedidoTI); }
    catch (e) { console.warn("Catálogo de Automação de TI indisponível:", e); }
}

// ── Boot ────────────────────────────────────────────────────────────────────────
async function boot() {
    iniciarLateral();
    await iniciar();

    const pedidoTI = chamar("catalogo.obter", { tipo: "automacaoTI" });
    pedidoTI.catch(() => { });
    const ini = await chamar("sistema.iniciar");
    app.tema = ini.tema; app.regras = ini.regras;
    aplicarTema(app.tema);
    await recarregarCatalogos(ini.catalogo, pedidoTI);

    document.getElementById("marca-icone").append(icone("orbita", 22));
    document.getElementById("conta-card").addEventListener("click", () => navegar("conta"));
    desenharNav(); desenharConta(); desenharAviso();
    iniciarPip();

    // eventos do C#
    ouvir("tema.alterado", async (t) => {
        app.tema = t; aplicarTema(t);
        try { await recarregarCatalogos(); } catch (e) { falhou(e); }
        emitApp("tema", t); emitApp("catalogo", app.catalogo);
    });
    ouvir("regras.alteradas", (r) => { app.regras = r; desenharConta(); desenharAviso(); emitApp("regras", r); });

    document.addEventListener("orion:recentes", (e) => { totalRecentes = e.detail; desenharNav(); });
    document.addEventListener("orion:editor-sujo", (e) => { editorSujo = e.detail; desenharNav(); });

    // o editor existe desde o inicio (mesmo escondido) para receber eventos de execucao
    navegar("editor"); navegar("fluxos");
    const rota = location.hash.replace("#/", "");
    if (rota && rota !== "fluxos") navegar(rota);

    // bloqueia o que quebraria a ilusao de "app": arrastar arquivo para a janela, menu do navegador
    addEventListener("dragover", (e) => e.preventDefault());
    addEventListener("drop", (e) => e.preventDefault());
    addEventListener("contextmenu", (e) => { if (!e.target.closest?.("input,textarea")) e.preventDefault(); });
}

function fecharSplash() {
    const sp = document.getElementById("splash");
    if (!sp) return;
    sp.classList.add("feito");
    setTimeout(() => sp.remove(), 250);
}

/** A splash só sai depois que a lista de fluxos foi desenhada (ou após 2,5 s), para não mostrar a tela vazia. */
const listaPronta = new Promise((ok) => {
    document.addEventListener("orion:recentes", () => ok(), { once: true });
    setTimeout(ok, 2500);
});
const aposPintura = () => new Promise((ok) => requestAnimationFrame(() => requestAnimationFrame(ok)));

boot().then(() => listaPronta).then(aposPintura).then(fecharSplash).catch((e) => {
    fecharSplash();
    console.error(e);
    document.body.append(h("pre", { style: { padding: "24px", color: "#f43f5e", whiteSpace: "pre-wrap", userSelect: "text" } }, "Falha ao iniciar a interface:\n\n" + (e?.stack || e)));
    toast?.(String(e?.message || e), "erro");
});