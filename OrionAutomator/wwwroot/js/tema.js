// Tema: o C# manda as cores do UiConfig (Primaria, PrimariaSuave...) e aqui viram variaveis CSS.
//   Primaria        → --primaria
//   PrimariaSuave   → --primaria-suave
//   RaioCard (px)   → --m-raio-card
const kebab = (s) => s.replace(/([a-z0-9])([A-Z])/g, "$1-$2").toLowerCase();

let aplicadas = [];
let ultimo = null;      // ultimo tema recebido do C# (para reaplicar ao restaurar)
let temaId = "";

// ── Cores personalizadas (por tema, guardadas no WebView2 / localStorage) ─────────────────────
// Ficam POR CIMA do tema escolhido: trocar de tema mostra o tema puro; voltar ao anterior traz as suas cores.
const CHAVE = "orion.tema.cores";
let sobrepor = {};      // { [idDoTema]: { "--fundo": "#rrggbb", ... } }
try { sobrepor = JSON.parse(localStorage.getItem(CHAVE) || "{}") || {}; } catch { sobrepor = {}; }
const gravar = () => { try { localStorage.setItem(CHAVE, JSON.stringify(sobrepor)); } catch { /* sem storage */ } };

/** O que o usuario pode escolher na tela Conta › Aparência: [variavel CSS, rotulo]. */
export const GRUPOS_COR = [
    {
        titulo: "Destaque", itens: [
            ["--primaria", "Cor principal", "Botões, links e itens selecionados"],
            ["--texto-sobre-primaria", "Texto sobre a cor principal", "Texto dentro dos botões de cor principal"]]
    },
    {
        titulo: "Fundos", itens: [
            ["--fundo", "Fundo da janela", "Fundo geral, atrás de tudo"],
            ["--superficie", "Painéis", "Painéis, menus e barras"],
            ["--superficie-alt", "Painéis (alternativo)", "Cartões e campos dentro dos painéis. Acompanha “Painéis” sozinho"],
            ["--borda", "Bordas", "Linhas ao redor de cartões, campos e divisores. Acompanha “Painéis” sozinho"]]
    },
    {
        titulo: "Texto", itens: [
            ["--texto", "Texto", "Texto principal"],
            ["--texto-secundario", "Texto secundário", "Legendas e textos de apoio"]]
    },
    {
        titulo: "Editor de fluxos", itens: [
            ["--canvas-fundo", "Fundo da área do fluxo", "Onde os cards do fluxo ficam"],
            ["--canvas-grade", "Grade", "Quadriculado da área do fluxo"]]
    },
];

export const CORES_DESTAQUE = ["#3b82f6", "#8b5cf6", "#ec4899", "#ef4444", "#f59e0b", "#10b981", "#14b8a6", "#00ff41"];

const ehHex = (v) => /^#[0-9a-f]{6}$/i.test(v);
const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
const hex = ([r, g, b]) => "#" + [r, g, b].map((n) => Math.round(Math.max(0, Math.min(255, n))).toString(16).padStart(2, "0")).join("");
/** t = quanto de b entra na mistura (0..1). */
const misturar = (a, b, t) => { const x = rgb(a), y = rgb(b); return hex(x.map((v, i) => v + (y[i] - v) * t)); };
const luminancia = (h) => { const [r, g, b] = rgb(h).map((v) => v / 255); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };

// ── Estilos prontos ────────────────────────────────────────────────────────────────────────
// Um estilo e uma paleta COMPLETA (janela, painéis, editor, textos, destaque): um clique muda o app inteiro.
// Hover, pressionado, fundo suave, texto sobre o destaque e grade forte saem calculados da paleta.
const montarEstilo = (id, nome, escuro, c) => ({
    id, nome, escuro, c,
    vars: {
        "--fundo": c.fundo, "--superficie": c.superficie, "--superficie-alt": c.alt, "--borda": c.borda,
        "--primaria": c.primaria,
        "--primaria-hover": misturar(c.primaria, "#ffffff", 0.25),
        "--primaria-pressionada": misturar(c.primaria, "#000000", 0.25),
        "--primaria-suave": misturar(c.fundo, c.primaria, 0.14),
        "--texto-sobre-primaria": luminancia(c.primaria) > 0.55 ? "#000000" : "#ffffff",
        "--texto": c.texto, "--texto-secundario": c.secundario,
        "--texto-desabilitado": misturar(c.superficie, c.texto, 0.35),
        "--canvas-fundo": c.canvas, "--canvas-grade": c.grade,
        "--canvas-grade-forte": misturar(c.grade, c.texto, 0.12),
    },
});

export const ESTILOS = [
    montarEstilo("oceano", "Oceano", true, { fundo: "#0b1220", superficie: "#111a2e", alt: "#18243d", borda: "#26364f", primaria: "#38bdf8", texto: "#e6eefb", secundario: "#8aa0bf", canvas: "#0d1526", grade: "#17233a" }),
    montarEstilo("ametista", "Ametista", true, { fundo: "#110d1c", superficie: "#181327", alt: "#221b36", borda: "#342a4f", primaria: "#a78bfa", texto: "#ece8fa", secundario: "#a39bc4", canvas: "#130f20", grade: "#1f1833" }),
    montarEstilo("ambar", "Âmbar", true, { fundo: "#14100a", superficie: "#1c1710", alt: "#271f14", borda: "#3d3220", primaria: "#f59e0b", texto: "#f5ecde", secundario: "#b8a587", canvas: "#16120b", grade: "#231c10" }),
    montarEstilo("rose", "Rosé", true, { fundo: "#1a0e14", superficie: "#22131b", alt: "#2e1a25", borda: "#472838", primaria: "#f472b6", texto: "#fbe9f2", secundario: "#c79ab2", canvas: "#1c1017", grade: "#2c1823" }),
    montarEstilo("contraste", "Contraste alto", true, { fundo: "#000000", superficie: "#0a0a0a", alt: "#151515", borda: "#5a5a5a", primaria: "#ffd60a", texto: "#ffffff", secundario: "#cfcfcf", canvas: "#000000", grade: "#1c1c1c" }),
    montarEstilo("neve", "Neve", false, { fundo: "#f4f6fa", superficie: "#ffffff", alt: "#eef1f6", borda: "#d8dee8", primaria: "#2563eb", texto: "#1b2430", secundario: "#5b6776", canvas: "#fafbfd", grade: "#e8ecf2" }),
    montarEstilo("menta", "Menta", false, { fundo: "#f1f7f4", superficie: "#ffffff", alt: "#e8f1ec", borda: "#cfdfd6", primaria: "#0f9d6b", texto: "#17261f", secundario: "#567064", canvas: "#f8fbf9", grade: "#e3ede7" }),
    montarEstilo("vista", "Windows Vista", false, { fundo: "#cfe0f4", superficie: "#f4f8fd", alt: "#e1ecf8", borda: "#8fb0d6", primaria: "#2f78c8", texto: "#0e1c2e", secundario: "#45617f", canvas: "#eaf2fb", grade: "#c9dbef" }),
];

/** Converte qualquer cor CSS (rgb(), nome, #abc) para #rrggbb; cor com transparencia vira null. */
function paraHex(valor) {
    const c = document.createElement("canvas").getContext("2d");
    c.fillStyle = "#000000"; c.fillStyle = (valor || "").trim();
    return ehHex(c.fillStyle) ? c.fillStyle : null;
}

/** Cor que esta valendo agora (tema + personalizacao) como #rrggbb. */
export function corAtual(variavel) {
    return paraHex(getComputedStyle(document.documentElement).getPropertyValue(variavel)) ?? "#000000";
}

// ── Janela nativa (barra de título e borda são do Windows/C#) ──────────────────────────────
let tmrJanela = 0;

/** Guarda as cores em uso para o js/preboot.js pintar a tela de carregamento certa no proximo start. */
function guardarUltimo() {
    try {
        localStorage.setItem("orion.tema.ultimo", JSON.stringify({
            fundo: corAtual("--fundo"), texto: corAtual("--texto-secundario"), principal: corAtual("--texto"),
            primaria: corAtual("--primaria"), suave: corAtual("--primaria-suave"),
            claro: document.documentElement.hasAttribute("data-claro"),
        }));
    } catch { /* sem storage */ }
}

function agendarJanela() {
    clearTimeout(tmrJanela);
    tmrJanela = setTimeout(() => {
        guardarUltimo();
        try {
            const j = window.chrome?.webview?.hostObjects?.orionJanela;
            if (!j) return;   // fora do WebView2 (modo dev) ou sem o objeto
            const escuro = !document.documentElement.hasAttribute("data-claro");
            Promise.resolve(j.AplicarCores(escuro, corAtual("--fundo"), corAtual("--texto"), corAtual("--borda"))).catch(() => { });
        } catch { /* C# antigo sem AplicarCores: a janela fica com as cores do tema */ }
    }, 60);
}

export const estiloAtual = () => sobrepor[temaId]?.__estilo ?? null;

/** Aplica uma paleta pronta (vale para o tema ativo; "Restaurar" volta ao tema). */
export function aplicarEstilo(id) {
    const e = ESTILOS.find((x) => x.id === id);
    if (!e) return false;
    sobrepor[temaId] = { ...e.vars, __manual: [], __estilo: id };
    aplicarSobreposicao();
    gravar();
    return true;
}

export const temPersonalizacao = () => Object.keys(sobrepor[temaId] ?? {}).some((k) => !k.startsWith("__"));

function aplicarSobreposicao() {
    const raiz = document.documentElement;
    const o = sobrepor[temaId];
    if (!o) { agendarJanela(); return; }
    for (const [v, c] of Object.entries(o)) { if (v.startsWith("__")) continue; raiz.style.setProperty(v, c); aplicadas.push(v); }
    if (o["--fundo"]) {   // fundo claro/escuro decide o esquema das caixas nativas (calendario, rolagem...)
        const claro = luminancia(o["--fundo"]) > 0.5;
        raiz.toggleAttribute("data-claro", claro);
        raiz.style.colorScheme = claro ? "light" : "dark";
    }
    agendarJanela();
}

/** Define uma cor (ao vivo, ja salva). Mudar a cor principal ou o fundo recalcula hover/pressionada/suave. */
export function definirCor(variavel, valor) {
    if (!ehHex(valor)) return false;
    const o = (sobrepor[temaId] ??= {});
    o[variavel] = valor.toLowerCase();
    aplicarSobreposicao();

    if (variavel === "--primaria" || variavel === "--fundo") {
        const p = corAtual("--primaria"), f = corAtual("--fundo");
        if (variavel === "--primaria") {
            o["--primaria-hover"] = misturar(p, "#ffffff", 0.25);
            o["--primaria-pressionada"] = misturar(p, "#000000", 0.25);
            o["--texto-sobre-primaria"] ??= luminancia(p) > 0.55 ? "#000000" : "#ffffff";
        }
        o["--primaria-suave"] = misturar(f, p, 0.14);
        aplicarSobreposicao();
    }

    // "Painéis (alternativo)" e "Bordas" acompanham Painéis e Texto, a menos que o usuario tenha mexido neles direto
    const manual = new Set(o.__manual ?? []);
    manual.add(variavel);
    if (variavel === "--superficie" || variavel === "--texto") {
        const sup = corAtual("--superficie"), tx = corAtual("--texto");
        if (!manual.has("--superficie-alt")) o["--superficie-alt"] = misturar(sup, tx, 0.07);
        if (!manual.has("--borda")) o["--borda"] = misturar(sup, tx, 0.2);
        aplicarSobreposicao();
    }
    o.__manual = [...manual];
    delete o.__estilo;   // mexeu na mao: deixa de ser o estilo pronto
    gravar();
    return true;
}

/** Volta ao tema original (apaga so as cores deste tema). */
export function restaurarCores(id = temaId) {
    delete sobrepor[id];
    gravar();
    if (ultimo && id === temaId) aplicarTema(ultimo);
}

export function aplicarTema(t) {
    ultimo = t; temaId = t.id ?? "";
    const raiz = document.documentElement;
    for (const n of ["--fundo", "--texto", "--texto-secundario", "--primaria", "--primaria-suave"]) raiz.style.removeProperty(n);   // sobras do preboot.js
    for (const n of aplicadas) raiz.style.removeProperty(n);   // nada do tema anterior sobra
    aplicadas = [];
    const set = (n, v) => { raiz.style.setProperty(n, v); aplicadas.push(n); };

    for (const [nome, valor] of Object.entries(t.cores ?? {})) set(`--${kebab(nome)}`, valor);
    for (const [nome, valor] of Object.entries(t.metricas ?? {})) set(`--m-${kebab(nome)}`, `${valor}px`);

    const m = t.metricas ?? {};
    if (m.RaioBotao != null) set("--raio", `${m.RaioBotao}px`);
    if (m.RaioCard != null) set("--raio-card", `${m.RaioCard}px`);

    if (t.fonteUi) {
        set("--fonte-ui", `"${t.fonteUi}", "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif`);
    }

    raiz.toggleAttribute("data-claro", !t.escuro);
    raiz.style.colorScheme = t.escuro ? "dark" : "light";

    aplicarSobreposicao();   // cores personalizadas por cima do tema
}