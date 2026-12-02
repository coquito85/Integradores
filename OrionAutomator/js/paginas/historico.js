// Pagina "Histórico": ultima execucao de cada fluxo conhecido (dados do AgendamentoStore).
import { chamar, ouvir } from "../bridge.js";
import { h, trocar, fmtDataHora, fmtDuracao, paraData } from "../util.js";
import { icone } from "../icones.js";
import { falhou } from "../ui.js";
import { app } from "../estado.js";

export default {
  id: "historico",

  montar(el) {
    const corpo = h("div", { class: "pagina-corpo" });
    const subtitulo = h("p", { class: "sub" }, "Última execução e resultado de cada fluxo.");
    el.append(
      h("header", { class: "pagina-topo" },
        h("div", null, h("h1", null, "Histórico"), subtitulo),
        h("div", { class: "acoes" }, h("button", { class: "btn", onclick: carregar }, icone("atualizar", 16), "Atualizar"))),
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
            h("td", null, f.existe ? h("button", { class: "btn pequeno fantasma", onclick: () => abrir(f) }, "Abrir") : null));
        }))));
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
