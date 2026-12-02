// Canvas do editor em SVG: nos, ligacoes, pan/zoom, arrastar, ligar pela porta de saida, soltar acoes do catalogo.
import { limitar } from "../util.js";
import { LARGURA as W, ALTURA as H, GRADE, buscar, novoNo, conectarAoFim, excluir, organizarVertical,
         podeConectar, conectar, numerarNos, tituloNo, linhaNo, ehInicio, ehFim, ehIgnorado, temPausa,
         alternarIgnorado, alternarPausa } from "./modelo.js";

const NS = "http://www.w3.org/2000/svg";
const ZMIN = 0.25, ZMAX = 3;

/** Texto do tooltip das portas (mesmos textos do FlowCanvas.GetPortTooltipText): primeira linha em negrito. */
const DICA_PORTA = {
  entrada: ["Entrada", "Recebe a conexão do nó anterior — define qual ação é executada ANTES desta."],
  saida: ["Saída", "Conecte ao próximo nó — define qual ação será executada DEPOIS desta."],
};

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
    this.selAresta = null;    // id do no de origem da ligacao selecionada
    this.estado = {};         // id -> "executando" | "sucesso" | "erro"
    this.interacao = null;
    this.espaco = false;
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
    this.gArestas = svg("g");
    this.gNos = svg("g");
    this.temp = svg("path", { class: "aresta-temp", d: "" });
    this.mundo = svg("g", {}, this.gArestas, this.gNos, this.temp);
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
    this.svg.addEventListener("contextmenu", (e) => {
      e.preventDefault();
      if (this.religar) return this.#cancelarReligacao();   // botao direito cancela o "mover conexao"
      const ar = e.target.closest?.(".aresta-grupo");
      if (ar) {   // clique direito no laco: menu da conexao
        host.focus({ preventScroll: true });
        const f = this.o.fluxo(), de = buscar(f, ar.dataset.de);
        const para = buscar(f, de?.proximo);
        if (!de || !para) return;
        this.#selecionarAresta(de.id, ar);
        return this.o.aoMenuAresta?.(de, para, e.clientX, e.clientY);
      }
      const g = e.target.closest?.(".no");
      host.focus({ preventScroll: true });
      if (g && !this.multi.has(g.dataset.id)) this.selecionar(g.dataset.id);
      this.o.aoMenu?.(g ? buscar(this.o.fluxo(), g.dataset.id) : null, e.clientX, e.clientY);
    });
    this.svg.addEventListener("wheel", (e) => this.#roda(e), { passive: false });
    this.svg.addEventListener("dblclick", (e) => { if (e.target === this.svg || e.target === this.fina || e.target === this.forte) this.ajustarVista(); });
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
      const de = buscar(f, this.selAresta);
      if (de) de.proximo = null;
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

  // ── Conexao (laco): selecionar, excluir e mover o destino para outro card ─────
  #selecionarAresta(deId, grupo) {
    this.selecionar(null);
    this.selAresta = deId;
    (grupo ?? this.gArestas.querySelector(`.aresta-grupo[data-de="${deId}"]`))?.classList.add("sel");
  }

  excluirAresta(de) {
    if (!de || this.o.somenteLeitura()) return;
    de.proximo = null; this.selAresta = null;
    this.render(); this.o.aoAlterar();
  }

  /** "Mover para outro card": a conexao passa a seguir o cursor ate o clique no novo destino (Esc/botao direito cancela). */
  iniciarReligacao(de) {
    if (!de?.proximo || this.o.somenteLeitura()) return;
    this.#cancelarReligacao();
    this.religar = { de, teclaEsc: (e) => { if (e.key === "Escape") { e.preventDefault(); this.#cancelarReligacao(); } } };
    document.addEventListener("keydown", this.religar.teclaEsc, true);
    this.host.classList.add("religando");
    this.gArestas.querySelector(`.aresta-grupo[data-de="${de.id}"]`)?.classList.add("religando");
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
    const { de } = this.religar, f = this.o.fluxo();
    this.#cancelarReligacao();
    if (!alvo || alvo === de || alvo.id === de.proximo) return;   // mesmo destino: nada a fazer (como no original)
    const r = podeConectar(f, de, alvo, this.o.catalogo());
    if (!r.ok) return this.o.aoAviso("⊘ " + r.motivo);
    conectar(f, de, alvo);
    this.selAresta = de.id;
    this.render(); this.o.aoAlterar();
  }

  #moverReligacao(e) {
    const p = this.#mundoDe(e), de = this.religar.de;
    this.temp.setAttribute("d", `M${de.x + W / 2} ${de.y + H}L${p.x} ${p.y}`);
    const alvo = this.#noEm(e);
    this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
    if (alvo && alvo !== de && podeConectar(this.o.fluxo(), de, alvo, this.o.catalogo()).ok)
      this.gNos.querySelector(`.no[data-id="${alvo.id}"] .porta`)?.classList.add("alvo");
  }

  // ── Menu de contexto: duplicar, copiar, colar, ignorar, ponto de pausa ──────────
  #criarDe(acao, valores, pos) {
    const f = this.o.fluxo(), cat = this.o.catalogo();
    const def = cat.buscar(acao);
    if (!f || !def || this.o.somenteLeitura()) return null;
    const no = novoNo(def, Math.round(pos.x / GRADE) * GRADE, Math.round(pos.y / GRADE) * GRADE);
    no.valores = { ...valores };
    f.nos.push(no);
    conectarAoFim(f, no, cat);   // como adicionar(): entra no fim da sequencia
    this.selecionar(no.id);
    this.render();
    this.mostrarNo(no);
    this.o.aoAlterar();
    return no;
  }

  duplicar(no) {
    if (!no || ehInicio(this.o.catalogo(), no)) return null;
    return this.#criarDe(no.acao, no.valores, { x: no.x + W + GRADE * 2, y: no.y });
  }

  copiar(no) {
    no ??= buscar(this.o.fluxo(), this.sel);
    if (!no || ehInicio(this.o.catalogo(), no)) return false;
    areaTransf = { acao: no.acao, valores: { ...no.valores } };
    return true;
  }

  colar() {
    if (!areaTransf) return null;
    const base = buscar(this.o.fluxo(), this.sel);
    const pos = base ? { x: base.x + W + GRADE * 2, y: base.y } : { x: 40, y: 40 };
    return this.#criarDe(areaTransf.acao, areaTransf.valores, pos);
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
    this.gArestas.querySelectorAll(".aresta-grupo").forEach((g) => g.classList.remove("sel"));
    this.o.aoSelecionar(buscar(this.o.fluxo(), id));
  }

  /** Selecao multipla (retangulo, Ctrl+A, Ctrl/Shift+clique). Com 1 so no, equivale a selecionar(id). */
  selecionarVarios(ids) {
    ids = [...ids];
    if (ids.length <= 1) return this.selecionar(ids[0] ?? null);
    this.multi = new Set(ids); this.sel = null; this.selAresta = null;
    this.#marcarSel();
    this.gArestas.querySelectorAll(".aresta-grupo").forEach((g) => g.classList.remove("sel"));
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
    this.gNos.replaceChildren(); this.gArestas.replaceChildren();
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
  }

  #desenharNo(no, cat) {
    const def = cat.buscar(no.acao);
    const cor = def?.cor ?? "var(--primaria)";
    const inicio = ehInicio(cat, no), fim = ehFim(cat, no);
    const est = this.estado[no.id];

    const ign = ehIgnorado(no), pausa = temPausa(no);
    const g = svg("g", { class: `no ${this.multi.has(no.id) ? "sel" : ""} ${est ? "est-" + est : ""} ${ign ? "ignorado" : ""}`, "data-id": no.id, transform: `translate(${no.x} ${no.y})` });
    g.append(
      svg("rect", { class: "corpo", width: W, height: H, rx: 7 }),
      svg("g", { "clip-path": "url(#clip-no)" }, svg("rect", { width: 5, height: H, fill: cor })),
      svg("rect", { x: 14, y: 15, width: 34, height: 34, rx: 8, style: `fill:color-mix(in srgb, ${cor} 20%, var(--fundo))` }),
      svg("text", { class: "emoji", x: 31, y: 33, "text-anchor": "middle", "dominant-baseline": "central" }, def?.icone || "❔"),
      svg("text", { class: "titulo", x: 58, y: 29 }, ajustar(tituloNo(def, no), "700 13px 'Segoe UI', sans-serif", W - 58 - 32)),
      svg("text", { class: "resumo", x: 58, y: 47 }, ajustar((ign ? "⊘ ignorado · " : "") + linhaNo(def, no), "11px 'Segoe UI', sans-serif", W - 58 - 12)));
    g.append(...this.#badge(this.numeros.get(no.id)));
    if (pausa) g.append(svg("circle", { class: "marca-pausa", cx: W - 14, cy: 32, r: 5 }, svg("title", {}, "Ponto de pausa (F9)")));
    if (!inicio) g.append(svg("circle", { class: "porta", cx: W / 2, cy: 0, r: 5 }), svg("circle", { class: "porta-area entrada-hit", "data-porta": "entrada", cx: W / 2, cy: 0, r: 11 }));
    if (!fim) g.append(svg("circle", { class: "porta saida", cx: W / 2, cy: H, r: 5 }), svg("circle", { class: "porta-area saida-hit", "data-porta": "saida", cx: W / 2, cy: H, r: 11 }));
    return g;
  }

  /** Selo com o numero do cartao (canto superior direito), como DrawOrderBadge do WinForms. */
  #badge(n) {
    if (!n) return [];
    const txt = String(n), bw = txt.length === 1 ? 16 : txt.length === 2 ? 20 : 26, bh = 14;
    const x = W - bw - 4, y = 4;
    return [svg("g", { class: "badge-ordem" },
      svg("rect", { x, y, width: bw, height: bh, rx: 2 }),
      svg("text", { x: x + bw / 2, y: y + bh / 2, "text-anchor": "middle", "dominant-baseline": "central" }, txt),
      svg("title", {}, `Ordem de execução: ${n}`))];
  }

  /** Recalcula os numeros e atualiza so os selos (ligacao criada/removida muda a sequencia). */
  #renumerar() {
    const f = this.o.fluxo();
    if (!f) return;
    this.numeros = numerarNos(f, this.o.catalogo());
    this.gNos.querySelectorAll(".no").forEach((g) => {
      g.querySelector(".badge-ordem")?.remove();
      const marca = g.querySelector(".marca-pausa");
      const selo = this.#badge(this.numeros.get(g.dataset.id));
      if (marca) marca.before(...selo); else g.append(...selo);
    });
  }

  // ── Tooltip das portas ────────────────────────────────────────────────────────
  #dicaPorta(e) {
    const porta = e.target?.dataset?.porta;
    if (!porta) return this.#esconderDica();
    const r = this.host.getBoundingClientRect();
    const x = e.clientX - r.left + 16, y = e.clientY - r.top + 18;
    if (this.dicaDe === porta + e.target.parentNode?.dataset?.id) return this.#posicionarDica(x, y, r);
    this.#esconderDica();
    this.dicaDe = porta + e.target.parentNode?.dataset?.id;
    this.dicaTimer = setTimeout(() => {
      const [titulo, texto] = DICA_PORTA[porta];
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

  #caminho(a, b) {   // da porta de baixo de "a" ate a porta de cima de "b"
    const x1 = a.x + W / 2, y1 = a.y + H, x2 = b.x + W / 2, y2 = b.y - 8;
    const dy = Math.max(30, Math.abs(y2 - y1) / 2);
    return `M${x1} ${y1}C${x1} ${y1 + dy} ${x2} ${y2 - dy} ${x2} ${y2}`;
  }

  #desenharArestas() {
    const f = this.o.fluxo();
    this.gArestas.replaceChildren();
    for (const de of f.nos) {
      const para = buscar(f, de.proximo);
      if (!para) continue;
      const d = this.#caminho(de, para);
      this.gArestas.append(svg("g", { class: `aresta-grupo ${this.selAresta === de.id ? "sel" : ""}`, "data-de": de.id },
        svg("path", { class: "aresta-area", d }), svg("path", { class: "aresta", d, "marker-end": "url(#seta)" })));
    }
  }

  // ── Ponteiro ──────────────────────────────────────────────────────────────────
  #baixo(e) {
    this.#esconderDica();
    this.host.focus({ preventScroll: true });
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

    // pan: botao do meio, Espaco, ou arrastar o fundo
    if (e.button === 1 || (e.button === 0 && this.espaco)) { e.preventDefault(); return this.#iniciarPan(e); }
    if (e.button !== 0) return;

    if (alvo.classList?.contains("saida-hit") && g && !ro) {
      const de = buscar(f, g.dataset.id);
      this.interacao = { tipo: "ligar", de, id: e.pointerId };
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
        no: n, x0: n.x, y0: n.y, g: this.gNos.querySelector(`.no[data-id="${n.id}"]`) }));
      this.interacao = { tipo: "mover", no, itens, px: p.x, py: p.y, moveu: false, emGrupo, id: e.pointerId };
      this.svg.setPointerCapture(e.pointerId);
      return;
    }
    const ar = alvo.closest?.(".aresta-grupo");
    if (ar) {
      this.selecionar(null);
      this.selAresta = ar.dataset.de; ar.classList.add("sel");
      return;
    }
    // fundo: arrastar com o botao pressionado desenha o retangulo de selecao (pan = botao do meio ou Espaco+arrastar)
    const aditivo = e.ctrlKey || e.shiftKey || e.metaKey;
    if (!aditivo) this.selecionar(null);
    const r = this.svg.getBoundingClientRect();
    this.interacao = { tipo: "marquee", x0: e.clientX - r.left, y0: e.clientY - r.top, base: aditivo ? new Set(this.multi) : new Set(),
      ativo: false, ids: new Set(this.multi), id: e.pointerId };
    this.svg.setPointerCapture(e.pointerId);
  }

  #iniciarPan(e) {
    this.interacao = { tipo: "pan", x: e.clientX, y: e.clientY, v0: { ...this.vista }, id: e.pointerId };
    this.svg.setPointerCapture(e.pointerId);
    this.host.classList.add("panando");
  }

  #mover(e) {
    const i = this.interacao;
    if (this.religar && !i) return this.#moverReligacao(e);
    if (!i) return this.#dicaPorta(e);
    if (i.tipo === "pan") {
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
      const p = this.#mundoDe(e), de = i.de;
      this.temp.setAttribute("d", `M${de.x + W / 2} ${de.y + H}L${p.x} ${p.y}`);
      const alvo = this.#noEm(e);
      this.gNos.querySelectorAll(".porta.alvo").forEach((c) => c.classList.remove("alvo"));
      if (alvo && podeConectar(this.o.fluxo(), de, alvo, this.o.catalogo()).ok)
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

    if (i.tipo === "mover") {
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
        const r = podeConectar(this.o.fluxo(), i.de, alvo, this.o.catalogo());
        if (!r.ok) this.o.aoAviso("⊘ " + r.motivo);
        else { conectar(this.o.fluxo(), i.de, alvo); this.#desenharArestas(); this.#renumerar(); this.o.aoAlterar(); }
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
    else if (e.key === "Escape") { this.#cancelarReligacao(); this.selecionar(null); }
  }
}
