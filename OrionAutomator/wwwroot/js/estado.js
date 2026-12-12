// Estado compartilhado entre paginas (sem framework): um objeto + um barramento de eventos minimo.
export const app = {
  tema: null,        // TemaDto
  regras: null,      // RegrasDto (licenca/versao + permissoes por funcionalidade)
  catalogo: null,    // CatalogoDto do RPA assistido + indice por id (ver indexarCatalogo)
  catalogos: {},     // um catalogo por tipo de fluxo: { assistida, automacaoTI }
  editor: null,      // API do editor (preenchida por paginas/editor.js)
  navegar: (_rota) => {},
  rotaAtual: "fluxos",
};

const ouvintes = new Map();

export function onApp(evento, fn) {
  if (!ouvintes.has(evento)) ouvintes.set(evento, new Set());
  ouvintes.get(evento).add(fn);
  return () => ouvintes.get(evento)?.delete(fn);
}

export function emitApp(evento, dados) {
  for (const fn of ouvintes.get(evento) ?? []) {
    try { fn(dados); } catch (e) { console.error(`[app ${evento}]`, e); }
  }
}

/** Catalogo do tipo de fluxo (cai no RPA assistido se o C# ainda nao enviou o do tipo pedido). */
export const catalogoDe = (tipo) => app.catalogos?.[tipo] ?? app.catalogo;

/** Acrescenta `porId` ao catalogo (acao.id → definicao) e `acoes` (lista plana). */
export function indexarCatalogo(cat) {
  const porId = new Map();
  for (const c of cat.categorias) for (const i of c.itens) if (i.acao) { garantirDescricao(i.acao); porId.set(i.acao.id.toLowerCase(), i.acao); }
  cat.porId = porId;
  cat.buscar = (id) => porId.get(String(id ?? "").toLowerCase()) ?? null;
  cat.porExecutor = (exec) => [...porId.values()].find((a) => a.executor === exec) ?? null;
  return cat;
}

/** A funcionalidade esta liberada pela licenca? (O C# confere de novo no momento da acao.) */
export function permitido(funcionalidade) {
  const p = app.regras?.permissoes?.[funcionalidade];
  return { ok: p ? p.ok : true, motivo: p?.motivo || "" };
}

/** Toda acao tem "Descricao do card" logo apos o titulo (o C# ja envia; isto cobre catalogo antigo e o mock). */
function garantirDescricao(acao) {
  const props = acao.propriedades;
  if (props.some((p) => p.nome.toLowerCase() === "descricao")) return;
  const i = props.findIndex((p) => p.nome.toLowerCase() === "titulo" || p.rotulo?.toLowerCase() === "nome do card");
  props.splice(i + 1, 0, {
    nome: "descricao", rotulo: "Descrição do card", tipo: "texto", padrao: "", opcoes: [], min: null, max: null,
    categoria: i >= 0 ? props[i].categoria : props[0]?.categoria ?? "Geral", filtro: "", obrigatorio: false,
    descricao: "Nota curta (até 20 caracteres) que aparece abaixo da ação no cartão. Não substitui o resumo da ação.",
  });
}
