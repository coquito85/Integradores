// Pre-visualizacao de dados extraidos: mostra uma amostra da tabela, deixa marcar os campos que seguem
// para o fluxo e montar condicoes de filtro de linhas. Grava nas propriedades "campos" e "filtros" do card.
// Canal C#: "dados.previa" { executor, valores, filtros, limite } → { colunas, linhas, lidas, filtradas, aviso, erro }
import { h, debounce } from "../util.js";
import { icone } from "../icones.js";
import { chamar } from "../bridge.js";
import { falhou } from "../ui.js";
import { valor, definirValor } from "./modelo.js";

const OPERADORES = ["igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a",
  "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"];
const SEM_VALOR = new Set(["está vazio", "não está vazio"]);

const lerFiltros = (t) => (t || "").split("\n").map((l) => l.replace(/\r$/, "")).filter((l) => l.trim())
  .map((l) => { const [coluna = "", operador = "igual a", ...r] = l.split("|"); return { coluna: coluna.trim(), operador: operador.trim(), valor: r.join("|") }; });
const gravarFiltros = (fs) => fs.filter((f) => f.coluna).map((f) => `${f.coluna}|${f.operador}|${SEM_VALOR.has(f.operador) ? "" : f.valor}`).join("\n");

/** abrirPreviaDados({ def, no, somenteLeitura }) → Promise<boolean>  (true = o card foi alterado) */
export function abrirPreviaDados({ def, no, somenteLeitura = false }) {
  return new Promise((resolve) => {
    const raiz = document.getElementById("modal-root");
    const anterior = document.activeElement;
    const valores = () => Object.fromEntries(def.propriedades.map((p) => [p.nome, valor(no, p.nome, p.padrao)]));

    let colunas = [];
    let marcados = new Set((valor(no, "campos") || "").split("|").map((s) => s.trim()).filter(Boolean));   // vazio = todos
    let todos = marcados.size === 0;
    let filtros = lerFiltros(valor(no, "filtros"));
    let seq = 0;

    const resumo = h("div", { class: "dp-resumo" }, "Carregando…");
    const aviso = h("div", { class: "dp-aviso oculto" });
    const areaFiltros = h("div", { class: "dp-filtros" });
    const tabela = h("div", { class: "dp-tabela" });
    const bOk = h("button", { class: "btn primario", disabled: somenteLeitura, onclick: aplicar }, "Aplicar ao card");

    function fechar(v) { veu.remove(); document.removeEventListener("keydown", tecla, true); anterior?.focus?.(); resolve(v); }
    const tecla = (e) => { if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); fechar(false); } };

    function aplicar() {
      const lista = colunas.filter((c) => todos || marcados.has(c));
      if (!lista.length) return falhou(new Error("Marque ao menos um campo."));
      definirValor(no, "campos", todos || lista.length === colunas.length ? "" : lista.join("|"));
      definirValor(no, "filtros", gravarFiltros(filtros));
      fechar(true);
    }

    function desenharFiltros() {
      areaFiltros.replaceChildren(
        h("div", { class: "dp-sub" }, "Condições — só as linhas que atendem a todas seguem para o fluxo"),
        ...filtros.map((f, i) => h("div", { class: "dp-filtro" },
          h("select", { class: "entrada", disabled: somenteLeitura, onchange: (e) => { f.coluna = e.target.value; recarregar(); } },
            h("option", { value: "" }, "(campo)"), ...colunas.map((c) => h("option", { value: c, selected: c === f.coluna }, c))),
          h("select", { class: "entrada", disabled: somenteLeitura, onchange: (e) => { f.operador = e.target.value; desenharFiltros(); recarregar(); } },
            OPERADORES.map((o) => h("option", { value: o, selected: o === f.operador }, o))),
          SEM_VALOR.has(f.operador) ? h("span") : h("input", { class: "entrada", type: "text", value: f.valor, disabled: somenteLeitura, placeholder: "valor ou {{variável}}",
            oninput: (e) => { f.valor = e.target.value; recarregarAtrasado(); } }),
          h("button", { class: "btn", disabled: somenteLeitura, title: "Remover condição", onclick: () => { filtros.splice(i, 1); desenharFiltros(); recarregar(); } }, icone("x", 14)))),
        h("button", { class: "btn", disabled: somenteLeitura || !colunas.length, onclick: () => { filtros.push({ coluna: colunas[0], operador: "igual a", valor: "" }); desenharFiltros(); } }, "+ Condição"));
    }

    function desenharTabela(r) {
      tabela.replaceChildren();
      if (r.erro) { tabela.append(h("div", { class: "prop-vazio" }, r.erro)); return; }
      const cab = h("tr", null, h("th", { class: "dp-n" }, "#"), ...colunas.map((c) => {
        const chk = h("input", { type: "checkbox", checked: todos || marcados.has(c), disabled: somenteLeitura, onchange: (e) => {
          if (todos) { marcados = new Set(colunas); todos = false; }
          e.target.checked ? marcados.add(c) : marcados.delete(c);
          if (marcados.size === colunas.length) { todos = true; marcados.clear(); }
          desenharTabela(r);
        } });
        return h("th", { class: (todos || marcados.has(c)) ? "" : "dp-off" }, h("label", null, chk, h("span", null, c)));
      }));
      const corpo = r.linhas.map((l, i) => h("tr", null, h("td", { class: "dp-n" }, String(i + 1)),
        ...colunas.map((c, j) => h("td", { class: (todos || marcados.has(c)) ? "" : "dp-off", title: l[j] ?? "" }, l[j] ?? ""))));
      tabela.append(h("table", null, h("thead", null, cab), h("tbody", null, corpo)));
    }

    async function recarregar() {
      const meu = ++seq;
      resumo.textContent = "Carregando…";
      try {
        const r = await chamar("dados.previa", { executor: def.executor, valores: valores(), filtros: gravarFiltros(filtros), limite: 100 });
        if (meu !== seq) return;
        const nova = r.colunas ?? [];
        if (nova.join("\u0001") !== colunas.join("\u0001")) { colunas = nova; desenharFiltros(); }
        r.linhas = r.linhas ?? [];
        resumo.textContent = r.erro ? "Não foi possível ler os dados." :
          `${r.filtradas} de ${r.lidas} linha(s) atendem às condições · mostrando ${r.linhas.length} · ${colunas.length} campo(s), ${todos ? colunas.length : marcados.size} marcado(s)`;
        aviso.textContent = r.aviso ?? ""; aviso.classList.toggle("oculto", !r.aviso);
        desenharTabela(r);
      } catch (e) { if (meu === seq) { resumo.textContent = ""; tabela.replaceChildren(h("div", { class: "prop-vazio" }, e.message)); } }
    }
    const recarregarAtrasado = debounce(recarregar, 450);

    const veu = h("div", { class: "veu", onmousedown: (e) => { if (e.target === veu) fechar(false); } },
      h("div", { class: "modal modal-dados", role: "dialog", "aria-modal": "true", "aria-label": "Pré-visualização dos dados" },
        h("h2", null, "Pré-visualização dos dados"),
        h("p", { class: "dp-dica" }, "Marque no cabeçalho os campos que seguem para o fluxo e monte as condições. Depois use {{tabela.Campo}} nos cards, ou ForEach + {{tabela[i].Campo}} para linha a linha."),
        h("div", { class: "dp-barra" },
          h("button", { class: "btn", disabled: somenteLeitura, onclick: () => { todos = true; marcados.clear(); recarregar(); } }, "Marcar todos"),
          h("button", { class: "btn", disabled: somenteLeitura, onclick: () => { todos = false; marcados = new Set(); recarregar(); } }, "Desmarcar todos"),
          resumo),
        aviso, areaFiltros, tabela,
        h("div", { class: "rodape" }, h("button", { class: "btn", onclick: () => fechar(false) }, "Cancelar"), bOk)));

    raiz.append(veu);
    document.addEventListener("keydown", tecla, true);
    desenharFiltros();
    recarregar();
  });
}
