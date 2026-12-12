import { chamar, ouvir } from "./bridge.js";
import { h, trocar } from "./util.js";
import { icone } from "./icones.js";

const ESPERA_INICIO_MS = 8000;
const MAX_LINHAS = 80;

const estado = { armado: false, ativo: false, nome: "", passo: "", linhas: [], exec: { emExecucao: false, pausado: false } };
const ui = {};
let temporizador = 0;

const hostJanela = () => window.chrome?.webview?.hostObjects?.orionJanela ?? null;

async function definirJanela(ativo) {
    const j = hostJanela();
    if (j) await j.DefinirPip(ativo);
}

export function armarPip(nome) {
    estado.armado = true;
    estado.nome = nome || "";
    clearTimeout(temporizador);
    temporizador = setTimeout(desarmarPip, ESPERA_INICIO_MS);
}

export function desarmarPip() {
    estado.armado = false;
    clearTimeout(temporizador);
}

function classeDaLinha(texto) {
    if (/^\s*(❌|⛔)/.test(texto)) return "erro";
    if (/^\s*(✓|✔)/.test(texto)) return "ok";
    if (/^\s*⚠/.test(texto)) return "aviso";
    return /^\s{2}/.test(texto) ? "detalhe" : "";
}

function registrar({ mensagem }) {
    const texto = String(mensagem ?? "");
    estado.linhas.push(texto);
    if (estado.linhas.length > MAX_LINHAS) estado.linhas.shift();
    if (texto.startsWith("▶ ") && !texto.startsWith("▶ Executando")) estado.passo = texto.slice(2).trim();
    atualizar();
}

function montar(raiz) {
    ui.ponto = h("span", { class: "pip-ponto", dataset: { estado: "executando" } });
    ui.titulo = h("div", { class: "pip-titulo" });
    ui.voltar = h("button", {
        class: "pip-icone", type: "button", title: "Voltar à janela normal (a execução continua)", "aria-label": "Voltar à janela normal",
        onclick: () => sair(),
    }, icone("externo", 16));
    ui.passo = h("div", { class: "pip-passo-texto" });
    ui.log = h("div", { class: "pip-log", role: "log", "aria-live": "off" });
    ui.pausa = h("button", { class: "btn", type: "button", onclick: alternarPausa });
    ui.parar = h("button", { class: "btn perigo", type: "button", onclick: () => chamar("execucao.parar").catch((e) => console.error(e)) },
        icone("parar", 16), "Parar");

    trocar(raiz,
        h("div", { class: "pip-topo" }, ui.ponto, ui.titulo, ui.voltar),
        h("div", { class: "pip-passo" }, h("div", { class: "pip-rotulo" }, "Passo atual"), ui.passo),
        ui.log,
        h("div", { class: "pip-rodape" }, ui.pausa, ui.parar, h("div", { class: "pip-dica" }, "Esc / F7 para · F6 pausa")));
}

async function alternarPausa() {
    try { await chamar(estado.exec.pausado ? "execucao.retomar" : "execucao.pausar"); } catch (e) { console.error(e); }
}

function atualizar() {
    if (!ui.log) return;
    const pausado = !!estado.exec.pausado;

    ui.ponto.dataset.estado = pausado ? "pausado" : "executando";
    ui.titulo.textContent = estado.nome || "Fluxo em execução";
    ui.titulo.title = ui.titulo.textContent;
    ui.passo.textContent = pausado ? "Pausado" : estado.passo || "Iniciando…";

    trocar(ui.pausa, icone(pausado ? "play" : "pausa", 16), pausado ? "Retomar" : "Pausar");

    trocar(ui.log, estado.linhas.map((t) => h("div", { class: `pip-linha ${classeDaLinha(t)}`.trim() }, t.replace(/^\s+/, ""))));
    ui.log.scrollTop = ui.log.scrollHeight;
}

async function entrar() {
    desarmarPip();
    if (estado.ativo) return;
    estado.ativo = true;
    estado.passo = "";
    estado.linhas = [];

    const raiz = document.documentElement;
    raiz.style.setProperty("--pip-w", `${innerWidth}px`);
    raiz.style.setProperty("--pip-h", `${innerHeight}px`);
    raiz.classList.add("pip");
    atualizar();

    try { await definirJanela(true); } catch (e) { console.error(e); }
}

async function sair() {
    if (!estado.ativo) return;
    estado.ativo = false;

    try { await definirJanela(false); } catch (e) { console.error(e); }

    const raiz = document.documentElement;
    raiz.classList.remove("pip");
    raiz.style.removeProperty("--pip-w");
    raiz.style.removeProperty("--pip-h");
}

export function iniciarPip() {
    const raiz = document.getElementById("pip-root");
    if (!raiz) { console.warn("#pip-root ausente no index.html"); return; }
    montar(raiz);

    ouvir("execucao.estado", (d) => {
        estado.exec = d;
        if (d.emExecucao && estado.armado) entrar();
        else if (!d.emExecucao && estado.ativo) sair();
        if (estado.ativo) atualizar();
    });

    ouvir("execucao.log", (d) => { if (estado.ativo) registrar(d); });
}