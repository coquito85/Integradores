// Pagina "Minha conta": licenca/versao (RegrasService) e aparencia (temas do UiConfig).
import { chamar } from "../bridge.js";
import { app, onApp, emitApp } from "../estado.js";
import { h, trocar } from "../util.js";
import { icone } from "../icones.js";
import { toast, falhou } from "../ui.js";

const fmtValidade = (iso) => {
  if (!iso) return "—";
  const [a, m, d] = iso.split("-");
  return `${d}/${m}/${a}`;
};

export default {
  id: "conta",

  montar(el) {
    let aba = "licenca";
    const corpo = h("div", { class: "pagina-corpo" });
    el.append(
      h("header", { class: "pagina-topo" },
        h("div", null, h("h1", null, "Conta"), h("p", { class: "sub" }, "Licença, versão e aparência do aplicativo.")),
        h("div", { class: "acoes" }, h("button", { class: "btn", onclick: atualizar }, icone("atualizar", 16), "Verificar agora"))),
      corpo);

    async function atualizar() {
      try {
        app.regras = await chamar("conta.obter");
        emitApp("regras", app.regras);
        toast("Licença e versão verificadas.", "ok", 2200);
      } catch (e) { falhou(e); }
    }

    function desenhar() {
      const r = app.regras;
      const dias = r.diasRestantes;

      const estat = (valor, rotulo, nota, cls = "", menor = false) =>
        h("div", { class: `card estat ${cls}` }, h("div", { class: `valor ${menor ? "menor" : ""}` }, valor), h("div", { class: "rotulo" }, rotulo), nota ? h("div", { class: "nota" }, nota) : null);

      const abas = [["licenca", "Licença", "escudo"], ["app", "Aplicativo", "info"], ["aparencia", "Aparência", "paleta"]];

      trocar(corpo,
        h("div", { class: "estatisticas" },
          estat(r.versaoAtual, "Versão instalada", r.versaoUltima ? `última: ${r.versaoUltima}` : ""),
          estat(fmtValidade(r.validade), "Licença válida até", "", !r.licencaValida ? "perigo" : "", true),
          estat(dias ?? "—", "Dias restantes", dias != null && dias >= 0 ? "contando hoje" : "", dias != null && dias <= 7 ? "aviso" : ""),
          estat(r.licencaValida ? "Ativa" : "Inválida", "Situação", "", r.licencaValida ? "" : "perigo", true)),
        h("div", { class: "abas", role: "tablist" }, abas.map(([id, rot, ic]) =>
          h("button", { class: "aba", role: "tab", "aria-selected": aba === id ? "true" : "false", onclick: () => { aba = id; desenhar(); } }, icone(ic, 16), rot))),
        aba === "licenca" ? abaLicenca(r) : aba === "app" ? abaApp(r) : abaAparencia());
    }

    function abaLicenca(r) {
      const item = (k, v) => h("div", { class: "item" }, h("div", { class: "k" }, k), h("div", { class: "v" }, v || "—"));
      const msgs = [
        r.mensagemBloqueio && ["perigo", r.mensagemBloqueio],
        r.mensagemAviso && ["aviso", r.mensagemAviso],
        r.mensagemVersaoNova && ["info", r.mensagemVersaoNova],
      ].filter(Boolean);

      return h("div", { class: "card card-pad" },
        h("div", { class: "titulo-secao" }, icone("escudo", 14), "Dados da licença"),
        h("div", { class: "conta-grade" },
          item("Titular", r.titular), item("Validade", fmtValidade(r.validade)),
          item("Versão instalada", r.versaoAtual), item("Última versão", r.versaoUltima)),
        msgs.length ? h("div", { class: "mensagens" }, msgs.map(([t, m]) => h("div", { class: `mensagem ${t}` }, m))) : null,
        r.versaoNovaDisponivel && r.urlDownload
          ? h("div", { class: "rodape-acoes" }, h("button", { class: "btn primario", onclick: () => chamar("sistema.abrirUrl", { url: r.urlDownload }).catch(falhou) }, icone("externo", 16), "Abrir página de download"))
          : null);
    }

    function abaApp(r) {
      const item = (k, v) => h("div", { class: "item" }, h("div", { class: "k" }, k), h("div", { class: "v" }, v));
      return h("div", { class: "card card-pad" },
        h("div", { class: "titulo-secao" }, icone("info", 14), "Aplicativo"),
        h("div", { class: "conta-grade" },
          item("Produto", "Orion Automator"), item("Versão", r.versaoAtual),
          item("Interface", "WebView2 (HTML/CSS/JS)"), item("Formato de fluxo", ".uax (XML)")),
        h("div", { class: "mensagens" }, h("div", { class: "mensagem" }, "A interface fica em wwwroot\\ ao lado do executável. Para ajustar o visual sem recompilar, edite esses arquivos ou aponte a variável de ambiente ORION_WWWROOT para a pasta do código-fonte.")));
    }

    function abaAparencia() {
      const t = app.tema;
      const amostra = (id) => ["fundo", "superficie", "primaria", "texto"];  // cores reais so do tema ativo; demais mostram o nome
      return h("div", { class: "card card-pad" },
        h("div", { class: "titulo-secao" }, icone("paleta", 14), "Tema"),
        h("div", { class: "temas" }, t.temas.map((x) =>
          h("button", { class: "tema-card", "aria-pressed": x.ativo ? "true" : "false", onclick: () => trocarTema(x.id) },
            x.ativo
              ? h("div", { class: "amostra" }, ["--fundo", "--superficie-alt", "--borda", "--primaria", "--texto"].map((v) => h("i", { style: { background: `var(${v})` } })))
              : h("div", { class: "amostra" }, h("i", { style: { background: "var(--superficie-alt)" } })),
            h("div", { class: "nome" }, x.nome, x.ativo ? h("span", { class: "selo ok" }, "ativo") : null)))),
        t.erro ? h("div", { class: "mensagens" }, h("div", { class: "mensagem aviso" }, "O tema foi carregado com avisos:\n" + t.erro)) : null,
        h("div", { class: "rodape-acoes" },
          h("button", { class: "btn", onclick: () => chamar("tema.recarregar").catch(falhou) }, icone("atualizar", 16), "Recarregar temas"),
          h("button", { class: "btn", onclick: criarPersonalizado }, icone("copiar", 16), "Criar tema personalizado"),
          h("button", { class: "btn fantasma", onclick: () => chamar("tema.abrirPasta").catch(falhou) }, icone("pasta", 16), "Abrir pasta de temas")));
    }

    async function trocarTema(id) {
      try { await chamar("tema.definir", { id }); } catch (e) { falhou(e); }   // o C# responde com o evento tema.alterado
    }

    async function criarPersonalizado() {
      try {
        const { caminho } = await chamar("tema.criarPersonalizado", { id: app.tema.id });
        toast(`Tema criado:\n${caminho}\n\nEdite o arquivo e use "Recarregar temas".`, "ok", 8000);
        await chamar("tema.recarregar");
      } catch (e) { falhou(e); }
    }

    const sair = [onApp("regras", desenhar), onApp("tema", desenhar)];
    desenhar();
    return () => sair.forEach((f) => f());
  },
};
