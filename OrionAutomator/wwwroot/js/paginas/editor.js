// Pagina "Editor": designer de fluxos (substitui frmDesignerFluxos + CanvasFluxo + PainelAcoes + PainelPropriedades).
// A instancia vive o tempo todo (so e escondida ao trocar de pagina): navegar nao perde o fluxo aberto nem a execucao.
import { chamar, ouvir } from "../bridge.js";
import { app, permitido, onApp, catalogoDe } from "../estado.js";
import { h, limitar, uuid, debounce } from "../util.js";
import { icone } from "../icones.js";
import { toast, falhou, confirmar, menu, escolherTipoFluxo } from "../ui.js";
import { Canvas, temAreaTransf } from "../editor/canvas.js";
import { criarCatalogo } from "../editor/catalogo.js";
import { criarPropriedades } from "../editor/propriedades.js";
import { Historico } from "../editor/desfazer.js";
import { gerarCodigo, tokenizarLinha } from "../editor/codigo.js";
import { armarPip, desarmarPip } from "../pip.js";
import { criarNosGravados } from "../editor/gravador.js";
import { TIPOS_FLUXO, tipoDe, novoFluxo, normalizar, serializar, numerarNos, totalConexoes, problemas, tituloNo, ehInicio, ehIgnorado, temPausa, ramoPara, RAMOS } from "../editor/modelo.js";

const pref = (k, p) => { try { return Number(localStorage.getItem("orion." + k)) || p; } catch { return p; } };
const gravarPref = (k, v) => { try { localStorage.setItem("orion." + k, String(Math.round(v))); } catch { /* sem storage */ } };

export default {
    id: "editor",
    persistente: true,

    montar(el) {
        // Abas: cada aba e um fluxo aberto com seu proprio estado (alteracoes, pan/zoom, selecao, cores de execucao).
        // "fluxo" sempre aponta para o fluxo da aba ativa; o resto do arquivo trabalha so com ele.
        const abas = [];
        let ativa = null;      // aba ativa
        let abaExec = null;    // aba que iniciou a execucao em andamento
        let fluxo = null;
        let exec = { emExecucao: false, pausado: false };
        let zoomAtual = 1;

        const ro = () => exec.emExecucao;
        const cat = () => catalogoDe(fluxo?.tipo);   // catalogo do tipo do fluxo da aba ativa

        // ── Barra de ferramentas ───────────────────────────────────────────────
        const btn = (ic, rotulo, aoClicar, extra = {}) =>
            h("button", { class: `btn ${extra.classe ?? ""} pequeno`, title: extra.dica ?? rotulo, onclick: aoClicar, "aria-label": rotulo },
                icone(ic, 16), extra.soIcone ? null : rotulo);

        const nome = h("input", {
            class: "ed-nome", value: "", spellcheck: false, "aria-label": "Nome do fluxo", placeholder: "Nome do fluxo",
            oninput: (e) => { if (fluxo) { fluxo.nome = e.target.value; registrar("nome"); marcarSujo(); } }
        });
        const abasEl = h("div", { class: "ed-abas", role: "tablist", "aria-label": "Fluxos abertos" });
        const marcaSujo = h("span", { class: "ed-sujo oculto", title: "Alterações não salvas" }, "●");

        const bNovo = btn("mais", "Novo", () => novo(), { dica: "Novo fluxo em nova aba" });
        const bAbrir = btn("pasta", "Abrir", () => escolherEAbrir(), { dica: "Abrir fluxo (Ctrl+O)" });
        const bSalvar = btn("salvar", "Salvar", () => salvar(false), { dica: "Salvar (Ctrl+S)" });
        const bSalvarComo = btn("salvarComo", "", () => salvar(true), { soIcone: true, dica: "Salvar como… (Ctrl+Shift+S)" });
        const bExec = btn("play", "Executar", () => executar(), { classe: "primario", dica: "Executar (F5)" });
        const bPausa = btn("pausa", "Pausar", () => alternarPausa(), { dica: "Pausar / Retomar (F6)" });
        const bParar = btn("parar", "Parar", () => chamar("execucao.parar").catch(falhou), { classe: "perigo", dica: "Parar (Shift+F5)" });
        const bPip = btn("externo", "PIP", () => executarEmPip(), { dica: "Executar em Picture in Picture: janela pequena, sempre visível, com andamento, Pausar e Parar" });
        const bGravar = btn("gravar", "Gravar", () => iniciarGravacao(), { dica: "Gravar mouse e teclado e transformar em cards (F8 para parar)" });
        const bDesfazer = btn("desfazer", "", () => desfazer(), { soIcone: true, dica: "Desfazer (Ctrl+Z)" });
        const bRefazer = btn("refazer", "", () => refazer(), { soIcone: true, dica: "Refazer (Ctrl+Y)" });
        const bOrg = btn("organizar", "Organizar", () => canvas.organizar(), { dica: "Organizar na vertical" });
        const bAjustar = btn("ajustar", "", () => canvas.ajustarVista(), { soIcone: true, dica: "Ajustar à tela" });
        const bMenos = btn("zoomMenos", "", () => canvas.zoomMenos(), { soIcone: true, dica: "Diminuir zoom" });
        const bMais = btn("zoomMais", "", () => canvas.zoomMais(), { soIcone: true, dica: "Aumentar zoom" });
        const lblZoom = h("button", { class: "ed-zoom btn fantasma pequeno", title: "Zoom 100%", onclick: () => canvas.zoom100() }, "100%");

        // Tipo do fluxo: so informativo. Nao da para trocar aqui (cada tipo tem catalogo e plataforma de execucao proprios).
        const bTipo = h("span", { class: "selo tipo ed-tipo" });

        const barra = h("div", { class: "ed-barra", role: "toolbar", "aria-label": "Ferramentas do editor" },
            nome, marcaSujo, bTipo, h("span", { class: "sep" }),
            bNovo, bAbrir, bSalvar, bSalvarComo, h("span", { class: "sep" }),
            bExec, bPausa, bParar, bPip, bGravar, h("span", { class: "sep" }),
            bDesfazer, bRefazer, h("span", { class: "sep" }),
            bOrg, h("span", { class: "ed-espaco" }), bAjustar, bMenos, lblZoom, bMais);

        let gravando = false;
        async function iniciarGravacao() {
            const ponte = window.chrome?.webview?.hostObjects?.orionGravador;
            if (!ponte) return toast("O gravador só funciona no aplicativo.");
            if (!fluxo) return toast("Abra ou crie um fluxo antes de gravar.");
            if (ro()) return toast("Aguarde o fim da execução para gravar.");
            if (gravando) return;
            gravando = true;
            const aba = ativa;
            const ouvinte = (ev) => {
                if (ev.data?.tipo !== "orionGravador") return;
                window.chrome.webview.removeEventListener("message", ouvinte);
                gravando = false;
                const r = ev.data.resultado;
                if (r?.erro) return toast(r.erro);
                if (aba !== ativa || !fluxo) return toast("A aba mudou durante a gravação; nada foi adicionado.");
                aplicarGravacao(r?.acoes ?? []);
            };
            window.chrome.webview.addEventListener("message", ouvinte);
            try { await ponte.Iniciar(); }
            catch (e) { window.chrome.webview.removeEventListener("message", ouvinte); gravando = false; falhou(e); }
        }

        function aplicarGravacao(acoes) {
            if (!acoes.length) return toast("Nada foi gravado.");
            const { criados, ignorados } = criarNosGravados(acoes, fluxo, cat());
            if (ignorados.length) log(`⊘ Sem ação no catálogo para: ${ignorados.join(", ")}.`, "aviso");
            if (!criados.length) return;
            canvas.selecionar(criados.at(-1).id);
            canvas.render();
            canvas.mostrarNo(criados.at(-1));
            registrar();
            marcarSujo();
            atualizarStatus();
            toast(`${criados.length} cards gravados.`);
        }

        // ── Paineis ────────────────────────────────────────────────────────────
        const catalogo = criarCatalogo({ catalogo: cat, aoAdicionar: (def) => canvas.adicionar(def) });
        const props = criarPropriedades({
            catalogo: cat, somenteLeitura: ro,
            aoAlterar: (no) => { canvas.atualizarNo(no); registrar(no.id); marcarSujo(); },
            escolherCard: (opc) => canvas.escolherNo(opc),
            buscarCard: (id) => fluxo?.nos.find((n) => n.id === id),
            numeroCard: (id) => canvas.numeros.get(id),
        });

        const areaCanvas = h("div", { class: "canvas", "aria-label": "Canvas do fluxo" });
        const canvas = new Canvas(areaCanvas, {
            catalogo: cat, fluxo: () => fluxo, somenteLeitura: ro,
            aoSelecionar: (no) => props.mostrar(no),
            aoAlterar: () => { registrar(); marcarSujo(); atualizarStatus(); },
            aoAviso: (m) => log(m, "aviso"),
            aoMenu: (no, x, y) => menuContexto(no, x, y),
            aoMenuAresta: (de, para, x, y) => menuAresta(de, para, x, y),
            aoVista: (z) => { zoomAtual = z; lblZoom.textContent = Math.round(z * 100) + "%"; },
        });

        const dica = h("div", { class: "dica" }, h("div", null, icone("fluxo", 44), h("b", null, "Nenhum fluxo aberto"),
            h("span", null, "Crie um novo fluxo ou abra um arquivo .uax."),
            h("div", { style: { display: "flex", gap: "10px", pointerEvents: "auto" } },
                h("button", { class: "btn primario", onclick: () => novo() }, icone("mais", 16), "Novo fluxo"),
                h("button", { class: "btn", onclick: () => escolherEAbrir() }, icone("pasta", 16), "Abrir arquivo"))));
        areaCanvas.append(dica);

        // Tela de "em desenvolvimento": cobre o editor quando o fluxo e do tipo Automação inteligente (ainda nao definido).
        const emDev = h("div", { class: "em-dev oculto" }, h("div", null,
            h("span", { class: "em-dev-icone" }, icone("faiscas", 40)),
            h("b", null, "Automação inteligente"),
            h("span", { class: "em-dev-selo" }, "Em desenvolvimento"),
            h("p", null, "Este tipo de automação ainda está sendo construído e ficará disponível em uma próxima versão."),
            h("button", { class: "btn", onclick: () => app.navegar?.("fluxos") }, icone("fluxo", 16), "Voltar para Fluxos")));
        areaCanvas.append(emDev);

        const logCorpo = h("div", { class: "ed-log-corpo", role: "log", "aria-live": "off" });
        const codCorpo = h("div", { class: "ed-cod-corpo", "aria-label": "Código C# gerado do fluxo" });
        const codContagem = h("span", { class: "ed-cod-contagem" }, "");
        let abaPainel = "log", codSujo = true, codTexto = "";

        const abaLog = h("button", { class: "ed-ptab ed-titulo-texto ativa", type: "button", role: "tab", "aria-selected": "true", onclick: () => trocarAbaPainel("log") }, "Registro de execução");
        const abaCod = h("button", { class: "ed-ptab", type: "button", role: "tab", "aria-selected": "false", onclick: () => trocarAbaPainel("codigo") }, "</> Código C#");
        const acoesLog = h("span", { class: "ed-titulo-acoes" },
            h("button", { class: "ed-limpar ac-log", type: "button", onclick: () => logCorpo.replaceChildren() }, "Limpar"),
            codContagem,
            h("button", { class: "ed-acao ac-cod", type: "button", title: "Copiar o código", onclick: () => copiarCodigo() }, icone("copiar", 14), "Copiar"),
            h("button", { class: "ed-acao ac-cod", type: "button", title: "Gerar o código de novo", onclick: () => desenharCodigo() }, icone("atualizar", 14), "Atualizar"));
        const painelLog = h("div", { class: "ed-log", dataset: { aba: "log" } },
            h("div", { class: "ed-painel-titulo" }, h("div", { class: "ed-ptabs", role: "tablist", "aria-label": "Painel inferior" }, abaLog, abaCod), acoesLog),
            logCorpo, codCorpo);

        // ── Código C# (gerado a partir do fluxo da aba ativa; realce de sintaxe + números de linha) ──
        function desenharCodigo() {
            codSujo = false;
            if (!fluxo) { codTexto = ""; codCorpo.replaceChildren(h("div", { class: "ed-cod-vazio" }, "Abra um fluxo para ver o código C#.")); codContagem.textContent = ""; return; }
            codTexto = gerarCodigo(fluxo, cat());
            const linhas = codTexto.split("\n"), frag = document.createDocumentFragment();
            linhas.forEach((ln, i) => frag.append(h("div", { class: "cod-lin" },
                h("span", { class: "cod-n" }, String(i + 1)),
                h("span", { class: "cod-t" }, ...tokenizarLinha(ln).map(([c, t]) => (c ? h("span", { class: c }, t) : t))))));
            const topo = codCorpo.scrollTop;
            codCorpo.replaceChildren(frag);
            codCorpo.scrollTop = topo;
            codContagem.textContent = `${linhas.length} linhas geradas`;
        }
        const pedirCodigo = debounce(() => {
            if (abaPainel === "codigo" && !raiz.classList.contains("rec-log")) desenharCodigo(); else codSujo = true;
        }, 250);

        function trocarAbaPainel(qual) {
            abaPainel = qual;
            painelLog.dataset.aba = qual;
            abaLog.classList.toggle("ativa", qual === "log"); abaLog.setAttribute("aria-selected", String(qual === "log"));
            abaCod.classList.toggle("ativa", qual === "codigo"); abaCod.setAttribute("aria-selected", String(qual === "codigo"));
            if (qual === "codigo" && (codSujo || !codCorpo.childElementCount)) desenharCodigo();
            if (qual === "log") logCorpo.scrollTop = logCorpo.scrollHeight;
        }

        async function copiarCodigo() {
            if (!codTexto) return;
            let ok = false;
            try { await navigator.clipboard.writeText(codTexto); ok = true; } catch { /* WebView2 pode negar: usa o plano B */ }
            if (!ok) {
                const t = h("textarea", { value: codTexto, style: { position: "fixed", opacity: "0", pointerEvents: "none" } });
                document.body.append(t); t.select();
                try { ok = document.execCommand("copy"); } catch { ok = false; }
                t.remove();
            }
            ok ? toast("Código C# copiado.", "ok", 1800) : toast("Não foi possível copiar. Selecione o texto e use Ctrl+C.", "aviso");
        }

        const divV1 = h("div", { class: "divisor v", role: "separator", "aria-orientation": "vertical", dataset: { div: "catalogo" } });
        const divV2 = h("div", { class: "divisor v", role: "separator", "aria-orientation": "vertical", dataset: { div: "props" } });
        const divH = h("div", { class: "divisor h", role: "separator", "aria-orientation": "horizontal", dataset: { div: "log" } });

        const centro = h("div", { class: "ed-centro" }, abasEl, areaCanvas, divH, painelLog);
        const corpo = h("div", { class: "ed-corpo" }, catalogo.el, divV1, centro, divV2, props.el);

        const stEstado = h("span", { class: "estado" }, "● Pronto");
        const stNos = h("span", null, "");
        const stArquivo = h("span", { class: "direita" }, "");
        const status = h("div", { class: "ed-status" }, stEstado, stNos, stArquivo);

        const raiz = h("div", { class: "pagina editor" }, barra, corpo, status);
        el.append(raiz);

        // ── Divisores redimensionaveis (tamanhos lembrados) ─────────────────────
        raiz.style.setProperty("--larg-catalogo", pref("catalogo", 250) + "px");
        raiz.style.setProperty("--larg-props", pref("props", 300) + "px");
        raiz.style.setProperty("--alt-log", pref("log", 170) + "px");

        function divisor(el, var_, chave, eixo, min, max, inverter) {
            el.addEventListener("pointerdown", (e) => {
                e.preventDefault(); el.setPointerCapture(e.pointerId); el.classList.add("ativo");
                const ini = eixo === "x" ? e.clientX : e.clientY;
                const v0 = parseFloat(getComputedStyle(raiz).getPropertyValue(var_));
                const mover = (m) => {
                    const d = (eixo === "x" ? m.clientX : m.clientY) - ini;
                    raiz.style.setProperty(var_, limitar(v0 + (inverter ? -d : d), min, max) + "px");
                };
                const fim = () => {
                    el.removeEventListener("pointermove", mover); el.removeEventListener("pointerup", fim);
                    el.classList.remove("ativo"); gravarPref(chave, parseFloat(getComputedStyle(raiz).getPropertyValue(var_)));
                };
                el.addEventListener("pointermove", mover); el.addEventListener("pointerup", fim);
            });
        }
        divisor(divV1, "--larg-catalogo", "catalogo", "x", 180, 420, false);
        divisor(divV2, "--larg-props", "props", "x", 240, 520, true);
        divisor(divH, "--alt-log", "log", "y", 70, 420, true);

        // ── Paineis recolhiveis (Acoes, Propriedades, Registro): estado lembrado entre execucoes ──
        const lerRec = (k) => { try { return localStorage.getItem("orion.rec." + k) === "1"; } catch { return false; } };
        const gravarRec = (k, v) => { try { localStorage.setItem("orion.rec." + k, v ? "1" : "0"); } catch { /* sem storage */ } };
        const seta = (dir) => h("span", { class: "ed-seta", dataset: { dir } }, icone("chevron", 15));

        const PAINEIS = {
            catalogo: { rotulo: "Ações", classe: "rec-catalogo", recolhe: "esq", expande: "dir", painel: catalogo.el },
            props: { rotulo: "Propriedades", classe: "rec-props", recolhe: "dir", expande: "esq", painel: props.el },
            log: { rotulo: "Registro de execução", classe: "rec-log", recolhe: "baixo", expande: "cima", painel: painelLog },
        };

        function atualizarPainel(chave, recolhido) {
            const p = PAINEIS[chave];
            const texto = `${recolhido ? "Expandir" : "Recolher"} ${p.rotulo}`;
            p.botao.title = texto;
            p.botao.setAttribute("aria-label", texto);
            p.botao.setAttribute("aria-expanded", String(!recolhido));
            p.botao.replaceChildren(seta(recolhido ? p.expande : p.recolhe));
            if (p.faixa) { p.faixa.title = `Expandir ${p.rotulo}`; p.faixa.setAttribute("aria-label", `Expandir ${p.rotulo}`); }
        }

        function alternarPainel(chave, recolher, gravar = true) {
            const p = PAINEIS[chave];
            const novo = recolher ?? !raiz.classList.contains(p.classe);
            raiz.classList.toggle(p.classe, novo);
            atualizarPainel(chave, novo);
            if (gravar) gravarRec(chave, novo);
            if (chave === "log" && !novo) {
                painelLog.classList.remove("tem-erro"); logCorpo.scrollTop = logCorpo.scrollHeight;
                if (abaPainel === "codigo" && codSujo) desenharCodigo();
            }
        }

        for (const [chave, p] of Object.entries(PAINEIS)) {
            p.painel.dataset.painel = chave;
            p.botao = h("button", { class: "ed-recolher", type: "button", onclick: (e) => { e.stopPropagation(); alternarPainel(chave); } });
            const titulo = p.painel.querySelector(".ed-painel-titulo");

            if (chave === "log") {
                acoesLog.append(p.botao);
                titulo.addEventListener("click", () => { if (raiz.classList.contains(p.classe)) alternarPainel(chave, false); });
            } else {
                titulo.append(p.botao);
                p.faixa = h("button", { class: "ed-faixa", type: "button", onclick: () => alternarPainel(chave, false) },
                    seta(p.expande), h("span", { class: "ed-faixa-texto" }, p.rotulo));
                p.painel.append(p.faixa);
            }
            alternarPainel(chave, lerRec(chave), false);
        }

        // ── Log ────────────────────────────────────────────────────────────────
        function log(texto, tipo, hora = new Date().toTimeString().slice(0, 8)) {
            if (!tipo) tipo = /❌|erro|falh/i.test(texto) ? "erro" : /✓|✔|conclu/i.test(texto) ? "ok" : /⊘|⛔|interromp|cancel/i.test(texto) ? "aviso" : /▶/.test(texto) ? "exec" : "";
            const perto = logCorpo.scrollTop + logCorpo.clientHeight >= logCorpo.scrollHeight - 24;
            logCorpo.append(h("div", { class: `log-linha ${tipo}` }, h("time", null, hora), texto));
            if (tipo === "erro" && raiz.classList.contains("rec-log")) painelLog.classList.add("tem-erro");
            while (logCorpo.childElementCount > 1500) logCorpo.firstElementChild.remove();
            if (perto) logCorpo.scrollTop = logCorpo.scrollHeight;
        }

        // ── Estado ─────────────────────────────────────────────────────────────
        const algumaSuja = () => abas.some((t) => t.sujo);
        /** A janela (C#) e o menu lateral precisam saber se QUALQUER aba tem alteracoes nao salvas. */
        function notificarSujo() {
            chamar("sistema.sujo", { sujo: algumaSuja() }).catch(() => { });
            document.dispatchEvent(new CustomEvent("orion:editor-sujo", { detail: algumaSuja() }));
        }

        function marcarSujo(v = true) {
            if (!ativa) return;
            ativa.sujo = v;
            marcaSujo.classList.toggle("oculto", !v);
            desenharAbas();
            notificarSujo();
            pedirCodigo();
        }

        // ── Desfazer / refazer (historico por aba) ─────────────────────────────
        const registrar = (chave = null) => { if (ativa?.hist && fluxo) ativa.hist.registrar(fluxo, chave); };

        function aplicarHistorico(acao) {
            if (!ativa?.hist || !fluxo || ro()) return;
            const selAntes = [...canvas.multi];
            if (!ativa.hist[acao](fluxo)) return;

            const ainda = selAntes.filter((id) => fluxo.nos.some((n) => n.id === id));
            canvas.render();
            if (ainda.length) canvas.selecionarVarios(ainda); else canvas.selecionar(null);
            props.mostrar(ainda.length === 1 ? fluxo.nos.find((n) => n.id === ainda[0]) : null);
            nome.value = fluxo.nome;
            marcarSujo();
            atualizarStatus();
        }
        const desfazer = () => aplicarHistorico("desfazer");
        const refazer = () => aplicarHistorico("refazer");

        // ── Abas ───────────────────────────────────────────────────────────────
        function desenharAbas() {
            abasEl.replaceChildren(
                ...abas.map((t) => h("div", {
                    class: `aba ${t === ativa ? "ativa" : ""} ${t === abaExec && exec.emExecucao ? "executando" : ""}`, role: "tab", "aria-selected": String(t === ativa),
                    title: t.fluxo.caminho ?? `${t.fluxo.nome} (não salvo)`,
                    onclick: () => ativarAba(t),
                    onauxclick: (e) => { if (e.button === 1) { e.preventDefault(); fechar(t); } },
                },
                    h("span", { class: "aba-nome" }, t.fluxo.nome || "(sem nome)"),
                    t.sujo ? h("span", { class: "aba-sujo", title: "Alterações não salvas" }, "●") : null,
                    h("button", {
                        class: "aba-fechar", type: "button", title: "Fechar (Ctrl+W)", "aria-label": `Fechar ${t.fluxo.nome}`,
                        onclick: (e) => { e.stopPropagation(); fechar(t); }
                    }, icone("x", 12)))),
                h("button", { class: "aba-nova", type: "button", title: "Novo fluxo em nova aba", "aria-label": "Novo fluxo", disabled: ro(), onclick: () => novo() }, icone("mais", 14)));
            abasEl.querySelector(".aba.ativa")?.scrollIntoView({ block: "nearest", inline: "nearest" });
        }

        /** Troca a aba mostrada (null = nenhuma aberta). Guarda o estado da que sai e restaura o da que entra. */
        function ativarAba(tab) {
            if (ativa && ativa !== tab) { ativa.vista = { ...canvas.vista }; ativa.estado = canvas.estado; ativa.sel = [...canvas.multi]; }
            ativa = tab;
            fluxo = tab?.fluxo ?? null;
            if (tab && !tab.hist) { tab.hist = new Historico(); tab.hist.iniciar(tab.fluxo); }
            catalogo.atualizar();   // cada tipo de fluxo tem o seu catalogo de acoes
            canvas.limparEstados();
            canvas.estado = tab?.estado ?? {};
            canvas.selecionar(null);
            canvas.render();
            props.mostrar(null);
            nome.value = fluxo?.nome ?? "";
            marcaSujo.classList.toggle("oculto", !tab?.sujo);
            if (tab?.vista) canvas.definirVista(tab.vista);
            else if (tab) requestAnimationFrame(() => canvas.ajustarVista());
            if (tab?.sel?.length) canvas.selecionarVarios(tab.sel);
            atualizarStatus();
            pedirCodigo();
        }

        function novaAba(f) {
            const tab = { id: uuid(), fluxo: f, sujo: false, vista: null, estado: {}, sel: [] };
            abas.push(tab);
            ativarAba(tab);
            app.navegar("editor");
            return tab;
        }

        async function fechar(tab) {
            if (abaExec === tab && exec.emExecucao) return toast("Este fluxo está em execução. Pare-o antes de fechar a aba.", "aviso");
            if (tab.sujo && !(await confirmar({ titulo: "Fechar fluxo?", mensagem: `O fluxo "${tab.fluxo.nome}" tem alterações não salvas. Deseja descartá-las?`, ok: "Descartar", perigo: true }))) return;
            const i = abas.indexOf(tab);
            if (i < 0) return;
            abas.splice(i, 1);
            if (abaExec === tab) abaExec = null;
            if (ativa === tab) { ativa = null; ativarAba(abas[Math.min(i, abas.length - 1)] ?? null); }
            else desenharAbas();
            notificarSujo();
        }

        function proximaAba(passo) {
            if (abas.length < 2 || !ativa) return;
            ativarAba(abas[(abas.indexOf(ativa) + passo + abas.length) % abas.length]);
        }

        /** Nome do arquivo sem pasta e sem extensao (C:\\Fluxos\\orion2.uax -> orion2). */
        const nomeDoArquivo = (caminho) => (caminho ?? "").split(/[\\/]/).pop().replace(/\.[^.]*$/, "");
        const mesmoCaminho = (a, b) => !!a && !!b && a.trim().toLowerCase() === b.trim().toLowerCase();
        const nomeLivre = (base) => {
            const usados = new Set(abas.map((t) => t.fluxo.nome));
            for (let n = 1; ; n++) { const c = n === 1 ? base : `${base} ${n}`; if (!usados.has(c)) return c; }
        };

        function atualizarStatus() {
            const temFluxo = !!fluxo;
            stNos.textContent = temFluxo ? `${fluxo.nos.length} nó(s) · ${totalConexoes(fluxo)} ligação(ões)` : "";
            stArquivo.textContent = fluxo?.caminho ?? (temFluxo ? "(não salvo)" : "");
            stArquivo.title = fluxo?.caminho ?? "";
            stEstado.className = "estado" + (exec.pausado ? " pausa" : exec.emExecucao ? " exec" : "");
            stEstado.textContent = exec.pausado ? "● Pausado" : exec.emExecucao ? "● Executando…" : "● Pronto";

            const nos = !exec.emExecucao;
            bNovo.disabled = bAbrir.disabled = !nos;
            bSalvar.disabled = bSalvarComo.disabled = !nos || !temFluxo;
            bExec.disabled = bPip.disabled = exec.emExecucao || !temFluxo;
            bPausa.disabled = bParar.disabled = !exec.emExecucao;
            bPausa.replaceChildren(icone(exec.pausado ? "play" : "pausa", 16), exec.pausado ? "Retomar" : "Pausar");
            bOrg.disabled = !nos || !temFluxo;
            bDesfazer.disabled = !nos || !ativa?.hist?.podeDesfazer;
            bRefazer.disabled = !nos || !ativa?.hist?.podeRefazer;
            nome.disabled = !nos || !temFluxo;
            bTipo.classList.toggle("oculto", !temFluxo);
            if (temFluxo) {
                const t = tipoDe(fluxo);
                bTipo.title = `Tipo do fluxo: ${t.rotulo}. ${t.descricao}`;
                bTipo.className = `selo tipo ed-tipo ${t.id}`;
                bTipo.replaceChildren(icone(t.icone, 14), h("span", { class: "rot" }, t.rotulo));
                bTipo.setAttribute("aria-label", `Tipo do fluxo: ${t.rotulo}`);
            }
            const emDesenv = temFluxo && !!tipoDe(fluxo).emDesenvolvimento;
            raiz.classList.toggle("em-desenvolvimento", emDesenv);
            emDev.classList.toggle("oculto", !emDesenv);
            if (emDesenv) {
                bSalvar.disabled = bSalvarComo.disabled = bExec.disabled = bPip.disabled = bOrg.disabled = true;
                bDesfazer.disabled = bRefazer.disabled = bMenos.disabled = bMais.disabled = bAjustar.disabled = lblZoom.disabled = true;
            }
            dica.classList.toggle("oculto", temFluxo);
            canvas.host.classList.toggle("sem-fluxo", !temFluxo);
            raiz.classList.toggle("sem-fluxo", !temFluxo);   // sem fluxo aberto: esconde o painel Ações
            desenharAbas();
        }

        // ── Abrir / novo / salvar ──────────────────────────────────────────────
        // perguntar = true (vindo da tela Fluxos): sempre pergunta o tipo.
        // Dentro do editor (Novo / aba +) com um fluxo aberto: a nova aba herda o tipo dele, sem perguntar.
        async function novo({ perguntar = false } = {}) {
            if (ro()) return;
            const tipo = (!perguntar && fluxo?.tipo) || await escolherTipoFluxo();
            if (!tipo) return;   // cancelou
            try { await chamar("fluxos.novo"); } catch (e) { return falhou(e); }
            novaAba(novoFluxo(catalogoDe(tipo), nomeLivre("Novo fluxo"), tipo));
        }

        /** Abre em uma aba nova (ou ativa a aba que ja tem esse arquivo). Uma aba "virgem" (novo e intacto) e reaproveitada. */
        async function abrir(dto, { executar: rodar = false } = {}) {
            if (ro()) return toast("Há uma execução em andamento. Pare-a antes de abrir outro fluxo.", "aviso");
            const existente = abas.find((t) => mesmoCaminho(t.fluxo.caminho, dto.caminho));
            if (existente) { ativarAba(existente); app.navegar("editor"); }
            else {
                // "naoAssistida" (nome antigo) era RPA sem usuario na frente: so vira Automacao de TI se todos os cards existirem nesse catalogo
                if (dto.tipo === "naoAssistida") dto.tipo = dto.nos.every((n) => catalogoDe("automacaoTI").buscar(n.acao)) ? "automacaoTI" : "assistida";
                const f = normalizar(dto, catalogoDe(tipoDe(dto).id));
                f.nome = nomeDoArquivo(f.caminho) || f.nome || "Novo fluxo";   // a aba mostra o nome do arquivo aberto
                const virgem = ativa && !ativa.sujo && !ativa.fluxo.caminho && ativa.fluxo.nos.length <= 1;
                if (virgem) { ativa.fluxo = f; ativa.hist = null; ativa.vista = null; ativa.estado = {}; ativa.sel = []; const t = ativa; ativa = null; ativarAba(t); app.navegar("editor"); }
                else novaAba(f);
            }
            if (rodar) executar();
        }

        async function escolherEAbrir() {
            if (ro()) return;
            try {
                const { caminho } = await chamar("fluxos.escolher");
                if (!caminho) return;
                const dto = await chamar("fluxos.abrir", { caminho, intencao: "AbrirArquivo" });
                await abrir(dto);
            } catch (e) { falhou(e); }
        }

        async function salvar(como) {
            if (!fluxo || ro()) return false;
            try {
                const r = await chamar("fluxos.salvar", { fluxo: serializar(fluxo), caminho: fluxo.caminho, salvarComo: !!como });
                if (!r.caminho) return false;   // cancelou o dialogo
                const arquivoNovo = !mesmoCaminho(fluxo.caminho, r.caminho);
                fluxo.caminho = r.caminho;
                if (arquivoNovo) { fluxo.nome = nomeDoArquivo(r.caminho) || fluxo.nome; nome.value = fluxo.nome; }   // salvou como: o nome acompanha o arquivo
                marcarSujo(false);   // (redesenha a aba: o titulo mostra o caminho)
                atualizarStatus();
                toast("Fluxo salvo.", "ok", 2200);
                return true;
            } catch (e) { falhou(e); return false; }
        }

        // ── Execucao ───────────────────────────────────────────────────────────
        /** inicioId = "Executar a partir daqui" (null = desde o Inicio). */
        async function executar(inicioId = null) {
            if (!fluxo || exec.emExecucao) return false;

            const desde = inicioId ? fluxo.nos.find((n) => n.id === inicioId) ?? null : null;
            const lista = problemas(fluxo, cat(), desde);
            if (lista.length) {
                log(`❌ O fluxo tem ${lista.length} problema(s) e não foi executado:`, "erro");
                for (const p of lista) log(`   • ${p.no && canvas.numeros.get(p.no.id) ? `#${canvas.numeros.get(p.no.id)} ` : ""}${p.titulo}: ${p.mensagem}`, "erro");   // "#n" = número do selo do card
                if (lista[0].no) { canvas.selecionar(lista[0].no.id); canvas.mostrarNo(lista[0].no); }
                toast("Corrija as propriedades destacadas antes de executar.", "aviso");
                return false;
            }

            canvas.limparEstados();
            log(`Tipo: ${tipoDe(fluxo).rotulo}`, "");
            abaExec = ativa;
            // O motor usa o MESMO número do selo nos registros ("▶ #14 Tecla Especial", "❌ Erro (card #14 ...)"); vai só na execução, nunca no arquivo salvo.
            const dto = serializar(fluxo), numeros = numerarNos(fluxo, cat());
            for (const n of dto.nos) { const num = numeros.get(n.id); if (num) n.valores._numero = String(num); }
            try { await chamar("execucao.iniciar", { fluxo: dto, inicioId }); return true; }
            catch (e) { falhou(e); return false; }
        }

        /** Botao PIP da barra: "arma" o painel pequeno (pip.js) e executa o fluxo da aba atual. */
        async function executarEmPip() {
            if (!fluxo || exec.emExecucao) return;
            try {
                const perm = await chamar("conta.permite", { funcionalidade: "Pip" });   // o C# e quem decide a licenca
                if (!perm.ok) return toast(perm.motivo || "Recurso indisponível na sua licença.", "aviso");
            } catch (e) { return falhou(e); }

            armarPip(fluxo.nome);
            if (!(await executar())) desarmarPip();   // nao iniciou (problemas no fluxo/erro): nao deixa armado
        }

        // ── Menu de clique direito no cartao ───────────────────────────────────
        function menuContexto(no, x, y) {
            const colarNoPonto = { texto: "Colar", icone: "colar", atalho: "Ctrl+V", desabilitado: ro() || !temAreaTransf(), aoClicar: () => canvas.colar({ x, y }) };
            if (!no) return menu(x, y, [colarNoPonto]);   // clique no fundo: so Colar, no ponto clicado

            const colar = { ...colarNoPonto, aoClicar: () => canvas.colar() };   // pelo cartao: ao lado da selecao
            const travado = ro();
            const grupo = canvas.multi.size > 1 && canvas.multi.has(no.id);

            if (grupo) {   // varios cartoes selecionados: duplicar/copiar/excluir levam o grupo todo (ligacoes entre eles incluidas)
                const semInicio = [...canvas.multi].some((id) => { const n = fluxo.nos.find((x) => x.id === id); return n && !ehInicio(cat(), n); });
                return menu(x, y, [
                    { cabecalho: `${canvas.multi.size} cards selecionados` },
                    { texto: "Duplicar", icone: "duplicar", desabilitado: travado || !semInicio, aoClicar: () => canvas.duplicar(no) },
                    { texto: "Copiar", icone: "copiar", atalho: "Ctrl+C", desabilitado: !semInicio, aoClicar: () => canvas.copiar(no) },
                    colar,
                    "-",
                    { texto: "Excluir", icone: "lixeira", perigo: true, desabilitado: travado || !semInicio, aoClicar: () => canvas.excluirSelecao() },
                ]);
            }

            const def = cat().buscar(no.acao);
            const inicio = ehInicio(cat(), no);
            menu(x, y, [
                { cabecalho: tituloNo(def, no) },
                { texto: "Duplicar", icone: "duplicar", desabilitado: travado || inicio, aoClicar: () => canvas.duplicar(no) },
                { texto: ehIgnorado(no) ? "Reativar" : "Ignorar", icone: "ignorar", desabilitado: travado || inicio, dica: "Nó ignorado é pulado na execução.", aoClicar: () => canvas.alternarIgnorado(no) },
                { texto: (temPausa(no) ? "Remover ponto de pausa" : "Adicionar ponto de pausa") + " (F9)", icone: "ponto", desabilitado: travado || inicio, aoClicar: () => canvas.alternarPausa(no) },
                { texto: "Executar a partir daqui", icone: "play", desabilitado: travado || !fluxo, aoClicar: () => executar(no.id) },
                "-",
                { texto: "Propriedades", icone: "engrenagem", aoClicar: () => { alternarPainel("props", false); canvas.selecionar(no.id); props.focar(); } },
                "-",
                { texto: "Copiar", icone: "copiar", atalho: "Ctrl+C", desabilitado: inicio, aoClicar: () => canvas.copiar(no) },
                colar,
                "-",
                { texto: "Excluir", icone: "lixeira", perigo: true, desabilitado: travado || inicio, aoClicar: () => { canvas.selecionar(no.id); canvas.excluirSelecao(); } },
            ]);
        }

        // ── Menu de clique direito num laco (conexao entre dois cartoes) ────────
        function menuAresta(de, para, x, y) {
            const travado = ro();
            const nome = (n) => tituloNo(cat().buscar(n.acao), n);
            const idx = de.proximos.indexOf(para.id), varias = !de.ramos && de.proximos.length > 1;   // laço/condição: a porta decide, nao a ordem
            const porta = ramoPara(de, para.id);
            menu(x, y, [
                { cabecalho: `${nome(de)}${porta ? `  ${RAMOS[porta].icone}` : ""}  →  ${nome(para)}` },
                // varias saidas: a ordem em que cada uma executa pode ser trocada (o numero na bolinha da conexao)
                ...(varias ? [
                    { texto: "Mover para antes (executa mais cedo)", icone: "subir", desabilitado: travado || idx <= 0, aoClicar: () => canvas.moverOrdemAresta(de, para.id, -1) },
                    { texto: "Mover para depois (executa mais tarde)", icone: "descer", desabilitado: travado || idx >= de.proximos.length - 1, aoClicar: () => canvas.moverOrdemAresta(de, para.id, +1) },
                    "-",
                ] : []),
                { texto: "Mover para outro card", icone: "trocar", desabilitado: travado, aoClicar: () => canvas.iniciarReligacao(de, para.id) },
                "-",
                { texto: "Excluir conexão", icone: "lixeira", perigo: true, desabilitado: travado, aoClicar: () => canvas.excluirAresta(de, para.id) },
            ]);
        }

        async function alternarPausa() {
            try { await chamar(exec.pausado ? "execucao.retomar" : "execucao.pausar"); } catch (e) { falhou(e); }
        }

        const sair = [
            ouvir("execucao.log", (d) => log(d.mensagem, null, d.hora)),
            ouvir("execucao.no", (d) => {   // a execucao pode ser de outra aba que nao a mostrada: guarda o estado nela
                if (!abaExec || abaExec === ativa) canvas.setEstado(d.id, d.estado); else abaExec.estado[d.id] = d.estado;
            }),
            ouvir("execucao.estado", (d) => {
                const era = exec.emExecucao;
                exec = d;
                atualizarStatus();
                if (era && !d.emExecucao) props.mostrar(canvas.sel ? fluxo?.nos.find((n) => n.id === canvas.sel) : null);
                desenharAbas();
            }),
            // catalogo novo (troca de tema muda as cores das acoes): redesenha tudo
            onApp("catalogo", () => { catalogo.atualizar(); canvas.render(); pedirCodigo(); props.mostrar(fluxo?.nos.find((n) => n.id === canvas.sel) ?? null); }),
        ];

        // ── Atalhos (so com o editor visivel) ──────────────────────────────────
        document.addEventListener("keydown", (e) => {
            if (app.rotaAtual !== "editor" || document.querySelector(".veu")) return;
            const k = e.key.toLowerCase(), ctrl = e.ctrlKey || e.metaKey;
            const emCampo = !!e.target.closest?.("input, textarea, select");   // nesses campos Ctrl+Z e do proprio texto
            if (!emCampo && ctrl && k === "z") { e.preventDefault(); e.shiftKey ? refazer() : desfazer(); }
            else if (!emCampo && ctrl && k === "y") { e.preventDefault(); refazer(); }
            else if (ctrl && k === "s") { e.preventDefault(); salvar(e.shiftKey); }
            else if (ctrl && k === "o") { e.preventDefault(); escolherEAbrir(); }
            else if (ctrl && k === "w") { e.preventDefault(); if (ativa) fechar(ativa); }
            else if (ctrl && k === "tab") { e.preventDefault(); proximaAba(e.shiftKey ? -1 : 1); }
            else if (ctrl && k === "0") { e.preventDefault(); canvas.zoom100(); }
            else if (e.key === "F5") { e.preventDefault(); e.shiftKey ? chamar("execucao.parar").catch(falhou) : executar(); }
            else if (e.key === "F9") { e.preventDefault(); canvas.alternarPausa(); }
            else if (e.key === "F6") { e.preventDefault(); if (exec.emExecucao) alternarPausa(); }
        });

        // ── API publica para as outras paginas ─────────────────────────────────
        app.editor = { novo, abrir, get sujo() { return algumaSuja(); }, get emExecucao() { return exec.emExecucao; } };

        atualizarStatus();
        chamar("execucao.estado").then((d) => { exec = d; atualizarStatus(); }).catch(() => { });

        return () => sair.forEach((f) => f());
    },

    mostrar() { document.dispatchEvent(new Event("orion:editor-visivel")); },
};