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
    const no = { id: uuid(), acao: def.id, x, y, proximos: [], valores, estado: "normal" };
    if (chavesPorExecutor(def.executor)) no.ramos = {};   // laco / condicao: cada saida tem porta propria
    return no;
}

// ── Tipo do fluxo ───────────────────────────────────────────────────────────────
// "assistida"    = RPA assistida: roda com o usuario presente (assume mouse/teclado, ele acompanha e pode intervir).
// "automacaoTI" = Automacao de TI: roda scripts/ferramentas (PowerShell, BAT, Servico do Windows) sem interface, sem mouse/teclado.
// (o antigo "naoAssistida" foi renomeado: arquivos .uax antigos sao migrados em normalizar())
// Arquivos antigos (.uax sem "tipo") sao tratados como assistidos: e o que eles ja faziam.
export const TIPOS_FLUXO = [
    {
        id: "assistida", rotulo: "Assistida (RPA)", curto: "Assistida", icone: "usuario",
        descricao: "O usuário acompanha a execução. O Orion assume o mouse e o teclado e o fluxo pode ser interrompido a qualquer momento."
    },
    // Tipo novo, em construcao (emDesenvolvimento): o editor mostra uma tela "em desenvolvimento" no lugar do canvas/catalogo.
    // Quando for definido, remova emDesenvolvimento e crie o catalogo proprio.
    {
        id: "inteligente", rotulo: "Automação inteligente", curto: "Inteligente", icone: "faiscas", emBreve: true, emDesenvolvimento: true,
        descricao: "Combina a automação tradicional com recursos inteligentes para lidar com variações e decisões durante a execução."
    },
    // Habilitada novamente.
    // Arquivos .uax que ja sao desse tipo continuam abrindo normalmente.
    {
        id: "automacaoTI", rotulo: "Automação de TI", curto: "Automação de TI", icone: "engrenagem",
        descricao: "Executa scripts e ferramentas de infraestrutura sem interface: PowerShell, BAT e serviços do Windows. Indicado para rotinas agendadas em segundo plano."
    },
];
export const TECNOLOGIAS_TI = ["PowerShell", "BAT"];
// Compatibilidade: nome antigo do tipo
export const TIPO_LEGADO = { naoAssistida: "automacaoTI" };
export const TIPO_PADRAO = "assistida";
export const tipoValido = (t) => t in TIPO_LEGADO || TIPOS_FLUXO.some((x) => x.id === t);
/** Definicao do tipo (cai no padrao se vier vazio/desconhecido). */
export const tipoDe = (t) => TIPOS_FLUXO.find((x) => x.id === (TIPO_LEGADO[typeof t === "object" ? t?.tipo : t] ?? (typeof t === "object" ? t?.tipo : t))) ?? TIPOS_FLUXO[0];

export function novoFluxo(cat, nome = "Novo fluxo", tipo = TIPO_PADRAO) {
    const f = { nome, caminho: null, tipo: tipoValido(tipo) ? tipo : TIPO_PADRAO, nos: [] };
    const def = cat.porExecutor("fluxo.inicio");
    if (def) f.nos.push(novoNo(def, 40, 40));
    return f;
}

/** Arruma um fluxo vindo do C#: chaves de valores na grafia do catalogo e estado inicial. */
export function normalizar(fluxo, cat) {
    fluxo.tipo = TIPO_LEGADO[fluxo.tipo] ?? (tipoValido(fluxo.tipo) ? fluxo.tipo : TIPO_PADRAO);
    for (const no of fluxo.nos) {
        no.estado = "normal";
        const def = cat.buscar(no.acao);
        const v = {};
        for (const [k, val] of Object.entries(no.valores ?? {})) {
            const p = def?.propriedades.find((x) => x.nome.toLowerCase() === k.toLowerCase());
            v[p ? p.nome : k] = val ?? "";
        }
        for (const k of Object.keys(v))   // descricao antiga mais longa que o limite: corta
            if (k.toLowerCase() === "descricao" && v[k].length > MAX_DESCRICAO) v[k] = v[k].slice(0, MAX_DESCRICAO);
        no.valores = v;
        // saidas: lista ordenada (ordem de execucao). Arquivos/C# antigos mandam so "proximo".
        const lista = Array.isArray(no.proximos) ? no.proximos : no.proximo ? [no.proximo] : [];
        no.proximos = [...new Set(lista.filter(Boolean))];
        delete no.proximo;
        // laco / condicao: cada saida (↻ corpo, ✓, ✗) e uma porta propria. Arquivos antigos so tem a ordem: 1ª = corpo/✓ Sim, 2ª = depois/✗ Não.
        const chaves = chavesPorExecutor(def?.executor);
        if (chaves) {
            const r = {};
            if (no.ramos && typeof no.ramos === "object") { for (const k of chaves) if (typeof no.ramos[k] === "string" && no.ramos[k]) r[k] = no.ramos[k]; }
            else chaves.slice(0, 2).forEach((k, i) => { if (no.proximos[i]) r[k] = no.proximos[i]; });
            no.ramos = r;
            sincronizar(no);
        } else delete no.ramos;
    }
    return fluxo;
}

/** Fluxo → DTO do C# (sem campos de tela como "estado"). */
export function serializar(fluxo) {
    return {
        nome: fluxo.nome,
        caminho: fluxo.caminho ?? null,
        tipo: tipoValido(fluxo.tipo) ? fluxo.tipo : TIPO_PADRAO,
        nos: fluxo.nos.map((n) => {
            const o = { id: n.id, acao: n.acao, x: Math.round(n.x), y: Math.round(n.y), proximo: n.proximos[0] ?? null, proximos: [...n.proximos], valores: { ...n.valores } };
            if (n.ramos) {   // "ramos" = saida de cada porta; "proximos" continua na ordem antiga (corpo, depois) para motores que ainda nao leem "ramos"
                o.ramos = { ...n.ramos };
                const { corpo, ok, sim, nao } = n.ramos;
                o.proximos = (corpo !== undefined || ok !== undefined ? [corpo, ok] : [sim, nao]).filter(Boolean);
                o.proximo = o.proximos[0] ?? null;
            }
            return o;
        }),
    };
}

// ── Consultas ───────────────────────────────────────────────────────────────────
export const buscar = (f, id) => (id ? f.nos.find((n) => n.id === id) ?? null : null);
const executor = (cat, no) => cat.buscar(no.acao)?.executor;
export const ehInicio = (cat, no) => executor(cat, no) === "fluxo.inicio";
export const ehFim = (cat, no) => executor(cat, no) === "fluxo.fim";

// ── Laços ───────────────────────────────────────────────────────────────────────
// Um laço (For, While, ForEach) tem 3 saidas, cada uma com a sua porta (como no editor antigo):
//   ↻ corpo (embaixo)  = o 1º nó das ações repetidas a cada volta
//   ✓ (direita, cima)  = segue quando o laço termina normalmente
//   ✗ (direita, baixo) = segue quando o laço e interrompido por um "Sair do loop" (sem ligação: segue pela ✓)
// Cada porta guarda o destino em no.ramos[chave]; no.proximos e so a lista (sem buracos) de todos os destinos.
const LACOS = new Set(["laco.for", "laco.while", "laco.foreach"]);
export const ehLaco = (cat, no) => LACOS.has(executor(cat, no));
export const ehSinalLaco = (cat, no) => ["laco.proximo", "laco.sair"].includes(executor(cat, no));
const CHAVES_LACO = ["corpo", "ok", "erro"], CHAVES_COND = ["sim", "nao"];
const ORDEM_RAMOS = ["corpo", "ok", "erro", "sim", "nao"];
export const chavesPorExecutor = (ex) => (LACOS.has(ex) ? CHAVES_LACO : CONDICOES.has(ex) ? CHAVES_COND : null);
export const chavesDe = (cat, no) => chavesPorExecutor(executor(cat, no));
/** Refaz no.proximos (todos os destinos, sem repetir) a partir de no.ramos. */
export function sincronizar(no) {
    if (!no.ramos) return;
    no.proximos = [...new Set(ORDEM_RAMOS.map((k) => no.ramos[k]).filter(Boolean))];
}
/** Chave da porta que leva a "paraId" (null se o no nao tem portas proprias ou nao liga a ele). */
export const ramoPara = (no, paraId) => (no.ramos ? ORDEM_RAMOS.find((k) => no.ramos[k] === paraId) ?? null : null);
/** Primeira porta livre (↻ corpo, depois ✓; a ✗ so se liga de proposito). */
const portaLivre = (cat, no) => chavesDe(cat, no)?.slice(0, 2).find((k) => !no.ramos[k]) ?? null;


// ── Condições (If / Else If) ────────────────────────────────────────────────────
// 2 portas na direita: ✓ Sim (condicao verdadeira) e ✗ Não (falsa).
// "Else If" e so outra condicao ligada na saida ✗ Não da anterior (encadeia: if → senao se → senao se...).
const CONDICOES = new Set(["fluxo.if", "fluxo.elseif"]);
export const ehCondicao = (cat, no) => CONDICOES.has(executor(cat, no));
export const ehElseIf = (cat, no) => executor(cat, no) === "fluxo.elseif";

/** Aparencia e textos de cada porta de saida nomeada (laço e condição). */
export const RAMOS = {
    corpo: { icone: "↻", cor: "#e67e22", titulo: "Corpo do laço (↻)", texto: "Conecte aqui o primeiro nó das ações que serão repetidas em cada iteração.", curto: "Repete (corpo do laço)" },
    ok: { icone: "✓", cor: "#27ae60", titulo: "Saída \"✓\"", texto: "Seguida quando o laço terminar normalmente (contagem concluída / condição encerrada).", curto: "Depois do laço (terminou normalmente)" },
    erro: { icone: "✗", cor: "#c0392b", titulo: "Saída \"✗\"", texto: "Seguida quando o laço for interrompido por um nó \"Sair do loop\". Sem ligação, o fluxo segue pela saída ✓.", curto: "Depois do laço (interrompido por Sair do loop)" },
    sim: { icone: "✓", cor: "#27ae60", titulo: "Saída \"✓\" (Sim)", texto: "Seguida quando a condição for verdadeira.", curto: "Sim (condição verdadeira)" },
    nao: { icone: "✗", cor: "#c0392b", titulo: "Saída \"✗\" (Não)", texto: "Seguida quando a condição for falsa. Ligue um Else If aqui para encadear outra condição.", curto: "Não (condição falsa)" },
};

export const inicioDe = (f, cat) => f.nos.find((n) => ehInicio(cat, n)) ?? f.nos[0] ?? null;
export const totalConexoes = (f) => f.nos.reduce((t, n) => t + n.proximos.filter((id) => buscar(f, id)).length, 0);

/** Destinos de um no, na ordem de execucao. */
export const destinos = (f, no) => no.proximos.map((id) => buscar(f, id)).filter(Boolean);

/** Nos alcancaveis, em largura a partir do Inicio ou de "desde" (cada no aparece uma vez; ciclos nao repetem). */
export function cadeia(f, cat, desde = null) {
    const out = [], vistos = new Set(), fila = [];
    const ini = desde ?? inicioDe(f, cat);
    if (ini) fila.push(ini);
    while (fila.length) {
        const n = fila.shift();
        if (vistos.has(n.id)) continue;
        vistos.add(n.id); out.push(n);
        for (const d of destinos(f, n)) if (!vistos.has(d.id)) fila.push(d);
    }
    return out;
}

/** Numero UNICO de cada card (o identificador que aparece no selo do canvas, no codigo C# e no registro de execucao).
 *  Segue a ordem de execucao do motor (busca em profundidade a partir do Inicio: 1ª saida inteira antes da 2ª), entao nenhum numero repete.
 *  Cards soltos (fora do fluxo) tambem recebem numero, depois dos que executam; ficam listados em mapa.soltos.
 *  ATENCAO: o motor C# repete este algoritmo (ExecutorService.Acoes.NumeracaoFluxo): mexeu aqui, mexa la. */
export function numerarNos(f, cat) {
    const m = new Map(), ini = inicioDe(f, cat);
    let seq = 0;
    const percorrer = (raiz) => {
        const pilha = [raiz];
        while (pilha.length) {
            const n = pilha.pop();
            if (m.has(n.id)) continue;
            m.set(n.id, ++seq);
            const d = destinos(f, n);
            for (let i = d.length - 1; i >= 0; i--) if (!m.has(d[i].id)) pilha.push(d[i]);   // empilha ao contrario: a 1ª saida sai primeiro
        }
    };
    if (ini) percorrer(ini);

    const executa = new Set(m.keys());
    const soltos = f.nos.filter((n) => !m.has(n.id));
    const alvos = new Set(soltos.flatMap((n) => n.proximos));
    const porPosicao = (a, b) => a.y - b.y || a.x - b.x || a.id.localeCompare(b.id);
    // primeiro as "cabecas" de cada grupo solto (ninguem liga nelas), de cima para baixo; depois o que sobrar (ciclos entre soltos)
    for (const n of soltos.filter((x) => !alvos.has(x.id)).sort(porPosicao)) percorrer(n);
    for (const n of soltos.filter((x) => !m.has(x.id)).sort(porPosicao)) percorrer(n);
    m.soltos = new Set([...m.keys()].filter((id) => !executa.has(id)));
    return m;
}

export const ultimoDaCadeia = (f, cat) => cadeia(f, cat).at(-1) ?? null;

// ── Edicao ──────────────────────────────────────────────────────────────────────
/** Liga o no novo ao fim da cadeia (um no solto no canvas entra na sequencia, como no WinForms). */
export function conectarAoFim(f, novo, cat) {
    if (ehInicio(cat, novo)) return;
    const fim = ultimoDaCadeia(f, cat);
    if (!fim || fim === novo || ehFim(cat, fim)) return;
    if (fim.ramos) {   // laço/condição: entra na primeira porta livre (↻ corpo, depois ✓); sem porta livre o novo card fica solto
        const k = portaLivre(cat, fim);
        if (k) conectar(f, fim, novo, k);
        return;
    }
    fim.proximos.push(novo.id);
}

/** Remove o no e religa A → X → B em A → B (na mesma posicao de A.proximos). Devolve um aviso se nao puder. */
export function excluir(f, no, cat) {
    if (ehInicio(cat, no)) return "⊘ O nó de Início não pode ser excluído.";
    for (const a of f.nos) {
        const i = a.proximos.indexOf(no.id);
        if (i < 0) continue;
        const novos = no.proximos.filter((id) => id !== a.id && !a.proximos.includes(id));
        if (a.ramos) {   // cada porta guarda um destino so: quem estava ligado ao excluido passa para o 1º destino dele (ou fica sem ligação)
            for (const k of Object.keys(a.ramos)) if (a.ramos[k] === no.id) { if (novos[0]) a.ramos[k] = novos[0]; else delete a.ramos[k]; }
            sincronizar(a);
        } else a.proximos.splice(i, 1, ...novos);
    }
    f.nos.splice(f.nos.indexOf(no), 1);
    return null;
}

export function organizarVertical(f, cat) {
    const ordem = cadeia(f, cat);
    const vistos = new Set(ordem.map((n) => n.id));
    ordem.push(...f.nos.filter((n) => !vistos.has(n.id)));
    ordem.forEach((n, i) => { n.x = 40; n.y = 40 + i * (ALTURA + ESPACO); });
}

/** Nos do CORPO de um laço: alcançaveis pela 1ª saida (↻), sem passar pelo proprio laço e sem o que vem DEPOIS (2ª saida).
 *  Seguro com ciclos (cada no e visitado uma vez). */
export function corpoDoLaco(f, laco) {
    const alcancar = (ini) => {
        const vistos = new Set(), pilha = ini ? [ini] : [];
        while (pilha.length) {
            const n = pilha.pop();
            if (n === laco || vistos.has(n.id)) continue;
            vistos.add(n.id);
            pilha.push(...destinos(f, n));
        }
        return vistos;
    };
    const corpo = alcancar(buscar(f, laco.ramos?.corpo));
    const depois = new Set([...alcancar(buscar(f, laco.ramos?.ok)), ...alcancar(buscar(f, laco.ramos?.erro))]);
    return f.nos.filter((n) => corpo.has(n.id) && !depois.has(n.id));
}

/** Quantas voltas o laço faz, quando da para saber so olhando o card (For com numeros; ForEach com lista escrita no card). null = so em execucao. */
export function voltasDoLaco(cat, no) {
    const ex = executor(cat, no);
    const num = (nome) => { const v = valor(no, nome).trim(); return /^[+-]?\d+(\.\d+)?$/.test(v) ? parseFloat(v) : null; };
    if (ex === "laco.for") {
        const de = num("de"), ate = num("ate"), passo = num("passo");
        if (de == null || ate == null || passo == null || passo === 0) return null;
        return (passo > 0 ? ate >= de : ate <= de) ? Math.floor((ate - de) / passo) + 1 : 0;
    }
    if (ex === "laco.foreach") {
        if (valor(no, "listaVar").trim()) return null;
        const lista = valor(no, "lista");
        if (!lista.trim() || /\{\{/.test(lista)) return null;
        const sep = valor(no, "separador");
        const unesc = (t) => t.replace(/\\n/g, "\n").replace(/\\t/g, "\t");
        const partes = lista.split(
            sep === "Ponto e vírgula" ? ";" : sep === "Quebra de linha" ? /\r?\n/ : sep === "Barra vertical" ? "|" :
                sep === "Tabulação" ? "\t" : sep === "Espaço" ? " " : sep === "Personalizado" ? (unesc(valor(no, "separadorTexto")) || ",") : ",");
        const bool = (n) => valor(no, n, "True").toLowerCase() === "true";
        let itens = bool("aparar") ? partes.map((t) => t.trim()) : partes;
        if (bool("ignorarVazios")) itens = itens.filter((t) => t.length);
        return itens.length;
    }
    return null;
}

/** Regras de ligacao manual (arrastar da porta de saida ate outro no). */
/** "substituindo": id do destino que esta sendo trocado (mover para outro card) — nao conta como uma saida a mais. */
export function podeConectar(f, de, para, cat, substituindo = null, ramo = null) {
    if (de === para) return { ok: false, motivo: "Um nó não pode ligar a si mesmo." };
    if (ehFim(cat, de)) return { ok: false, motivo: "Nada vem depois do nó Fim." };
    if (ehInicio(cat, para)) return { ok: false, motivo: "Nada vem antes do nó Início." };
    if (de.proximos.includes(para.id)) return { ok: false, motivo: "Já existe uma conexão igual para esse card." };
    if (de.ramos && !substituindo) {   // laço/condição: cada porta liga a um card so
        const k = ramo ?? portaLivre(cat, de);
        if (!k) return { ok: false, motivo: "As saídas ↻ e ✓ já estão ligadas. Arraste a partir da porta ✗ ou exclua uma conexão antes." };
        if (de.ramos[k]) return { ok: false, motivo: `A saída ${RAMOS[k].icone} já está ligada. Exclua a conexão dela (ou use \"Mover para outro card\") antes de ligar outra.` };
    }
    // Pode ligar a QUALQUER card (inclusive um que ja tem conexoes ou que fica antes na sequencia: o fluxo volta e repete).
    // Unica excecao: de dentro do corpo de um laco de volta ao proprio laco. O corpo ja repete sozinho a cada volta; ligar de
    // volta faria o laco ser aberto de novo dentro de si mesmo.
    if (ehLaco(cat, para) && corpoDoLaco(f, para).some((n) => n === de))
        return { ok: false, motivo: "Não ligue o corpo de volta ao próprio laço: o corpo (↻) já se repete sozinho a cada volta. Para sair antes, use 'Sair do loop'." };
    return { ok: true };
}

/** Nova saida de "de" (entra no fim da ordem). Um cartao pode ter varias entradas: as ligacoes anteriores de "para" continuam. */
export function conectar(f, de, para, ramo = null, cat = null) {
    if (de.ramos) {
        const k = ramo ?? (cat ? portaLivre(cat, de) : null);
        if (!k) return;
        de.ramos[k] = para.id; sincronizar(de);
        return;
    }
    if (!de.proximos.includes(para.id)) de.proximos.push(para.id);
}

/** "Mover para outro card": troca o destino mantendo a posicao na ordem de execucao. */
export function religarDestino(f, de, antigoId, novo) {
    if (de.ramos) {
        for (const k of Object.keys(de.ramos)) if (de.ramos[k] === antigoId) de.ramos[k] = novo.id;
        sincronizar(de);
        return;
    }
    const i = de.proximos.indexOf(antigoId);
    if (i >= 0) de.proximos[i] = novo.id; else de.proximos.push(novo.id);
}

export function removerConexao(de, paraId) {
    if (de.ramos) {
        for (const k of Object.keys(de.ramos)) if (de.ramos[k] === paraId) delete de.ramos[k];
        sincronizar(de);
        return;
    }
    de.proximos = de.proximos.filter((id) => id !== paraId);
}

/** Muda a ordem de execucao de uma saida (dir = -1 antes, +1 depois). Devolve false se nao deu. */
export function moverOrdem(de, paraId, dir) {
    if (de.ramos) return false;   // laço/condição: a porta decide o que executa, nao a ordem
    const i = de.proximos.indexOf(paraId), j = i + dir;
    if (i < 0 || j < 0 || j >= de.proximos.length) return false;
    [de.proximos[i], de.proximos[j]] = [de.proximos[j], de.proximos[i]];
    return true;
}

// ── Referencias entre cartoes (valor DINAMICO) ─────────────────────────────────
// Um valor pode ser "{no:<idDoCard>.<Propriedade>}" em vez de um literal: na execucao o C# troca pelo valor que o
// card de origem produziu (ou, se ele nao produziu nada, pelo que esta configurado nele). Ver ReferenciasNo.cs.
const RE_REF = /\{no:([0-9A-Za-z_]+)\.([A-Za-z_]\w*)\}/g;
export const ehReferencia = (v) => !!lerReferencia(v);
export const montarReferencia = (id, prop) => `{no:${id}.${prop}}`;
export function lerReferencia(v) {
    const m = /^\s*\{no:([0-9A-Za-z_]+)\.([A-Za-z_]\w*)\}\s*$/.exec(v ?? "");
    return m ? { id: m[1], prop: m[2] } : null;
}
export const referenciasDe = (no) => Object.values(no.valores).flatMap((v) => [...String(v).matchAll(RE_REF)].map((m) => ({ id: m[1], prop: m[2] })));
/** Ao colar um grupo: referencias a cards DO grupo passam a apontar para as copias; as demais continuam como estao. */
export const remapearReferencias = (v, mapa) => String(v).replace(RE_REF, (t, id, p) => (mapa.has(id) ? `{no:${mapa.get(id)}.${p}}` : t));

// ── Texto do cartao ─────────────────────────────────────────────────────────────
export const tituloNo = (def, no) => valor(no, "titulo").trim() || def?.rotulo || no.acao;

/** Descricao curta do cartao (opcional). Aparece EM ADICAO ao resumo da acao, nunca no lugar dele. */
export const MAX_DESCRICAO = 20;
export const descricaoNo = (no) => valor(no, "descricao").trim().slice(0, MAX_DESCRICAO);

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
export function resumoNo(def, no, nomeRef = () => "↪") {
    if (!def) return "ação desconhecida";
    if (!def.resumo) return "";
    return def.resumo.replace(/\{([A-Za-z_]\w*)\}/g, (_, nome) => {
        const p = def.propriedades.find((x) => x.nome.toLowerCase() === nome.toLowerCase());
        const ref = lerReferencia(valor(no, nome));
        const v = ref ? nomeRef(ref) : valor(no, nome);
        if (p?.tipo === "bool") return v.toLowerCase() === "true" ? p.rotulo + "+" : "";
        if (p?.tipo === "arquivo" && v && !/\{\{/.test(v)) return v.split(/[\\/]/).pop();   // so o nome do arquivo (o caminho inteiro nao cabe no cartao)
        return v;
    }).trim();
}

// ── Validacao (mesmas regras de DefinicaoPropriedade.Validar do C#) ─────────────
export function validar(p, v) {
    v = v ?? "";
    if (p.obrigatorio && !v.trim()) return `'${p.rotulo}' é obrigatório.`;
    if (v.length === 0) return "";
    if (ehReferencia(v)) return "";   // valor dinamico (outro card): e resolvido na execucao
    if (p.nome.toLowerCase() === "descricao" && v.length > MAX_DESCRICAO) return `'${p.rotulo}' aceita no máximo ${MAX_DESCRICAO} caracteres.`;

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
/** Ids dos cartoes dos quais "no" e alcancavel (executam antes dele). */
function antecessores(f, no) {
    const preds = new Map();
    for (const n of f.nos) for (const id of n.proximos) (preds.get(id) ?? preds.set(id, []).get(id)).push(n.id);
    const vistos = new Set(), pilha = [...(preds.get(no.id) ?? [])];
    while (pilha.length) {
        const id = pilha.pop();
        if (vistos.has(id)) continue;
        vistos.add(id); pilha.push(...(preds.get(id) ?? []));
    }
    return vistos;
}

/** O card esta no corpo (alcancavel pela 1ª saida) de algum laço? */
function dentroDeLaco(f, cat, no) {
    for (const l of f.nos) {
        if (!ehLaco(cat, l)) continue;
        const corpo = buscar(f, l.ramos?.corpo);
        if (!corpo) continue;
        const vistos = new Set(), pilha = [corpo];
        while (pilha.length) {
            const n = pilha.pop();
            if (vistos.has(n.id)) continue;
            vistos.add(n.id);
            if (n === no) return true;
            pilha.push(...destinos(f, n));
        }
    }
    return false;
}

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
        if (ehLaco(cat, no) && !buscar(f, no.ramos?.corpo))
            lista.push({ no, titulo: tituloNo(def, no), mensagem: "O laço não tem corpo: ligue a porta ↻ (embaixo do card) ao que deve se repetir." });
        if (ehCondicao(cat, no) && !buscar(f, no.ramos?.sim))
            lista.push({ no, titulo: tituloNo(def, no), mensagem: "A condição não tem saída: ligue a porta ✓ (Sim) ao que deve rodar quando for verdadeira." });
        if (ehElseIf(cat, no) && !f.nos.some((c) => ehCondicao(cat, c) && c.ramos?.nao === no.id))
            lista.push({ no, titulo: tituloNo(def, no), mensagem: "O Else If precisa estar ligado à porta ✗ (Não) de um If ou de outro Else If." });
        if (ehSinalLaco(cat, no) && !dentroDeLaco(f, cat, no))
            lista.push({ no, titulo: tituloNo(def, no), mensagem: "Só funciona dentro de um laço: ligue este card à porta ↻ (corpo) de um For, While ou ForEach." });
        for (const r of referenciasDe(no)) {   // posicao/valor vindo de outro card: o card precisa existir e executar ANTES
            const origem = buscar(f, r.id);
            if (!origem) lista.push({ no, titulo: tituloNo(def, no), mensagem: `Usa '${r.prop}' de um card que não existe mais (foi excluído?). Desvincule ou escolha outro card.` });
            else if (origem === no || !antecessores(f, no).has(origem.id))
                lista.push({ no, titulo: tituloNo(def, no), mensagem: `Usa '${r.prop}' de '${tituloNo(cat.buscar(origem.acao), origem)}', que não executa antes deste card.` });
        }
    }
    return lista;
}