// Pagina "Fluxos": recentes + agendamento (substitui o antigo frmGerenciadorFluxos).
import { chamar, ouvir } from "../bridge.js";
import { app, permitido, onApp } from "../estado.js";
import { h, trocar, fmtData, fmtHora, fmtDataHora, fmtDuracao, paraData } from "../util.js";
import { icone } from "../icones.js";
import { tipoDe } from "../editor/modelo.js";
import { toast, falhou, confirmar, menu } from "../ui.js";
import { armarPip, desarmarPip } from "../pip.js";

// ── Textos das linhas do cartao (porta de TextoAgenda/TextoUltima do WinForms) ──
function textoAgenda(a) {
    let t = `Ordem: ${a.ordem}`;
    const exec = paraData(a.dataExecucao);
    if (a.agendado && exec) {
        t += `  ·  Agendado: ${fmtData(exec)} ${fmtHora(exec)}`;
        const fim = paraData(a.dataFim);
        if (fim) t += ` → ${fmtHora(fim)}`;
        const ult = paraData(a.ultimoInicio);
        if (ult && ult >= exec) t += "  (processado)";
    }
    return t;
}

function textoUltima(a) {
    const ign = paraData(a.ignoradoEm), ult = paraData(a.ultimoInicio);
    if (ign && (!ult || ign > ult))
        return { texto: `Ignorado em ${fmtDataHora(a.ignoradoEm, false)} (horário passou sem executar)`, erro: true };
    if (ult)
        return { texto: `Última execução: ${fmtDataHora(a.ultimoInicio)}  ·  ${fmtDuracao(a.duracaoSegundos)}  ·  ${a.ultimoStatus}`, erro: a.ultimoErro };
    return { texto: "Nunca executado", erro: false };
}
export { textoAgenda, textoUltima };

export default {
    id: "fluxos",

    montar(el) {
        let lista = [];
        let selecionado = null;      // caminho
        const limpar = [];

        const perm = (f) => permitido(f);
        const botaoPerm = (f, props, ...filhos) => {
            const p = perm(f);
            return h("button", { ...props, disabled: !p.ok, title: p.ok ? props.title || "" : p.motivo }, ...filhos);
        };

        // ── Topo ───────────────────────────────────────────────────────────────
        const topo = h("header", { class: "pagina-topo" },
            h("div", null,
                h("h1", null, "Fluxos"),
                h("p", { class: "sub" }, "Seus fluxos de automação, execução e agendamento.")),
            h("div", { class: "acoes" },
                botaoPerm("Chat", { class: "btn fantasma", onclick: assistente }, icone("robo", 17), "Assistente"),
                botaoPerm("AbrirArquivo", { class: "btn", onclick: abrirArquivo }, icone("pasta", 17), "Abrir arquivo"),
                botaoPerm("NovoFluxo", { class: "btn primario", onclick: novo }, icone("mais", 17), "Novo fluxo")));

        const colunaLista = h("section", { class: "fluxos-lista", "aria-label": "Fluxos recentes" });
        const conteudoAgenda = h("div", { class: "agenda-conteudo" });
        const setaAgenda = (dir) => h("span", { class: "agenda-seta", dataset: { dir } }, icone("chevron", 15));
        const botaoRecolherAgenda = h("button", {
            class: "agenda-recolher", type: "button", title: "Recolher Agendamento", "aria-label": "Recolher Agendamento",
            onclick: () => alternarAgenda(true),
        }, setaAgenda("dir"));
        const faixaAgenda = h("button", {
            class: "agenda-faixa", type: "button", title: "Expandir Agendamento", "aria-label": "Expandir Agendamento",
            onclick: () => alternarAgenda(false),
        }, setaAgenda("esq"), h("span", { class: "agenda-faixa-texto" }, "Agendamento"));
        const colunaAgenda = h("aside", { class: "agenda", "aria-label": "Agendamento" }, conteudoAgenda, faixaAgenda);
        const corpo = h("div", { class: "fluxos" }, colunaLista, colunaAgenda);

        el.append(topo, corpo);

        const lerRecAgenda = () => { try { return localStorage.getItem("orion.rec.agenda") === "1"; } catch { return false; } };
        function alternarAgenda(recolher, gravar = true) {
            corpo.classList.toggle("rec-agenda", recolher);
            if (gravar) { try { localStorage.setItem("orion.rec.agenda", recolher ? "1" : "0"); } catch { /* sem storage */ } }
        }
        function topoAgenda() {
            return h("div", { class: "agenda-topo" }, h("h2", null, icone("calendario", 18), "Agendamento"), botaoRecolherAgenda);
        }
        alternarAgenda(lerRecAgenda(), false);

        // ── Lista ──────────────────────────────────────────────────────────────
        async function carregar(manterSelecao = true) {
            try { lista = await chamar("fluxos.recentes"); } catch (e) { falhou(e); lista = []; }
            if (!manterSelecao || !lista.some((f) => f.caminho === selecionado)) selecionado = null;
            desenharLista();
            desenharAgenda();
            document.dispatchEvent(new CustomEvent("orion:recentes", { detail: lista.length }));
        }

        function desenharLista() {
            const itens = lista.length
                ? lista.map(cartao)
                : [h("div", { class: "vazio card" }, icone("fluxo", 40), h("b", null, "Nenhum fluxo recente"),
                    h("span", null, "Crie um novo fluxo ou abra um arquivo .uax para começar."))];

            trocar(colunaLista,
                h("div", { class: "fluxos-lista-topo" }, h("h2", null, "Recentes"), h("span", null, `${lista.length} fluxo(s)`)),
                ...itens);
        }

        function cartao(f) {
            const sel = f.caminho === selecionado;
            let meta1, meta2;
            if (!f.existe) meta1 = h("div", { class: "meta erro" }, "(arquivo não encontrado)");
            else if (f.agenda) {
                const u = textoUltima(f.agenda);
                meta1 = h("div", { class: "meta" }, textoAgenda(f.agenda));
                meta2 = h("div", { class: `meta ${u.erro ? "erro" : ""}` }, u.texto);
            } else meta1 = h("div", { class: "meta fraco" }, "Sem agendamento");

            const metaUso = f.existe && f.ultimoUso
                ? h("div", { class: "meta fraco", title: f.usoRegistrado ? "Último uso registrado pelo Orion" : "Data de modificação do arquivo (ainda não foi aberto pelo Orion)" },
                    `${f.usoRegistrado ? "Usado em" : "Modificado em"} ${fmtDataHora(f.ultimoUso, false)}`)
                : null;

            return h("div", {
                class: `fluxo-card ${f.existe ? "" : "ausente"}`, role: "option", tabindex: 0, "aria-selected": sel ? "true" : "false",
                onclick: () => selecionar(f.caminho),
                ondblclick: () => executar(f),
                oncontextmenu: (e) => { e.preventDefault(); selecionar(f.caminho); menuDe(e.clientX, e.clientY, f); },
                onkeydown: (e) => {
                    if (e.key === "Enter") { e.preventDefault(); abrirNoEditor(f); }
                    else if (e.key === "Delete") { e.preventDefault(); remover(f); }
                    else if (e.key === " ") { e.preventDefault(); selecionar(f.caminho); }
                },
            },
                h("div", { class: "fluxo-icone" }, icone("fluxo", 20)),
                h("div", { class: "fluxo-info" },
                    h("div", { class: "nome-linha" },
                        h("div", { class: "nome", title: f.nome }, f.nome),
                        h("span", { class: `selo tipo ${tipoDe(f).id}`, title: tipoDe(f).descricao }, icone(tipoDe(f).icone, 12), tipoDe(f).curto)),
                    h("div", { class: "pasta", title: f.pasta }, h("bdi", null, f.pasta)),
                    metaUso, meta1, meta2),
                botaoEditar(f));
        }

        function botaoEditar(f) {
            const p = perm("AbrirNoEditor");
            const ok = f.existe && p.ok;
            const parar = (e) => e.stopPropagation();
            return h("button", {
                class: "btn pequeno fluxo-editar", disabled: !ok,
                title: !f.existe ? "Arquivo não encontrado" : p.ok ? "Abrir no editor" : p.motivo,
                "aria-label": `Abrir ${f.nome} no editor`,
                onclick: (e) => { parar(e); abrirNoEditor(f); },
                ondblclick: parar,
                onkeydown: parar,
            }, icone("editor", 16), "Editar");
        }

        function selecionar(caminho) {
            if (selecionado === caminho) return;
            selecionado = caminho;
            desenharLista();
            desenharAgenda();
        }

        function menuDe(x, y, f) {
            const p = (n) => perm(n);
            menu(x, y, [
                { texto: "Executar", icone: "play", desabilitado: !f.existe || !p("AbrirRecente").ok, dica: p("AbrirRecente").motivo, aoClicar: () => executar(f) },
                { texto: "Abrir no editor", icone: "editor", desabilitado: !f.existe || !p("AbrirNoEditor").ok, dica: p("AbrirNoEditor").motivo, aoClicar: () => abrirNoEditor(f) },
                { texto: "Executar em Picture in Picture", icone: "externo", desabilitado: !f.existe || !p("Pip").ok, dica: p("Pip").motivo, aoClicar: () => pip(f) },
                "-",
                { texto: "Remover da lista", icone: "lixeira", perigo: true, desabilitado: !p("Remover").ok, dica: p("Remover").motivo, aoClicar: () => remover(f) },
            ]);
        }

        // ── Acoes ──────────────────────────────────────────────────────────────
        async function novo() {
            try { await app.editor.novo({ perguntar: true }); } catch (e) { falhou(e); }   // o editor pergunta o tipo e chama "fluxos.novo"
        }

        async function abrirArquivo() {
            try {
                const { caminho } = await chamar("fluxos.escolher");
                if (!caminho) return;
                const fluxo = await chamar("fluxos.abrir", { caminho, intencao: "AbrirArquivo" });
                await app.editor.abrir(fluxo);
            } catch (e) { falhou(e); }
        }

        async function abrirNoEditor(f) {
            if (!f.existe) return toast("Arquivo não encontrado:\n" + f.caminho, "aviso");
            try {
                const fluxo = await chamar("fluxos.abrir", { caminho: f.caminho, intencao: "AbrirNoEditor" });
                await app.editor.abrir(fluxo);
            } catch (e) { falhou(e); }
        }

        async function executar(f) {
            if (!f.existe) return toast("Arquivo não encontrado:\n" + f.caminho, "aviso");
            const assistida = tipoDe(f).id === "assistida";
            const ok = await confirmar({
                titulo: `Executar "${f.nome}"?`,
                mensagem: assistida
                    ? "Fluxo assistido (RPA): o Orion vai assumir o mouse e o teclado para executar este fluxo. Deixe a tela de destino visível. Para interromper, use Parar (Shift+F5) no editor."
                    : "Fluxo não assistido: ele será executado sozinho, sem interação do usuário. Para interromper, use Parar (Shift+F5) no editor.",
                ok: "Executar",
            });
            if (!ok) return;
            try {
                const fluxo = await chamar("fluxos.abrir", { caminho: f.caminho, intencao: "AbrirRecente" });
                await app.editor.abrir(fluxo, { executar: true });
            } catch (e) { falhou(e); }
        }

        async function pip(f) {
            if (!f.existe) return toast("Arquivo não encontrado:\n" + f.caminho, "aviso");
            const ok = await confirmar({
                titulo: `Executar "${f.nome}" em Picture in Picture?`,
                mensagem: "O Orion vai assumir o mouse e o teclado para executar este fluxo. A janela encolhe para um painel pequeno, sempre visível no canto da tela, com o andamento, Pausar e Parar. Ao terminar, ela volta ao tamanho normal. Para interromper, use Parar no painel ou Esc / F7.",
                ok: "Executar",
            });
            if (!ok) return;
            try {
                const fluxo = await chamar("fluxos.abrir", { caminho: f.caminho, intencao: "Pip" });
                armarPip(f.nome);
                await app.editor.abrir(fluxo, { executar: true });
            } catch (e) { desarmarPip(); falhou(e); }
        }

        async function assistente() {
            try { const r = await chamar("chat.abrir"); toast(r.mensagem, "info"); } catch (e) { falhou(e); }
        }

        async function remover(f) {
            try {
                await chamar("fluxos.remover", { caminho: f.caminho });
                if (selecionado === f.caminho) selecionado = null;
                await carregar();
            } catch (e) { falhou(e); }
        }

        // ── Painel de agendamento ──────────────────────────────────────────────
        let tokenAgenda = 0;

        async function desenharAgenda() {
            const f = lista.find((x) => x.caminho === selecionado);
            const meu = ++tokenAgenda;

            if (!f) {
                trocar(conteudoAgenda,
                    topoAgenda(),
                    h("div", { class: "vazio" }, icone("calendario", 34), h("span", null, "Selecione um fluxo para agendar.")));
                return;
            }

            let dados;
            try { dados = await chamar("fluxos.agenda.obter", { caminho: f.caminho }); }
            catch (e) { return falhou(e); }
            if (meu !== tokenAgenda) return;   // outra selecao chegou antes

            const p = perm("Agendar");
            const data = h("input", { class: "entrada", type: "date", value: dados.data, disabled: !p.ok });
            const ini = h("input", { class: "entrada", type: "time", step: "1", value: dados.horaIni, disabled: !p.ok });
            const fim = h("input", { class: "entrada", type: "time", step: "1", value: dados.horaFim, disabled: !p.ok });
            const chk = h("input", { type: "checkbox", checked: dados.agendado, disabled: !p.ok });
            // sem "Agendado" ligado, data e horas ficam travadas (so voltam a editar com o interruptor ligado)
            const travarCampos = () => { data.disabled = ini.disabled = fim.disabled = !p.ok || !chk.checked; };
            chk.addEventListener("change", travarCampos);
            travarCampos();

            const salvar = async () => {
                try {
                    await chamar("fluxos.agenda.salvar", { caminho: f.caminho, data: data.value, horaIni: ini.value, horaFim: fim.value, agendado: chk.checked });
                    toast(chk.checked ? `Agendamento salvo.\nInício: ${fmtData(new Date(`${data.value}T${ini.value}`))} ${ini.value}` : "Agendamento salvo (desativado).", "ok");
                    await carregar();
                } catch (e) { falhou(e); }
            };

            trocar(conteudoAgenda,
                topoAgenda(),
                h("div", { class: "alvo", title: f.caminho }, f.nome),
                h("div", { class: `selo tipo ${tipoDe(f).id}`, title: tipoDe(f).descricao }, icone(tipoDe(f).icone, 12), tipoDe(f).rotulo),
                tipoDe(f).id === "assistida"
                    ? h("div", { class: "dica-tipo" }, "Fluxo assistido: o usuário precisa estar presente no horário agendado.")
                    : null,
                h("div", { class: "campo" }, h("label", null, "Data"), data),
                h("div", { class: "linha2" },
                    h("div", { class: "campo" }, h("label", null, "Hora inicial"), ini),
                    h("div", { class: "campo" }, h("label", null, "Hora final"), fim)),
                h("label", { class: "interruptor" }, chk, h("span", { class: "trilho" }), "Agendado"),
                h("button", { class: "btn primario", disabled: !p.ok, title: p.ok ? "" : p.motivo, onclick: salvar }, icone("salvar", 16), "Salvar agendamento"),
                !p.ok ? h("div", { class: "mensagem perigo" }, "Agendamento bloqueado.\n" + p.motivo) : null,
                h("div", null, h("div", { class: "titulo-secao" }, icone("relogio", 14), "Última execução"), caixaHistorico(dados.historico)));
        }

        function caixaHistorico(a) {
            if (!a || !a.ultimoInicio) {
                return h("div", { class: "historico-box" }, "Nunca executado.",
                    a?.ignoradoEm ? h("div", { class: "detalhe" }, `Ignorado: ${fmtDataHora(a.ignoradoEm)}\n(o horário passou sem executar)`) : null);
            }
            const linha = (k, v, cls = "") => h("div", { class: "linha" }, h("span", null, k), h("b", { class: cls }, v));
            return h("div", { class: "historico-box" },
                linha("Início", fmtDataHora(a.ultimoInicio)),
                linha("Fim", fmtDataHora(a.ultimoFim)),
                linha("Duração", fmtDuracao(a.duracaoSegundos)),
                linha("Resultado", a.ultimoStatus, a.ultimoErro ? "erro" : "ok"),
                a.ultimoDetalhe ? h("div", { class: "detalhe" }, a.ultimoDetalhe) : null,
                a.ignoradoEm ? h("div", { class: "detalhe" }, `Ignorado: ${fmtDataHora(a.ignoradoEm)}\n(o horário passou sem executar)`) : null);
        }

        // ── Reatividade ────────────────────────────────────────────────────────
        limpar.push(ouvir("agenda.atualizada", () => carregar()));
        limpar.push(onApp("regras", () => { /* permissoes mudaram: redesenha topo e painel */ montarTopoNovo(); desenharAgenda(); }));

        function montarTopoNovo() {
            const novoTopo = h("div", { class: "acoes" },
                botaoPerm("Chat", { class: "btn fantasma", onclick: assistente }, icone("robo", 17), "Assistente"),
                botaoPerm("AbrirArquivo", { class: "btn", onclick: abrirArquivo }, icone("pasta", 17), "Abrir arquivo"),
                botaoPerm("NovoFluxo", { class: "btn primario", onclick: novo }, icone("mais", 17), "Novo fluxo"));
            topo.querySelector(".acoes").replaceWith(novoTopo);
        }

        carregar(false);

        return () => limpar.forEach((f) => f());
    },
};