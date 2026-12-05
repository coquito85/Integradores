// Pecas de interface compartilhadas: toast, modal de confirmacao, menu de contexto.
import { h } from "./util.js";
import { icone } from "./icones.js";
import { TIPOS_FLUXO, TIPO_PADRAO } from "./editor/modelo.js";

// ── Toast ─────────────────────────────────────────────────────────────────────
const ICONE_TOAST = { ok: "ok", erro: "alerta", aviso: "alerta", info: "info" };

/** toast("Salvo.", "ok" | "erro" | "aviso" | "info") */
export function toast(mensagem, tipo = "info", ms = tipo === "erro" ? 7000 : 3800) {
  const raiz = document.getElementById("toasts");
  const el = h("div", { class: `toast ${tipo === "aviso" ? "aviso-t" : tipo}`, role: tipo === "erro" ? "alert" : "status" },
    icone(ICONE_TOAST[tipo] ?? "info", 18), h("div", { class: "msg" }, mensagem));
  raiz.append(el);
  const sair = () => el.remove();
  el.addEventListener("click", sair);
  setTimeout(sair, ms);
}

/** Mostra a mensagem de um erro vindo da ponte. */
export const falhou = (e) => toast(e?.message || String(e), "erro");

// ── Modal ─────────────────────────────────────────────────────────────────────
/**
 * confirmar({titulo, mensagem, ok:"Executar", cancelar:"Cancelar", perigo:false}) → Promise<boolean>
 * Esc cancela, Enter confirma; o foco inicial fica no botao seguro (Cancelar) quando a acao e perigosa.
 */
export function confirmar({ titulo, mensagem, ok = "Confirmar", cancelar = "Cancelar", perigo = false, soAviso = false }) {
  return new Promise((resolve) => {
    const raiz = document.getElementById("modal-root");
    const anterior = document.activeElement;

    const fechar = (v) => { veu.remove(); document.removeEventListener("keydown", tecla, true); anterior?.focus?.(); resolve(v); };
    const tecla = (e) => {
      if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); fechar(false); }
      else if (e.key === "Enter" && !perigo) { e.preventDefault(); e.stopPropagation(); fechar(true); }
    };

    const bOk = h("button", { class: `btn ${perigo ? "perigo-cheio" : "primario"}`, onclick: () => fechar(true) }, ok);
    const bCancelar = soAviso ? null : h("button", { class: "btn", onclick: () => fechar(false) }, cancelar);

    const veu = h("div", { class: "veu", onmousedown: (e) => { if (e.target === veu) fechar(false); } },
      h("div", { class: "modal", role: "dialog", "aria-modal": "true", "aria-label": titulo },
        h("h2", null, titulo), h("p", null, mensagem),
        h("div", { class: "rodape" }, bCancelar, bOk)));

    raiz.append(veu);
    document.addEventListener("keydown", tecla, true);
    (perigo && bCancelar ? bCancelar : bOk).focus();
  });
}

// ── Escolha do tipo de fluxo ──────────────────────────────────────────────────
/** escolherTipoFluxo(atual?) → Promise<"assistida" | "automacaoTI" | null> (null = cancelou) */
export function escolherTipoFluxo(atual = TIPO_PADRAO) {
  return new Promise((resolve) => {
    const raiz = document.getElementById("modal-root");
    const anterior = document.activeElement;
    let escolhido = atual;

    const fechar = (v) => { veu.remove(); document.removeEventListener("keydown", tecla, true); anterior?.focus?.(); resolve(v); };
    const tecla = (e) => {
      if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); fechar(null); }
      else if (e.key === "Enter" && !e.target.closest?.(".opcao-tipo")) { e.preventDefault(); e.stopPropagation(); fechar(escolhido); }
    };

    const opcoes = TIPOS_FLUXO.map((t) => h("button", {
      type: "button", class: "opcao-tipo" + (t.emBreve ? " em-breve" : ""), role: "radio", "aria-checked": String(t.id === escolhido),
      "aria-disabled": t.emBreve ? "true" : null, disabled: !!t.emBreve, "data-tipo": t.id,
      onclick: () => { if (t.emBreve) return; escolhido = t.id; opcoes.forEach((o) => o.setAttribute("aria-checked", String(o.dataset.tipo === escolhido))); },
      ondblclick: () => { if (!t.emBreve) fechar(t.id); },
    },
      h("span", { class: "opcao-tipo-icone" }, icone(t.icone, 22)),
      h("span", { class: "opcao-tipo-texto" },
        h("b", null, t.rotulo, t.emBreve ? h("em", { class: "selo-breve" }, "Em breve") : null),
        h("span", null, t.descricao))));

    const veu = h("div", { class: "veu", onmousedown: (e) => { if (e.target === veu) fechar(null); } },
      h("div", { class: "modal modal-tipo", role: "dialog", "aria-modal": "true", "aria-label": "Tipo do fluxo" },
        h("h2", null, "Qual o tipo do fluxo?"),
        h("p", null, "O tipo define o ambiente do fluxo e não pode ser alterado depois."),
        h("div", { class: "opcoes-tipo", role: "radiogroup", "aria-label": "Tipo do fluxo" }, opcoes),
        h("div", { class: "rodape" },
          h("button", { class: "btn", onclick: () => fechar(null) }, "Cancelar"),
          h("button", { class: "btn primario", onclick: () => fechar(escolhido) }, "Criar fluxo"))));

    raiz.append(veu);
    document.addEventListener("keydown", tecla, true);
    opcoes.find((o) => o.dataset.tipo === escolhido)?.focus();
  });
}

// ── Menu de contexto ──────────────────────────────────────────────────────────
/** menu(x, y, [{texto, icone?, atalho?, aoClicar, desabilitado?, perigo?, dica?} | {cabecalho} | "-"]) */
export function menu(x, y, itens) {
  document.querySelector(".menu")?.remove();

  const el = h("div", { class: "menu", role: "menu" }, itens.map((i) => {
    if (i === "-") return h("hr");
    if (i.cabecalho != null) return h("div", { class: "menu-cab" }, i.cabecalho);
    return h("button", {
      role: "menuitem", class: i.perigo ? "perigo" : "", disabled: !!i.desabilitado, title: i.dica || "",
      onclick: () => { fechar(); i.aoClicar?.(); },
    }, i.icone ? icone(i.icone, 16) : h("span", { class: "menu-sem-icone" }), i.texto, i.atalho ? h("span", { class: "menu-atalho" }, i.atalho) : null);
  }));

  const fechar = () => { el.remove(); document.removeEventListener("pointerdown", fora, true); document.removeEventListener("keydown", tecla, true); window.removeEventListener("blur", fechar); };
  const fora = (e) => { if (!el.contains(e.target)) fechar(); };
  const tecla = (e) => { if (e.key === "Escape") fechar(); };

  document.body.append(el);
  const r = el.getBoundingClientRect();
  el.style.left = `${Math.max(8, Math.min(x, innerWidth - r.width - 8))}px`;
  el.style.top = `${Math.max(8, Math.min(y, innerHeight - r.height - 8))}px`;

  document.addEventListener("pointerdown", fora, true);
  document.addEventListener("keydown", tecla, true);
  window.addEventListener("blur", fechar);
  el.querySelector("button:not(:disabled)")?.focus();
}
