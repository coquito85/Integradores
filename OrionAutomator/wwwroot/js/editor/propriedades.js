import { h } from "../util.js";
import { icone } from "../icones.js";
import { chamar, emWebView } from "../bridge.js";
import { abrirPreviaDados } from "./dados-previa.js";
import { falhou, toast, menu } from "../ui.js";
import { valor, definirValor, validar, tituloNo, paresCaptura, MAX_DESCRICAO, lerReferencia, montarReferencia, referenciasDe } from "./modelo.js";

const semAcento = (t) => t.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();
const baseDe = (cat) => semAcento(cat.replace(/^\s*\d+\s*-\s*/, "").trim());
const numeroDe = (cat) => { const m = /^\s*(\d+)\s*-/.exec(cat); return m ? parseInt(m[1], 10) : null; };
const ABERTAS = new Set(["geral", "acao/posicao", "saida"]);
const abertos = new Map();
const estaAberto = (base, numerada) => abertos.get(base) ?? (!numerada || ABERTAS.has(base));

function agrupar(props) {
    const mapa = new Map();
    props.forEach((p, i) => {
        const cat = (p.categoria || "Geral").trim();
        const base = baseDe(cat), num = numeroDe(cat);
        let g = mapa.get(base);
        if (!g) mapa.set(base, g = { base, nome: cat, num, ordem: i, props: [] });
        else if (g.num == null && num != null) { g.nome = cat; g.num = num; }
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

const MASCARAS = {
    data: {
        dica: "dd/mm/aaaa",
        formatar: (t) => { const d = t.replace(/\D/g, "").slice(0, 8); return d.length > 4 ? `${d.slice(0, 2)}/${d.slice(2, 4)}/${d.slice(4)}` : d.length > 2 ? `${d.slice(0, 2)}/${d.slice(2)}` : d; }
    },
    hora: {
        dica: "hh:mm",
        formatar: (t) => { const d = t.replace(/\D/g, "").slice(0, 4); return d.length > 2 ? `${d.slice(0, 2)}:${d.slice(2)}` : d; }
    }
};
const mascaraDe = (p) => MASCARAS[(p.mascara || "").toLowerCase()] ?? null;

function validarMascara(p, v) {
    const t = (v ?? "").trim();
    if (!t || t.includes("{{")) return "";
    const tipo = (p.mascara || "").toLowerCase();
    if (tipo === "data") {
        const m = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(t);
        const d = m && new Date(+m[3], +m[2] - 1, +m[1]);
        return d && d.getFullYear() === +m[3] && d.getMonth() === +m[2] - 1 && d.getDate() === +m[1]
            ? "" : `'${p.rotulo}' deve estar no formato dd/MM/aaaa (ex.: 07/12/2026).`;
    }
    if (tipo === "hora") {
        const m = /^(\d{1,2}):(\d{2})$/.exec(t);
        return m && +m[1] < 24 && +m[2] < 60 ? "" : `'${p.rotulo}' deve estar no formato HH:mm (ex.: 08:01).`;
    }
    return "";
}

const nomesHabilitar = (p) => (p.habilitarSe || "").split("|").map((x) => x.trim().toLowerCase()).filter(Boolean);

const ehCampoImagem = (p) => p.tipo === "arquivo" && p.nome.toLowerCase() === "imagem";

let capturaEmCurso = false;

function aguardarResultadoCaptura() {
    const web = window.chrome.webview;
    let ouvinte;
    const promessa = new Promise((resolve) => {
        ouvinte = (ev) => {
            if (ev.data?.tipo !== "orionCaptura") return;
            web.removeEventListener("message", ouvinte);
            resolve(ev.data.resultado);
        };
        web.addEventListener("message", ouvinte);
    });
    return { promessa, cancelar: () => web.removeEventListener("message", ouvinte) };
}

async function capturarImagem(comPonto = false) {
    const ponte = window.chrome?.webview?.hostObjects?.orionCaptura;
    if (!ponte) {
        if (emWebView) throw new Error("A captura de imagem não está registrada no C# (orionCaptura).");
        return { caminho: "C:\\Capturas\\template_exemplo.png", largura: 120, altura: 40, ...(comPonto ? { deslocX: -30, deslocY: 2 } : {}) };
    }

    if (capturaEmCurso) return { cancelado: true };
    capturaEmCurso = true;

    const espera = aguardarResultadoCaptura();
    try {
        await (comPonto ? ponte.IniciarComPonto() : ponte.Iniciar());
        const r = await espera.promessa;
        if (r?.erro) throw new Error(r.erro);
        return r;
    } catch (e) {
        espera.cancelar();
        throw e;
    } finally {
        capturaEmCurso = false;
    }
}

function previaImagem(caminho) {
    const caixa = h("div", { class: "previa-imagem" });
    const atualizar = (c) => {
        c = (c ?? "").trim();
        caixa.replaceChildren();
        if (!c || /\{\{/.test(c) || !emWebView) { caixa.append(h("span", null, c ? "Pré-visualização indisponível" : "Nenhuma imagem")); return; }
        const img = h("img", { alt: "Pré-visualização", src: `https://previa.orion/?p=${encodeURIComponent(c)}&t=${Date.now()}` });
        img.onerror = () => { caixa.replaceChildren(h("span", null, "Pré-visualização indisponível")); };
        caixa.append(img);
    };
    atualizar(caminho);
    return { el: caixa, atualizar };
}

export function criarPropriedades({ catalogo, aoAlterar, somenteLeitura, escolherCard, buscarCard, numeroCard }) {
    const corpo = h("div", { class: "ed-painel-corpo" });
    const acoes = h("div", { class: "prop-acoes oculto" });
    const rodape = h("div", { class: "ed-rodape-prop" }, "Selecione um nó para editar.");
    const raiz = h("div", { class: "ed-painel" }, h("div", { class: "ed-painel-titulo" }, "Propriedades"), corpo, acoes, rodape);

    let no = null;

    const ligado = (def, nome) => {
        const q = def?.propriedades?.find((x) => x.nome.toLowerCase() === nome);
        return String(valor(no, q?.nome ?? nome, q?.padrao ?? "")).toLowerCase() === "true";
    };
    const habilitada = (p, def) => { const ns = nomesHabilitar(p); return ns.length === 0 || ns.some((n) => ligado(def, n)); };
    const temDependentes = (p, def) => !!def?.propriedades?.some((q) => nomesHabilitar(q).includes(p.nome.toLowerCase()));

    function campo(p, def) {
        const hab = habilitada(p, def);
        const ro = somenteLeitura() || !hab || p.somenteLeitura === true || p.nome.toLowerCase() === "titulo";
        const esmaecer = (el) => { if (!hab) el.style.opacity = "0.55"; return el; };
        const mascara = mascaraDe(p);
        const atual = valor(no, p.nome, p.padrao);
        const erro = h("div", { class: "prop-erro oculto" });
        const checar = (ctl) => {
            const m = hab ? (validar(p, valor(no, p.nome)) || validarMascara(p, valor(no, p.nome))) : "";
            ctl?.classList?.toggle("invalida", !!m);
            erro.textContent = m; erro.classList.toggle("oculto", !m);
        };
        const gravar = (v, ctl) => { definirValor(no, p.nome, v); checar(ctl); aoAlterar(no); };
        const descrever = () => { rodape.textContent = p.descricao || p.rotulo; };
        let ctl, extra = null, previa = null;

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
            return esmaecer(h("div", { class: "prop-campo", onmouseenter: descrever },
                h("div", { class: "campo" }, h("label", null, p.rotulo), h("div", { class: "linha-campo" }, ctl, extra))));
        }

        if (p.tipo === "bool") {
            const chk = h("input", {
                type: "checkbox", checked: atual.toLowerCase() === "true", disabled: ro,
                onchange: (e) => {
                    gravar(e.target.checked ? "True" : "False", null);
                    if (temDependentes(p, def)) { const topo = corpo.scrollTop; mostrar(no); corpo.scrollTop = topo; }
                }
            });
            return esmaecer(h("div", { class: "prop-campo", onmouseenter: descrever },
                h("label", { class: "interruptor" }, chk, h("span", { class: "trilho" }), p.rotulo)));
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
                inputMode: p.tipo === "int" || mascara ? "numeric" : p.tipo === "numero" ? "decimal" : "text",
                oninput: (e) => {
                    if (mascara && !e.target.value.includes("{")) e.target.value = mascara.formatar(e.target.value);
                    gravar(e.target.value, ctl);
                }
            });
            if (mascara) ctl.placeholder = mascara.dica;
            if (p.tipo === "arquivo") {
                extra = h("button", {
                    class: "btn", disabled: ro, title: "Procurar arquivo…", onclick: async () => {
                        try {
                            const r = await chamar("sistema.escolherArquivo", { titulo: p.rotulo, filtro: p.filtro });
                            if (r.caminho) { ctl.value = r.caminho; gravar(r.caminho, ctl); previa?.atualizar(r.caminho); }
                        } catch (e) { falhou(e); }
                    }
                }, icone("pasta", 16));
            }
            if (ehCampoImagem(p)) {
                previa = previaImagem(atual);
                ctl.addEventListener("input", () => { clearTimeout(previa.t); previa.t = setTimeout(() => previa.atualizar(ctl.value), 350); });
                const aplicar = (c) => { ctl.value = c; gravar(c, ctl); previa.atualizar(c); };
                const btnPasta = extra;
                const btnCapturar = h("button", {
                    class: "btn", disabled: ro, title: "Capturar imagem da tela: arraste o retângulo sobre o que será procurado.", onclick: async () => {
                        try {
                            const comPonto = !!def?.propriedades?.some((x) => x.nome === "deslocX" && x.tipo === "int");
                            const r = await capturarImagem(comPonto);
                            if (!r || r.cancelado) return;
                            aplicar(r.caminho);
                            if (comPonto) {
                                const dx = r.deslocX ?? 0, dy = r.deslocY ?? 0;
                                definirValor(no, "deslocX", String(dx)); definirValor(no, "deslocY", String(dy));
                                aoAlterar(no); mostrar(no);
                                toast(r.deslocX != null ? `Imagem capturada (${r.largura}×${r.altura}) · ponto de clique: X ${dx}, Y ${dy} do centro`
                                    : `Imagem capturada (${r.largura ?? "?"}×${r.altura ?? "?"}) · clique no centro`, "ok", 3200);
                            } else toast(`Imagem capturada (${r.largura ?? "?"}×${r.altura ?? "?"})`, "ok", 2400);
                        } catch (e) { falhou(e); }
                    }
                }, icone("busca", 16));
                extra = h("div", { class: "linha-botoes" }, btnCapturar, btnPasta);
            }
        }
        ctl.addEventListener("focus", descrever);
        const dicaVar = {
            posvar: ["nome da variável, sem chaves (ex.: posBotao)", "Digite só o nome (sem {{ }}). A variável precisa conter a posição no formato X,Y."],
            variavel: ["nome da variável, sem chaves (ex.: cliente)", "Só o nome, sem {{ }}. Para ler o valor em outros cards, escreva {{nome}} nos campos de texto."],
            textovar: ["nome da variável, sem chaves (ex.: nomeCliente)", "Digite só o nome (sem {{ }}). O valor da variável será digitado no lugar do campo Texto."]
        }[p.nome.toLowerCase()];
        if (dicaVar && ctl.tagName === "INPUT") {
            ctl.placeholder = dicaVar[0];
            ctl.title = dicaVar[1];
        }
        checar(ctl);

        let contador = null;
        if (p.nome.toLowerCase() === "descricao") {
            contador = h("span", { class: "contador" }, `${atual.length}/${MAX_DESCRICAO}`);
            ctl.addEventListener("input", () => { contador.textContent = `${ctl.value.length}/${MAX_DESCRICAO}`; });
        }

        return esmaecer(h("div", { class: "prop-campo", onmouseenter: descrever },
            h("div", { class: "campo" },
                h("label", { class: p.obrigatorio ? "prop-obrig" : "" }, p.rotulo, contador),
                extra ? h("div", { class: "linha-campo" }, ctl, extra) : ctl,
                previa ? h("div", { class: "previa-rotulo" }, "Pré-visualização") : null,
                previa?.el,
                erro)));
    }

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

    async function usarDeOutro(par) {
        const alvoNo = no;
        try {
            const r = await escolherCard?.({ excluirId: alvoNo.id, aviso: "⌖ Clique no card cuja posição será usada aqui (Esc cancela)." });
            if (!r || no !== alvoNo) return;
            const origem = r.no, pares = paresCaptura(catalogo().buscar(origem.acao));
            const nome = tituloNo(catalogo().buscar(origem.acao), origem);
            const copiar = (p) => {
                if (referenciasDe(origem).some((r) => r.id === alvoNo.id)) return toast(`“${nome}” já usa a posição deste card: o vínculo seria circular.`, "aviso");
                definirValor(alvoNo, par.x, montarReferencia(origem.id, p.x)); definirValor(alvoNo, par.y, montarReferencia(origem.id, p.y));
                aoAlterar(alvoNo); mostrar(alvoNo);
                toast(`Posição vinculada a “${nome}”: é lida dele na execução.`, "ok", 3200);
            };
            if (!pares.length) return toast(`O card “${nome}” não tem posição (X/Y).`, "aviso");
            if (pares.length === 1) return copiar(pares[0]);
            menu(r.x, r.y, [
                { cabecalho: `Qual posição de “${nome}”?` },
                ...pares.map((p) => ({ texto: `${rotuloPar(p)}  (X ${valor(origem, p.x)}, Y ${valor(origem, p.y)})`, aoClicar: () => copiar(p) })),
            ]);
        } catch (e) { falhou(e); }
    }
    const rotuloPar = (par) => par.rotulo.replace(/^Capturar /, "").replace(/^./, (c) => c.toUpperCase());

    function desenharAcoes(def) {
        acoes.replaceChildren();
        const pares = def ? paresCaptura(def) : [];
        const temDados = !!def?.executor?.startsWith("dados.") && def.propriedades.some((p) => p.nome === "campos");
        acoes.classList.toggle("oculto", !pares.length && !temDados);
        if (temDados)
            acoes.append(h("button", {
                class: "btn primario dados", onclick: async () => {
                    if (await abrirPreviaDados({ def, no, somenteLeitura: somenteLeitura() })) { aoAlterar(no); mostrar(no); }
                }, title: "Lê o arquivo, mostra uma amostra e deixa escolher os campos e as condições."
            }, icone("busca", 16), "Pré-visualizar e escolher campos"));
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

    function focar() {
        corpo.scrollTop = 0;
        corpo.querySelector("input:not([type=checkbox]):not(:disabled), select:not(:disabled), textarea:not(:disabled)")?.focus();
    }

    mostrar(null);
    return { el: raiz, mostrar, focar };
}