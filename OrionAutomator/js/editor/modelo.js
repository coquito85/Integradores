// Modelo do fluxo no navegador (espelho de Acoes\NoFluxo.cs + regras do antigo CanvasFluxo.cs).
// O JS edita; o C# e a fonte de verdade ao salvar/executar (valida de novo e converte para ModeloFluxo).
import { uuid } from "../util.js";

export const LARGURA = 210, ALTURA = 64, ESPACO = 40, GRADE = 20;

// ── Valores (chave sem diferenciar maiusculas, como o Dictionary do C#) ─────────
export function valor(no, nome, padrao = "") {
    if (nome in no.valores) return no.valores[nome] ?? padrao;
    const k = Object.keys(no.valores).find((x) => x.toLowerCase() === nome.toLowerCase());
    return k !== undefined ? no.valores[k] ?? padrao : padrao;
}

export function definirValor(no, nome, v) {
    const k = Object.keys(no.valores).find((x) => x.toLowerCase() === nome.toLowerCase());
    no.valores[k ?? nome] = v;
}

export function novoNo(def, x, y) {
    const valores = {};
    for (const p of def.propriedades) valores[p.nome] = p.padrao;
    return { id: uuid(), acao: def.id, x, y, proximo: null, valores, estado: "normal" };
}

export function novoFluxo(cat, nome = "Novo fluxo") {
    const f = { nome, caminho: null, nos: [] };
    const def = cat.porExecutor("fluxo.inicio");
    if (def) f.nos.push(novoNo(def, 40, 40));
    return f;
}

/** Arruma um fluxo vindo do C#: chaves de valores na grafia do catalogo e estado inicial. */
export function normalizar(fluxo, cat) {
    for (const no of fluxo.nos) {
        no.estado = "normal";
        const def = cat.buscar(no.acao);
        const v = {};
        for (const [k, val] of Object.entries(no.valores ?? {})) {
            const p = def?.propriedades.find((x) => x.nome.toLowerCase() === k.toLowerCase());
            v[p ? p.nome : k] = val ?? "";
        }
        no.valores = v;
        no.proximo = no.proximo || null;
    }
    return fluxo;
}

/** Fluxo → DTO do C# (sem campos de tela como "estado"). */
export function serializar(fluxo) {
    return {
        nome: fluxo.nome,
        caminho: fluxo.caminho ?? null,
        nos: fluxo.nos.map((n) => ({ id: n.id, acao: n.acao, x: Math.round(n.x), y: Math.round(n.y), proximo: n.proximo, valores: { ...n.valores } })),
    };
}

// ── Consultas ───────────────────────────────────────────────────────────────────
export const buscar = (f, id) => (id ? f.nos.find((n) => n.id === id) ?? null : null);
const executor = (cat, no) => cat.buscar(no.acao)?.executor;
export const ehInicio = (cat, no) => executor(cat, no) === "fluxo.inicio";
export const ehFim = (cat, no) => executor(cat, no) === "fluxo.fim";

export const inicioDe = (f, cat) => f.nos.find((n) => ehInicio(cat, n)) ?? f.nos[0] ?? null;
export const totalConexoes = (f) => f.nos.filter((n) => n.proximo && buscar(f, n.proximo)).length;

/** Nos na ordem em que o motor executa (a partir do Inicio ou de "desde"; para num ciclo). */
export function cadeia(f, cat, desde = null) {
    const out = [], vistos = new Set();
    let atual = desde ?? inicioDe(f, cat);
    while (atual && !vistos.has(atual.id)) { vistos.add(atual.id); out.push(atual); atual = buscar(f, atual.proximo); }
    return out;
}

/** Numero de cada no = posicao na sequencia de execucao a partir do Inicio (espelho de FlowCanvas.UpdateNodeOrder).
 *  Nos soltos (fora da cadeia) nao entram no mapa: ficam sem numero. */
export function numerarNos(f, cat) {
    const m = new Map();
    cadeia(f, cat).forEach((n, i) => m.set(n.id, i + 1));
    return m;
}

export const ultimoDaCadeia = (f, cat) => cadeia(f, cat).at(-1) ?? null;

// ── Edicao ──────────────────────────────────────────────────────────────────────
/** Liga o no novo ao fim da cadeia (um no solto no canvas entra na sequencia, como no WinForms). */
export function conectarAoFim(f, novo, cat) {
    if (ehInicio(cat, novo)) return;
    const fim = ultimoDaCadeia(f, cat);
    if (!fim || fim === novo || ehFim(cat, fim)) return;
    fim.proximo = novo.id;
}

/** Remove o no e religa A → X → B em A → B. Devolve um aviso (texto) se nao puder. */
export function excluir(f, no, cat) {
    if (ehInicio(cat, no)) return "⊘ O nó de Início não pode ser excluído.";
    for (const a of f.nos) if (a.proximo === no.id) a.proximo = no.proximo;
    f.nos.splice(f.nos.indexOf(no), 1);
    return null;
}

export function organizarVertical(f, cat) {
    const ordem = cadeia(f, cat);
    const vistos = new Set(ordem.map((n) => n.id));
    ordem.push(...f.nos.filter((n) => !vistos.has(n.id)));
    ordem.forEach((n, i) => { n.x = 40; n.y = 40 + i * (ALTURA + ESPACO); });
}

/** Regras de ligacao manual (arrastar da porta de saida ate outro no). */
export function podeConectar(f, de, para, cat) {
    if (de === para) return { ok: false, motivo: "Um nó não pode ligar a si mesmo." };
    if (ehFim(cat, de)) return { ok: false, motivo: "Nada vem depois do nó Fim." };
    if (ehInicio(cat, para)) return { ok: false, motivo: "Nada vem antes do nó Início." };
    // ciclo: seguindo a partir de "para" nao pode chegar em "de" (o motor nao suporta lacos)
    const vistos = new Set();
    for (let n = para; n && !vistos.has(n.id); n = buscar(f, n.proximo)) {
        if (n === de) return { ok: false, motivo: "Essa ligação criaria um laço (ainda não suportado)." };
        vistos.add(n.id);
    }
    return { ok: true };
}

export function conectar(f, de, para) {
    for (const outro of f.nos) if (outro !== de && outro.proximo === para.id) outro.proximo = null;   // uma entrada por no
    de.proximo = para.id;
}

// ── Texto do cartao ─────────────────────────────────────────────────────────────
export const tituloNo = (def, no) => valor(no, "titulo").trim() || def?.rotulo || no.acao;

/** Linha de baixo do cartao: a descricao digitada pelo usuario; se vazia, o resumo automatico do catalogo. */
export const linhaNo = (def, no) => valor(no, "descricao").trim() || resumoNo(def, no);

// ── Marcas do menu de contexto (ficam em valores com "_": o C# grava no XML e repassa sem mudar a ponte) ──
const K_IGNORADO = "_ignorado", K_PAUSA = "_pausa";
const ligado = (no, k) => valor(no, k).toLowerCase() === "true";
export const ehIgnorado = (no) => ligado(no, K_IGNORADO);
export const temPausa = (no) => ligado(no, K_PAUSA);
export function alternarMarca(no, chave) {
    if (ligado(no, chave)) delete no.valores[chave]; else no.valores[chave] = "True";
}
export const alternarIgnorado = (no) => alternarMarca(no, K_IGNORADO);
export const alternarPausa = (no) => alternarMarca(no, K_PAUSA);

/** Pares X/Y que o botao "Capturar posicao" preenche (descobertos pelo nome, igual ao C#: DefinicaoAcao.ParesCaptura). */
const PARES = [["X", "Y", "Capturar posição"], ["DeX", "DeY", "Capturar origem"], ["ParaX", "ParaY", "Capturar destino"], ["AteX", "AteY", "Capturar fim"]];
export function paresCaptura(def) {
    const real = (n) => def?.propriedades.find((p) => p.nome.toLowerCase() === n.toLowerCase())?.nome;
    return PARES.map(([x, y, rotulo]) => ({ x: real(x), y: real(y), rotulo })).filter((p) => p.x && p.y);
}

/** Troca {Prop} pelo valor. Bool verdadeiro vira "Rotulo+", falso vira vazio (ex.: Ctrl+Enter). */
export function resumoNo(def, no) {
    if (!def) return "ação desconhecida";
    if (!def.resumo) return "";
    return def.resumo.replace(/\{([A-Za-z_]\w*)\}/g, (_, nome) => {
        const p = def.propriedades.find((x) => x.nome.toLowerCase() === nome.toLowerCase());
        const v = valor(no, nome);
        if (p?.tipo === "bool") return v.toLowerCase() === "true" ? p.rotulo + "+" : "";
        return v;
    }).trim();
}

// ── Validacao (mesmas regras de DefinicaoPropriedade.Validar do C#) ─────────────
export function validar(p, v) {
    v = v ?? "";
    if (p.obrigatorio && !v.trim()) return `'${p.rotulo}' é obrigatório.`;
    if (v.length === 0) return "";

    const intervalo = (n) => {
        if (p.min != null && n < p.min) return `'${p.rotulo}' deve ser ≥ ${p.min}.`;
        if (p.max != null && n > p.max) return `'${p.rotulo}' deve ser ≤ ${p.max}.`;
        return "";
    };

    switch (p.tipo) {
        case "int":
            if (!/^[+-]?\d+$/.test(v.trim())) return `'${p.rotulo}' deve ser um número inteiro.`;
            return intervalo(parseInt(v, 10));
        case "numero":
            if (!/^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$/.test(v.trim())) return `'${p.rotulo}' deve ser um número.`;
            return intervalo(parseFloat(v));
        case "lista":
            if (p.opcoes.length && !p.opcoes.some((o) => o.toLowerCase() === v.toLowerCase()))
                return `'${p.rotulo}': valor fora da lista (${p.opcoes.join(", ")}).`;
            return "";
        default:
            return "";
    }
}

/** Problemas dos nos que o motor vai executar: [{no, titulo, mensagem}]. Lista vazia = pode rodar. */
export function problemas(f, cat, desde = null) {
    const lista = [];
    if (!desde && !inicioDe(f, cat)) return [{ no: null, titulo: "Fluxo", mensagem: "O fluxo não tem nó de Início." }];
    for (const no of cadeia(f, cat, desde)) {
        if (ehIgnorado(no)) continue;   // nos ignorados nao executam: nao precisam estar validos
        const def = cat.buscar(no.acao);
        if (!def) { lista.push({ no, titulo: no.acao, mensagem: `Ação '${no.acao}' não existe no catálogo.` }); continue; }
        for (const p of def.propriedades) {
            const m = validar(p, valor(no, p.nome));
            if (m) lista.push({ no, titulo: tituloNo(def, no), mensagem: m });
        }
    }
    return lista;
}