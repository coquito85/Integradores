// Painel direito do editor: propriedades do no selecionado, geradas a partir do catalogo (Acoes.xml).
import { h } from "../util.js";
import { icone } from "../icones.js";
import { chamar } from "../bridge.js";
import { falhou, toast, menu } from "../ui.js";
import { valor, definirValor, validar, tituloNo, paresCaptura, MAX_DESCRICAO, lerReferencia, montarReferencia, referenciasDe } from "./modelo.js";

// ── Grupos (acordeao) ───────────────────────────────────────────────────────────
// "1 - Geral" e "Geral" sao a MESMA secao: compara-se pelo nome sem o prefixo numerico e sem acentos.
const semAcento = (t) => t.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();
const baseDe = (cat) => semAcento(cat.replace(/^\s*\d+\s*-\s*/, "").trim());
const numeroDe = (cat) => { const m = /^\s*(\d+)\s*-/.exec(cat); return m ? parseInt(m[1], 10) : null; };
// como no NodePropertyAccordion do WinForms: so "Resolucao" nasce recolhida; categorias sem numero (catalogo novo) nascem abertas
const ABERTAS = new Set(["geral", "acao/posicao", "saida"]);
const abertos = new Map();   // base -> aberto? (lembra a escolha ao trocar de no)
const estaAberto = (base, numerada) => abertos.get(base) ?? (!numerada || ABERTAS.has(base));

/** Junta as propriedades por secao (mesclando variantes do nome), ordena e poe a Descricao logo apos o Nome do Card. */
function agrupar(props) {
    const mapa = new Map();
    props.forEach((p, i) => {
        const cat = (p.categoria || "Geral").trim();
        const base = baseDe(cat), num = numeroDe(cat);
        let g = mapa.get(base);
        if (!g) mapa.set(base, g = { base, nome: cat, num, ordem: i, props: [] });
        else if (g.num == null && num != null) { g.nome = cat; g.num = num; }   // prefere o nome numerado ("1 - Geral")
        g.props.push(p);
    });
    const grupos = [...mapa.values()];
    for (const g of grupos) {
        const ti = g.props.findIndex((p) => p.nome.toLowerCase() === "titulo" || semAcento(p.rotulo) === "nome do card");
        const di = g.props.findIndex((p) => p.nome.toLowerCase() === "descricao");
        if (ti >= 0 && di >= 0 && di !== ti + 1) { const [d] = g.props.splice(di, 1); g.props.splice(g.props.findIndex((p) => p.nome.toLowerCase() === "titulo" || semAcento(p.rotulo) === "nome do card") + 1, 0, d); }
    }
    return grupos.sort((a, b) => (a.num ?? 1000 + a.ordem) - (b.num ?? 1000 + b.ordem));
}

/**
 * Pre-visualizacao de um campo "arquivo" de imagem (filtro que comeca com "Imagens"). Pede os bytes ao C#
 * (canal "sistema.lerImagem" → data URI), porque a pagina so enxerga a pasta wwwroot. Sem o canal, mostra um aviso.
 */
function previa(getCaminho) {
    const img = h("img", { class: "prop-previa-img", alt: "", hidden: true });
    const vazio = h("span", { class: "prop-previa-vazio" }, "Sem imagem");
    let seq = 0, t = 0;
    const atualizar = async () => {
        const meu = ++seq, c = (getCaminho() || "").trim();
        img.hidden = true; vazio.hidden = false;
        if (!c) { vazio.textContent = "Sem imagem"; return; }
        if (c.includes("{{")) { vazio.textContent = "Caminho dinâmico (variável)"; return; }
        try {
            const r = await chamar("sistema.lerImagem", { caminho: c });
            if (meu !== seq) return;
            if (r?.dados) { img.src = r.dados; img.hidden = false; vazio.hidden = true; }
            else vazio.textContent = "Imagem não encontrada";
        } catch { if (meu === seq) vazio.textContent = "Pré-visualização indisponível"; }
    };
    const el = h("div", { class: "campo prop-previa-wrap" }, h("label", null, "Pré-visualização"), h("div", { class: "prop-previa" }, img, vazio));
    setTimeout(atualizar, 0);
    return { el, atualizar, agendar() { clearTimeout(t); t = setTimeout(atualizar, 350); } };
}

export function criarPropriedades({ catalogo, aoAlterar, somenteLeitura, escolherCard, buscarCard, numeroCard }) {
    const corpo = h("div", { class: "ed-painel-corpo" });
    const acoes = h("div", { class: "prop-acoes oculto" });
    const rodape = h("div", { class: "ed-rodape-prop" }, "Selecione um nó para editar.");
    const raiz = h("div", { class: "ed-painel" }, h("div", { class: "ed-painel-titulo" }, "Propriedades"), corpo, acoes, rodape);

    let no = null;

    function campo(p, def) {
        const ro = somenteLeitura();
        const atual = valor(no, p.nome, p.padrao);
        const erro = h("div", { class: "prop-erro oculto" });
        const checar = (ctl) => {
            const m = validar(p, valor(no, p.nome));
            ctl?.classList?.toggle("invalida", !!m);
            erro.textContent = m; erro.classList.toggle("oculto", !m);
        };
        const gravar = (v, ctl) => { definirValor(no, p.nome, v); checar(ctl); aoAlterar(no); };
        const descrever = () => { rodape.textContent = p.descricao || p.rotulo; };
        let ctl, extra = null, prev = null;

        // valor DINAMICO: aponta para uma propriedade de outro card (resolvida na execucao)
        const ref = p.tipo === "bool" || p.tipo === "lista" ? null : lerReferencia(atual);
        if (ref) {
            const origem = buscarCard?.(ref.id), n = origem && numeroCard?.(ref.id);
            const texto = origem ? `↪ ${tituloNo(catalogo().buscar(origem.acao), origem)}${n ? ` (#${n})` : ""} · ${ref.prop}` : "↪ card não encontrado";
            ctl = h("input", {
                class: `entrada referencia ${origem ? "" : "invalida"}`, type: "text", readOnly: true, value: texto,
                title: "Valor dinâmico: na execução é lido do card de origem."
            });
            extra = h("button", {
                class: "btn", disabled: ro, title: "Desvincular: volta a um valor fixo (o atual do card de origem).", onclick: () => {
                    gravar(origem ? valor(origem, ref.prop) : p.padrao ?? "", null); mostrar(no);
                }
            }, icone("x", 16));
            return h("div", { class: "prop-campo", onmouseenter: descrever },
                h("div", { class: "campo" }, h("label", null, p.rotulo), h("div", { class: "linha-campo" }, ctl, extra)));
        }

        if (p.tipo === "bool") {
            const chk = h("input", {
                type: "checkbox", checked: atual.toLowerCase() === "true", disabled: ro,
                onchange: (e) => gravar(e.target.checked ? "True" : "False", null)
            });
            return h("div", { class: "prop-campo", onmouseenter: descrever },
                h("label", { class: "interruptor" }, chk, h("span", { class: "trilho" }), p.rotulo));
        }

        if (p.tipo === "lista") {
            ctl = h("select", { class: "entrada", disabled: ro, onchange: (e) => gravar(e.target.value, ctl) },
                p.opcoes.map((o) => h("option", { value: o, selected: o.toLowerCase() === atual.toLowerCase() }, o)));
        } else if (p.tipo === "textoLongo") {
            ctl = h("textarea", { class: "entrada", value: atual, disabled: ro, oninput: (e) => gravar(e.target.value, ctl) });
        } else {
            ctl = h("input", {
                class: "entrada", type: "text", value: atual, disabled: ro, spellcheck: false,
                maxLength: p.nome.toLowerCase() === "descricao" ? MAX_DESCRICAO : undefined,
                inputMode: p.tipo === "int" ? "numeric" : p.tipo === "numero" ? "decimal" : "text",
                oninput: (e) => gravar(e.target.value, ctl)
            });
            if (p.tipo === "arquivo") {
                if (/^imagens/i.test(p.filtro || "")) { prev = previa(() => ctl.value); ctl.addEventListener("input", () => prev.agendar()); }
                extra = h("button", {
                    class: "btn", disabled: ro, title: "Procurar arquivo…", onclick: async () => {
                        try {
                            const r = await chamar("sistema.escolherArquivo", { titulo: p.rotulo, filtro: p.filtro });
                            if (r.caminho) { ctl.value = r.caminho; gravar(r.caminho, ctl); prev?.atualizar(); }
                        } catch (e) { falhou(e); }
                    }
                }, icone("pasta", 16));
            }
        }
        ctl.addEventListener("focus", descrever);
        const dicaVar = {
            posvar: ["nome da variável, sem chaves (ex.: posBotao)", "Digite só o nome (sem {{ }}). A variável precisa conter a posição no formato X,Y."],
            variavel: ["nome da variável, sem chaves (ex.: cliente)", "Só o nome, sem {{ }}. Para ler o valor em outros cards, escreva {{nome}} nos campos de texto."],
            textovar: ["nome da variável, sem chaves (ex.: nomeCliente)", "Digite só o nome (sem {{ }}). O valor da variável será digitado no lugar do campo Texto."]
        }[p.nome.toLowerCase()];
        if (dicaVar && ctl.tagName === "INPUT") {   // o motor ja envolve o nome em {{ }}: digitar so o nome
            ctl.placeholder = dicaVar[0];
            ctl.title = dicaVar[1];
        }
        checar(ctl);

        // "Descricao do card": limite de 20 caracteres com contador
        let contador = null;
        if (p.nome.toLowerCase() === "descricao") {
            contador = h("span", { class: "contador" }, `${atual.length}/${MAX_DESCRICAO}`);
            ctl.addEventListener("input", () => { contador.textContent = `${ctl.value.length}/${MAX_DESCRICAO}`; });
        }

        return h("div", { class: "prop-campo", onmouseenter: descrever },
            h("div", { class: "campo" },
                h("label", { class: p.obrigatorio ? "prop-obrig" : "" }, p.rotulo, contador),
                extra ? h("div", { class: "linha-campo" }, ctl, extra) : ctl,
                prev?.el,
                erro));
    }

    /** "Capturar posicao": o C# minimiza a janela, espera o clique do usuario e devolve {x,y} (ou {cancelado:true}). */
    async function capturar(par) {
        try {
            const r = await chamar("captura.posicao");
            if (!r || r.cancelado) return;
            definirValor(no, par.x, String(r.x));
            definirValor(no, par.y, String(r.y));
            aoAlterar(no);
            mostrar(no);
            toast(`Posição capturada: X ${r.x}, Y ${r.y}`, "ok", 2600);
        } catch (e) { falhou(e); }
    }

    /** "Posicao de outro card": clique no card de origem e os valores X/Y dele sao copiados para este. */
    async function usarDeOutro(par) {
        const alvoNo = no;
        try {
            const r = await escolherCard?.({ excluirId: alvoNo.id, aviso: "⌖ Clique no card cuja posição será usada aqui (Esc cancela)." });
            if (!r || no !== alvoNo) return;
            const origem = r.no, pares = paresCaptura(catalogo().buscar(origem.acao));
            const nome = tituloNo(catalogo().buscar(origem.acao), origem);
            const copiar = (p) => {   // VINCULA (nao copia numeros): na execucao o valor vem do card de origem
                if (referenciasDe(origem).some((r) => r.id === alvoNo.id)) return toast(`“${nome}” já usa a posição deste card: o vínculo seria circular.`, "aviso");
                definirValor(alvoNo, par.x, montarReferencia(origem.id, p.x)); definirValor(alvoNo, par.y, montarReferencia(origem.id, p.y));
                aoAlterar(alvoNo); mostrar(alvoNo);
                toast(`Posição vinculada a “${nome}”: é lida dele na execução.`, "ok", 3200);
            };
            if (!pares.length) return toast(`O card “${nome}” não tem posição (X/Y).`, "aviso");
            if (pares.length === 1) return copiar(pares[0]);
            menu(r.x, r.y, [   // card de origem com mais de uma posicao (ex.: origem e destino): escolhe qual
                { cabecalho: `Qual posição de “${nome}”?` },
                ...pares.map((p) => ({ texto: `${rotuloPar(p)}  (X ${valor(origem, p.x)}, Y ${valor(origem, p.y)})`, aoClicar: () => copiar(p) })),
            ]);
        } catch (e) { falhou(e); }
    }
    const rotuloPar = (par) => par.rotulo.replace(/^Capturar /, "").replace(/^./, (c) => c.toUpperCase());

    function desenharAcoes(def) {
        acoes.replaceChildren();
        const pares = def ? paresCaptura(def) : [];
        acoes.classList.toggle("oculto", !pares.length);
        for (const par of pares)
            acoes.append(
                h("button", {
                    class: "btn primario", disabled: somenteLeitura(), onclick: () => capturar(par),
                    title: "Minimiza o Orion; clique no ponto desejado da tela (Esc cancela)."
                }, icone("alvo", 16), par.rotulo),
                h("button", {
                    class: "btn", disabled: somenteLeitura(), onclick: () => usarDeOutro(par),
                    title: "Vincula X/Y à posição de outro card (clique nele no canvas): o valor é lido dele na execução."
                }, icone("trocar", 16), `${rotuloPar(par)} de outro card`));
    }

    function mostrar(n) {
        no = n;
        corpo.replaceChildren();
        desenharAcoes(null);
        if (!no) {
            corpo.append(h("div", { class: "prop-vazio" }, "Nenhum nó selecionado.\nClique em um nó do fluxo para editar suas propriedades."));
            rodape.textContent = "Selecione um nó para editar.";
            return;
        }
        const cat = catalogo();
        const def = cat.buscar(no.acao);
        if (!def) { corpo.append(h("div", { class: "prop-vazio" }, `Ação '${no.acao}' não existe no catálogo.`)); return; }

        corpo.append(h("div", { class: "prop-cab-no", style: { "--cor": def.cor } },
            h("span", { class: "ic" }, def.icone), h("div", null, h("b", null, tituloNo(def, no)), h("span", null, def.descricao || def.rotulo))));

        // agrupa por secao (mesclando "Geral" e "1 - Geral"); cada secao expande/recolhe e lembra o estado
        for (const g of agrupar(def.propriedades)) {
            const aberto = estaAberto(g.base, g.num != null);
            const cab = h("button", { class: "prop-grupo-cab", type: "button", "aria-expanded": String(aberto) },
                icone("chevron", 14), h("span", null, g.nome));
            const grupo = h("section", { class: `prop-grupo ${aberto ? "" : "fechado"}`, style: { "--cor": def.cor } },
                cab, h("div", { class: "prop-grupo-corpo" }, g.props.map((p) => campo(p, def))));
            cab.addEventListener("click", () => {
                const fechar = !grupo.classList.contains("fechado");
                grupo.classList.toggle("fechado", fechar);
                cab.setAttribute("aria-expanded", String(!fechar));
                abertos.set(g.base, !fechar);
            });
            corpo.append(grupo);
        }

        desenharAcoes(def);
        rodape.textContent = def.descricao || def.rotulo;
    }

    /** "Propriedades" do menu de contexto: leva o foco ao primeiro campo do painel. */
    function focar() {
        corpo.scrollTop = 0;
        corpo.querySelector("input:not([type=checkbox]), select, textarea")?.focus();
    }

    mostrar(null);
    return { el: raiz, mostrar, focar };
}