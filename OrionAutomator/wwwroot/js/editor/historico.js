// Desfazer / refazer por aba. Guarda "fotos" (JSON) do fluxo.
// Como o editor chama aoAlterar() DEPOIS de cada mudanca, guardamos sempre a foto do estado atual
// ("atual"); quando algo muda, a foto anterior vai para a pilha de desfazer.
// Coloque em: wwwroot/js/editor/historico.js

const LIMITE = 100;          // maximo de passos guardados por aba
const JANELA_MS = 800;       // mudancas seguidas com a mesma "chave" viram um unico passo (ex.: digitar texto)

/** Foto do que importa para desfazer (sem "estado" de execucao e sem "caminho"). */
function foto(fluxo) {
    return JSON.stringify({
        nome: fluxo.nome,
        tipo: fluxo.tipo,
        nos: fluxo.nos.map((n) => ({
            id: n.id, acao: n.acao, x: n.x, y: n.y,
            proximos: [...n.proximos], ramos: n.ramos ? { ...n.ramos } : undefined, valores: { ...n.valores },
        })),
    });
}

export class Historico {
    constructor() {
        this.desfazerPilha = [];
        this.refazerPilha = [];
        this.atual = null;
        this.ultimaChave = null;
        this.ultimoTempo = 0;
    }

    get podeDesfazer() { return this.desfazerPilha.length > 0; }
    get podeRefazer() { return this.refazerPilha.length > 0; }

    /** Chame ao abrir/criar o fluxo: a foto inicial e o ponto de partida. */
    iniciar(fluxo) {
        this.desfazerPilha = [];
        this.refazerPilha = [];
        this.atual = foto(fluxo);
        this.ultimaChave = null;
    }

    /** Chame depois de qualquer mudanca. "chave" agrupa mudancas rapidas do mesmo tipo (ex.: id do no sendo digitado). */
    registrar(fluxo, chave = null) {
        const nova = foto(fluxo);
        if (nova === this.atual) return;                       // nada mudou de fato

        const agora = performance.now();
        const agrupar = chave && chave === this.ultimaChave && agora - this.ultimoTempo < JANELA_MS;
        if (!agrupar) {
            this.desfazerPilha.push(this.atual);
            if (this.desfazerPilha.length > LIMITE) this.desfazerPilha.shift();
        }
        this.refazerPilha = [];                                // uma mudanca nova invalida o "refazer"
        this.atual = nova;
        this.ultimaChave = chave;
        this.ultimoTempo = agora;
    }

    /** Volta um passo. Devolve true se mexeu no fluxo. */
    desfazer(fluxo) {
        if (!this.podeDesfazer) return false;
        this.refazerPilha.push(this.atual);
        this.atual = this.desfazerPilha.pop();
        this.ultimaChave = null;
        aplicar(fluxo, this.atual);
        return true;
    }

    refazer(fluxo) {
        if (!this.podeRefazer) return false;
        this.desfazerPilha.push(this.atual);
        this.atual = this.refazerPilha.pop();
        this.ultimaChave = null;
        aplicar(fluxo, this.atual);
        return true;
    }
}

/** Restaura a foto NO MESMO objeto fluxo (o canvas e as abas guardam referencia a ele). */
function aplicar(fluxo, json) {
    const s = JSON.parse(json);
    fluxo.nome = s.nome;
    fluxo.tipo = s.tipo;
    fluxo.nos = s.nos.map((n) => ({ ...n, estado: "normal" }));
}
