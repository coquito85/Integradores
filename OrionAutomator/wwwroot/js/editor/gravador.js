import { novoNo, conectarAoFim, LARGURA, ALTURA, ESPACO, GRADE } from "./modelo.js";

const norm = (s) => String(s ?? "").toLowerCase().normalize("NFD").replace(/[̀-ͯ]/g, "");
const bool = (v) => (v ? "True" : "False");

function definir(no, def, nome, valor) {
  const p = def.propriedades.find((x) => norm(x.nome) === norm(nome));
  if (!p) return false;
  no.valores[p.nome] = String(valor);
  return true;
}

function definirScroll(no, def, a) {
  definir(no, def, "X", a.x);
  definir(no, def, "Y", a.y);
  const subir = a.passos > 0;
  const qtd = Math.abs(a.passos);
  const direcao = def.propriedades.find((p) => p.tipo === "lista" && p.opcoes.some((o) => /cima|baixo|up|down/i.test(norm(o))));
  if (direcao) {
    const alvo = direcao.opcoes.find((o) => (subir ? /cima|up/ : /baixo|down/).test(norm(o)));
    if (alvo) no.valores[direcao.nome] = alvo;
    const quantidade = def.propriedades.find((p) => p !== direcao && p.tipo === "int" && !/^(x|y|velocidade|atraso)$/i.test(p.nome));
    if (quantidade) no.valores[quantidade.nome] = String(qtd);
    return true;
  }
  const quantidade = def.propriedades.find((p) => p.tipo === "int" && /quant|passo|delta|linha|rolag|valor|cliques/i.test(norm(p.nome)));
  if (quantidade) { no.valores[quantidade.nome] = String(subir ? qtd : -qtd); return true; }
  return false;
}

function definicaoScroll(cat) {
  for (const ex of ["mouse.scroll", "mouse.rolar", "mouse.rolagem", "mouse.roda"]) {
    const d = cat.porExecutor?.(ex);
    if (d) return d;
  }
  for (const id of ["scroll", "rolar", "rolagem"]) {
    const d = cat.buscar?.(id);
    if (d) return d;
  }
  return null;
}

export function criarNosGravados(acoes, fluxo, cat) {
  const defs = {
    clique: cat.porExecutor("mouse.clique"),
    arrastar: cat.porExecutor("mouse.arrastar"),
    digitar: cat.porExecutor("teclado.digitar"),
    tecla: cat.porExecutor("teclado.tecla"),
    aguardar: cat.porExecutor("fluxo.aguardar"),
    scroll: definicaoScroll(cat),
  };

  const x = fluxo.nos.length ? fluxo.nos.reduce((a, n) => (n.y >= a.y ? n : a)).x : 40;
  let y = fluxo.nos.length ? Math.max(...fluxo.nos.map((n) => n.y)) + ALTURA + ESPACO : 40;
  y = Math.round(y / GRADE) * GRADE;

  const criados = [];
  const ignorados = new Set();

  for (const a of acoes) {
    const def = defs[a.tipo];
    if (!def) { ignorados.add(a.tipo); continue; }
    const no = novoNo(def, x, y);
    let ok = true;
    switch (a.tipo) {
      case "clique":
        definir(no, def, "X", a.x); definir(no, def, "Y", a.y);
        definir(no, def, "botao", a.botao); definir(no, def, "cliques", a.cliques);
        break;
      case "arrastar":
        definir(no, def, "DeX", a.deX); definir(no, def, "DeY", a.deY);
        definir(no, def, "ParaX", a.paraX); definir(no, def, "ParaY", a.paraY);
        break;
      case "digitar":
        definir(no, def, "texto", a.texto);
        break;
      case "tecla":
        definir(no, def, "tecla", a.tecla);
        definir(no, def, "ctrl", bool(a.ctrl)); definir(no, def, "shift", bool(a.shift)); definir(no, def, "alt", bool(a.alt));
        break;
      case "aguardar":
        definir(no, def, "tempoMs", a.tempoMs);
        break;
      case "scroll":
        ok = definirScroll(no, def, a);
        if (!ok) ignorados.add("scroll");
        break;
    }
    if (!ok) continue;
    fluxo.nos.push(no);
    conectarAoFim(fluxo, no, cat);
    criados.push(no);
    y += ALTURA + ESPACO;
  }
  return { criados, ignorados: [...ignorados] };
}
