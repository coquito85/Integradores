// Canvas do editor em SVG: nos, ligacoes, pan/zoom, arrastar, ligar pela porta de saida, soltar acoes do catalogo.
import { limitar } from "../util.js";
import {
    LARGURA as W, ALTURA as H, GRADE, buscar, novoNo, conectarAoFim, ultimoDaCadeia, excluir, organizarVertical,
    podeConectar, conectar, sincronizar, religarDestino, removerConexao, moverOrdem, destinos, numerarNos, tituloNo, resumoNo, descricaoNo, referenciasDe, remapearReferencias, ehInicio, ehFim, ehIgnorado, temPausa,
    alternarIgnorado, alternarPausa, ehLaco, ehCondicao, RAMOS, ramoPara, chavesDe, corpoDoLaco, voltasDoLaco
} from "./modelo.js";

const NS = "http://www.w3.org/2000/svg";
const ZMIN = 0.25, ZMAX = 3;

/** Cores da ordem de execucao quando um card tem varias saidas (mesma paleta do FlowCanvas.OrderColors). */
const CORES_ORDEM = ["#e04f4f", "#2980b9", "#279b5c", "#9b59b6", "#e67e22", "#009696", "#c7821e", "#787878"];

/** Texto do tooltip das portas (mesmos textos do FlowCanvas.GetPortTooltipText): primeira linha em negrito. */
const DICA_PORTA = {
    entrada: ["Entrada", "Recebe a conexão do nó anterior — define qual ação é executada ANTES desta."],
    saida: ["Saída", "Conecte ao próximo nó — define qual ação será executada DEPOIS desta."],
};

/** Portas de saida nomeadas (laço e condição): ↻ corpo embaixo; ✓ e ✗ na borda direita. */
const PORTA_Y = { ok: 26, sim: 26, erro: 48, nao: 48 };
/** Ponto de saida de um card (no mundo) e o lado por onde a curva sai: "b" = baixo, "d" = direita. */
function saidaDe(no, ramo) {
    if (ramo && ramo !== "corpo") return { x: no.x + W, y: no.y + PORTA_Y[ramo], lado: "d" };
    return { x: no.x + W / 2, y: no.y + H, lado: "b" };
}

/** Area de transferencia do editor (so em memoria: o WebView2 nega a permissao do clipboard do sistema). */
let areaTransf = null;
export const temAreaTransf = () => !!areaTransf;

/** Acao que esta sendo arrastada do catalogo (dragover nao deixa ler dataTransfer). */
export const arrasto = { id: null };

const svg = (tag, attrs = {}, ...filhos) => {
    const e = document.createElementNS(NS, tag);
    for (const [k, v] of Object.entries(attrs)) if (v != null) e.setAttribute(k, v);
    e.append(...filhos);
    return e;
};

// medidor de texto para truncar com reticencias dentro do cartao
const ctx = document.createElement("canvas").getContext("2d");
const cacheTxt = new Map();
function ajustar(txt, fonte, max) {
    const chave = fonte + "|" + max + "|" + txt;
    if (cacheTxt.has(chave)) return cacheTxt.get(chave);
    ctx.font = fonte;
    let t = txt;
    if (ctx.measureText(t).width > max) {
        while (t.length > 1 && ctx.measureText(t + "…").width > max) t = t.slice(0, -1);
        t = t.trimEnd() + "…";
    }
    if (cacheTxt.size > 4000) cacheTxt.clear();
    cacheTxt.set(chave, t);
    return t;
}

export class Canvas {
    /**
     * o = { catalogo(): cat, fluxo(): fluxo|null, somenteLeitura(): bool,
     *       aoSelecionar(no|null), aoAlterar(), aoAviso(msg), aoVista(zoom), aoMenu(no|null, x, y) }
     */
    constructor(host, o) {
        this.host = host; this.o = o;
        this.vista = { x: 40, y: 40, z: 1 };
        this.sel = null;          // id do no selecionado (so quando ha exatamente 1; com varios fica null)
        this.multi = new Set();   // ids de todos os nos selecionados
        this.selAresta = null;    // {de, para} (ids) da ligacao selecionada
        this.estado = {};         // id -> "executando" | "sucesso" | "erro"
        this.interacao = null;
        this.espaco = false;
        this.escolher = null;     // {resolve, excluirId, teclaEsc, sobre} enquanto o usuario escolhe um cartao (ex.: "usar posicao de outro card")
        this.religar = null;      // {de, teclaEsc} enquanto o usuario escolhe o novo destino de uma conexao
        this.numeros = new Map(); // id -> numero na sequencia de execucao
        this.dicaTimer = null; this.dicaDe = null;

        this.dica = document.createElement("div");
        this.dica.className = "dica-porta"; this.dica.hidden = true; this.dica.setAttribute("role", "tooltip");
        this.dicaTitulo = document.createElement("strong"); this.dicaTexto = document.createElement("span");
        this.dica.append(this.dicaTitulo, this.dicaTexto);

        this.svg = svg("svg", { role: "application", "aria-label": "Área do fluxo" });
        this.defs = svg("defs", {},
            svg("pattern", { id: "g-fina", width: GRADE, height: GRADE, patternUnits: "userSpaceOnUse" },
                svg("path", { d: `M${GRADE} 0H0V${GRADE}`, fill: "none", stroke: "var(--canvas-grade)", "stroke-width": 1 })),
            svg("pattern", { id: "g-forte", width: GRADE * 5, height: GRADE * 5, patternUnits: "userSpaceOnUse" },
                svg("path", { d: `M${GRADE * 5} 0H0V${GRADE * 5}`, fill: "none", stroke: "var(--canvas-grade-forte)", "stroke-width": 1 })),
            svg("marker", { id: "seta", viewBox: "0 0 10 10", refX: 8, refY: 5, markerWidth: 8, markerHeight: 8, orient: "auto" },
                svg("path", { d: "M0 0L10 5L0 10z", fill: "context-stroke" })),
            svg("clipPath", { id: "clip-no" }, svg("rect", { width: W, height: H, rx: 7 })));
        this.fina = svg("rect", { width: "100%", height: "100%", fill: "url(#g-fina)" });
        this.forte = svg("rect", { width: "100%", height: "100%", fill: "url(#g-forte)" });
        this.gLacos = svg("g", { class: "lacos" });   // bordas dos corpos de laço: atrás de tudo
        this.gArestas = svg("g");
        this.gNos = svg("g");
        this.gOrdem = svg("g");   // bolinhas de ordem das conexoes: acima dos cartoes
        this.temp = svg("path", { class: "aresta-temp", d: "" });
        this.mundo = svg("g", {}, this.gLacos, this.gArestas, this.gNos, this.gOrdem, this.temp);
        this.svg.append(this.defs, this.fina, this.forte, this.mundo);

        host.tabIndex = 0;
        this.marquee = document.createElement("div");
        this.marquee.className = "marquee"; this.marquee.hidden = true;
        host.append(this.svg, this.dica, this.marquee);

        this.svg.addEventListener("pointerdown", (e) => this.#baixo(e));
        this.svg.addEventListener("pointermove", (e) => this.#mover(e));
        this.svg.addEventListener("pointerleave", () => this.#esconderDica());
        this.svg.addEventListener("pointerup", (e) => this.#soltar(e));
        this.svg.addEventListener("pointercancel", (e) => this.#soltar(e, true));
        // o menu abre ao SOLTAR o botao direito sem ter arrastado (arrastar com o direito = mover a vista, ver #baixo)
        this.svg.addEventListener("contextmenu", (e) => e.preventDefault());
        this.svg.addEventListener("wheel", (e) => this.#roda(e), { passive: false });
        this.svg.addEventListener("dblclick", (e) => {
            const alvo = document.elementFromPoint(e.clientX, e.clientY);
            if (alvo === this.svg || alvo === this.fina || alvo === this.forte) this.ajustarVista();
        });
        host.addEventListener("keydown", (e) => this.#tecla(e));
        host.addEventListener("keyup", (e) => { if (e.code === "Space") { this.espaco = false; host.classList.remove("pan-espaco"); } });
        host.addEventListener("blur", () => { this.espaco = false; host.classList.remove("pan-espaco"); });

        host.addEventListener("dragover", (e) => {
            if (!arrasto.id || this.o.somenteLeitura()) return;
            e.preventDefault(); e.dataTransfer.dropEffect = "copy"; host.classList.add("arrastando-acao");
        });
        host.addEventListener("dragleave", () => host.classList.remove("arrastando-acao"));
        host.addEventListener("drop", (e) => {
            host.classList.remove("arrastando-acao");
            if (!arrasto.id || this.o.somenteLeitura()) return;
            e.preventDefault();
            const p = this.#mundoDe(e);
            this.adicionar(this.o.catalogo().buscar(arrasto.id), { x: p.x - W / 2, y: p.y - H / 2 });
            arrasto.id = null;
        });

        new ResizeObserver(() => this.#aplicarVista()).observe(host);
        this.#aplicarVista();
    }

    // ── Vista ─────────────────────────────────────────────────────────────────────
    #aplicarVista() {
        const { x, y, z } = this.vista;
        this.mundo.setAttribute("transform", `translate(${x} ${y}) scale(${z})`);
        const t = `translate(${x} ${y}) scale(${z})`;
        this.defs.querySelector("#g-fina").setAttribute("patternTransform", t);
        this.defs.querySelector("#g-forte").setAttribute("patternTransform", t);
        this.o.aoVista?.(z);
    }

    #mundoDe(e) {
        const r = this.svg.getBoundingClientRect();
        return { x: (e.clientX - r.left - this.vista.x) / this.vista.z, y: (e.clientY - r.top - this.vista.y) / this.vista.z };
    }

    zoomPara(z, cx, cy) {
        const r = this.svg.getBoundingClientRect();
        cx ??= r.width / 2; cy ??= r.height / 2;
        const nz = limitar(z, ZMIN, ZMAX), v = this.vista;
        v.x = cx - ((cx - v.x) / v.z) * nz;
        v.y = cy - ((cy - v.y) / v.z) * nz;
        v.z = nz;
        this.#aplicarVista();
    }
    zoomMais() { this.zoomPara(this.vista.z * 1.2); }
    zoomMenos() { this.zoomPara(this.vista.z / 1.2); }
    zoom100() { this.zoomPara(1); }
    /** Restaura pan/zoom (ao voltar para uma aba). */
    definirVista(v) { this.vista = { x: v.x, y: v.y, z: v.z }; this.#aplicarVista(); }

    ajustarVista() {
        const f = this.o.fluxo();
        const r = this.svg.getBoundingClientRect();
        if (!f?.nos.length || !r.width) { this.vista = { x: 40, y: 40, z: 1 }; return this.#aplicarVista(); }
        const x0 = Math.min(...f.nos.map((n) => n.x)), y0 = Math.min(...f.nos.map((n) => n.y));
        const x1 = Math.max(...f.nos.map((n) => n.x + W)), y1 = Math.max(...f.nos.map((n) => n.y + H));
        const m = 48;
        const z = limitar(Math.min((r.width - 2 * m) / (x1 - x0), (r.height - 2 * m) / (y1 - y0)), ZMIN, 1.5);
        this.vista = { z, x: (r.width - (x1 - x0) * z) / 2 - x0 * z, y: (r.height - (y1 - y0) * z) / 2 - y0 * z };
        this.#aplicarVista();
    }

    mostrarNo(no) {
        const r = this.svg.getBoundingClientRect(), v = this.vista;
        const sx = no.x * v.z + v.x, sy = no.y * v.z + v.y;
        if (sx < 0 || sy < 0 || sx + W * v.z > r.width || sy + H * v.z > r.height) {
            v.x = r.width / 2 - (no.x + W / 2) * v.z; v.y = r.height / 2 - (no.y + H / 2) * v.z; this.#aplicarVista();
        }
    }

    // ── Operacoes de modelo (sempre pelo canvas, para manter selecao/estado coerentes) ──
    adicionar(def, pos) {
        const f = this.o.fluxo();
        if (!f || !def || this.o.somenteLeitura()) return null;
        const cat = this.o.catalogo();

        if (!def.disponivel) { this.o.aoAviso(`⊘ A ação "${def.rotulo}" ainda não tem executor.`); return null; }
        if (def.executor === "fluxo.inicio" && f.nos.some((n) => ehInicio(cat, n))) { this.o.aoAviso("⊘ O fluxo já tem um nó de Início."); return null; }

        if (!pos) {   // duplo clique no catalogo: abaixo do ultimo no
            const abaixo = f.nos.length ? Math.max(...f.nos.map((n) => n.y)) + H + 40 : 40;
            pos = { x: f.nos.length ? f.nos.at(-1).x : 40, y: abaixo };
            const ult = f.nos.reduce((a, n) => (n.y >= (a?.y ?? -1) ? n : a), null);
            if (ult) pos.x = ult.x;
        }
        const no = novoNo(def, Math.round(pos.x / GRADE) * GRADE, Math.round(pos.y / GRADE) * GRADE);
        f.nos.push(no);
        conectarAoFim(f, no, cat);
        this.selecionar(no.id);
        this.render();
        this.mostrarNo(no);
        this.o.aoAlterar();
        return no;
    }

    excluirSelecao() {
        const f = this.o.fluxo();
        if (!f || this.o.somenteLeitura()) return;
        if (this.selAresta) {
            const de = buscar(f, this.selAresta.de);
            if (de) removerConexao(de, this.selAresta.para);
            this.selAresta = null; this.render(); this.o.aoAlterar(); return;
        }
        if (this.multi.size > 1) {   // varios: o Inicio fica (nao pode ser excluido); os demais sao religados A → X → B
            const cat = this.o.catalogo();
            const alvos = f.nos.filter((n) => this.multi.has(n.id) && !ehInicio(cat, n));
            for (const n of alvos) excluir(f, n, cat);
            this.selecionar(null); this.render(); this.o.aoAlterar();
            if (alvos.length < this.multi.size) this.o.aoAviso("⊘ O nó de Início não pode ser excluído.");
            return;
        }
        const no = buscar(f, this.sel);
        if (!no) return;
        const aviso = excluir(f, no, this.o.catalogo());
        if (aviso) return this.o.aoAviso(aviso);
        this.selecionar(null); this.render(); this.o.aoAlterar();
    }

    // ── Escolher um cartao clicando nele (ex.: copiar a posicao de outro card) ────────
    /** Espera o clique em um cartao. Resolve {no, x, y} (x/y = ponto do clique na tela) ou null se cancelar (Esc / botao direito / fundo). */
    escolherNo({ excluirId = null, aviso = "Clique no card desejado (Esc cancela)." } = {}) {
        this.#cancelarEscolha(null);
        this.#cancelarReligacao();
        return new Promise((resolve) => {
            const teclaEsc = (e) => { if (e.key === "Escape") { e.preventDefault(); this.#cancelarEscolha(null); } };
            this.escolher = { resolve, excluirId, teclaEsc, sobre: null };
            document.addEventListener("keydown", teclaEsc, true);
            this.host.classList.add("religando");
            this.o.aoAviso(aviso);
        });
    }

    #cancelarEscolha(resultado) {
        const c = this.escolher;
        if (!c) return;
        document.removeEventListener("keydown", c.teclaEsc, true);
        this.escolher = null;
        this.host.classList.remove("religando");
        this.gNos.querySelectorAll(".no.escolhendo").forEach((g) => g.classList.remove("escolhendo"));
        c.resolve(resultado);
    }

    #moverEscolha(e) {
        const c = this.escolher, no = this.#noEm(e), id = no && no.id !== c.excluirId ? no.id : null;
        if (id === c.sobre) return;
        c.sobre = id;
        this.gNos.querySelectorAll(".no.escolhendo").forEach((g) => g.classList.remove("escolhendo"));
        if (id) this.gNos.querySelector(`.no[data-id="${id}"]`)?.classList.add("escolhendo");
    }

    // ── Conexao (laco): selecionar, excluir e mover o destino para outro card ─────
    #selecionarAresta(deId, paraId) {
        this.selecionar(null);
        this.selAresta = { de: deId, para: paraId };
        this.#arestasEl().forEach((g) =>
            g.classList.toggle("sel", g.dataset.de === deId && g.dataset.para === paraId));
    }

    #arestasEl() { return [...this.gArestas.children, ...this.gOrdem.children]; }

    #grupoAresta(deId, paraId) {
        return [...this.gArestas.querySelectorAll(".aresta-grupo")].find((g) => g.dataset.de === deId && g.dataset.para === paraId);
    }

    excluirAresta(de, paraId) {
        if (!de || this.o.somenteLeitura()) return;
        removerConexao(de, paraId); this.selAresta = null;
        this.render(); this.o.aoAlterar();
    }

    /** "Mover para antes/depois": muda a ordem de execucao das saidas do card. */
    moverOrdemAresta(de, paraId, dir) {
        if (!de || this.o.somenteLeitura() || !moverOrdem(de, paraId, dir)) return;
        this.selAresta = { de: de.id, para: paraId };
        this.#desenharArestas(); this.o.aoAlterar();
    }

    /** "Mover para outro card": a conexao passa a seguir o cursor ate o clique no novo destino (Esc/botao direito cancela). */
    iniciarReligacao(de, paraId) {
        if (!de || !de.proximos.includes(paraId) || this.o.somenteLeitura()) return;
        this.#cancelarReligacao();
        this.religar = { de, paraId, teclaEsc: (e) => { if (e.key === "Escape") { e.preventDefault(); this.#cancelarReligacao(); } } };
        document.addEventListener("keydown", this.religar.teclaEsc, true);
        this.host.classList.add("religando");
        this.#grupoAresta(de.id, paraId)?.classList.add("religando");
        this.o.aoAviso("⇄ Clique no card que será o novo destino da conexão (Esc cancela).");
    }

    #cancelarReligacao() {
        const r = this.religar;
        if (!r) return;
        document.removeEventListener("keydown", r.teclaEsc, true);
        this.religar = null;
        this.host.classList.remove("religando");
        this.gArestas.querySelectorAll(".aresta-grupo.religando").forEach((g) => g.classList.remove("religando"));
        this.temp.setAttribute("d", "");
        this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
    }

    #concluirReligacao(alvo) {
        const { de, paraId } = this.religar, f = this.o.fluxo();
        this.#cancelarReligacao();
        if (!alvo || alvo === de || alvo.id === paraId) return;   // mesmo destino: nada a fazer (como no original)
        const r = podeConectar(f, de, alvo, this.o.catalogo(), paraId);
        if (!r.ok) return this.o.aoAviso((r.motivo.startsWith("Já existe") ? "⚠ " : "⊘ ") + r.motivo);
        religarDestino(f, de, paraId, alvo);
        this.selAresta = { de: de.id, para: alvo.id };
        this.render(); this.o.aoAlterar();
    }

    #moverReligacao(e) {
        const p = this.#mundoDe(e), de = this.religar.de, s = saidaDe(de, ramoPara(de, this.religar.paraId));
        this.temp.setAttribute("d", `M${s.x} ${s.y}L${p.x} ${p.y}`);
        const alvo = this.#noEm(e);
        this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
        if (alvo && alvo !== de && podeConectar(this.o.fluxo(), de, alvo, this.o.catalogo(), this.religar.paraId).ok)
            this.gNos.querySelector(`.no[data-id="${alvo.id}"] .porta`)?.classList.add("alvo");
    }

    // ── Menu de contexto: duplicar, copiar, colar, ignorar, ponto de pausa ──────────
    /** Cartoes alvo de copiar/duplicar: a selecao multipla (se "no" faz parte dela) ou so o cartao. O Inicio nunca entra. */
    #alvos(no) {
        const f = this.o.fluxo(), cat = this.o.catalogo();
        if (!f) return [];
        const lista = no && !(this.multi.size > 1 && this.multi.has(no.id))
            ? [no]
            : this.multi.size > 1 ? f.nos.filter((n) => this.multi.has(n.id)) : [buscar(f, this.sel)].filter(Boolean);
        return lista.filter((n) => !ehInicio(cat, n));
    }

    /** Foto dos cartoes: posicoes relativas e as ligacoes ENTRE eles (com a ordem das saidas). Ligacoes para fora ficam de fora. */
    #empacotar(nos) {
        const ids = new Set(nos.map((n) => n.id));
        const x0 = Math.min(...nos.map((n) => n.x)), y0 = Math.min(...nos.map((n) => n.y));
        const x1 = Math.max(...nos.map((n) => n.x + W)), y1 = Math.max(...nos.map((n) => n.y + H));
        return {
            x0, y0, largura: x1 - x0, altura: y1 - y0, vezes: 0,
            nos: nos.map((n) => ({
                id: n.id, acao: n.acao, dx: n.x - x0, dy: n.y - y0, valores: { ...n.valores },
                proximos: n.proximos.filter((id) => ids.has(id)),
                ramos: n.ramos ? Object.fromEntries(Object.entries(n.ramos).filter(([, id]) => ids.has(id))) : null
            })),
        };
    }

    /** Cria os cartoes da foto em "pos" (canto superior esquerdo) com ids novos, refazendo as ligacoes entre eles. */
    #criarGrupo(dados, pos, ligar = null) {
        const f = this.o.fluxo(), cat = this.o.catalogo();
        if (!f || this.o.somenteLeitura()) return [];
        const mapa = new Map(), criados = [];
        for (const d of dados.nos) {
            const def = cat.buscar(d.acao);
            if (!def) continue;
            const no = novoNo(def, Math.round((pos.x + d.dx) / GRADE) * GRADE, Math.round((pos.y + d.dy) / GRADE) * GRADE);
            no.valores = { ...d.valores };
            mapa.set(d.id, no); criados.push(no);
        }
        if (!criados.length) return [];
        for (const d of dados.nos) {
            const no = mapa.get(d.id);
            if (!no) continue;
            if (no.ramos && d.ramos) {
                no.ramos = Object.fromEntries(Object.entries(d.ramos).map(([k, id]) => [k, mapa.get(id)?.id]).filter(([, id]) => id));
                sincronizar(no);
            } else no.proximos = d.proximos.map((id) => mapa.get(id)?.id).filter(Boolean);
        }
        const ids = new Map([...mapa].map(([velho, n]) => [velho, n.id]));
        for (const no of criados) for (const k of Object.keys(no.valores)) no.valores[k] = remapearReferencias(no.valores[k], ids);
        f.nos.push(...criados);
        if (criados.length === 1) (ligar ?? ((n) => conectarAoFim(f, n, cat)))(criados[0]);
        this.selecionarVarios(criados.map((n) => n.id));
        this.render();
        this.mostrarNo(criados[0]);
        this.o.aoAlterar();
        return criados;
    }

    /** Canto superior esquerdo do retangulo que envolve os cartoes dados. */
    #aoLado(nos, dados) {
        return { x: Math.max(...nos.map((n) => n.x + W)) + GRADE * 2, y: Math.min(...nos.map((n) => n.y)) };
    }

    duplicar(no) {
        const nos = this.#alvos(no);
        if (!nos.length) return null;
        const dados = this.#empacotar(nos);
        const origem = nos.length === 1 ? nos[0] : null;
        return this.#criarGrupo(dados, this.#aoLado(nos, dados), (copia) => this.#inserirDepois(origem, copia));
    }

    /** Duplicar um card: a copia entra logo depois do original (original → copia → proximo do original). Condicao/laco ficam soltos. */
    #inserirDepois(origem, copia) {
        if (!origem || origem.ramos || copia.ramos || ehFim(this.o.catalogo(), origem)) return;
        copia.proximos = [...origem.proximos];
        origem.proximos = [copia.id];
    }

    copiar(no) {
        const nos = this.#alvos(no);
        if (!nos.length) return false;
        areaTransf = this.#empacotar(nos);
        return true;
    }

    /** Posicao livre logo abaixo do fim da cadeia: e onde um card unico colado vai se ligar, entao fica colado nele (sem conector longo). */
    #abaixoDoFim(f, cat) {
        const fim = ultimoDaCadeia(f, cat);
        if (!fim || ehFim(cat, fim)) return null;
        const x = fim.x;
        let y = fim.y + H + GRADE * 2;
        while (f.nos.some((n) => Math.abs(n.x - x) < W && Math.abs(n.y - y) < H)) y += H + GRADE * 2;
        return { x, y };
    }

    /** Cola ao lado da selecao atual, ou (com "ponto" em coordenadas de tela, ex.: clique direito no fundo) naquele ponto.
     *  Um card unico sem ponto escolhido entra abaixo do fim da cadeia, onde sera ligado. */
    colar(ponto = null) {
        if (!areaTransf) return null;
        const f = this.o.fluxo();
        let pos;
        if (ponto) {
            const p = this.#mundoDe({ clientX: ponto.x, clientY: ponto.y });
            pos = { x: p.x, y: p.y };
        } else if (areaTransf.nos.length === 1 && (pos = this.#abaixoDoFim(f, this.o.catalogo()))) {
            // pos ja definido: abaixo do ultimo card da cadeia
        } else {
            const sel = f.nos.filter((n) => this.multi.has(n.id));
            pos = sel.length ? this.#aoLado(sel) : { x: areaTransf.x0 + GRADE * 2 * ++areaTransf.vezes, y: areaTransf.y0 + GRADE * 2 * areaTransf.vezes };
        }
        return this.#criarGrupo(areaTransf, pos);
    }

    alternarIgnorado(no) {
        no ??= buscar(this.o.fluxo(), this.sel);
        if (!no || this.o.somenteLeitura() || ehInicio(this.o.catalogo(), no)) return;
        alternarIgnorado(no); this.atualizarNo(no); this.o.aoAlterar();
    }

    alternarPausa(no) {
        no ??= buscar(this.o.fluxo(), this.sel);
        if (!no || this.o.somenteLeitura() || ehInicio(this.o.catalogo(), no)) return;
        alternarPausa(no); this.atualizarNo(no); this.o.aoAlterar();
    }

    organizar() {
        const f = this.o.fluxo();
        if (!f || this.o.somenteLeitura()) return;
        organizarVertical(f, this.o.catalogo());
        this.render(); this.ajustarVista(); this.o.aoAlterar();
    }

    selecionar(id) {
        if (this.sel === id && !this.selAresta && this.multi.size === (id ? 1 : 0)) return;
        this.sel = id; this.selAresta = null; this.multi = new Set(id ? [id] : []);
        this.#marcarSel();
        this.#arestasEl().forEach((g) => g.classList.remove("sel"));
        this.o.aoSelecionar(buscar(this.o.fluxo(), id));
    }

    /** Selecao multipla (retangulo, Ctrl+A, Ctrl/Shift+clique). Com 1 so no, equivale a selecionar(id). */
    selecionarVarios(ids) {
        ids = [...ids];
        if (ids.length <= 1) return this.selecionar(ids[0] ?? null);
        this.multi = new Set(ids); this.sel = null; this.selAresta = null;
        this.#marcarSel();
        this.#arestasEl().forEach((g) => g.classList.remove("sel"));
        this.o.aoSelecionar(null);
    }

    selecionarTudo() { this.selecionarVarios((this.o.fluxo()?.nos ?? []).map((n) => n.id)); }

    #marcarSel(ids = this.multi) {
        this.gNos.querySelectorAll(".no").forEach((g) => g.classList.toggle("sel", ids.has(g.dataset.id)));
    }

    setEstado(id, est) {
        this.estado[id] = est;
        const g = this.gNos.querySelector(`.no[data-id="${id}"]`);
        if (g) { g.classList.remove("est-executando", "est-sucesso", "est-erro"); if (est && est !== "normal") g.classList.add("est-" + est); }
    }
    limparEstados() { this.estado = {}; this.gNos.querySelectorAll(".no").forEach((g) => g.classList.remove("est-executando", "est-sucesso", "est-erro")); }

    // ── Desenho ───────────────────────────────────────────────────────────────────
    render() {
        const f = this.o.fluxo(), cat = this.o.catalogo();
        this.gNos.replaceChildren(); this.gArestas.replaceChildren(); this.gOrdem.replaceChildren(); this.gLacos.replaceChildren();
        if (!f) return;
        if (this.sel && !buscar(f, this.sel)) this.sel = null;
        for (const id of [...this.multi]) if (!buscar(f, id)) this.multi.delete(id);
        this.numeros = numerarNos(f, cat);
        for (const no of f.nos) this.gNos.append(this.#desenharNo(no, cat));
        this.#desenharArestas();
    }

    atualizarNo(no) {   // titulo/resumo mudaram (painel de propriedades)
        const velho = this.gNos.querySelector(`.no[data-id="${no.id}"]`);
        if (!velho) return;
        velho.replaceWith(this.#desenharNo(no, this.o.catalogo()));
        this.#desenharLacos();   // "×N repetições" depende das propriedades do laço
    }

    #desenharNo(no, cat) {
        const def = cat.buscar(no.acao);
        const cor = def?.cor ?? "var(--primaria)";
        const inicio = ehInicio(cat, no), fim = ehFim(cat, no);
        const est = this.estado[no.id];

        const ign = ehIgnorado(no), pausa = temPausa(no), desc = descricaoNo(no);
        const g = svg("g", { class: `no ${this.multi.has(no.id) ? "sel" : ""} ${est ? "est-" + est : ""} ${ign ? "ignorado" : ""}`, "data-id": no.id, transform: `translate(${no.x} ${no.y})` });
        g.append(
            svg("rect", { class: "corpo", width: W, height: H, rx: 7 }),
            svg("g", { "clip-path": "url(#clip-no)" }, svg("rect", { width: 5, height: H, fill: cor })),
            svg("rect", { x: 14, y: 15, width: 34, height: 34, rx: 8, style: `fill:color-mix(in srgb, ${cor} 20%, var(--fundo))` }),
            svg("text", { class: "emoji", x: 31, y: 33, "text-anchor": "middle", "dominant-baseline": "central" }, def?.icone || "❔"),
            svg("text", { class: "titulo", x: 58, y: desc ? 24 : 29 }, ajustar(tituloNo(def, no), "700 13px 'Segoe UI', sans-serif", W - 58 - 32)),
            // a linha da ACAO (ex.: "Clique (Esquerdo) em X:0 Y:0") sempre aparece; a descricao do usuario vem abaixo dela
            svg("text", { class: "resumo", x: 58, y: desc ? 40 : 47 }, ajustar((ign ? "⊘ ignorado · " : "") + resumoNo(def, no, (r) => `↪${this.numeros.get(r.id) ?? "?"}.${r.prop}`), "11px 'Segoe UI', sans-serif", W - 58 - 12)));
        if (desc) g.append(svg("text", { class: "descricao-no", x: 58, y: 55, style: `fill:color-mix(in srgb, ${cor} 75%, var(--texto))` },
            ajustar(desc, "italic 10.5px 'Segoe UI', sans-serif", W - 58 - 12)));
        g.append(...this.#badge(this.numeros.get(no.id), this.numeros.soltos?.has(no.id)));
        if (pausa) g.append(svg("circle", { class: "marca-pausa", cx: W - 14, cy: 32, r: 5 }, svg("title", {}, "Ponto de pausa (F9)")));
        if (!inicio) g.append(svg("circle", { class: "porta", cx: W / 2, cy: 0, r: 5 }), svg("circle", { class: "porta-area entrada-hit", "data-porta": "entrada", cx: W / 2, cy: 0, r: 11 }));
        const chaves = fim ? null : chavesDe(cat, no);
        if (chaves) {   // laço / condição: uma porta para cada saida, com cor e símbolo (↻ corpo, ✓, ✗)
            for (const k of chaves) {
                const s = saidaDe({ x: 0, y: 0 }, k), r = RAMOS[k], ligada = !!no.ramos?.[k];
                g.append(
                    svg("circle", { class: `porta saida ramo ${ligada ? "ligada" : ""}`, style: `--cor-ramo:${r.cor}`, cx: s.x, cy: s.y, r: 8 }),
                    svg("text", { class: "porta-glifo", style: `--cor-ramo:${r.cor}`, x: s.x, y: s.y + .5, "text-anchor": "middle", "dominant-baseline": "central" }, r.icone),
                    svg("circle", { class: "porta-area saida-hit", "data-porta": "saida", "data-ramo": k, cx: s.x, cy: s.y, r: 12 }));
            }
        } else if (!fim) g.append(svg("circle", { class: "porta saida", cx: W / 2, cy: H, r: 5 }), svg("circle", { class: "porta-area saida-hit", "data-porta": "saida", cx: W / 2, cy: H, r: 11 }));
        return g;
    }

    /** Selo com o numero do cartao (canto superior direito), como DrawOrderBadge do WinForms. */
    #badge(n, solto = false) {
        if (!n) return [];
        const txt = String(n), bw = txt.length === 1 ? 16 : txt.length === 2 ? 20 : 26, bh = 14;
        const x = W - bw - 4, y = 4;
        return [svg("g", { class: solto ? "badge-ordem solto" : "badge-ordem" },
            svg("rect", { x, y, width: bw, height: bh, rx: 2 }),
            svg("text", { x: x + bw / 2, y: y + bh / 2, "text-anchor": "middle", "dominant-baseline": "central" }, txt),
            svg("title", {}, solto ? `Card nº ${n} (solto: fora do fluxo, não executa)` : `Card nº ${n} (ordem de execução; é o número que aparece no registro)`))];
    }

    /** Recalcula os numeros e atualiza so os selos (ligacao criada/removida muda a sequencia). */
    #renumerar() {
        const f = this.o.fluxo();
        if (!f) return;
        this.numeros = numerarNos(f, this.o.catalogo());
        for (const n of f.nos) if (referenciasDe(n).length) this.atualizarNo(n);   // o resumo mostra o numero do card referenciado
        this.gNos.querySelectorAll(".no").forEach((g) => {
            g.querySelector(".badge-ordem")?.remove();
            const marca = g.querySelector(".marca-pausa");
            const selo = this.#badge(this.numeros.get(g.dataset.id), this.numeros.soltos?.has(g.dataset.id));
            if (marca) marca.before(...selo); else g.append(...selo);
        });
    }

    // ── Tooltip das portas ────────────────────────────────────────────────────────
    #dicaPorta(e) {
        const porta = e.target?.dataset?.porta;
        if (!porta) return this.#esconderDica();
        const r = this.host.getBoundingClientRect();
        const x = e.clientX - r.left + 16, y = e.clientY - r.top + 18;
        const ramo = e.target.dataset.ramo ?? "";
        if (this.dicaDe === porta + ramo + e.target.parentNode?.dataset?.id) return this.#posicionarDica(x, y, r);
        this.#esconderDica();
        this.dicaDe = porta + ramo + e.target.parentNode?.dataset?.id;
        this.dicaTimer = setTimeout(() => {
            const rm = RAMOS[ramo];
            const [titulo, texto] = rm ? [rm.titulo, rm.texto] : DICA_PORTA[porta];
            this.dicaTitulo.textContent = titulo; this.dicaTexto.textContent = texto;
            this.dica.hidden = false;
            this.#posicionarDica(x, y, r);
        }, 150);
    }

    #posicionarDica(x, y, r) {
        this.dica.style.left = Math.max(4, Math.min(x, r.width - this.dica.offsetWidth - 4)) + "px";
        this.dica.style.top = Math.max(4, Math.min(y, r.height - this.dica.offsetHeight - 4)) + "px";
    }

    #esconderDica() {
        clearTimeout(this.dicaTimer); this.dicaTimer = null; this.dicaDe = null;
        this.dica.hidden = true;
    }

    /**
     * Pontos de controle da curva (porta de baixo de "a" → porta de cima de "b").
     * - Ligação "para frente" (b abaixo de a): S suave; a folga vertical é limitada, então não estica em distâncias grandes.
     * - Ligação "para trás" (b acima de a, ex.: card colado/copiado acima): a curva sai de lado numa volta compacta,
     *   em vez de descer e subir uma distância proporcional à altura (que gerava o "laço" gigante).
     */
    #controles(a, b, ramo = null) {
        const s = saidaDe(a, ramo), x1 = s.x, y1 = s.y, x2 = b.x + W / 2, y2 = b.y - 8;
        const dist = y2 - y1;
        if (s.lado === "d") {   // porta ✓/✗ na borda direita: sai para o lado e entra por cima do destino
            const bx = 70;
            if (dist >= 24) {
                const dy = Math.min(110, Math.max(30, dist / 2));
                return { x1, y1, c1x: x1 + bx, c1y: y1, c2x: x2, c2y: y2 - dy, x2, y2 };
            }
            const dy = 70 + Math.min(60, Math.abs(dist) * 0.1);
            return { x1, y1, c1x: x1 + bx * 1.6, c1y: y1, c2x: x2, c2y: y2 - dy, x2, y2 };
        }
        if (dist >= 30) {
            const dy = Math.min(120, Math.max(30, dist / 2));
            return { x1, y1, c1x: x1, c1y: y1 + dy, c2x: x2, c2y: y2 - dy, x2, y2 };
        }
        const dy = Math.min(70, 36 + Math.abs(dist) * 0.1);
        const dx = x2 - x1, lado = dx >= 0 ? 1 : -1;
        const bx = Math.min(110, 50 + Math.abs(dx) * 0.25) * lado;
        const mesmaColuna = Math.abs(dx) < W;
        return { x1, y1, c1x: x1 + bx, c1y: y1 + dy, c2x: mesmaColuna ? x2 + bx : x2 - bx, c2y: y2 - dy, x2, y2 };
    }

    #caminho(a, b, ramo = null) {   // da porta de saida de "a" ate a porta de cima de "b"
        const p = this.#controles(a, b, ramo);
        return `M${p.x1} ${p.y1}C${p.c1x} ${p.c1y} ${p.c2x} ${p.c2y} ${p.x2} ${p.y2}`;
    }

    /** Ponto da curva (t de 0 a 1) da porta de baixo de "a" ate a de cima de "b" (para a bolinha de ordem). */
    #pontoNaCurva(a, b, t, ramo = null) {
        const p = this.#controles(a, b, ramo), u = 1 - t;
        return {
            x: u ** 3 * p.x1 + 3 * u * u * t * p.c1x + 3 * u * t * t * p.c2x + t ** 3 * p.x2,
            y: u ** 3 * p.y1 + 3 * u * u * t * p.c1y + 3 * u * t * t * p.c2y + t ** 3 * p.y2
        };
    }

    /** Borda tracejada em volta de cada laço + os cards do corpo (↻), com "corpo do laço" e "×N repetições". Segue os cards ao arrastar. */
    #desenharLacos() {
        const f = this.o.fluxo(), cat = this.o.catalogo();
        this.gLacos.replaceChildren();
        if (!f) return;
        const lacos = f.nos.filter((n) => ehLaco(cat, n)).map((l) => ({ l, corpo: corpoDoLaco(f, l) })).filter((x) => x.corpo.length);
        // laços dentro de laços: o de fora fica mais folgado para a borda do de dentro caber (e é desenhado primeiro, por baixo)
        const altura = new Map();
        const nivel = (x, visitando = new Set()) => {
            if (altura.has(x.l.id)) return altura.get(x.l.id);
            if (visitando.has(x.l.id)) return 0;
            visitando.add(x.l.id);
            const h = 1 + Math.max(0, ...lacos.filter((y) => y !== x && x.corpo.includes(y.l)).map((y) => nivel(y, visitando)));
            visitando.delete(x.l.id);
            altura.set(x.l.id, h);
            return h;
        };
        lacos.sort((a, b) => nivel(b) - nivel(a));
        for (const x of lacos) {
            const def = cat.buscar(x.l.acao), cor = def?.cor ?? "var(--primaria)";
            const nos = [x.l, ...x.corpo], pad = 18 + 12 * (nivel(x) - 1), topo = 20;
            const x0 = Math.min(...nos.map((n) => n.x)) - pad, y0 = Math.min(...nos.map((n) => n.y)) - pad - topo;
            const x1 = Math.max(...nos.map((n) => n.x + W)) + pad, y1 = Math.max(...nos.map((n) => n.y + H)) + pad;
            const voltas = voltasDoLaco(cat, x.l);
            const g = svg("g", { class: "laco-regiao", style: `--cor-laco:${cor}`, "data-laco": x.l.id },
                svg("rect", { x: x0, y: y0, width: x1 - x0, height: y1 - y0, rx: 10 }),
                svg("text", { class: "laco-rotulo", x: x0 + 10, y: y0 + 14 }, "↻ corpo do laço"));
            if (voltas != null) {
                const t = `×${voltas} ${voltas === 1 ? "repetição" : "repetições"}`;
                g.append(svg("text", { class: "laco-rotulo", x: x1 - 10, y: y0 + 14, "text-anchor": "end" }, t));
            }
            this.gLacos.append(g);
        }
    }

    /** Uma curva por saida. Com 2+ saidas cada uma ganha cor e a bolinha com a ordem de execucao (1, 2, 3…). */
    #desenharArestas() {
        const f = this.o.fluxo(), cat = this.o.catalogo(), selos = [];
        this.gArestas.replaceChildren(); this.gOrdem.replaceChildren();
        this.#desenharLacos();
        for (const de of f.nos) {
            const nomeada = !!de.ramos;   // laço / condição: cada ligação sai de uma porta (↻ ✓ ✗) e leva o símbolo dela
            const varias = nomeada || de.proximos.length > 1;
            de.proximos.forEach((id, i) => {
                const para = buscar(f, id);
                if (!para) return;
                const k = ramoPara(de, id), sl = k ? RAMOS[k] : null;
                const d = this.#caminho(de, para, k), cor = sl ? sl.cor : CORES_ORDEM[i % CORES_ORDEM.length];
                const sel = this.selAresta?.de === de.id && this.selAresta?.para === id;
                const g = svg("g", { class: `aresta-grupo ${varias ? "ordem" : ""} ${sel ? "sel" : ""}`, "data-de": de.id, "data-para": id, style: varias ? `--cor-ordem:${cor}` : null },
                    svg("path", { class: "aresta-area", d }), svg("path", { class: "aresta", d, "marker-end": "url(#seta)" }));
                if (varias && k !== "corpo") {   // ↻ corpo: a propria porta (laranja, com o símbolo) ja identifica a conexao
                    const c = this.#pontoNaCurva(de, para, 0.5, k);
                    // as bolinhas ficam numa camada acima de todas as curvas (a area clicavel de outra curva nao pode cobri-las)
                    selos.push(svg("g", { class: `aresta-ordem ${sel ? "sel" : ""}`, "data-de": de.id, "data-para": id, transform: `translate(${c.x} ${c.y})`, style: `--cor-ordem:${cor}` },
                        svg("circle", { r: 9 }), svg("text", { "text-anchor": "middle", "dominant-baseline": "central" }, sl ? sl.icone : String(i + 1)),
                        svg("title", {}, sl ? `${sl.icone} ${sl.curto}` : `Executa em ${i + 1}º lugar`)));
                }
                this.gArestas.append(g);
            });
        }
        this.gOrdem.append(...selos);
    }

    // ── Ponteiro ──────────────────────────────────────────────────────────────────
    #baixo(e) {
        this.#esconderDica();
        this.host.focus({ preventScroll: true });
        if (this.escolher) {   // aguardando o cartao escolhido: o proximo clique decide
            e.preventDefault();
            const no = e.button === 0 ? this.#noEm(e) : null;
            this.#cancelarEscolha(no && no.id !== this.escolher.excluirId ? { no, x: e.clientX, y: e.clientY } : null);
            return;
        }
        if (this.religar) {   // aguardando o novo destino da conexao: o proximo clique decide
            e.preventDefault();
            if (e.button === 0) this.#concluirReligacao(this.#noEm(e)); else this.#cancelarReligacao();
            return;
        }
        const ro = this.o.somenteLeitura();
        const alvo = e.target;
        const g = alvo.closest?.(".no");
        const f = this.o.fluxo();
        if (!f) return;

        // botao direito: arrastar move a vista (cursor de mao); soltar sem arrastar abre o menu de contexto
        if (e.button === 2) {
            e.preventDefault();
            this.interacao = { tipo: "pan", direito: true, moveu: false, alvo, x: e.clientX, y: e.clientY, v0: { ...this.vista }, id: e.pointerId };
            this.svg.setPointerCapture(e.pointerId);
            return;
        }
        // pan: botao do meio, Espaco, ou arrastar o fundo
        if (e.button === 1 || (e.button === 0 && this.espaco)) { e.preventDefault(); return this.#iniciarPan(e); }
        if (e.button !== 0) return;

        if (alvo.classList?.contains("saida-hit") && g && !ro) {
            const de = buscar(f, g.dataset.id), ramo = alvo.dataset.ramo || null;
            if (ramo && de.ramos?.[ramo]) {   // porta ja ligada: clicar seleciona a conexao (Delete exclui; botao direito move para outro card)
                this.selecionar(de.id); this.#selecionarAresta(de.id, de.ramos[ramo]);
                return;
            }
            this.interacao = { tipo: "ligar", de, ramo, id: e.pointerId };
            this.svg.setPointerCapture(e.pointerId);
            this.selecionar(de.id);
            return;
        }
        if (g) {
            const no = buscar(f, g.dataset.id);
            if (e.ctrlKey || e.shiftKey || e.metaKey) {   // Ctrl/Shift+clique: inclui/retira da selecao
                const ids = new Set(this.multi);
                if (ids.has(no.id)) ids.delete(no.id); else ids.add(no.id);
                return this.selecionarVarios(ids);
            }
            const emGrupo = this.multi.size > 1 && this.multi.has(no.id);   // arrasta o grupo todo
            if (!emGrupo) this.selecionar(no.id);
            if (ro) return;
            const p = this.#mundoDe(e);
            const itens = (emGrupo ? f.nos.filter((n) => this.multi.has(n.id)) : [no]).map((n) => ({
                no: n, x0: n.x, y0: n.y, g: this.gNos.querySelector(`.no[data-id="${n.id}"]`)
            }));
            this.interacao = { tipo: "mover", no, itens, px: p.x, py: p.y, moveu: false, emGrupo, id: e.pointerId };
            this.svg.setPointerCapture(e.pointerId);
            return;
        }
        const ar = alvo.closest?.(".aresta-grupo, .aresta-ordem");
        if (ar) {
            this.#selecionarAresta(ar.dataset.de, ar.dataset.para);
            return;
        }
        // fundo: arrastar com o botao pressionado desenha o retangulo de selecao (pan = botao do meio ou Espaco+arrastar)
        const aditivo = e.ctrlKey || e.shiftKey || e.metaKey;
        if (!aditivo) this.selecionar(null);
        const r = this.svg.getBoundingClientRect();
        this.interacao = {
            tipo: "marquee", x0: e.clientX - r.left, y0: e.clientY - r.top, base: aditivo ? new Set(this.multi) : new Set(),
            ativo: false, ids: new Set(this.multi), id: e.pointerId
        };
        this.svg.setPointerCapture(e.pointerId);
    }

    /** Menu de clique direito: laco, cartao ou fundo. */
    #abrirMenu(alvo, cx, cy) {
        const ar = alvo?.closest?.(".aresta-grupo, .aresta-ordem");
        if (ar) {   // laco (ou bolinha de ordem): menu da conexao
            const f = this.o.fluxo(), de = buscar(f, ar.dataset.de), para = buscar(f, ar.dataset.para);
            if (!de || !para) return;
            this.#selecionarAresta(de.id, para.id);
            return this.o.aoMenuAresta?.(de, para, cx, cy);
        }
        const g = alvo?.closest?.(".no");
        if (g && !this.multi.has(g.dataset.id)) this.selecionar(g.dataset.id);
        this.o.aoMenu?.(g ? buscar(this.o.fluxo(), g.dataset.id) : null, cx, cy);
    }

    #iniciarPan(e) {
        this.interacao = { tipo: "pan", x: e.clientX, y: e.clientY, v0: { ...this.vista }, id: e.pointerId };
        this.svg.setPointerCapture(e.pointerId);
        this.host.classList.add("panando");
    }

    #mover(e) {
        const i = this.interacao;
        if (this.escolher && !i) return this.#moverEscolha(e);
        if (this.religar && !i) return this.#moverReligacao(e);
        if (!i) return this.#dicaPorta(e);
        if (i.tipo === "pan") {
            if (i.direito && !i.moveu) {
                if (Math.hypot(e.clientX - i.x, e.clientY - i.y) < 4) return;   // tolerancia: ainda e um clique
                i.moveu = true; this.host.classList.add("panando");
            }
            this.vista.x = i.v0.x + e.clientX - i.x; this.vista.y = i.v0.y + e.clientY - i.y; this.#aplicarVista();
        } else if (i.tipo === "mover") {
            const p = this.#mundoDe(e), dx = p.x - i.px, dy = p.y - i.py;
            i.moveu = true;
            for (const it of i.itens) {
                it.no.x = it.x0 + dx; it.no.y = it.y0 + dy;
                it.g?.setAttribute("transform", `translate(${it.no.x} ${it.no.y})`); it.g?.classList.add("movendo");
            }
            this.#desenharArestas();
        } else if (i.tipo === "marquee") {
            this.#moverMarquee(e, i);
        } else if (i.tipo === "ligar") {
            const p = this.#mundoDe(e), de = i.de, s = saidaDe(de, i.ramo);
            this.temp.setAttribute("d", `M${s.x} ${s.y}L${p.x} ${p.y}`);
            const alvo = this.#noEm(e);
            this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
            if (alvo && podeConectar(this.o.fluxo(), de, alvo, this.o.catalogo(), null, i.ramo).ok)
                this.gNos.querySelector(`.no[data-id="${alvo.id}"] .porta`)?.classList.add("alvo");
        }
    }

    /** Retangulo de selecao: marca ao vivo os nos que ele toca; a selecao so e confirmada ao soltar. */
    #moverMarquee(e, i) {
        const r = this.svg.getBoundingClientRect();
        const x = e.clientX - r.left, y = e.clientY - r.top;
        if (!i.ativo && Math.hypot(x - i.x0, y - i.y0) < 4) return;   // tolerancia: um clique simples nao e arrasto
        i.ativo = true;
        const L = Math.min(x, i.x0), T = Math.min(y, i.y0), Wd = Math.abs(x - i.x0), Ht = Math.abs(y - i.y0);
        Object.assign(this.marquee.style, { left: L + "px", top: T + "px", width: Wd + "px", height: Ht + "px" });
        this.marquee.hidden = false;
        const { x: vx, y: vy, z } = this.vista;
        const x0 = (L - vx) / z, y0 = (T - vy) / z, x1 = (L + Wd - vx) / z, y1 = (T + Ht - vy) / z;
        const ids = new Set(i.base);
        for (const n of this.o.fluxo().nos)
            if (n.x < x1 && n.x + W > x0 && n.y < y1 && n.y + H > y0) ids.add(n.id);
        i.ids = ids;
        this.#marcarSel(ids);
    }

    #noEm(e) {
        const el = document.elementFromPoint(e.clientX, e.clientY)?.closest?.(".no");
        return el ? buscar(this.o.fluxo(), el.dataset.id) : null;
    }

    #soltar(e, cancelado = false) {
        const i = this.interacao;
        if (!i) return;
        this.interacao = null;
        try { this.svg.releasePointerCapture(i.id); } catch { /* ja liberado */ }
        this.host.classList.remove("panando");

        if (i.tipo === "pan") {
            if (i.direito && !i.moveu && !cancelado) { this.host.focus({ preventScroll: true }); this.#abrirMenu(i.alvo, e.clientX, e.clientY); }
        } else if (i.tipo === "mover") {
            i.itens.forEach((it) => it.g?.classList.remove("movendo"));
            if (i.moveu && !cancelado) {   // encaixa na grade ao soltar, como no WinForms
                for (const it of i.itens) {
                    it.no.x = Math.round(it.no.x / GRADE) * GRADE; it.no.y = Math.round(it.no.y / GRADE) * GRADE;
                    it.g?.setAttribute("transform", `translate(${it.no.x} ${it.no.y})`);
                }
                this.#desenharArestas(); this.o.aoAlterar();
            } else if (i.emGrupo && !i.moveu) this.selecionar(i.no.id);   // clique simples num do grupo: fica so ele
            else if (i.moveu && cancelado) { for (const it of i.itens) { it.no.x = it.x0; it.no.y = it.y0; it.g?.setAttribute("transform", `translate(${it.x0} ${it.y0})`); } this.#desenharArestas(); }
        } else if (i.tipo === "marquee") {
            this.marquee.hidden = true;
            if (i.ativo && !cancelado) this.selecionarVarios(i.ids);
            else if (i.ativo) this.#marcarSel();
        } else if (i.tipo === "ligar") {
            this.temp.setAttribute("d", "");
            this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
            const alvo = cancelado ? null : this.#noEm(e);
            if (alvo) {
                const r = podeConectar(this.o.fluxo(), i.de, alvo, this.o.catalogo(), null, i.ramo);
                if (!r.ok) this.o.aoAviso("⊘ " + r.motivo);
                else { conectar(this.o.fluxo(), i.de, alvo, i.ramo, this.o.catalogo()); if (i.de.ramos) this.atualizarNo(i.de); this.#desenharArestas(); this.#renumerar(); this.o.aoAlterar(); }
            }
        }
    }

    #roda(e) {
        e.preventDefault(); this.#esconderDica();
        const r = this.svg.getBoundingClientRect();
        this.zoomPara(this.vista.z * Math.pow(1.0015, -e.deltaY), e.clientX - r.left, e.clientY - r.top);
    }

    #tecla(e) {
        if (e.code === "Space" && !e.repeat) { this.espaco = true; this.host.classList.add("pan-espaco"); e.preventDefault(); }
        else if (e.key === "Delete" || e.key === "Backspace") { e.preventDefault(); this.excluirSelecao(); }
        else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "c") { e.preventDefault(); this.copiar(); }
        else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "v") { e.preventDefault(); this.colar(); }
        else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "a") { e.preventDefault(); this.selecionarTudo(); }
        else if (e.key === "Escape") { this.#cancelarReligacao(); this.#cancelarEscolha(null); this.selecionar(null); }
    }
}