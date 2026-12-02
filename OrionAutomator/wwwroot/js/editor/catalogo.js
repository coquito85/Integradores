// Painel esquerdo do editor: catalogo de acoes (busca, categorias recolhiveis, arrastar ou duplo clique).
import { h, normalizar } from "../util.js";
import { icone } from "../icones.js";
import { arrasto } from "./canvas.js";

export function criarCatalogo({ catalogo, aoAdicionar }) {
  const recolhidas = new Set();
  let filtro = "";

  const busca = h("input", { class: "entrada", type: "search", placeholder: "Buscar ação…", "aria-label": "Buscar ação",
    oninput: (e) => { filtro = normalizar(e.target.value); desenhar(); } });
  const lista = h("div", { class: "ed-painel-corpo", role: "list" });
  const raiz = h("div", { class: "ed-painel" },
    h("div", { class: "ed-painel-titulo" }, "Ações"),
    h("div", { class: "cat-busca" }, icone("busca", 15), busca), lista);

  function item(a) {
    const el = h("div", {
      class: `cat-acao ${a.disponivel ? "" : "indisponivel"}`, role: "listitem", tabindex: 0,
      draggable: a.disponivel, style: { "--cor": a.cor },
      title: a.descricao || a.rotulo,
      ondblclick: () => aoAdicionar(a),
      onkeydown: (e) => { if (e.key === "Enter") aoAdicionar(a); },
      ondragstart: (e) => {
        if (!a.disponivel) return e.preventDefault();
        arrasto.id = a.id;
        e.dataTransfer.setData("text/plain", "orion-acao:" + a.id);
        e.dataTransfer.effectAllowed = "copy";
      },
      ondragend: () => { arrasto.id = null; },
    }, h("span", { class: "ic" }, a.icone), a.rotulo, a.disponivel ? null : h("span", { class: "em-breve" }, "em breve"));
    return el;
  }

  function desenhar() {
    const cat = catalogo();
    lista.replaceChildren();
    if (!cat) return;

    if (cat.erro) lista.append(h("div", { class: "prop-vazio" }, "Catálogo carregado com avisos:\n" + cat.erro));

    for (const c of cat.categorias) {
      const itens = c.itens.filter((i) => !i.acao || !filtro || normalizar(i.acao.rotulo + " " + i.acao.descricao).includes(filtro));
      if (!itens.some((i) => i.acao)) continue;

      const aberta = filtro ? true : !recolhidas.has(c.nome);
      lista.append(h("button", {
        class: "cat-cab", style: { "--cor": c.cor }, "aria-expanded": aberta ? "true" : "false",
        onclick: () => { recolhidas.has(c.nome) ? recolhidas.delete(c.nome) : recolhidas.add(c.nome); desenhar(); },
      }, h("i"), c.nome.toUpperCase(), icone("chevron", 15)));

      if (!aberta) continue;
      let grupoAtual = null;
      for (const i of itens) {
        if (i.grupo != null) { grupoAtual = i.grupo; continue; }
        if (grupoAtual != null) { lista.append(h("div", { class: "cat-grupo" }, grupoAtual)); grupoAtual = null; }
        lista.append(item(i.acao));
      }
    }
  }

  desenhar();
  return { el: raiz, atualizar: desenhar };
}
