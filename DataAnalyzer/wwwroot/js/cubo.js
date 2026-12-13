/* ============================================================================
   CUBO DINÂMICO — tabela dinâmica do DataAnalyzer
   ----------------------------------------------------------------------------
   Calcula no navegador, sobre os dados JÁ CORRIGIDOS da Prévia (S.preview.corrigido),
   então qualquer mudança de layout é instantânea (sem ir ao C#).

   Recursos: Linhas (hierarquia com expandir/recolher) · Colunas (multinível) · Filtros (por valor)
   · vários Valores (soma, média, contagem, distintos, mín, máx) · "mostrar como" (% total/linha/coluna)
   · campos de data viram Ano/Trimestre/Mês · ordenar por coluna · Top N · mapa de calor · gráfico
   · detalhar célula (duplo clique) · copiar/CSV · arrastar e soltar entre as áreas.

   Persistência: tudo fica em processo.cubo (linhas, colunas, valores, filtros, opc). Para o processamento
   (C#) continuam valendo cubo.dimensoes / cubo.medidas — são recalculados por sync() a cada mudança,
   então o cubo "achatado" gravado no destino segue funcionando sem alterações no back-end.

   Este arquivo recebe as dependências do app.js (que é um IIFE fechado): CuboDinamico(ctx).
   ========================================================================== */
window.CuboDinamico = function (ctx) {
  'use strict';
  const { S, A, XL, $, esc, ic, IC, xlNum, toast, dirty, renderLeft, renderRight, renderRibbon,
    openModal, copiarTexto, rbB, rbG, rbC, rbM, SEL, blankSheet } = ctx;

  /* ------------------------------------------------------------------ constantes */
  const AGG = { soma: 'Soma', media: 'Média', contagem: 'Contagem', distintos: 'Contagem distinta', min: 'Mínimo', max: 'Máximo' };
  const BACK = ['soma', 'media', 'contagem', 'min', 'max'];        // agregações que o processamento (C#) sabe gerar
  const MOSTRAR = { valor: 'Valor', pctTotal: '% do total geral', pctLinha: '% do total da linha', pctCol: '% do total da coluna' };
  const MOSTRAR_CURTO = { pctTotal: '% total', pctLinha: '% linha', pctCol: '% coluna' };
  const TOPS = [0, 5, 10, 20, 50];
  const MAXLIN = 3000;                    // máximo de linhas desenhadas na tabela
  const SEP = '\u001f', TOT = '\u0000', VAZIO = '(vazio)';
  const DER = / \((Ano|Trimestre|Mês)\)$/;
  const TIPO_ROT = { num: '123', data: 'Dt', texto: 'Aa' };
  const CORES = ['var(--pri)', '#10b981', '#f59e0b', '#ec4899', '#8b5cf6', '#ef4444', '#14b8a6', '#64748b'];

  Object.assign(IC, {
    chart: '<path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/>',
    table: '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 10h18M9 4v16"/>',
    download: '<path d="M12 3v12M7 10l5 5 5-5M4 21h16"/>',
    expand: '<path d="M7 9l5-5 5 5M7 15l5 5 5-5"/>',
    collapse: '<path d="M7 5l5 5 5-5M7 19l5-5 5 5"/>',
    heat: '<rect x="3" y="3" width="8" height="8" rx="1.5"/><rect x="13" y="3" width="8" height="8" rx="1.5"/><rect x="3" y="13" width="8" height="8" rx="1.5"/><rect x="13" y="13" width="8" height="8" rx="1.5"/>',
    top: '<path d="M4 6h16M4 12h10M4 18h5"/>',
    gbarh: '<path d="M3 4v16M3 6h12M3 12h17M3 18h8"/>',
    gstack: '<path d="M4 20h16"/><rect x="6" y="9" width="4" height="11"/><rect x="14" y="4" width="4" height="16"/><path d="M6 15h4M14 11h4"/>',
    gline: '<path d="M3 3v18h18"/><path d="M6 16l4-5 4 3 6-8"/>',
    garea: '<path d="M3 20V12l5-5 4 3 8-6v16z"/>',
    gpie: '<circle cx="12" cy="12" r="9"/><path d="M12 3v9h9"/>',
    gdonut: '<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3.5"/>',
  });
  /* tipos de gráfico do cubo */
  const GRAF = {
    barras: { n: 'Barras', i: 'gbarh', d: 'Barras horizontais, boas para nomes longos' },
    colunas: { n: 'Colunas', i: 'chart', d: 'Colunas verticais lado a lado' },
    empilhadas: { n: 'Colunas empilhadas', i: 'gstack', d: 'Soma das séries por categoria (só valores positivos)' },
    linhas: { n: 'Linhas', i: 'gline', d: 'Evolução entre categorias (ex.: meses)' },
    area: { n: 'Área', i: 'garea', d: 'Linhas com a área preenchida' },
    pizza: { n: 'Pizza', i: 'gpie', d: 'Participação de cada item no total (usa a 1ª série, só positivos)' },
    rosca: { n: 'Rosca', i: 'gdonut', d: 'Pizza com o total no centro' },
  };
  const CORES12 = [...CORES, '#0ea5e9', '#84cc16', '#f97316', '#a855f7'];

  /* Fonte dos dados: a prévia vem limitada (200 linhas); quando o C# suporta, 'cubo.dados' traz TODAS e fica em preview.completo */
  const fonte = () => { const pv = S.preview; return pv ? (pv.completo || pv) : null; };
  const LIMITES = [10000, 100000, 1000000, 0];                       // 0 = todas as linhas
  const rotLim = v => v ? v.toLocaleString('pt-BR') : 'Todas';
  const CUBO = { limite: 1000000, side: true, faixa: true, giro: true, pausaAte: 0, q: '', pq: '', fech: new Set(), view: null, pop: null, drag: null, cache: null, campos: null, unicos: new Map() };
  try { CUBO.side = localStorage.getItem('da.cubo.side') !== '0'; CUBO.faixa = localStorage.getItem('da.cubo.faixa') !== '0'; CUBO.giro = localStorage.getItem('da.cubo.giro') !== '0'; const l = localStorage.getItem('da.cubo.limite'); if (l !== null && LIMITES.includes(+l)) CUBO.limite = +l; } catch (e) { }

  /* ------------------------------------------------------------------ formatação */
  const fmtNum = v => v.toLocaleString('pt-BR', { minimumFractionDigits: Number.isInteger(v) ? 0 : 2, maximumFractionDigits: Math.abs(v) < 1 ? 4 : 2 });
  const fmtPct = p => p.toLocaleString('pt-BR', { style: 'percent', minimumFractionDigits: 1, maximumFractionDigits: 1 });
  const fmtEixo = (v, pct) => pct ? v.toLocaleString('pt-BR', { style: 'percent', maximumFractionDigits: 0 }) : v.toLocaleString('pt-BR', { notation: 'compact', maximumFractionDigits: 1 });

  /* ------------------------------------------------------------------ configuração do processo */
  function norm(c) {
    if (c.linhas === undefined) c.linhas = [...(c.dimensoes || [])];       // processo antigo: dimensões viram linhas
    if (!c.colunas) c.colunas = [];
    if (!c.valores) c.valores = (c.medidas || []).map(m => ({ campo: m.coluna || '', agg: m.agg, mostrar: 'valor' }));
    if (!c.filtros) c.filtros = [];
    if (!c.opc) c.opc = {};
    const d = { totLin: true, totCol: true, calor: false, grafico: false, topN: 0, ordem: null, medGraf: 0, tipoGraf: 'barras' };
    for (const k in d) if (c.opc[k] === undefined) c.opc[k] = d[k];
    return c;
  }
  const realCol = id => { const cols = S.preview?.colunas; return cols ? cols.includes(id) : !DER.test(id); };
  function sync(c) {     // mantém o formato "achatado" que o C# conhece
    c.dimensoes = [...new Set([...c.linhas, ...c.colunas].filter(realCol))];
    c.medidas = c.valores.filter(v => BACK.includes(v.agg) && (!v.campo || realCol(v.campo))).map(v => ({ coluna: v.campo || '', agg: v.agg }));
  }
  const rotValor = v => { const b = v.agg === 'contagem' && !v.campo ? 'Contagem de linhas' : AGG[v.agg] + (v.campo ? ' de ' + v.campo : '');
    return v.mostrar && v.mostrar !== 'valor' ? `${b} · ${MOSTRAR_CURTO[v.mostrar]}` : b; };
  const aditivo = agg => agg === 'soma' || agg === 'contagem';

  /* ------------------------------------------------------------------ campos (colunas + derivados de data) */
  function dataDe(s) {
    let m = s.match(/^(\d{1,2})\/(\d{1,2})\/(\d{4})/); if (m && +m[2] >= 1 && +m[2] <= 12) return [+m[3], +m[2], +m[1]];
    m = s.match(/^(\d{4})-(\d{2})-(\d{2})/); if (m && +m[2] >= 1 && +m[2] <= 12) return [+m[1], +m[2], +m[3]];
    return null;
  }
  function campos() {
    const pv = fonte(); if (!pv) return [];
    if (CUBO.campos && CUBO.campos.pv === pv) return CUBO.campos.lista;
    const rows = pv.corrigido, lista = [];
    pv.colunas.forEach((nome, i) => {
      let n = 0, num = 0, dt = 0;
      for (let r = 0; r < rows.length && n < 1000; r++) {
        const v = rows[r][i]; if (v == null) continue; const s = String(v).trim(); if (!s) continue;
        n++; if (xlNum(s) != null) num++; else if (dataDe(s)) dt++;
      }
      const tipo = n && num / n >= 0.9 ? 'num' : n && dt / n >= 0.9 ? 'data' : 'texto';
      lista.push({ id: nome, i, tipo });
      if (tipo === 'data') [['ano', 'Ano'], ['tri', 'Trimestre'], ['mes', 'Mês']].forEach(([der, r]) => lista.push({ id: `${nome} (${r})`, i, tipo: 'texto', der, base: nome }));
    });
    CUBO.campos = { pv, lista }; return lista;
  }
  function pega(f) {     // função linha -> texto da dimensão
    const i = f.i;
    if (f.der) return r => { const d = dataDe(String(r[i] ?? '').trim()); return !d ? VAZIO : f.der === 'ano' ? String(d[0]) : f.der === 'tri' ? 'T' + Math.ceil(d[1] / 3) : String(d[1]).padStart(2, '0'); };
    return r => { const v = r[i]; if (v == null) return VAZIO; const s = String(v).trim(); return s === '' ? VAZIO : s; };
  }
  function cmpNat(a, b) {
    if (a === b) return 0; if (a === VAZIO) return 1; if (b === VAZIO) return -1;
    const x = xlNum(a), y = xlNum(b); if (x != null && y != null) return x - y || a.localeCompare(b, 'pt-BR');
    const da = dataDe(a), db = dataDe(b); if (da && db) return (da[0] - db[0]) || (da[1] - db[1]) || (da[2] - db[2]);
    return a.localeCompare(b, 'pt-BR', { numeric: true, sensitivity: 'base' });
  }
  const cmpPath = (a, b) => { for (let i = 0; i < a.length; i++) { const d = cmpNat(a[i], b[i]); if (d) return d; } return 0; };
  function unicos(id) {   // valores distintos de um campo (com contagem) — para o filtro
    const pv = fonte(), k = id, ch = CUBO.unicos.get(k); if (ch && ch.pv === pv) return ch.lista;
    const f = campos().find(x => x.id === id); if (!f) return [];
    const g = pega(f), m = new Map(); for (const r of pv.corrigido) { const v = g(r); m.set(v, (m.get(v) || 0) + 1); }
    const lista = [...m].map(([v, n]) => ({ v, n })).sort((a, b) => cmpNat(a.v, b.v));
    CUBO.unicos.set(k, { pv, lista }); return lista;
  }

  /* ------------------------------------------------------------------ motor de agregação */
  function valorAcc(q, agg) {
    if (!q || !q.c) return null;
    switch (agg) { case 'soma': return q.s; case 'media': return q.s / q.c; case 'min': return q.mn; case 'max': return q.mx; case 'distintos': return q.set.size; default: return q.c; }
  }
  function motor(pv, c) {
    const lista = campos(), porId = new Map(lista.map(f => [f.id, f])), avisos = new Set();
    const ok = id => { if (porId.has(id)) return true; avisos.add(`O campo “${id}” não existe nos dados atuais — ignorado.`); return false; };
    const L = c.linhas.filter(ok).map(id => porId.get(id)), C = c.colunas.filter(ok).map(id => porId.get(id));
    let V = c.valores.filter(v => !v.campo || ok(v.campo)).map(v => ({ ...v, f: v.campo ? porId.get(v.campo) : null }));
    const implicito = !V.length;
    if (implicito) V = [{ campo: '', agg: 'contagem', mostrar: 'valor', f: null }];
    const Fil = c.filtros.filter(x => x.sel && ok(x.campo)).map(x => ({ g: pega(porId.get(x.campo)), sel: new Set(x.sel) }));
    const Lg = L.map(pega), Cg = C.map(pega);
    const med = V.map(v => {
      if (!v.f) return () => 1;                                                   // contagem de linhas
      const i = v.f.i, g = v.f.der ? pega(v.f) : null;
      if (v.agg === 'distintos') { const gg = g || pega(v.f); return r => { const s = gg(r); return s === VAZIO ? null : s; }; }
      if (v.agg === 'contagem') return r => { const x = r[i]; return x == null || String(x).trim() === '' ? null : 1; };
      return g ? r => xlNum(g(r)) : r => xlNum(r[i]);
    });
    const novo = () => V.map(v => ({ c: 0, s: 0, mn: Infinity, mx: -Infinity, set: v.agg === 'distintos' && v.f ? new Set() : null }));
    const acum = (a, x) => { for (let j = 0; j < x.length; j++) { const val = x[j]; if (val == null) continue; const q = a[j]; q.c++;
      if (q.set) q.set.add(val); else { q.s += val; if (val < q.mn) q.mn = val; if (val > q.mx) q.mx = val; } } };
    const nos = new Map(), cols = new Map(), tot = C.length ? TOT : '';
    const no = (key, path) => { let n = nos.get(key); if (!n) nos.set(key, n = { key, path, nivel: path.length, cel: new Map() }); return n; };
    const cel = (n, ck) => { let a = n.cel.get(ck); if (!a) n.cel.set(ck, a = novo()); return a; };
    let usadas = 0; const achou = V.map(() => 0);
    const passa = r => !Fil.length || Fil.every(f => f.sel.has(f.g(r)));
    for (const r of pv.corrigido) {
      if (!passa(r)) continue; usadas++;
      const rp = Lg.map(g => g(r)), cp = Cg.map(g => g(r)), ck = C.length ? cp.join(SEP) : '', x = med.map(m => m(r)); x.forEach((val, j) => { if (val != null) achou[j]++; });
      for (let lv = 0; lv <= rp.length; lv++) {
        const path = rp.slice(0, lv), n = no(path.join(SEP), path);
        acum(cel(n, ck), x); if (C.length) acum(cel(n, TOT), x);
      }
      if (C.length && !cols.has(ck)) cols.set(ck, cp);
    }
    /* Soma/Média/Mín/Máx num campo sem números ficariam em branco: avisa em vez de deixar o usuário sem resposta */
    V.forEach((v, j) => { if (usadas && v.f && !achou[j] && ['soma', 'media', 'min', 'max'].includes(v.agg)) avisos.add(`“${v.campo}” não tem valores numéricos, então ${AGG[v.agg]} fica em branco. Clique no valor em Valores e escolha Contagem ou Contagem distinta.`); });
    const colunas = [...cols].map(([key, path]) => ({ key, path })).sort((a, b) => cmpPath(a.path, b.path));
    const filhos = new Map();
    for (const n of nos.values()) { if (!n.nivel) continue; const pk = n.path.slice(0, -1).join(SEP); (filhos.get(pk) || filhos.set(pk, []).get(pk)).push(n); }
    const grand = nos.get('') || { key: '', path: [], nivel: 0, cel: new Map() };
    let nFolhas = 0; if (usadas) nFolhas = L.length ? [...nos.values()].filter(n => n.nivel === L.length).length : 1;
    return { L, C, V, implicito, nos, cols: colunas, filhos, grand, tot, usadas, total: pv.corrigido.length, nFolhas, avisos: [...avisos], Lg, Cg, passa };
  }
  function calc() {
    const pv = fonte(); if (!pv) return null;
    const c = norm(S.atual.cubo), sig = JSON.stringify([c.linhas, c.colunas, c.valores, c.filtros]);
    if (CUBO.cache && CUBO.cache.pv === pv && CUBO.cache.sig === sig) return CUBO.cache.res;
    const res = motor(pv, c); CUBO.cache = { pv, sig, res }; return res;
  }

  /* ------------------------------------------------------------------ modelo (ordenação, Top N, células, cabeçalho) */
  function modelo(res, c, limite = MAXLIN) {
    const o = c.opc, { L, C, V, cols, filhos, grand, tot } = res;
    const vc = [];
    (C.length ? cols : [{ key: '', path: [] }]).forEach(col => V.forEach((v, j) => vc.push({ ck: col.key, path: col.path, j, tot: false })));
    if (C.length && o.totCol) V.forEach((v, j) => vc.push({ ck: TOT, path: [], j, tot: true }));

    const celula = (n, k) => {
      const x = vc[k], v = V[x.j], raw = valorAcc(n.cel.get(x.ck)?.[x.j], v.agg);
      if (raw == null) return { v: null, t: '' };
      const m = v.mostrar || 'valor';
      if (m !== 'valor' && aditivo(v.agg)) {
        const d = m === 'pctTotal' ? valorAcc(grand.cel.get(tot)?.[x.j], v.agg) : m === 'pctLinha' ? valorAcc(n.cel.get(tot)?.[x.j], v.agg) : valorAcc(grand.cel.get(x.ck)?.[x.j], v.agg);
        const p = d ? raw / d : null; return { v: p, t: p == null ? '' : fmtPct(p), p: true };
      }
      return { v: raw, t: fmtNum(raw) };
    };

    let ord = o.ordem; if (!ord && o.topN > 0) ord = { col: tot, med: 0, dir: 'desc' };
    const ordOk = ord && V[ord.med];
    const cmpNo = (a, b) => {
      if (ordOk) { const x = valorAcc(a.cel.get(ord.col)?.[ord.med], V[ord.med].agg), y = valorAcc(b.cel.get(ord.col)?.[ord.med], V[ord.med].agg);
        if (x != null || y != null) { if (x == null) return 1; if (y == null) return -1; if (x !== y) return ord.dir === 'asc' ? x - y : y - x; } }
      return cmpNat(a.path.at(-1), b.path.at(-1));
    };
    const memo = new Map(), kids = key => { let a = memo.get(key); if (!a) memo.set(key, a = (filhos.get(key) || []).slice().sort(cmpNo)); return a; };

    const linhas = [], nodes = []; let omit = 0, cortados = 0;
    const push = (n, nivel, rot, tipo) => {
      if (tipo !== 'tot' && linhas.length >= limite) { omit++; return null; }
      const id = nodes.push(n) - 1, tem = tipo === 'no' && !!filhos.get(n.key)?.length;
      const row = { id, nivel, rot, tipo, tem, aberto: tem && !CUBO.fech.has(n.key), n, path: n.path, cels: vc.map((_, k) => celula(n, k)) };
      linhas.push(row); return row;
    };
    if (!L.length) push(grand, 0, 'Total', 'tot');
    else {
      let top = kids(''); if (o.topN > 0 && top.length > o.topN) { cortados = top.length - o.topN; top = top.slice(0, o.topN); }
      const visita = (n, nivel) => { const r = push(n, nivel, n.path.at(-1), 'no'); if (r && r.tem && r.aberto) kids(n.key).forEach(f => visita(f, nivel + 1)); };
      top.forEach(n => visita(n, 1));
      if (o.totLin) push(grand, 0, 'Total geral', 'tot');
    }

    if (o.calor) {     // mapa de calor: escala por valor, só nas linhas folha
      const ext = V.map(() => [Infinity, -Infinity]), folha = r => r.tipo === 'no' && !r.tem;
      linhas.forEach(r => { if (folha(r)) r.cels.forEach((x, k) => { if (!vc[k].tot && x.v != null) { const e = ext[vc[k].j]; if (x.v < e[0]) e[0] = x.v; if (x.v > e[1]) e[1] = x.v; } }); });
      linhas.forEach(r => { if (folha(r)) r.cels.forEach((x, k) => { const e = ext[vc[k].j]; if (!vc[k].tot && x.v != null && e[1] > e[0]) x.calor = (x.v - e[0]) / (e[1] - e[0]); }); });
    }

    const cab = [], nHead = C.length ? C.length + (V.length > 1 ? 1 : 0) : 1;
    const rotL = L.length ? L.map(f => f.id).join(' › ') : 'Linhas';
    if (!C.length) cab.push([{ corner: true, rs: 1, t: rotL }, ...V.map((v, j) => ({ t: rotValor(v), k: j, cls: 'm' }))]);
    else {
      for (let lv = 0; lv < C.length; lv++) {
        const row = []; if (lv === 0) row.push({ corner: true, rs: nHead, t: rotL, sub: V.length === 1 ? rotValor(V[0]) : '' });
        for (let i = 0; i < cols.length;) {
          const pre = cols[i].path.slice(0, lv + 1).join(SEP); let n = 0;
          while (i + n < cols.length && cols[i + n].path.slice(0, lv + 1).join(SEP) === pre) n++;
          const x = { t: cols[i].path[lv], cs: n * V.length, cls: lv === C.length - 1 ? 'leaf' : 'grp' };
          if (lv === C.length - 1 && V.length === 1) x.k = i;
          row.push(x); i += n;
        }
        if (lv === 0 && o.totCol) row.push({ t: 'Total', cs: V.length, rs: C.length, cls: 'grp tot', k: V.length === 1 ? cols.length : undefined });
        cab.push(row);
      }
      if (V.length > 1) { const row = [];
        cols.forEach((_, ci) => V.forEach((v, j) => row.push({ t: rotValor(v), k: ci * V.length + j, cls: 'm' })));
        if (o.totCol) V.forEach((v, j) => row.push({ t: rotValor(v), k: cols.length * V.length + j, cls: 'm tot' }));
        cab.push(row); }
    }
    return { cab, linhas, vc, nodes, V, L, C, cortados, omit, nHead, kids, celula };
  }

  /* ------------------------------------------------------------------ desenho: tabela e gráfico */
  const ALT = 28;

  /* ---- layout tabular (como a tabela dinâmica do Cockpit / Excel "formato tabular"):
     cada campo de linha ocupa a sua coluna e o valor repetido vira uma célula mesclada (rowspan) centralizada;
     só as linhas "folha" (ou grupos recolhidos) mostram valores; subtotais por grupo são opcionais (opc.subtot). */
  function tabPlano(m, c) {
    const nL = m.L.length, porKey = new Map(m.linhas.filter(r => r.tipo === 'no').map(r => [r.n.key, r])), out = [], span = new Map();
    const emite = (d, cadeia) => { const i = out.length; d.cadeia = cadeia; out.push(d); cadeia.forEach(a => { let q = span.get(a.id); if (!q) span.set(a.id, q = { i, n: 0 }); q.n++; }); };
    const visita = (r, cadeia) => {
      const aqui = [...cadeia, r];
      if (!r.tem || !r.aberto) return emite({ k: 'folha', r }, aqui);
      m.kids(r.n.key).forEach(f => { const fr = porKey.get(f.key); if (fr) visita(fr, aqui); });
      if (c.opc.subtot) emite({ k: 'sub', r }, cadeia);
    };
    m.linhas.filter(r => r.tipo === 'no' && r.nivel === 1).forEach(r => visita(r, []));
    const tot = m.linhas.find(r => r.tipo === 'tot'); if (tot) emite({ k: 'tot', r: tot }, []);
    return { nL, linhas: out, span };
  }
  function cantosTab(m, x) {
    return m.L.map((f, i) => `<th class="pv-corner pv-ctab" rowspan="${x.rs}"><b>${esc(f.id)}</b>${x.sub && i === m.L.length - 1 ? `<small>${esc(x.sub)}</small>` : ''}</th>`).join('');
  }
  function corpoTab(m) {
    const { nL, linhas, span } = tabPlano(m, { opc: norm(S.atual.cubo).opc });
    const caret = r => r.tem ? `<button class="pv-cr ${r.aberto ? 'open' : ''}" data-act="cvtog" data-n="${r.id}" title="${r.aberto ? 'Recolher' : 'Expandir'}">${ic('caret', 12)}</button>` : '';
    return linhas.map((d, i) => {
      let h = '';
      d.cadeia.forEach(a => {
        const q = span.get(a.id); if (q.i !== i) return;
        const propria = d.k === 'folha' && a === d.r, cs = propria ? nL - a.nivel + 1 : 1;
        h += `<th class="pv-rh pv-mg${propria ? ' pv-lf' : ''}" ${q.n > 1 ? `rowspan="${q.n}"` : ''} ${cs > 1 ? `colspan="${cs}"` : ''}>${caret(a)}<span class="t" title="${esc(a.rot)}">${esc(a.rot)}</span></th>`;
      });
      if (d.k === 'sub') h += `<th class="pv-rh pv-st" colspan="${nL - d.r.nivel + 1}"><span class="t">Total ${esc(d.r.rot)}</span></th>`;
      if (d.k === 'tot') h += `<th class="pv-rh pv-st" colspan="${nL}"><span class="t">${esc(d.r.rot)}</span></th>`;
      const r = d.r;
      return `<tr class="${d.k === 'tot' ? 'tot' : d.k === 'sub' ? 'sub' : ''}">${h}`
        + r.cels.map((x, k) => `<td class="num ${m.vc[k].tot ? 'tot' : ''}" data-n="${r.id}" data-k="${k}" ${x.calor != null && d.k === 'folha' ? `style="background:color-mix(in srgb, var(--pri) ${Math.round(8 + x.calor * 42)}%, transparent)"` : ''}>${esc(x.t)}</td>`).join('') + '</tr>';
    }).join('');
  }
  function tabela(m, c) {
    const ord = c.opc.ordem, tab = c.opc.layout === 'tab' && m.L.length > 0;     // tabular: um campo de linha por coluna, células mescladas
    const hc = (x, lv) => {
      if (x.corner && tab) return cantosTab(m, x);
      if (x.corner) return `<th class="pv-corner" rowspan="${x.rs}"><b>${esc(x.t)}</b>${x.sub ? `<small>${esc(x.sub)}</small>` : ''}</th>`;
      const vcx = x.k != null ? m.vc[x.k] : null, on = vcx && ord && ord.col === vcx.ck && ord.med === vcx.j;
      return `<th class="pv-ch ${x.cls || ''} ${vcx ? 'srt' : ''}" ${x.cs > 1 ? `colspan="${x.cs}"` : ''} ${x.rs > 1 ? `rowspan="${x.rs}"` : ''} style="top:${lv * ALT}px" ${vcx ? `data-act="cvsort" data-k="${x.k}" title="Classificar por esta coluna"` : ''}>${esc(x.t)}${on ? `<i>${ord.dir === 'asc' ? '▲' : '▼'}</i>` : ''}</th>`;
    };
    const corpo = tab ? corpoTab(m) : m.linhas.map(r => `<tr class="${r.tipo === 'tot' ? 'tot' : r.tem ? 'sub' : ''}"><th class="pv-rh" style="padding-left:${8 + r.nivel * 16}px">`
      + `${r.tem ? `<button class="pv-cr ${r.aberto ? 'open' : ''}" data-act="cvtog" data-n="${r.id}" title="${r.aberto ? 'Recolher' : 'Expandir'}">${ic('caret', 12)}</button>` : '<span class="pv-cr sp"></span>'}`
      + `<span class="t" title="${esc(r.rot)}">${esc(r.rot)}</span></th>`
      + r.cels.map((x, k) => `<td class="num ${m.vc[k].tot ? 'tot' : ''}" data-n="${r.id}" data-k="${k}" ${x.calor != null ? `style="background:color-mix(in srgb, var(--pri) ${Math.round(8 + x.calor * 42)}%, transparent)"` : ''}>${esc(x.t)}</td>`).join('') + '</tr>').join('');
    return `<table class="pv-t"><thead>${m.cab.map((row, lv) => `<tr>${row.map(x => hc(x, lv)).join('')}</tr>`).join('')}</thead><tbody>${corpo}</tbody></table>`;
  }

  function grafico(m, c) {
    const t = GRAF[c.opc.tipoGraf] ? c.opc.tipoGraf : 'barras';
    return t === 'barras' ? graficoBarras(m, c) : graficoGeral(m, c, t);
  }

  /* colunas, empilhadas, linhas, área, pizza e rosca */
  function graficoGeral(m, c, tipo) {
    const o = c.opc, V = m.V, j = Math.min(o.medGraf || 0, V.length - 1), v = V[j], circ = tipo === 'pizza' || tipo === 'rosca';
    if (!m.L.length) return `<div class="pv-vazio">${ic('chart', 28)}<h4>Gráfico</h4><p>Defina ao menos um campo em <b>Linhas</b> para desenhar o gráfico.</p></div>`;
    const cats = m.linhas.filter(r => r.tipo === 'no' && r.nivel === 1).slice(0, circ ? 12 : 30);
    if (!cats.length) return `<div class="pv-vazio">${ic('chart', 28)}<h4>Sem dados</h4><p>Nenhuma linha atende aos filtros atuais.</p></div>`;
    const ks = m.vc.map((x, k) => k).filter(k => !m.vc[k].tot && m.vc[k].j === j).slice(0, circ ? 1 : 8);
    const nome = k => m.vc[k].path.length ? m.vc[k].path.join(' / ') : rotValor(v), pct = cats.some(r => ks.some(k => r.cels[k].p));
    const cut = (t, n) => t.length > n ? t.slice(0, n - 1) + '…' : t, cor = i => CORES12[i % CORES12.length];
    const titulo = `<div class="pv-gt"><b>${esc(rotValor(v))}</b> por ${esc(m.L[0].id)}</div>`;
    let nota = [m.linhas.filter(r => r.tipo === 'no' && r.nivel === 1).length > cats.length ? `Mostrando as ${cats.length} primeiras linhas do 1º nível.` : '', m.vc.filter(x => !x.tot && x.j === j).length > ks.length ? `Mostrando as ${ks.length} primeiras colunas.` : ''];

    if (circ) {                                                         // ---------- pizza / rosca
      const k = ks[0], todos = cats.map(r => ({ rot: r.rot, v: r.cels[k].v, t: r.cels[k].t })), itens = todos.filter(x => x.v != null && x.v > 0);
      const tot = itens.reduce((a, x) => a + x.v, 0);
      if (!itens.length) return `<div class="pv-graf">${titulo}<div class="pv-vazio">${ic('chart', 28)}<h4>Sem valores positivos</h4><p>Pizza e rosca só mostram valores maiores que zero. Escolha outro tipo de gráfico.</p></div></div>`;
      if (todos.length > itens.length) nota.push(`${todos.length - itens.length} item(ns) sem valor positivo ficaram de fora.`);
      if (ks.length === 1 && m.vc.filter(x => !x.tot && x.j === j).length > 1) nota.push('Pizza usa só a primeira coluna do cubo.');
      const cx = 200, cy = 200, R = 180, r0 = tipo === 'rosca' ? 108 : 0, P = (a, r) => `${(cx + r * Math.cos(a)).toFixed(2)} ${(cy + r * Math.sin(a)).toFixed(2)}`;
      let a = -Math.PI / 2;
      const fatias = itens.length === 1
        ? `<circle cx="${cx}" cy="${cy}" r="${R}" style="fill:${cor(0)}"><title>${esc(itens[0].rot)}: ${esc(itens[0].t)} (100%)</title></circle>${r0 ? `<circle cx="${cx}" cy="${cy}" r="${r0}" class="furo"/>` : ''}`
        : itens.map((x, i) => {
          const f = x.v / tot, a1 = a + f * 2 * Math.PI, big = f > .5 ? 1 : 0, mid = (a + a1) / 2;
          const d = r0 ? `M${P(a, R)} A${R} ${R} 0 ${big} 1 ${P(a1, R)} L${P(a1, r0)} A${r0} ${r0} 0 ${big} 0 ${P(a, r0)}Z` : `M${cx} ${cy} L${P(a, R)} A${R} ${R} 0 ${big} 1 ${P(a1, R)}Z`;
          const rl = (R + r0) / 2, lab = f >= .05 ? `<text x="${cx + rl * Math.cos(mid)}" y="${cy + rl * Math.sin(mid) + 4}" text-anchor="middle" class="pl">${Math.round(f * 100)}%</text>` : '';
          a = a1; return `<path d="${d}" class="fatia" style="fill:${cor(i)}"><title>${esc(x.rot)}: ${esc(x.t)} (${(f * 100).toFixed(1).replace('.', ',')}%)</title></path>${lab}`;
        }).join('');
      const centro = r0 ? `<text x="${cx}" y="${cy - 2}" text-anchor="middle" class="ct">${esc(pct ? fmtPct(tot) : fmtNum(tot))}</text><text x="${cx}" y="${cy + 16}" text-anchor="middle" class="ax">total</text>` : '';
      const lista = itens.map((x, i) => `<li><i style="background:${cor(i)}"></i><span class="t" title="${esc(x.rot)}">${esc(cut(x.rot, 30))}</span><b>${esc(x.t)}</b><small>${(x.v / tot * 100).toFixed(1).replace('.', ',')}%</small></li>`).join('');
      return `<div class="pv-graf">${titulo}<div class="pv-pie"><svg class="pv-svg pie" viewBox="0 0 400 400" width="400" height="400" role="img">${fatias}${centro}</svg><ul class="pv-pl">${lista}</ul></div>${nota.filter(Boolean).length ? `<p class="hint">${nota.filter(Boolean).join(' ')}</p>` : ''}</div>`;
    }

    // ---------- eixos: colunas, empilhadas, linhas, área
    const n = cats.length, W = 900, H = 400, L0 = 66, R0 = 24, T0 = 22, B0 = n > 8 ? 100 : 58, pw = W - L0 - R0, ph = H - T0 - B0, band = pw / n, stack = tipo === 'empilhadas';
    const dado = ks.map(k => cats.map(r => r.cels[k].v));
    let vmin, vmax;
    if (stack) { vmin = 0; vmax = Math.max(0, ...cats.map((_, ci) => dado.reduce((s, sr) => s + Math.max(0, sr[ci] ?? 0), 0))); if (dado.some(sr => sr.some(x => x != null && x < 0))) nota.push('Valores negativos não entram no empilhado.'); }
    else { const vs = dado.flat().filter(x => x != null); vmin = Math.min(0, ...vs); vmax = Math.max(0, ...vs); }
    if (vmax === vmin) vmax = vmin + 1;
    const y = x => T0 + ph - (x - vmin) / (vmax - vmin) * ph, y0 = y(0), cxs = ci => L0 + band * (ci + .5);
    const ticks = Array.from({ length: 6 }, (_, i) => vmin + i * (vmax - vmin) / 5);
    const grade = ticks.map(t => `<line x1="${L0}" x2="${W - R0}" y1="${y(t)}" y2="${y(t)}" class="g"/><text x="${L0 - 8}" y="${y(t) + 4}" text-anchor="end" class="ax">${esc(fmtEixo(t, pct))}</text>`).join('');
    const rot = n > 8;
    const eixoX = cats.map((r, ci) => `<text x="${cxs(ci)}" y="${H - B0 + 18}" ${rot ? `text-anchor="end" transform="rotate(-35 ${cxs(ci)} ${H - B0 + 18})"` : 'text-anchor="middle"'}><title>${esc(r.rot)}</title>${esc(cut(r.rot, rot ? 18 : 16))}</text>`).join('');
    const rotulos = ks.length === 1 && n <= 14;
    let marcas = '';
    if (tipo === 'colunas') {
      const bw = Math.max(4, Math.min(46, band * .8 / ks.length));
      marcas = cats.map((r, ci) => ks.map((k, si) => { const x = dado[si][ci]; if (x == null) return ''; const bx = cxs(ci) - bw * ks.length / 2 + si * bw, yy = Math.min(y(x), y0);
        return `<rect x="${bx}" y="${yy}" width="${bw - 2}" height="${Math.max(1, Math.abs(y(x) - y0))}" rx="2" style="fill:${cor(si)}"><title>${esc(r.rot)} — ${esc(nome(k))}: ${esc(r.cels[k].t)}</title></rect>`
          + (rotulos ? `<text x="${bx + (bw - 2) / 2}" y="${x >= 0 ? yy - 5 : yy + Math.abs(y(x) - y0) + 12}" text-anchor="middle" class="vl">${esc(r.cels[k].t)}</text>` : ''); }).join('')).join('');
    } else if (stack) {
      const bw = Math.max(8, Math.min(64, band * .7));
      marcas = cats.map((r, ci) => { let acc = 0; return ks.map((k, si) => { const x = Math.max(0, dado[si][ci] ?? 0); if (!x) return ''; const yt = y(acc + x), yb = y(acc); acc += x;
        return `<rect x="${cxs(ci) - bw / 2}" y="${yt}" width="${bw}" height="${Math.max(1, yb - yt)}" style="fill:${cor(si)}"><title>${esc(r.rot)} — ${esc(nome(k))}: ${esc(r.cels[k].t)}</title></rect>`; }).join(''); }).join('');
    } else {                                                                              // linhas / área
      marcas = ks.map((k, si) => {
        const trechos = []; let atual = [];                                  // valores vazios interrompem a linha
        cats.forEach((r, ci) => { const x = dado[si][ci]; if (x == null) { if (atual.length) trechos.push(atual); atual = []; } else atual.push([cxs(ci), y(x)]); });
        if (atual.length) trechos.push(atual);
        const linhas = trechos.map(t => `<path d="M${t.map(p => p.join(' ')).join(' L')}" class="ln" style="stroke:${cor(si)}"/>`).join('');
        const areas = tipo === 'area' ? trechos.map(t => `<path d="M${t[0][0]} ${y0} L${t.map(p => p.join(' ')).join(' L')} L${t[t.length - 1][0]} ${y0}Z" style="fill:${cor(si)};opacity:.18"/>`).join('') : '';
        const pts = cats.map((r, ci) => { const x = dado[si][ci]; if (x == null) return ''; return `<circle cx="${cxs(ci)}" cy="${y(x)}" r="3.6" style="fill:${cor(si)}"><title>${esc(r.rot)} — ${esc(nome(k))}: ${esc(r.cels[k].t)}</title></circle>`
          + (rotulos ? `<text x="${cxs(ci)}" y="${y(x) - 9}" text-anchor="middle" class="vl">${esc(r.cels[k].t)}</text>` : ''); }).join('');
        return areas + linhas + pts;
      }).join('');
    }
    const leg = ks.length > 1 || (ks.length && m.vc[ks[0]].path.length) ? `<div class="pv-leg">${ks.map((k, si) => `<span><i style="background:${cor(si)}"></i>${esc(nome(k))}</span>`).join('')}</div>` : '';
    return `<div class="pv-graf">${titulo}${leg}<svg class="pv-svg" viewBox="0 0 ${W} ${H}" width="100%" role="img">${grade}<line x1="${L0}" x2="${W - R0}" y1="${y0}" y2="${y0}" class="z"/>${marcas}${eixoX}</svg>${nota.filter(Boolean).length ? `<p class="hint">${nota.filter(Boolean).join(' ')}</p>` : ''}</div>`;
  }

  function graficoBarras(m, c) {
    const o = c.opc, V = m.V, j = Math.min(o.medGraf || 0, V.length - 1), v = V[j];
    const cats = m.linhas.filter(r => r.tipo === 'no' && r.nivel === 1).slice(0, 25);
    if (!m.L.length) return `<div class="pv-vazio">${ic('chart', 28)}<h4>Gráfico</h4><p>Defina ao menos um campo em <b>Linhas</b> para desenhar o gráfico.</p></div>`;
    if (!cats.length) return `<div class="pv-vazio">${ic('chart', 28)}<h4>Sem dados</h4><p>Nenhuma linha atende aos filtros atuais.</p></div>`;
    const ks = m.vc.map((x, k) => k).filter(k => !m.vc[k].tot && m.vc[k].j === j).slice(0, 8);
    const nome = k => m.vc[k].path.length ? m.vc[k].path.join(' / ') : rotValor(v), pct = cats.some(r => ks.some(k => r.cels[k].p));
    const vals = cats.flatMap(r => ks.map(k => r.cels[k].v)).filter(x => x != null);
    let vmin = Math.min(0, ...vals), vmax = Math.max(0, ...vals); if (vmax === vmin) vmax = vmin + 1;
    const W = 900, lab = 200, dir = 80, bh = 14, gap = 12, top = 24, rowH = ks.length * bh + gap, H = top + cats.length * rowH + 8;
    const sx = x => lab + (x - vmin) / (vmax - vmin) * (W - lab - dir), x0 = sx(0);
    const ticks = Array.from({ length: 5 }, (_, i) => vmin + i * (vmax - vmin) / 4);
    const cut = (s, n) => s.length > n ? s.slice(0, n - 1) + '…' : s;
    const grade = ticks.map(t => `<line x1="${sx(t)}" x2="${sx(t)}" y1="${top - 6}" y2="${H - 6}" class="g"/><text x="${sx(t)}" y="${top - 10}" text-anchor="middle" class="ax">${esc(fmtEixo(t, pct))}</text>`).join('');
    const barras = cats.map((r, ci) => {
      const y = top + ci * rowH;
      return `<text x="${lab - 10}" y="${y + (ks.length * bh) / 2 + 4}" text-anchor="end"><title>${esc(r.rot)}</title>${esc(cut(r.rot, 28))}</text>`
        + ks.map((k, si) => { const x = r.cels[k].v; if (x == null) return ''; const a = Math.min(x0, sx(x)), w = Math.max(1, Math.abs(sx(x) - x0));
          return `<rect x="${a}" y="${y + si * bh}" width="${w}" height="${bh - 2}" rx="2" style="fill:${CORES[si % CORES.length]}"><title>${esc(r.rot)} — ${esc(nome(k))}: ${esc(r.cels[k].t)}</title></rect>`
            + (ks.length === 1 ? `<text x="${sx(x) + (x >= 0 ? 6 : -6)}" y="${y + bh - 3}" text-anchor="${x >= 0 ? 'start' : 'end'}" class="vl">${esc(r.cels[k].t)}</text>` : ''); }).join('');
    }).join('');
    const leg = ks.length > 1 || (ks.length && m.vc[ks[0]].path.length) ? `<div class="pv-leg">${ks.map((k, si) => `<span><i style="background:${CORES[si % CORES.length]}"></i>${esc(nome(k))}</span>`).join('')}</div>` : '';
    const nota = [cats.length >= 25 ? 'Mostrando as 25 primeiras linhas do 1º nível.' : '', m.vc.filter(x => !x.tot && x.j === j).length > 8 ? 'Mostrando as 8 primeiras colunas.' : ''].filter(Boolean).join(' ');
    return `<div class="pv-graf"><div class="pv-gt"><b>${esc(rotValor(v))}</b> por ${esc(m.L[0].id)}</div>${leg}`
      + `<svg class="pv-svg" viewBox="0 0 ${W} ${H}" width="100%" role="img">${grade}<line x1="${x0}" x2="${x0}" y1="${top - 6}" y2="${H - 6}" class="z"/>${barras}</svg>${nota ? `<p class="hint">${nota}</p>` : ''}</div>`;
  }

  /* ------------------------------------------------------------------ biblioteca de campos e construtor do cubo */
  const PAPEL = { l: 'Linhas', c: 'Colunas', v: 'Medidas', f: 'Filtros' };
  const emZona = (c, id) => ({ l: c.linhas.includes(id), c: c.colunas.includes(id), f: c.filtros.some(x => x.campo === id), v: c.valores.some(v => v.campo === id) });

  /* Lista de campos do cubo (à direita, como a tabela dinâmica do Excel): caixas de seleção + 4 áreas.
     Marcar um campo o coloca na área padrão (número → Valores; texto/data → Rótulos de linha); desmarcar remove de todas as áreas. */
  function lateral(c, lista) {
    const q = CUBO.q.trim().toLowerCase();
    const linha = f => { const z = emZona(c, f.id), usado = Object.values(z).some(Boolean);
      const usos = ['f', 'c', 'l', 'v'].filter(k => z[k]).map(k => `<i class="u ${k}" title="Em uso: ${PAPEL[k]}"></i>`).join('');
      return `<label class="pv-f ${f.der ? 'der' : ''} ${usado ? 'usado' : ''}" draggable="true" data-campo="${esc(f.id)}" ${q && !f.id.toLowerCase().includes(q) ? 'hidden' : ''}>`
        + `<input type="checkbox" data-cv="fchk" data-campo="${esc(f.id)}" ${usado ? 'checked' : ''}>`
        + `<span class="ty ${f.tipo}" title="${{ num: 'Número', data: 'Data', texto: 'Texto' }[f.tipo]}">${f.der ? '↳' : TIPO_ROT[f.tipo]}</span><span class="nm" title="${esc(f.id)}">${esc(f.id)}</span>${usos}</label>`; };
    const nd = c.linhas.length + c.colunas.length, nm = c.valores.length, nf = c.filtros.length;
    const pl = (n, u, p) => `${n} ${n === 1 ? u : p}`, resumo = !nd && !nm && !nf ? 'Cubo vazio' : [pl(nd, 'dimensão', 'dimensões'), pl(nm, 'medida', 'medidas'), nf ? pl(nf, 'filtro', 'filtros') : ''].filter(Boolean).join(' · ');
    return `<aside class="pv-side"><div class="pv-sh"><div class="pv-st"><b>Lista de campos do cubo</b><small>${resumo}</small></div>`
      + `<div class="pv-cubo">${cubo3d(c)}<button class="pvb-giro ${CUBO.giro ? 'on' : ''}" data-act="cvgiro" title="${CUBO.giro ? 'Parar o giro automático' : 'Girar automaticamente'}">${ic('refresh', 12)}</button></div></div>`
      + `<div class="pv-ajuda">Escolha os campos para adicionar ao cubo:</div><div class="pv-busca"><input type="text" id="pvq" placeholder="Buscar campo…" value="${esc(CUBO.q)}" autocomplete="off"></div>`
      + `<div class="pv-corpo"><div class="pv-fields">${lista.map(linha).join('') || '<p class="hint" style="padding:10px">Sem campos.</p>'}</div>${areas(c, lista)}</div>`
      + `<div class="pv-dica-rod">Arraste os campos entre as áreas. Arraste de volta para a lista para remover.</div></aside>`;
  }

  /* Cubo 3D (CSS 3D): frente = Linhas, topo = Colunas, lado direito = Medidas; a fatia âmbar no meio são os Filtros.
     Cada face acende quando a área tem campos. Arraste o cubo para girar; dois cliques voltam à posição inicial. */
  const ROT0 = { x: -24, y: -36 };
  const cuboRot = () => CUBO.rot || ROT0;
  function cubo3d(c) {
    const n = { l: c.linhas.length, c: c.colunas.length, v: c.valores.length, f: c.filtros.length };
    const nomes = { l: c.linhas, c: c.colunas, v: c.valores.map(v => v.campo), f: c.filtros.map(x => x.campo) };
    const face = (k, cls, t) => `<div class="cf ${cls} ${k} ${n[k] ? 'on' : ''}"><b>${t}</b>${n[k] ? `<span>${esc(nomes[k][0])}${n[k] > 1 ? ` +${n[k] - 1}` : ''}</span>` : '<span class="v">vazio</span>'}</div>`;
    const r = cuboRot();
    return `<div class="cube3d-wrap" title="Arraste para girar · dois cliques para centralizar"><div class="cube3d" style="transform:rotateX(${r.x}deg) rotateY(${r.y}deg)">`
      + face('l', 'fr', 'Linhas') + face('v', 'rt', 'Medidas') + face('c', 'tp', 'Colunas')
      + '<div class="cf bk"></div><div class="cf lf"></div><div class="cf bt"></div>'
      + `<div class="cf slice ${n.f ? 'on' : ''}"></div></div><div class="cube3d-sombra"></div></div>`;
  }
  function areas(c, lista) {
    const existe = id => lista.some(f => f.id === id);
    const dim = (z, arr) => arr.map((id, i) => `<span class="pv-c ${z} ${existe(id) ? '' : 'miss'}" draggable="true" data-z="${z}" data-i="${i}" data-campo="${esc(id)}" ${existe(id) ? '' : 'title="Este campo não existe nos dados atuais"'}><span class="nm" title="${esc(id)}">${esc(id)}</span><button class="pv-x" data-act="cvx" data-z="${z}" data-i="${i}" title="Remover">${ic('x', 11)}</button></span>`).join('');
    const fil = c.filtros.map((x, i) => `<span class="pv-c f ${existe(x.campo) ? '' : 'miss'}" draggable="true" data-z="f" data-i="${i}" data-campo="${esc(x.campo)}"><span class="nm" data-act="cvchip" data-z="f" data-i="${i}" title="Escolher valores">${esc(x.campo)}${x.sel ? ` <small>${x.sel.length}</small>` : ''}</span><button class="pv-x" data-act="cvx" data-z="f" data-i="${i}" title="Remover">${ic('x', 11)}</button></span>`).join('');
    const val = c.valores.map((v, i) => `<span class="pv-c v ${!v.campo || existe(v.campo) ? '' : 'miss'}" draggable="true" data-z="v" data-i="${i}" data-campo="${esc(v.campo)}"><span class="nm" data-act="cvchip" data-z="v" data-i="${i}" title="Resumir por / mostrar como">${esc(rotValor(v))}</span><button class="pv-x" data-act="cvx" data-z="v" data-i="${i}" title="Remover">${ic('x', 11)}</button></span>`).join('');
    const zona = (z, t, ico, corpo, n) => `<div class="pv-z z-${z} ${n ? 'cheia' : ''}" data-z="${z}"><div class="pv-zt"><span class="zi">${ic(ico, 13)}</span><b>${t}</b><span class="zn">${n || ''}</span></div><div class="pv-zb">${corpo || '<span class="pv-ph">Arraste campos para cá</span>'}</div></div>`;
    return `<div class="pv-areas">${zona('f', 'Filtros', 'filter', fil, c.filtros.length)}${zona('c', 'Rótulos de coluna', 'table', dim('c', c.colunas), c.colunas.length)}${zona('l', 'Rótulos de linha', 'list', dim('l', c.linhas), c.linhas.length)}${zona('v', 'Valores', 'chart', val, c.valores.length)}</div>`;
  }

  function carregarCompleto(pv) {
    pv.carga = 'carregando';
    window.Bridge.call('cubo.dados', { processo: S.atual, limite: CUBO.limite || 2147483647, somenteCorrigido: true }).then(r => { pv.completo = r; pv.carga = 'ok'; })
      .catch(e => { pv.carga = 'erro'; pv.cargaErro = e && e.message || 'erro desconhecido'; })
      .finally(() => { if (S.preview === pv && S.tab === 'cubo') refrescar(); });
  }
  function html() {
    const pv = S.preview;
    if (!pv) return blankSheet('cube', 'Cubo dinâmico', 'Atualize os dados para montar o cubo com os dados corrigidos.', ['preview', 'refresh', 'Atualizar dados']);
    const disp = pv.lidas != null ? pv.lidas - (pv.removidas || 0) : pv.corrigido.length, nFonte = (pv.completo || pv).corrigido.length, parcial = nFonte < disp;
    if (parcial && !pv.carga && !pv.completo) carregarCompleto(pv);            // começa a trazer todas as linhas assim que a aba Cubo abre
    const c = norm(S.atual.cubo), o = c.opc, lista = campos();
    const vazio = !c.linhas.length && !c.colunas.length && !c.valores.length, res = vazio ? null : calc();
    let corpo = '', notas = '';
    if (vazio) corpo = `<div class="pv-vazio">${ic('cube', 30)}<h4>Monte o seu cubo</h4><p>Marque os campos na <b>lista à direita</b> ou arraste-os para <b>Rótulos de linha</b>, <b>Rótulos de coluna</b> e <b>Valores</b>. O resultado muda na hora.</p><button class="btn pri" data-act="cvsug">${ic('wand', 15)} Sugerir um cubo</button></div>`;
    else {
      const m = modelo(res, c); CUBO.view = { nodes: m.nodes, vc: m.vc, res };
      const nt = [];
      if (!c.ativo) nt.push(['warn', `O cubo está desligado no processo — ele só será gerado na execução se for ativado.`, `<button class="btn sm" data-act="cubotog">Ativar</button>`]);
      if (pv.carga === 'carregando') nt.push(['', `Carregando todas as ${disp.toLocaleString('pt-BR')} linhas para o cubo… (por enquanto usando as ${pv.corrigido.length.toLocaleString('pt-BR')} da prévia)`, '']);
      else if (parcial) nt.push(['warn', pv.completo ? `O cubo usa ${nFonte.toLocaleString('pt-BR')} de ${disp.toLocaleString('pt-BR')} linhas (limite de linhas do cubo). Aumente em Cubo › Linhas do cubo.` : `O cubo usa só as ${nFonte.toLocaleString('pt-BR')} linhas da prévia, de ${disp.toLocaleString('pt-BR')} disponíveis.${pv.carga === 'erro' ? ` Não foi possível carregar todas: ${pv.cargaErro}` : ''}`, pv.carga === 'erro' ? '<button class="btn sm" data-act="cvrecarga">Tentar de novo</button>' : '']);
      res.avisos.forEach(a => nt.push(['warn', a, '']));
      if (res.implicito) nt.push(['', 'Sem valores definidos: exibindo a contagem de linhas. Use Σ para escolher o que somar.', '']);
      if (m.cortados) nt.push(['', `Top ${o.topN}: ${m.cortados.toLocaleString('pt-BR')} item(ns) de “${m.L[0].id}” fora da lista. O total geral considera todos.`, '']);
      if (m.omit) nt.push(['warn', `Mostrando ${MAXLIN.toLocaleString('pt-BR')} linhas; ${m.omit.toLocaleString('pt-BR')} não foram desenhadas. Use filtros, Top N ou recolha os grupos.`, '']);
      notas = nt.map(([k, t, b]) => `<div class="pv-note ${k}">${ic('alert', 14)}<span>${esc(t)}</span>${b}</div>`).join('');
      corpo = !res.usadas ? `<div class="pv-vazio">${ic('search', 28)}<h4>Nenhuma linha atende aos filtros</h4><p>Ajuste os filtros para ver o cubo.</p></div>`
        : o.grafico ? grafico(m, c) : tabela(m, c);
    }
    const fchips = c.filtros.map((x, i) => `<button class="pv-fc ${x.sel ? 'ativo' : ''}" data-act="cvchip" data-z="f" data-i="${i}" title="Escolher valores">${ic('search', 12)}${esc(x.campo)}: ${x.sel ? `${x.sel.length} de ${unicos(x.campo).length}` : 'todos'}</button>`).join('');
    const info = res && res.usadas != null ? `<span class="chip" title="Linhas que entram no cubo">${res.usadas.toLocaleString('pt-BR')} de ${res.total.toLocaleString('pt-BR')} linhas</span>${res.nFolhas ? `<span class="chip">${res.nFolhas.toLocaleString('pt-BR')} grupo(s)</span>` : ''}` : '';
    const seletor = o.grafico && c.valores.length > 1 ? `<select data-cv="medgraf" title="Valor exibido no gráfico">${c.valores.map((v, i) => `<option value="${i}" ${i === (o.medGraf || 0) ? 'selected' : ''}>${esc(rotValor(v))}</option>`).join('')}</select>` : '';
    return `<div class="pv ${CUBO.side ? '' : 'noside'}" id="pv"><section class="pv-main">`
      + `<div class="pv-bar"><button class="btn sm ghost ${CUBO.side ? 'on' : ''}" data-act="cvlado" title="Mostrar/ocultar a lista de campos">${ic('list', 15)} Lista de campos</button>`
      + `<div class="pv-seg"><button class="${o.grafico ? '' : 'on'}" data-act="cvvis" data-v="t">${ic('table', 14)} Tabela</button><button class="${o.grafico ? 'on' : ''}" data-act="cvvis" data-v="g">${ic('chart', 14)} Gráfico</button></div>${o.grafico ? tiposBarra(o) : ''}${seletor}${fchips}<span class="sp"></span>${info}</div>`
      + `${notas}<div class="pv-scroll">${corpo}</div></section>`
      + `<div class="pv-hdl-w"><button class="pv-hdl" data-act="cvlado" title="Recolher / mostrar a lista de campos">${ic('caret', 14)}</button></div>${lateral(c, lista)}</div>`;
  }

  const tiposBarra = o => `<div class="pv-seg gt">${Object.entries(GRAF).map(([k, g]) => `<button class="${(o.tipoGraf || 'barras') === k ? 'on' : ''}" data-act="cvgtipo" data-v="${k}" title="${g.n} — ${g.d}">${ic(g.i, 15)}</button>`).join('')}</div>`;

  /* repinta só o cubo (sem refazer a planilha inteira) preservando rolagens */
  function refrescar() {
    const el = $('#pv'); if (!el || S.tab !== 'cubo') return renderRight();
    const sc = $('.pv-scroll'), fl = $('.pv-fields'), k = { t: sc?.scrollTop || 0, l: sc?.scrollLeft || 0, f: fl?.scrollTop || 0 };
    el.outerHTML = html(); CUBO.pausaAte = Math.max(CUBO.pausaAte, performance.now() + 3000);
    const sc2 = $('.pv-scroll'), fl2 = $('.pv-fields'); if (sc2) { sc2.scrollTop = k.t; sc2.scrollLeft = k.l; } if (fl2) fl2.scrollTop = k.f;
    const tab = document.querySelector('.stab[data-t="cubo"]'), n = contagem();
    if (tab) { tab.querySelector('.n')?.remove(); if (n) tab.insertAdjacentHTML('beforeend', `<span class="n">${n.toLocaleString('pt-BR')}</span>`); }
    renderRibbon(); if (CUBO.pop) { const b = popAncora(); b ? posicionarPop(b) : fecharPop(); }
  }
  function contagem() { const k = CUBO.cache; return k && k.pv === fonte() ? k.res.nFolhas : 0; }
  function mudou(c) {
    if (!c.ativo && c.linhas.length + c.colunas.length + c.valores.length) c.ativo = true;
    if (c.opc.ordem && !c.valores[c.opc.ordem.med] && c.valores.length) c.opc.ordem = null;
    if (!c.valores.length) c.opc.ordem = null;
    if ((c.opc.medGraf || 0) >= Math.max(1, c.valores.length)) c.opc.medGraf = 0;
    sync(c); dirty(); refrescar(); renderLeft();
  }

  /* ------------------------------------------------------------------ mover / adicionar / remover campos */
  const padraoAgg = id => { const f = campos().find(x => x.id === id); return f && f.tipo === 'num' ? 'soma' : f ? 'distintos' : 'contagem'; };
  function mover(campo, de, deI, para, paraI) {
    const c = norm(S.atual.cubo);
    const dim = z => z === 'l' ? c.linhas : z === 'c' ? c.colunas : c.filtros, nome = x => typeof x === 'string' ? x : x.campo;
    let item = null;
    if (de === 'v') item = c.valores.splice(deI, 1)[0]; else if (de) item = dim(de).splice(deI, 1)[0];
    if (para) {
      const pos = (a, i) => i < 0 ? a.length : Math.min(i, a.length);
      if (para === 'v') c.valores.splice(pos(c.valores, paraI), 0, de === 'v' ? item : { campo, agg: padraoAgg(campo), mostrar: 'valor' });
      else {
        if (de !== para) ['l', 'c', 'f'].forEach(z => { const a = dim(z), k = a.findIndex(x => nome(x) === campo); if (k >= 0) a.splice(k, 1); });
        const a = dim(para); a.splice(pos(a, paraI), 0, para === 'f' ? (item && typeof item === 'object' ? item : { campo, sel: null }) : campo);
      }
    }
    mudou(c);
  }
  function alternar(campo, z) {
    const c = norm(S.atual.cubo);
    const dentro = z === 'l' ? c.linhas.indexOf(campo) : z === 'c' ? c.colunas.indexOf(campo) : z === 'f' ? c.filtros.findIndex(x => x.campo === campo) : -1;
    if (z === 'v') {                                                  // Σ liga/desliga: se o campo já está em Valores, remove
      if (c.valores.some(v => v.campo === campo)) { c.valores = c.valores.filter(v => v.campo !== campo); return mudou(c); }
      return mover(campo, '', -1, 'v', -1);                           // (para ter soma E média do mesmo campo: arraste-o de novo para Valores)
    }
    if (dentro >= 0) return mover(campo, z, dentro, '', -1);
    mover(campo, '', -1, z, -1);
  }
  function sugerir() {
    const pv = fonte(); if (!pv) return;
    const lista = campos(), c = norm(S.atual.cubo);
    const card = f => { const s = new Set(), g = pega(f); for (const r of pv.corrigido) { s.add(g(r)); if (s.size > 40) break; } return s.size; };
    const cat = lista.filter(f => f.tipo === 'texto' && !f.der).map(f => [f, card(f)]).filter(([, n]) => n >= 2 && n <= 30).sort((a, b) => a[1] - b[1]);
    const ano = lista.find(f => f.der === 'ano' && card(f) <= 12), num = lista.find(f => f.tipo === 'num');
    if (!cat.length && !num) return toast('Não encontrei campos adequados para sugerir um cubo. Monte-o manualmente.', 'err');
    c.linhas = cat.slice(0, 2).map(([f]) => f.id); c.colunas = ano ? [ano.id] : []; c.filtros = [];
    c.valores = [...(num ? [{ campo: num.id, agg: 'soma', mostrar: 'valor' }] : []), { campo: '', agg: 'contagem', mostrar: 'valor' }];
    c.opc.ordem = null; CUBO.fech.clear(); mudou(c);
  }
  function limpar() {
    const c = norm(S.atual.cubo); c.linhas = []; c.colunas = []; c.filtros = []; c.valores = []; c.opc.ordem = null; c.opc.topN = 0;
    CUBO.fech.clear(); sync(c); fecharPop();
  }
  function agrupar(tipo, cols) {        // chamado pela Prévia: "Agrupar por" / "Somar" etc. sobre as colunas selecionadas
    const c = norm(S.atual.cubo); c.ativo = true;
    if (tipo === 'dim') cols.forEach(n => { if (!c.linhas.includes(n) && !c.colunas.includes(n) && !c.filtros.some(x => x.campo === n)) c.linhas.push(n); });
    else if (tipo === 'contagem') { if (!c.valores.some(m => m.agg === 'contagem' && !m.campo)) c.valores.push({ campo: '', agg: 'contagem', mostrar: 'valor' }); }
    else {
      const lista = campos(), texto = [];
      cols.forEach(n => {
        const f = lista.find(x => x.id === n), num = ['soma', 'media', 'min', 'max'].includes(tipo);
        if (num && f && f.tipo !== 'num') { texto.push(n); c.valores.push({ campo: n, agg: 'distintos', mostrar: 'valor' }); }   // campo de texto não soma: conta os distintos
        else c.valores.push({ campo: n, agg: tipo, mostrar: 'valor' });
      });
      if (texto.length) toast(`${texto.join(', ')}: não é numérico, então não dá para ${AGG[tipo].toLowerCase()}. Usei Contagem distinta.`);
    }
    sync(c);
  }

  /* ------------------------------------------------------------------ popover (valores e filtros) */
  const popEl = () => document.getElementById('pv-pop');
  function popAncora() {
    const p = CUBO.pop; if (!p) return null;
    return document.querySelector(`#pv .pv-c.${p.z}[data-i="${p.i}"] .nm`) || (p.z === 'f' ? document.querySelector(`#pv .pv-fc[data-i="${p.i}"]`) : null);
  }
  function popHtml() {
    const p = CUBO.pop, c = norm(S.atual.cubo);
    const it = (act, v, l, cur, dis) => `<button class="xl-mi ${cur ? 'cur' : ''}" data-act="${act}" data-v="${v}" ${dis ? 'disabled' : ''}><span class="ck">${cur ? ic('check', 13) : ''}</span>${l}</button>`;
    if (p.z === 'v') {
      const v = c.valores[p.i]; if (!v) return '';
      return `<div class="pv-ph2">${esc(rotValor(v))}</div><div class="pv-pt">Resumir por</div>${Object.entries(AGG).map(([k, l]) => it('cvagg', k, l, v.agg === k)).join('')}`
        + `<hr><div class="pv-pt">Mostrar valores como</div>${Object.entries(MOSTRAR).map(([k, l]) => it('cvmostrar', k, l, (v.mostrar || 'valor') === k, k !== 'valor' && !aditivo(v.agg))).join('')}`
        + (aditivo(v.agg) ? '' : '<p class="hint" style="margin:4px 8px 6px">Percentuais só estão disponíveis para Soma e Contagem.</p>');
    }
    const f = c.filtros[p.i]; if (!f) return '';
    return `<div class="pv-ph2">Filtrar “${esc(f.campo)}”</div><input type="text" id="pvfq" placeholder="Buscar valor…" value="${esc(CUBO.pq)}" autocomplete="off">`
      + `<div class="pv-fa"><button class="btn sm" data-act="cvfall">Todos</button><button class="btn sm" data-act="cvfnone">Nenhum</button></div><div class="pv-list" id="pvlist">${popLista()}</div>`;
  }
  function popLista() {
    const p = CUBO.pop, c = norm(S.atual.cubo), f = c.filtros[p.i]; if (!f) return '';
    const q = CUBO.pq.trim().toLowerCase(), sel = f.sel ? new Set(f.sel) : null;
    const todos = unicos(f.campo).filter(x => !q || x.v.toLowerCase().includes(q)), lista = todos.slice(0, 300);
    return lista.map(x => `<label class="pv-opt"><input type="checkbox" data-cv="fsel" data-v="${esc(x.v)}" ${!sel || sel.has(x.v) ? 'checked' : ''}><span class="t" title="${esc(x.v)}">${esc(x.v)}</span><small>${x.n.toLocaleString('pt-BR')}</small></label>`).join('')
      + (todos.length > 300 ? `<p class="hint" style="margin:6px 8px">+${todos.length - 300} valores — refine a busca.</p>` : '') || '<p class="hint" style="margin:6px 8px">Nenhum valor.</p>';
  }
  function abrirPop(z, i, ancora) {
    CUBO.pop = { z, i }; CUBO.pq = '';
    let el = popEl(); if (!el) { el = document.createElement('div'); el.id = 'pv-pop'; el.className = 'pv-pop'; document.body.appendChild(el); }
    el.innerHTML = popHtml(); posicionarPop(ancora);
    el.querySelector('#pvfq')?.focus();
  }
  function posicionarPop(a) {
    const el = popEl(); if (!el || !a) return; const r = a.getBoundingClientRect();
    el.style.left = Math.max(8, Math.min(r.left, innerWidth - 300)) + 'px'; el.style.top = Math.min(r.bottom + 4, innerHeight - 120) + 'px';
    const b = el.getBoundingClientRect(); if (b.bottom > innerHeight - 8) el.style.top = Math.max(8, innerHeight - 8 - b.height) + 'px';
  }
  function fecharPop() { popEl()?.remove(); CUBO.pop = null; }
  const repintarPop = () => { const el = popEl(); if (el && CUBO.pop) { const v = popHtml(); if (!v) return fecharPop(); el.innerHTML = v; } };

  /* ------------------------------------------------------------------ detalhar célula (duplo clique) */
  function detalhar(n, k) {
    const v = CUBO.view; if (!v) return; const no = v.nodes[n], col = v.vc[k], res = v.res, pv = fonte(); if (!no || !col) return;
    const dados = [];
    for (const r of pv.corrigido) {
      if (!res.passa(r)) continue;
      if (no.path.some((x, i) => res.Lg[i](r) !== x)) continue;
      if (!col.tot && col.path.some((x, i) => res.Cg[i](r) !== x)) continue;
      dados.push(r);
    }
    const LIM = 300, tit = [...no.path, ...(col.tot ? [] : col.path)].join(' › ') || 'Total geral';
    openModal({ title: `Detalhe — ${esc(tit)}`,
      body: () => `<div class="pv-drill"><div class="pv-dscroll"><table class="pv-dt"><thead><tr>${pv.colunas.map(x => `<th>${esc(x)}</th>`).join('')}</tr></thead><tbody>${dados.slice(0, LIM).map(r => `<tr>${r.map(x => `<td>${x == null ? '<i>nulo</i>' : esc(x)}</td>`).join('')}</tr>`).join('')}</tbody></table></div></div>`,
      footer: () => `<span class="sp">${dados.length.toLocaleString('pt-BR')} linha(s)${dados.length > LIM ? ` — mostrando as ${LIM} primeiras` : ''}</span><button class="btn pri" data-act="mclose">Fechar</button>` });
  }

  /* ------------------------------------------------------------------ exportar (tabela plana: folhas + total geral) */
  function plano() {
    const res = calc(); if (!res) return null; const c = norm(S.atual.cubo), m = modelo(res, c, Infinity);
    const { L, C, V } = m, rot = x => V.length > 1 || !C.length ? rotValor(V[x.j]) : '';
    const cab = [...L.map(f => f.id), ...m.vc.map(x => x.tot ? ['Total', rot(x)].filter(Boolean).join(' · ') : [x.path.join(' / '), rot(x)].filter(Boolean).join(' · ') || rotValor(V[x.j]))];
    const out = [];
    const desce = n => { const f = m.kids(n.key); if (!f.length || n.nivel === L.length) { out.push([...L.map((_, i) => n.path[i] ?? ''), ...m.vc.map((_, k) => m.celula(n, k).t)]); return; } f.forEach(desce); };
    if (!L.length) out.push(m.vc.map((_, k) => m.celula(res.grand, k).t));
    else { let top = m.kids(''); if (c.opc.topN > 0) top = top.slice(0, c.opc.topN); top.forEach(desce); if (c.opc.totLin) out.push(['Total geral', ...L.slice(1).map(() => ''), ...m.vc.map((_, k) => m.celula(res.grand, k).t)]); }
    return { cab, linhas: out };
  }
  /* tabular: copia também como HTML, e o Excel cola com as células mescladas (igual à tela) */
  function htmlTabular(res, c) {
    const salvo = CUBO.fech; CUBO.fech = new Set();                    // exporta tudo aberto
    try {
      const m = modelo(res, c, Infinity), { nL, linhas, span } = tabPlano(m, c), V = m.V, C = m.C, e = x => esc(String(x ?? ''));
      const bd = 'border:1px solid #999;padding:2px 6px;';
      const cab = m.cab.map((row, lv) => '<tr>' + row.map(x => x.corner
        ? m.L.map(f => `<td rowspan="${x.rs}" style="${bd}font-weight:bold;background:#eee">${e(f.id)}</td>`).join('')
        : `<td ${x.cs > 1 ? `colspan="${x.cs}"` : ''} ${x.rs > 1 ? `rowspan="${x.rs}"` : ''} style="${bd}font-weight:bold;background:#eee;text-align:center">${e(x.t)}</td>`).join('') + '</tr>').join('');
      const corpo = linhas.map((d, i) => {
        let h = '';
        d.cadeia.forEach(a => { const q = span.get(a.id); if (q.i !== i) return; const cs = d.k === 'folha' && a === d.r ? nL - a.nivel + 1 : 1;
          h += `<td ${q.n > 1 ? `rowspan="${q.n}"` : ''} ${cs > 1 ? `colspan="${cs}"` : ''} style="${bd}text-align:center;vertical-align:middle">${e(a.rot)}</td>`; });
        if (d.k === 'sub') h += `<td colspan="${nL - d.r.nivel + 1}" style="${bd}font-weight:bold">${e('Total ' + d.r.rot)}</td>`;
        if (d.k === 'tot') h += `<td colspan="${nL}" style="${bd}font-weight:bold">${e(d.r.rot)}</td>`;
        return `<tr>${h}${d.r.cels.map(x => `<td style="${bd}text-align:right;${d.k !== 'folha' ? 'font-weight:bold' : ''}">${e(x.t)}</td>`).join('')}</tr>`;
      }).join('');
      return `<table style="border-collapse:collapse;font-family:Calibri,Arial,sans-serif;font-size:11pt"><thead>${cab}</thead><tbody>${corpo}</tbody></table>`;
    } finally { CUBO.fech = salvo; }
  }
  function copiar() {
    const p = plano(); if (!p) return;
    const c = norm(S.atual.cubo), tab = c.opc.layout === 'tab' && c.linhas.length && !c.opc.grafico && typeof ClipboardItem !== 'undefined' && navigator.clipboard?.write;
    if (tab) {
      const txt = [p.cab, ...p.linhas].map(l => l.map(x => String(x).replace(/[\t\r\n]+/g, ' ')).join('\t')).join('\r\n');
      navigator.clipboard.write([new ClipboardItem({ 'text/html': new Blob([htmlTabular(calc(), c)], { type: 'text/html' }), 'text/plain': new Blob([txt], { type: 'text/plain' }) })])
        .then(() => toast('Cubo copiado com células mescladas — cole no Excel.', 'ok'))
        .catch(() => copiarTexto(txt).then(() => toast('Cubo copiado — cole no Excel.', 'ok')));
      return;
    }
    copiarTexto([p.cab, ...p.linhas].map(l => l.map(x => String(x).replace(/[\t\r\n]+/g, ' ')).join('\t')).join('\r\n')).then(() => toast('Cubo copiado — cole no Excel.', 'ok'));
  }
  function baixarCsv() {
    const p = plano(); if (!p) return;
    const q = x => { const s = String(x ?? ''); return /[;"\r\n]/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s; };
    const txt = '\ufeff' + [p.cab, ...p.linhas].map(l => l.map(q).join(';')).join('\r\n');
    const u = URL.createObjectURL(new Blob([txt], { type: 'text/csv;charset=utf-8' })), a = document.createElement('a');
    a.href = u; a.download = `cubo_${(S.atual.nome || 'processo').replace(/[^\w\-]+/g, '_')}.csv`; document.body.appendChild(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(u), 2000);
    toast('CSV gerado.', 'ok');
  }

  /* ------------------------------------------------------------------ faixa de opções e painel do processo */
  function ribbon() {
    const c = norm(S.atual.cubo), o = c.opc, pv = S.preview, busy = !!S.busy, sem = !pv, n = c.linhas.length + c.colunas.length + c.valores.length;
    const me = (t, g, l) => rbB('xlagr', '', l, { g, a: `data-t="${t}" ${SEL}`, dis: 1 });
    const top = TOPS.map(v => `<button class="xl-mi ${o.topN === v ? 'cur' : ''}" data-act="cvtop" data-v="${v}"><span class="ck">${o.topN === v ? ic('check', 13) : ''}</span>${v ? 'Top ' + v : 'Todos os itens'}</button>`).join('');
    const lim = rbM('layers', `Linhas: ${rotLim(CUBO.limite)}`, LIMITES.map(v => `<button class="xl-mi ${CUBO.limite === v ? 'cur' : ''}" data-act="cvlim" data-v="${v}"><span class="ck">${CUBO.limite === v ? ic('check', 13) : ''}</span>${v ? 'Até ' + rotLim(v) + ' linhas' : 'Todas as linhas'}</button>`).join('') + '<hr><div class="xl-mi" style="opacity:.7;cursor:default">Limite de linhas que o cubo lê da origem. Maior = mais completo, porém mais lento.</div>', { big: 1, dis: sem });
    return rbG('Cubo', rbB('cubotog', 'cube', c.ativo ? 'Ativo' : 'Desligado', { big: 1, on: c.ativo, tip: 'Liga/desliga a geração do cubo na execução do processo' }),
        rbC(rbB('cubover', 'eye', 'Ver'), rbB('cvsug', 'wand', 'Sugerir', { dis: sem, tip: 'Monta um cubo inicial a partir do tipo das colunas' })),
        rbC(rbB('cubolimpar', 'trash', 'Limpar', { dis: !n, tip: 'Limpa as dimensões e medidas do cubo' }), rbB('cvlado', 'list', 'Campos', { on: CUBO.side, tip: 'Mostra/oculta a lista de campos e áreas' })))
      + rbG('Montar', rbC(rbB('xlagr', 'list', 'Agrupar por', { a: `data-t="dim" ${SEL}`, dis: 1, tip: 'As colunas selecionadas na Prévia viram Linhas do cubo' }), rbB('xlagr', 'list', 'Contar linhas', { a: 'data-t="contagem"', dis: busy })), rbC(me('soma', 'Σ', 'Somar'), me('media', 'μ', 'Média de')), rbC(me('min', 'Mín', 'Mínimo de'), me('max', 'Máx', 'Máximo de')))
      + rbG('Layout', rbC(rbB('cvexp', 'expand', 'Expandir tudo', { dis: sem }), rbB('cvrec', 'collapse', 'Recolher tudo', { dis: sem })), rbC(rbB('cvtl', '', 'Total das linhas', { chk: 1, on: o.totLin }), rbB('cvtc', '', 'Total das colunas', { chk: 1, on: o.totCol })),
        rbC(rbM(o.layout === 'tab' ? 'table' : 'list', o.layout === 'tab' ? 'Tabular' : 'Compacto', ['comp', 'tab'].map(k => `<button class="xl-mi ${(o.layout || 'comp') === k ? 'cur' : ''}" data-act="cvlayout" data-v="${k}"><span class="ck">${(o.layout || 'comp') === k ? ic('check', 13) : ''}</span>${k === 'tab' ? 'Tabular — um campo por coluna, células mescladas' : 'Compacto — hierarquia recuada'}</button>`).join(''), { dis: sem, tip: 'Forma de desenhar os rótulos de linha' }),
          rbB('cvsubt', '', 'Subtotais', { chk: 1, on: o.subtot, dis: sem || o.layout !== 'tab', tip: 'No layout tabular, uma linha de total ao fim de cada grupo' })))
      + rbG('Exibição', rbB('cvvis', o.grafico ? 'table' : 'chart', o.grafico ? 'Ver tabela' : 'Ver gráfico', { big: 1, dis: sem, a: `data-v="${o.grafico ? 't' : 'g'}"` }), rbM(GRAF[o.tipoGraf || 'barras'].i, 'Tipo: ' + GRAF[o.tipoGraf || 'barras'].n, Object.entries(GRAF).map(([k, g]) => `<button class="xl-mi ${(o.tipoGraf || 'barras') === k ? 'cur' : ''}" data-act="cvgtipo" data-v="${k}" title="${esc(g.d)}"><span class="ck">${ic(g.i, 15)}</span>${g.n}</button>`).join(''), { big: 1, dis: sem, cls: 'fecha', tip: 'Tipo de gráfico' }), rbB('cvcalor', 'heat', 'Mapa de calor', { big: 1, on: o.calor, dis: sem }), rbM('top', o.topN ? 'Top ' + o.topN : 'Todos', top, { big: 1, dis: sem }))
      + rbG('Dados', lim, rbB('cvcopy', 'copy', 'Copiar', { big: 1, dis: sem || !n, tip: 'Copia a tabela plana (para colar no Excel)' }), rbB('cvcsv', 'download', 'CSV', { big: 1, dis: sem || !n, tip: 'Baixa a tabela plana em CSV (;)' }));
  }
  function painel() {
    const c = norm(S.atual.cubo);
    if (!c.ativo) return '<p class="hint" style="margin:0">Desligado. Ative para consolidar os dados em um cubo dinâmico (linhas, colunas, filtros e valores).</p>';
    const lin = (t, arr) => arr.length ? `<div class="pv-sum"><span>${t}</span><b>${arr.map(esc).join(' › ')}</b></div>` : '';
    const nada = !c.linhas.length && !c.colunas.length && !c.valores.length;
    return `<p class="hint">${nada ? 'Monte o cubo na aba <b>Cubo</b> (embaixo): arraste campos para Linhas, Colunas, Valores e Filtros.' : 'Calculado na aba <b>Cubo</b> sobre os dados corrigidos. Ao executar, é gravado no destino em formato tabular.'}</p>`
      + lin('Linhas', c.linhas) + lin('Colunas', c.colunas) + lin('Valores', c.valores.map(rotValor)) + lin('Filtros', c.filtros.map(x => x.campo + (x.sel ? ` (${x.sel.length})` : '')))
      + `<button class="btn" style="margin-top:10px" data-act="cubover">${ic('cube', 15)} Abrir cubo dinâmico</button>`;
  }

  /* ------------------------------------------------------------------ ações */
  const opcao = (k, v) => { const c = norm(S.atual.cubo); c.opc[k] = v; dirty(); refrescar(); };
  Object.assign(A, {
    cvz: b => alternar(b.dataset.campo, b.dataset.z),
    cvx: b => { const z = b.dataset.z, i = +b.dataset.i, c = norm(S.atual.cubo), a = z === 'l' ? c.linhas : z === 'c' ? c.colunas : z === 'f' ? c.filtros : c.valores; a.splice(i, 1); fecharPop(); mudou(c); },
    cvchip: (b, e) => { e.stopPropagation(); const z = b.dataset.z, i = +b.dataset.i; if (CUBO.pop && CUBO.pop.z === z && CUBO.pop.i === i) return fecharPop(); abrirPop(z, i, b); },
    cvagg: b => { const c = norm(S.atual.cubo), v = c.valores[CUBO.pop?.i]; if (!v) return; v.agg = b.dataset.v; if (!aditivo(v.agg)) v.mostrar = 'valor'; mudou(c); repintarPop(); },
    cvmostrar: b => { const c = norm(S.atual.cubo), v = c.valores[CUBO.pop?.i]; if (!v) return; v.mostrar = b.dataset.v; mudou(c); repintarPop(); },
    cvfall: () => { const c = norm(S.atual.cubo), f = c.filtros[CUBO.pop?.i]; if (!f) return; f.sel = null; mudou(c); repintarPop(); },
    cvfnone: () => { const c = norm(S.atual.cubo), f = c.filtros[CUBO.pop?.i]; if (!f) return; f.sel = []; mudou(c); repintarPop(); },
    cvtog: b => { const n = CUBO.view?.nodes[+b.dataset.n]; if (!n) return; CUBO.fech.has(n.key) ? CUBO.fech.delete(n.key) : CUBO.fech.add(n.key); refrescar(); },
    cvexp: () => { CUBO.fech.clear(); refrescar(); },
    cvrec: () => { const res = calc(); if (!res) return; CUBO.fech.clear(); (res.filhos.get('') || []).forEach(n => { if (res.filhos.get(n.key)?.length) CUBO.fech.add(n.key); }); refrescar(); },
    cvsort: b => { const x = CUBO.view?.vc[+b.dataset.k]; if (!x) return; const c = norm(S.atual.cubo), cur = c.opc.ordem;
      c.opc.ordem = cur && cur.col === x.ck && cur.med === x.j ? (cur.dir === 'desc' ? { col: x.ck, med: x.j, dir: 'asc' } : null) : { col: x.ck, med: x.j, dir: 'desc' };
      dirty(); refrescar(); },
    cvtop: b => { xlFecha(); const c = norm(S.atual.cubo); c.opc.topN = +b.dataset.v; dirty(); refrescar(); },
    cvtl: () => opcao('totLin', !norm(S.atual.cubo).opc.totLin),
    cvtc: () => opcao('totCol', !norm(S.atual.cubo).opc.totCol),
    cvcalor: () => opcao('calor', !norm(S.atual.cubo).opc.calor),
    cvlayout: b => { xlFecha(); opcao('layout', b.dataset.v === 'tab' ? 'tab' : 'comp'); },
    cvsubt: () => opcao('subtot', !norm(S.atual.cubo).opc.subtot),
    cvgtipo: b => { const c = norm(S.atual.cubo); c.opc.tipoGraf = b.dataset.v; c.opc.grafico = true; dirty(); refrescar(); },
    cvvis: b => opcao('grafico', b.dataset.v ? b.dataset.v === 'g' : !norm(S.atual.cubo).opc.grafico),
    cvlado: () => { CUBO.side = !CUBO.side; try { localStorage.setItem('da.cubo.side', CUBO.side ? '1' : '0'); } catch (e) { } $('#pv')?.classList.toggle('noside', !CUBO.side); renderRibbon(); },
    cvgiro: () => { CUBO.giro = !CUBO.giro; try { localStorage.setItem('da.cubo.giro', CUBO.giro ? '1' : '0'); } catch (e) { } const b = $('.pvb-giro'); if (b) { b.classList.toggle('on', CUBO.giro); b.title = CUBO.giro ? 'Parar o giro automático' : 'Girar automaticamente'; } },
    cvfaixa: () => { CUBO.faixa = !CUBO.faixa; try { localStorage.setItem('da.cubo.faixa', CUBO.faixa ? '1' : '0'); } catch (e) { } $('.pvb')?.classList.toggle('min', !CUBO.faixa); },
    cvlim: b => { xlFecha(); CUBO.limite = +b.dataset.v; try { localStorage.setItem('da.cubo.limite', String(CUBO.limite)); } catch (e) { }
      const pv = S.preview; if (pv) { delete pv.completo; delete pv.carga; } refrescar(); },
    cvrecarga: () => { const pv = S.preview; if (pv) { delete pv.carga; refrescar(); } },
    cvsug: sugerir, cvcopy: copiar, cvcsv: baixarCsv,
  });
  const xlFecha = () => document.querySelectorAll('.xl-dd.open').forEach(e => e.classList.remove('open'));

  /* ------------------------------------------------------------------ eventos (delegados no document) */
  document.addEventListener('input', e => {
    if (e.target.id === 'pvq') { CUBO.q = e.target.value; const q = CUBO.q.trim().toLowerCase(); document.querySelectorAll('#pv .pv-f').forEach(f => { f.hidden = !!q && !f.dataset.campo.toLowerCase().includes(q); }); }
    else if (e.target.id === 'pvfq') { CUBO.pq = e.target.value; const l = $('#pvlist'); if (l) l.innerHTML = popLista(); }
  });
  document.addEventListener('change', e => {
    const el = e.target;
    if (el.dataset.cv === 'fchk') {
      const c = norm(S.atual.cubo), id = el.dataset.campo, info = campos().find(x => x.id === id), usado = Object.values(emZona(c, id)).some(Boolean);
      if (el.checked) { if (!usado) alternar(id, info && info.tipo === 'num' ? 'v' : 'l'); }
      else if (usado) { c.linhas = c.linhas.filter(x => x !== id); c.colunas = c.colunas.filter(x => x !== id); c.filtros = c.filtros.filter(x => x.campo !== id); c.valores = c.valores.filter(v => v.campo !== id); fecharPop(); mudou(c); }
      return;
    }
    if (el.dataset.cv === 'fsel') {
      const c = norm(S.atual.cubo), f = c.filtros[CUBO.pop?.i]; if (!f) return;
      const todos = unicos(f.campo).map(x => x.v), set = new Set(f.sel ?? todos); el.checked ? set.add(el.dataset.v) : set.delete(el.dataset.v);
      f.sel = set.size === todos.length ? null : [...set]; mudou(c);
      const t = popEl()?.querySelector('.pv-ph2'); if (t) t.textContent = `Filtrar “${f.campo}”`;
    } else if (el.dataset.cv === 'medgraf') opcao('medGraf', +el.value);
  });
  document.addEventListener('dblclick', e => {
    const td = e.target.closest('.pv-t td[data-n]'); if (td) detalhar(+td.dataset.n, +td.dataset.k); });
  document.addEventListener('mousedown', e => { if (CUBO.pop && !e.target.closest('#pv-pop') && !e.target.closest('[data-act="cvchip"]')) fecharPop(); }, true);
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && CUBO.pop) { fecharPop(); e.stopPropagation(); } }, true);

  /* girar o cubo 3D arrastando */
  let giro = null;
  document.addEventListener('pointerdown', e => { const w = e.target.closest('.cube3d-wrap'); if (!w) return; const r = cuboRot(); giro = { x0: e.clientX, y0: e.clientY, rx: r.x, ry: r.y, el: w.querySelector('.cube3d') }; w.setPointerCapture?.(e.pointerId); CUBO.pausaAte = Infinity; e.preventDefault(); });
  document.addEventListener('pointermove', e => { if (!giro) return; CUBO.rot = { x: Math.max(-80, Math.min(80, giro.rx - (e.clientY - giro.y0) * .6)), y: giro.ry + (e.clientX - giro.x0) * .6 }; giro.el.style.transform = `rotateX(${CUBO.rot.x}deg) rotateY(${CUBO.rot.y}deg)`; });
  document.addEventListener('pointerup', () => { if (giro) CUBO.pausaAte = performance.now() + 4000; giro = null; });
  document.addEventListener('dblclick', e => { if (!e.target.closest('.cube3d-wrap')) return; CUBO.rot = null; const el = $('.cube3d'); if (el) { el.classList.add('anim'); el.style.transform = `rotateX(${ROT0.x}deg) rotateY(${ROT0.y}deg)`; setTimeout(() => el.classList.remove('anim'), 500); } });

  /* giro automático lento: roda por JS (e não por CSS) porque o cubo é redesenhado a cada mudança e a animação CSS reiniciaria.
     Pausa com o mouse sobre o cubo, ao girar à mão, ao arrastar campos e por 3 s depois de qualquer alteração. */
  const reduzido = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
  let tPrev = 0;
  (function quadro(t) {
    requestAnimationFrame(quadro);
    const dt = Math.min(0.1, (t - tPrev) / 1000); tPrev = t;
    if (!CUBO.giro || reduzido || document.hidden || giro || CUBO.drag || t < CUBO.pausaAte) return;
    const w = document.querySelector('.cube3d-wrap'); if (!w || w.matches(':hover') || S.tab !== 'cubo') return;
    const r = cuboRot(); CUBO.rot = { x: r.x, y: (r.y + dt * 14) % 360 };
    const el = w.querySelector('.cube3d'); if (el && !el.classList.contains('anim')) el.style.transform = `rotateX(${CUBO.rot.x}deg) rotateY(${CUBO.rot.y}deg)`;
  })(0);

  /* arrastar e soltar */
  document.addEventListener('dragstart', e => {
    const f = e.target.closest?.('#pv .pv-f, #pv .pv-c'); if (!f) return;
    CUBO.drag = f.classList.contains('pv-f') ? { campo: f.dataset.campo, de: '', i: -1 } : { campo: f.dataset.campo, de: f.dataset.z, i: +f.dataset.i };
    e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', CUBO.drag.campo); f.classList.add('drag'); CUBO.pausaAte = performance.now() + 3000;
  });
  const limpaDrag = () => { document.querySelectorAll('#pv .over,#pv .drag').forEach(x => x.classList.remove('over', 'drag')); const cb = $('.cube3d'); if (cb) delete cb.dataset.hot; };
  document.addEventListener('dragover', e => { if (!CUBO.drag) return; const z = e.target.closest?.('#pv .pv-z, #pv .pv-fields'); if (!z) return; e.preventDefault(); e.dataTransfer.dropEffect = 'move'; z.classList.add('over'); const cb = $('.cube3d'); if (cb && z.dataset.z) cb.dataset.hot = z.dataset.z; });
  document.addEventListener('dragleave', e => { const z = e.target.closest?.('#pv .pv-z, #pv .pv-fields'); if (z && !z.contains(e.relatedTarget)) z.classList.remove('over'); });
  document.addEventListener('drop', e => {
    if (!CUBO.drag) return; const z = e.target.closest?.('#pv .pv-z, #pv .pv-fields'); if (!z) return;
    e.preventDefault(); const d = CUBO.drag; CUBO.drag = null; limpaDrag();
    const chip = e.target.closest('.pv-c'), idx = chip && chip.closest('.pv-z') === z ? +chip.dataset.i : -1;
    if (!z.classList.contains('pv-z') && !d.de) return;                       // soltou da lista na própria lista: nada
    mover(d.campo, d.de, d.i, z.classList.contains('pv-z') ? z.dataset.z : '', idx);
  });
  document.addEventListener('dragend', () => { CUBO.drag = null; limpaDrag(); });

  const fech = v => { if (v) CUBO.fech = v; return CUBO.fech; };
  return { html, ribbon, painel, agrupar, limpar, contagem, norm, sync, fech, fecharPop };
};
