// Utilitarios sem dependencias. Nada aqui usa innerHTML com dados do usuario: o DOM e montado com h().

/** h("div", {class:"x", onclick:fn}, "texto", outroNo) → HTMLElement */
export function h(tag, props, ...filhos) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) {
    if (v == null || v === false) continue;
    if (k === "class") el.className = v;
    else if (k === "style" && typeof v === "object") Object.assign(el.style, v);
    else if (k === "dataset") Object.assign(el.dataset, v);
    else if (k.startsWith("on") && typeof v === "function") el.addEventListener(k.slice(2).toLowerCase(), v);
    else if (k in el && k !== "list" && typeof v !== "object") { try { el[k] = v; } catch { el.setAttribute(k, v); } }
    else el.setAttribute(k, v === true ? "" : v);
  }
  anexar(el, filhos);
  return el;
}

function anexar(el, filhos) {
  for (const f of filhos.flat(Infinity)) {
    if (f == null || f === false) continue;
    el.append(f instanceof Node ? f : document.createTextNode(String(f)));
  }
}

/** Esvazia e preenche um elemento. */
export function trocar(el, ...filhos) { el.replaceChildren(); anexar(el, filhos); return el; }

export const uuid = () => (crypto?.randomUUID ? crypto.randomUUID().replaceAll("-", "") : Math.random().toString(16).slice(2).padEnd(32, "0"));

export const limitar = (v, min, max) => Math.min(max, Math.max(min, v));

export function debounce(fn, ms = 200) {
  let t;
  return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); };
}

// ── Datas e textos (pt-BR, sem depender de Intl para o formato fixo) ──────────
const dois = (n) => String(n).padStart(2, "0");

export function paraData(iso) {
  if (!iso) return null;
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? null : d;
}
export const fmtData = (d) => `${dois(d.getDate())}/${dois(d.getMonth() + 1)}/${d.getFullYear()}`;
export const fmtHora = (d, seg = false) => `${dois(d.getHours())}:${dois(d.getMinutes())}` + (seg ? `:${dois(d.getSeconds())}` : "");
export const fmtDataHora = (iso, seg = true) => { const d = paraData(iso); return d ? `${fmtData(d)} ${fmtHora(d, seg)}` : "—"; };

export function fmtDuracao(segundos) {
  const t = Math.max(0, Math.floor(segundos || 0));
  const hh = Math.floor(t / 3600), mm = Math.floor((t % 3600) / 60), ss = t % 60;
  if (hh >= 1) return `${hh}h ${mm}min ${ss}s`;
  if (mm >= 1) return `${mm}min ${ss}s`;
  return `${ss}s`;
}

export function iniciais(texto) {
  const p = String(texto || "").trim().split(/\s+/).filter(Boolean);
  if (!p.length) return "OR";
  return (p.length === 1 ? p[0].slice(0, 2) : p[0][0] + p[p.length - 1][0]).toUpperCase();
}

/** Compara texto sem acento/caixa (busca do catalogo). */
export const normalizar = (s) => String(s || "").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase();
