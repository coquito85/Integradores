// Estado compartilhado entre paginas (sem framework): um objeto + um barramento de eventos minimo.
export const app = {
  tema: null,        // TemaDto
  regras: null,      // RegrasDto (licenca/versao + permissoes por funcionalidade)
  catalogo: null,    // CatalogoDto + indice por id (ver indexarCatalogo)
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

/** Acrescenta `porId` ao catalogo (acao.id → definicao) e `acoes` (lista plana). */
export function indexarCatalogo(cat) {
  const porId = new Map();
  for (const c of cat.categorias) for (const i of c.itens) if (i.acao) porId.set(i.acao.id.toLowerCase(), i.acao);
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
