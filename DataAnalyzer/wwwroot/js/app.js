(() => {
'use strict';
const $ = (s, r = document) => r.querySelector(s);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const IC = {
  flow: '<rect x="3" y="3" width="6" height="6" rx="1"/><rect x="15" y="15" width="6" height="6" rx="1"/><path d="M6 9v3a3 3 0 0 0 3 3h6"/>',
  layers: '<path d="M12 2l10 5-10 5L2 7z"/><path d="M2 17l10 5 10-5"/><path d="M2 12l10 5 10-5"/>',
  plug: '<path d="M12 22v-5"/><path d="M9 8V2"/><path d="M15 8V2"/><path d="M18 8v5a4 4 0 0 1-4 4h-4a4 4 0 0 1-4-4V8z"/>',
  history: '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/><path d="M12 7v5l3 2"/>',
  play: '<polygon points="6 4 20 12 6 20 6 4"/>', stop: '<rect x="6" y="6" width="12" height="12" rx="1"/>',
  eye: '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
  db: '<ellipse cx="12" cy="5" rx="8" ry="3"/><path d="M4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5"/><path d="M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>',
  plus: '<path d="M12 5v14M5 12h14"/>', x: '<path d="M18 6L6 18M6 6l12 12"/>', check: '<path d="M20 6L9 17l-5-5"/>',
  folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
  refresh: '<path d="M21 12a9 9 0 1 1-3-6.7L21 8"/><path d="M21 3v5h-5"/>',
  edit: '<path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
  trash: '<path d="M3 6h18"/><path d="M8 6V4h8v2"/><path d="M19 6l-1 14H6L5 6"/>',
  wand: '<path d="M5 3v4M3 5h4M19 17v4M17 19h4M12 3l2 5 5 2-5 2-2 5-2-5-5-2 5-2z"/>',
  cube: '<path d="M21 8l-9-5-9 5v8l9 5 9-5z"/><path d="M3 8l9 5 9-5"/><path d="M12 13v9"/>',
  arrow: '<path d="M5 12h14M13 6l6 6-6 6"/>', copy: '<rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h10"/>',
  alert: '<path d="M12 9v4M12 17h.01"/><path d="M10.3 3.9L1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"/>',
  list: '<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>', save: '<path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z"/><path d="M17 21v-8H7v8M7 3v5h8"/>',
};
const ic = (n, s = 16) => `<svg class="ic" width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${IC[n] || ''}</svg>`;

const PROV = {
  sqlserver: { sig: 'SQL', nome: 'SQL Server', porta: '1433', srv: 'localhost\\SQLEXPRESS' }, postgres: { sig: 'PG', nome: 'PostgreSQL', porta: '5432', srv: 'localhost' },
  mysql: { sig: 'MY', nome: 'MySQL / MariaDB', porta: '3306', srv: 'localhost' },
  oracle: { sig: 'ORA', nome: 'Oracle', porta: '1521', srv: 'localhost', bancoLbl: 'Serviço (service name)' }, firebird: { sig: 'FB', nome: 'Firebird / InterBase', porta: '3050', srv: 'localhost', bancoLbl: 'Arquivo ou alias do banco' },
  sqlite: { sig: 'LITE', nome: 'SQLite' }, access: { sig: 'ACC', nome: 'Microsoft Access' },
};
const REGRAS = {
  trim: { n: 'Remover espaços das pontas' }, upper: { n: 'MAIÚSCULAS' }, lower: { n: 'minúsculas' }, title: { n: 'Nome Próprio' },
  replace: { n: 'Substituir texto', p: [['de', 'Texto a procurar'], ['para', 'Substituir por']] },
  regex: { n: 'Regex (substituir)', p: [['padrao', 'Padrão (regex)'], ['para', 'Substituir por']] },
  default: { n: 'Valor padrão quando vazio', p: [['valor', 'Valor padrão']] },
  digits: { n: 'Manter somente dígitos' }, numberbr: { n: 'Número pt-BR → decimal (1.234,50 → 1234.50)' },
  date: { n: 'Data → yyyy-MM-dd', p: [['formato', 'Formato de origem (ex.: dd/MM/yyyy)']] },
  dedupe: { n: 'Remover duplicados' },
};
const AGG = { soma: 'Soma', media: 'Média', contagem: 'Contagem', min: 'Mínimo', max: 'Máximo' };
const MODOS = { append: 'Adicionar registros', replace: 'Substituir tudo (limpa o destino)', upsert: 'Atualizar/Inserir (chave)' };

const S = { page: 'gerenciador', tab: 'fluxo', modo: 'corrigido', processos: [], conexoes: [], historico: [], atual: null, dirty: false,
  preview: null, ran: false, log: [], busy: '', pct: 0, colunas: [], info: {}, testes: {} };
const novoProc = () => ({ id: '', nome: 'Novo processo', origem: { conexaoId: '', objeto: '' }, correcoes: [],
  cubo: { ativo: false, dimensoes: [], medidas: [] }, destino: { conexaoId: '', objeto: '', modo: 'append', chave: '', lote: 1000, conteudo: 'dados' } });
const conn = id => S.conexoes.find(c => c.id === id);
const TIPO_NOME = { db: 'Banco de dados', xl: 'Excel', csv: 'CSV', txt: 'TXT', json: 'JSON', xml: 'XML' };
/* o que o campo "objeto" do destino significa para cada tipo de conexão */
const objDestino = c => !c ? null : c.tipo === 'db' ? { lbl: 'Tabela de destino', ph: 'Ex.: CLIENTES_TRATADOS', req: true }
  : c.tipo === 'xl' ? { lbl: 'Planilha (aba) de destino', ph: 'Dados (padrão)', req: false } : null;
/* o destino está completo? (arquivo não precisa de objeto; banco precisa de tabela; upsert precisa de chave) */
const destOk = p => { const dc = conn(p.destino.conexaoId), o = objDestino(dc);
  return !!dc && (!o?.req || !!p.destino.objeto.trim()) && (p.destino.modo !== 'upsert' || (dc.tipo === 'db' && !!(p.destino.chave || '').trim())); };
const destTxt = p => { const dc = conn(p.destino.conexaoId); return dc ? `${dc.nome}${p.destino.objeto && objDestino(dc) ? ' → ' + p.destino.objeto : ''}` : 'Nenhuma conexão'; };
const sig = c => c.tipo === 'db' ? (PROV[c.provider]?.sig || 'DB') : c.tipo.toUpperCase();
const descCon = c => c.tipo === 'db' ? `${PROV[c.provider]?.nome || 'Banco'} · ${c.servidor || c.arquivo || (c.stringConexao ? 'string de conexão personalizada' : '')}` : `${c.tipo.toUpperCase()} · ${c.arquivo || ''}`;
const getP = (o, p) => p.split('.').reduce((a, k) => a?.[k], o);
const setP = (o, p, v) => { const k = p.split('.'); const l = k.pop(); k.reduce((a, x) => a[x], o)[l] = v; };
const fmtN = v => { const n = Number(v); return v !== '' && v != null && isFinite(n) ? n.toLocaleString('pt-BR', { maximumFractionDigits: 4 }) : v; };

function toast(msg, tipo = '') {
  const d = document.createElement('div'); d.textContent = msg; if (tipo) d.className = tipo; $('#toast').append(d); setTimeout(() => d.remove(), 4500);
}
const call = async (a, p) => { try { return await Bridge.call(a, p); } catch (e) { toast(e.message, 'err'); throw e; } };

/* ---------------------------------------------------------------- shell */
function renderSide() {
  const it = (k, i, t, n) => `<button class="nav ${S.page === k ? 'on' : ''}" data-act="go" data-p="${k}">${ic(i, 18)}<span>${t}</span>${n != null ? `<span class="n">${n}</span>` : ''}</button>`;
  $('#side').innerHTML = `
    <div class="brand"><div class="logo">{ }</div><div><b>DataAnalyzer</b><small>Integrador · Dados</small></div></div>
    <div class="nav-t">Trabalho</div>
    ${it('gerenciador', 'flow', 'Gerenciador')}${it('processos', 'layers', 'Processos', S.processos.length)}${it('conexoes', 'plug', 'Conexões', S.conexoes.length)}${it('historico', 'history', 'Histórico')}
    <div class="acct"><div class="av">DE</div><div><b>Minha conta</b><br><small>${esc(S.info.ambiente || '')}</small></div></div>
    <div class="ver"><span>Versão</span><span>${esc(S.info.versao || '')}</span></div>`;
}
function go(p) { S.page = p; renderSide(); ({ gerenciador: viewGer, processos: viewProc, conexoes: viewCon, historico: viewHist })[p](); }
const head = (t, sub, extra = '') => `<div class="head"><div><h1>${t}</h1><p>${sub}</p></div><div class="sp"></div>${extra}</div>`;

/* ---------------------------------------------------------------- Gerenciador */
function viewGer() {
  $('#view').innerHTML = head('Gerenciador de processos', 'Origem → correções → cubo → destino. Configure, valide e execute o processo completo.') +
    `<div class="work"><div class="col" id="left"></div><div class="col-r" id="right"></div></div><div class="foot" id="foot"></div>`;
  renderLeft(); renderRight(); renderFoot();
}
const connBox = alvo => {
  const c = conn(S.atual[alvo].conexaoId);
  return c ? `<div class="conn"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div><button class="btn sm" data-act="pickcon" data-alvo="${alvo}">${ic('plug', 14)} Alterar</button></div>`
           : `<button class="btn empty-pick" data-act="pickcon" data-alvo="${alvo}">${ic('plug')} Selecionar conexão</button>`;
};
const bind = (path, extra = '') => `data-bind="${path}" ${extra}`;

function renderLeft() {
  const el = $('#left'); if (!el) return; const top = el.scrollTop, p = S.atual, oc = conn(p.origem.conexaoId);
  const regras = p.correcoes.map((r, i) => `<div class="rule ${r.ativa === false ? 'off' : ''}"><span class="n">${i + 1}</span>
    <div class="t"><b>${esc(REGRAS[r.regra]?.n || r.regra)}</b><small>${r.regra === 'dedupe' ? 'Chave: ' : 'Coluna: '}${esc(r.coluna || '(todas)')}${r.params && Object.values(r.params).some(Boolean) ? ' · ' + esc(Object.values(r.params).join(' → ')) : ''}</small></div>
    <label class="switch" title="Ativar/desativar"><input type="checkbox" ${r.ativa !== false ? 'checked' : ''} data-act="togr" data-i="${i}"><i></i></label>
    <button class="ibtn" data-act="delr" data-i="${i}" title="Remover">${ic('trash', 15)}</button></div>`).join('');
  const meds = p.cubo.medidas.map((m, i) => `<div class="rule"><div class="t"><b>${AGG[m.agg]}${m.coluna ? ' de ' + esc(m.coluna) : ''}</b></div><button class="ibtn" data-act="delm" data-i="${i}">${ic('x', 15)}</button></div>`).join('');
  el.innerHTML = `
  <datalist id="cols">${S.colunas.map(c => `<option value="${esc(c)}">`).join('')}</datalist>
  <div class="card"><h3>Processo</h3>
    <label class="lbl">Nome</label><input ${bind('nome')} value="${esc(p.nome)}">
    <div class="row" style="margin-top:10px"><select data-change="abrirproc"><option value="">${p.id ? '— trocar de processo —' : '(novo, não salvo)'}</option>${S.processos.map(x => `<option value="${x.id}">${esc(x.nome)}</option>`).join('')}</select>
    <button class="btn fit" data-act="novo">${ic('plus', 15)} Novo</button><button class="btn fit pri" data-act="salvar">${ic('save', 15)} Salvar</button></div></div>

  <div class="card"><h3><span class="num">1</span>Origem</h3>
    <label class="lbl">Conexão</label>${connBox('origem')}
    ${oc?.tipo === 'db' ? `<label class="lbl">Tabela, view ou SELECT</label><input ${bind('origem.objeto')} value="${esc(p.origem.objeto)}" placeholder="Ex.: CLIENTES  ou  SELECT * FROM CLIENTES WHERE ATIVO = 1">` : oc ? `<p class="hint" style="margin-top:10px">Arquivo: ${esc(oc.arquivo)}</p>` : ''}</div>

  <div class="card"><h3><span class="num">2</span>Correções</h3>
    <p class="hint">${p.correcoes.length ? 'Aplicadas na ordem abaixo, linha a linha.' : 'Sem correções: os dados passam sem alteração.'}</p>${regras}
    <button class="btn" data-act="addr">${ic('plus', 15)} Adicionar correção</button></div>

  <div class="card"><h3><span class="num">3</span>Cubo de informações
    <label class="switch sw"><input type="checkbox" ${bind('cubo.ativo')} data-rr="1" ${p.cubo.ativo ? 'checked' : ''}><i></i></label></h3>
    ${p.cubo.ativo ? `<p class="hint">Agrupa os dados corrigidos por dimensões e calcula as medidas.</p>
      <label class="lbl">Dimensões (colunas, separadas por vírgula)</label><input data-csv="cubo.dimensoes" list="cols" value="${esc(p.cubo.dimensoes.join(', '))}" placeholder="Ex.: UF, Cidade">
      <label class="lbl">Medidas</label>${meds}
      <div class="row"><select id="medAgg">${Object.entries(AGG).map(([k, v]) => `<option value="${k}">${v}</option>`).join('')}</select><input id="medCol" list="cols" placeholder="Coluna (vazio = linhas)"><button class="btn fit" data-act="addm">${ic('plus', 15)}</button></div>`
      : '<p class="hint" style="margin:0">Desligado. Ative para consolidar os dados em um cubo (soma, média, contagem…).</p>'}</div>

  <div class="card"><h3><span class="num">4</span>Destino</h3>
    <label class="lbl">Conexão</label>${connBox('destino')}
    ${(() => { const dc = conn(p.destino.conexaoId), o = objDestino(dc);
      return o ? `<label class="lbl">${o.lbl}</label><input ${bind('destino.objeto')} value="${esc(p.destino.objeto)}" placeholder="${esc(o.ph)}">`
        : dc ? `<p class="hint" style="margin-top:10px">Arquivo: ${esc(dc.arquivo || '(não definido)')}</p>` : ''; })()}
    <div class="row"><div><label class="lbl">Gravar</label><select ${bind('destino.conteudo')}>${[['dados', 'Dados corrigidos'], ['cubo', 'Cubo'], ['ambos', 'Dados e cubo']].map(([k, v]) => `<option value="${k}" ${p.destino.conteudo === k ? 'selected' : ''}>${v}</option>`).join('')}</select></div>
    <div><label class="lbl">Lote</label><input type="number" min="1" ${bind('destino.lote')} data-num="1" value="${p.destino.lote}"></div></div>
    ${p.destino.conteudo === 'ambos' ? '<p class="hint">Dados e cubo: o cubo vai para “tabela_CUBO” (banco), “aba_CUBO” (Excel) ou “arquivo_cubo” (CSV/TXT/JSON/XML).</p>' : ''}
    <label class="lbl">Modo</label><select ${bind('destino.modo')} data-rr="1">${Object.entries(MODOS).map(([k, v]) => `<option value="${k}" ${p.destino.modo === k ? 'selected' : ''}>${v}</option>`).join('')}</select>
    ${p.destino.modo === 'upsert' ? `<label class="lbl">Coluna(s)-chave (separadas por vírgula)</label><input ${bind('destino.chave')} list="cols" value="${esc(p.destino.chave || '')}" placeholder="Ex.: CODIGO">
      <p class="hint">Atualiza a linha com a mesma chave; se não existir, insere. Só para banco de dados.</p>` : ''}
    ${p.destino.modo === 'replace' ? '<p class="hint">A tabela/arquivo/aba é esvaziado e regravado. No banco, tudo na mesma transação: se falhar, nada é perdido.</p>' : ''}</div>`;
  el.scrollTop = top;
}

function validar() {
  const p = S.atual, oc = conn(p.origem.conexaoId), l = [];
  l.push({ ok: !!oc, req: true, t: oc ? `Origem: ${oc.nome}` : 'Selecione a conexão de origem.' });
  if (oc?.tipo === 'db') l.push({ ok: !!p.origem.objeto.trim(), req: true, t: p.origem.objeto.trim() ? `Objeto: ${p.origem.objeto}` : 'Informe a tabela, view ou SELECT de origem.' });
  l.push({ ok: p.correcoes.length > 0, req: false, t: p.correcoes.length ? `${p.correcoes.filter(r => r.ativa !== false).length} correção(ões) ativa(s).` : 'Nenhuma correção definida (opcional).' });
  if (p.cubo.ativo) l.push({ ok: p.cubo.dimensoes.length + p.cubo.medidas.length > 0, req: true, t: p.cubo.dimensoes.length + p.cubo.medidas.length ? `Cubo: ${p.cubo.dimensoes.length} dimensão(ões), ${p.cubo.medidas.length} medida(s).` : 'Cubo ligado: defina dimensões e/ou medidas.' });
  const dc = conn(p.destino.conexaoId);
  l.push({ ok: destOk(p), req: false, t: !dc ? 'Destino não definido — a execução só lerá e corrigirá.'
    : !destOk(p) ? (p.destino.modo === 'upsert' ? (conn(p.destino.conexaoId).tipo !== 'db' ? 'Atualizar/Inserir só funciona com banco de dados.' : 'Modo Atualizar/Inserir: informe a(s) coluna(s)-chave.') : 'Destino: informe a tabela.')
    : `Destino: ${destTxt(p)}` });
  return l;
}

function nodeState(i) {
  const p = S.atual, on = [true, p.correcoes.some(r => r.ativa !== false), p.cubo.ativo, true][i];
  if (!on) return ['', 'Desativado'];
  if (S.busy === 'exec') { const lim = [30, 60, 90, 101][i]; const ini = [0, 30, 60, 90][i]; return S.pct >= lim ? ['ok', 'Concluído'] : S.pct >= ini ? ['run', 'Executando'] : ['', 'Aguardando']; }
  const v = validar();
  if (i === 0) return v[0].ok && (v[1]?.req ? v[1].ok : true) ? ['ok', 'Configurada'] : ['warn', 'Pendente'];
  if (i === 2) return p.cubo.dimensoes.length + p.cubo.medidas.length ? [S.ran ? 'ok' : '', S.ran ? 'Gerado' : 'Configurado'] : ['warn', 'Pendente'];
  if (i === 3) return destOk(p) ? ['', 'Configurado'] : ['warn', conn(p.destino.conexaoId) ? 'Incompleto' : 'Não definido'];
  return [S.ran ? 'ok' : '', S.ran ? 'Aplicadas' : 'Configuradas'];
}

function renderRight() {
  const el = $('#right'); if (!el) return; const p = S.atual, pv = S.preview;
  const T = (k, i, t) => `<button class="tab ${S.tab === k ? 'on' : ''}" data-act="tab" data-t="${k}">${ic(i, 15)}${t}</button>`;
  let body = '';
  if (S.tab === 'fluxo') {
    const oc = conn(p.origem.conexaoId), dc = conn(p.destino.conexaoId);
    const nodes = [['db', 'Origem', oc ? `${oc.nome}${p.origem.objeto ? ' · ' + p.origem.objeto : ''}` : 'Nenhuma conexão'],
      ['wand', 'Correções', `${p.correcoes.filter(r => r.ativa !== false).length} regra(s) ativa(s)`],
      ['cube', 'Cubo', p.cubo.ativo ? `${p.cubo.dimensoes.length} dim. · ${p.cubo.medidas.length} medida(s)` : 'Não será gerado'],
      ['db', 'Destino', destTxt(p)]];
    body = `<div class="panel"><div class="flow">${nodes.map((n, i) => { const [c, t] = nodeState(i);
      return (i ? `<span class="arr">${ic('arrow', 18)}</span>` : '') + `<div class="node ${t === 'Desativado' ? 'off' : ''}"><div class="ico">${ic(n[0], 22)}</div><b>${n[1]}</b><small>${esc(n[2])}</small><span class="chip ${c}">${t}</span></div>`; }).join('')}</div>
      <ul class="todo">${validar().map(v => `<li class="${v.ok ? 'ok' : ''}">${ic(v.ok ? 'check' : 'alert', 16)}<span>${esc(v.t)}</span></li>`).join('')}</ul></div>`;
  } else if (S.tab === 'previa') {
    if (!pv) body = empty('eye', 'Veja os dados antes de executar', 'Escolha a conexão e clique em “Pré-visualizar”. As células alteradas pelas correções ficam destacadas.');
    else {
      const A = S.modo === 'original' ? pv.original : pv.corrigido;
      body = `<div class="panel"><div class="stats"><span class="chip">${pv.lidas.toLocaleString('pt-BR')} lidas</span><span class="chip warn">${pv.alteracoes} células corrigidas</span><span class="chip">${pv.removidas} duplicadas removidas</span>
        ${pv.avisos.map(a => `<span class="chip err">${esc(a)}</span>`).join('')}
        <div class="seg sp" style="width:230px"><button class="${S.modo === 'corrigido' ? 'on' : ''}" data-act="modo" data-m="corrigido">Corrigido</button><button class="${S.modo === 'original' ? 'on' : ''}" data-act="modo" data-m="original">Original</button></div></div>
        <div class="grid"><table><thead><tr>${pv.colunas.map(c => `<th>${esc(c)}</th>`).join('')}</tr></thead><tbody>${A.map((l, r) => `<tr>${l.map((v, c) => {
          const ch = S.modo === 'corrigido' && v !== pv.original[r][c];
          return `<td class="${ch ? 'chg' : ''} ${v == null ? 'nul' : ''}" ${ch ? `title="Original: ${esc(pv.original[r][c] ?? '(nulo)')}"` : ''}>${v == null ? 'nulo' : esc(v)}</td>`; }).join('')}</tr>`).join('')}</tbody></table></div></div>`;
    }
  } else if (S.tab === 'cubo') {
    const cb = pv?.cubo;
    if (!cb) body = empty('cube', 'Cubo de informações', p.cubo.ativo ? 'Clique em “Pré-visualizar” para calcular o cubo com os dados corrigidos.' : 'Ative o cubo na etapa 3 e defina dimensões e medidas.');
    else { const nd = p.cubo.dimensoes.length;
      body = `<div class="panel"><div class="stats"><span class="chip ok">${cb.linhas.length} linhas no cubo</span></div><div class="grid"><table><thead><tr>${cb.colunas.map((c, i) => `<th class="${i >= nd ? 'num' : ''}">${esc(c)}</th>`).join('')}</tr></thead>
        <tbody>${cb.linhas.map(l => `<tr>${l.map((v, c) => c >= nd ? `<td class="num">${esc(fmtN(v) ?? '')}</td>` : `<td>${esc(v ?? '')}</td>`).join('')}</tr>`).join('')}</tbody></table></div></div>`; }
  } else {
    body = `<div class="panel">${S.log.length ? `<div class="log">${S.log.map(l => `<div class="${l.nivel}"><time>${l.hora}</time>${esc(l.msg)}</div>`).join('')}</div>` : empty('list', 'Nenhuma execução ainda', 'O andamento do processo aparece aqui em tempo real.')}</div>`;
  }
  el.innerHTML = `<div class="tabs">${T('fluxo', 'flow', 'Fluxo')}${T('previa', 'eye', 'Prévia')}${T('cubo', 'cube', 'Cubo')}${T('log', 'list', 'Log')}</div>${body}`;
}
const empty = (i, t, d) => `<div class="empty">${ic(i, 30)}<h4>${t}</h4><p>${d}</p></div>`;

function renderFoot() {
  const el = $('#foot'); if (!el) return; const run = S.busy === 'exec';
  const st = run ? (S.log.at(-1)?.msg || 'Executando…') : S.busy === 'prev' ? 'Lendo dados…' : S.dirty ? 'Alterações não salvas.' : !S.atual.id ? 'Processo novo — ainda não salvo.' : 'Pronto.';
  el.innerHTML = `<span class="st ${S.dirty && !S.busy ? 'dirty' : ''}">${esc(st)}</span>${run ? `<div class="bar"><i style="width:${S.pct}%"></i></div>` : ''}
    <button class="btn" data-act="preview" ${S.busy ? 'disabled' : ''}>${ic('eye')} Pré-visualizar</button>
    ${run ? `<button class="btn danger" data-act="cancelar">${ic('stop')} Cancelar</button>` : `<button class="btn pri" data-act="executar" ${S.busy ? 'disabled' : ''}>${ic('play')} Executar processo</button>`}`;
}
const dirty = () => { S.dirty = true; renderFoot(); };

/* ---------------------------------------------------------------- ações do processo */
async function salvarProc() {
  S.atual = await call('processos.save', S.atual); S.processos = await call('processos.list'); S.dirty = false;
  renderSide(); renderLeft(); renderFoot(); toast('Processo salvo.');
}
function falhaOrigem() { const v = validar().find(x => x.req && !x.ok); return v?.t; }
async function preview() {
  const f = falhaOrigem(); if (f) { S.tab = 'fluxo'; renderRight(); return toast(f, 'err'); }
  S.busy = 'prev'; renderFoot();
  try { S.preview = await call('run.preview', { processo: S.atual }); S.colunas = S.preview.colunas; S.tab = 'previa'; }
  catch { /* toast já exibido */ } finally { S.busy = ''; renderLeft(); renderRight(); renderFoot(); }
}
async function executar() {
  const f = falhaOrigem(); if (f) { S.tab = 'fluxo'; renderRight(); return toast(f, 'err'); }
  if (S.dirty || !S.atual.id) await salvarProc();
  S.busy = 'exec'; S.pct = 0; S.log = []; S.ran = false; S.tab = 'log'; renderRight(); renderFoot();
  try { S.preview = await call('run.execute', { processo: S.atual }); S.colunas = S.preview.colunas; S.ran = true; toast('Processo concluído.'); }
  catch { S.log.push({ hora: new Date().toLocaleTimeString('pt-BR'), msg: 'Execução interrompida.', nivel: 'erro' }); }
  finally { S.busy = ''; S.historico = await call('historico.list'); renderRight(); renderFoot(); }
}
Bridge.on('run.progress', d => { S.pct = d.pct; S.log.push(d); if (S.page === 'gerenciador') { renderFoot(); if (S.tab === 'log' || S.tab === 'fluxo') renderRight(); const l = $('.log'); if (l) l.scrollTop = l.scrollHeight; } });

/* ---------------------------------------------------------------- Processos / Conexões / Histórico */
function viewProc() {
  $('#view').innerHTML = head('Processos', 'Fluxos cadastrados: origem, correções, cubo e destino.', `<button class="btn pri" data-act="novo">${ic('plus')} Novo processo</button>`) +
    `<div class="body">${S.processos.length ? `<div class="cards">${S.processos.map(p => { const o = conn(p.origem?.conexaoId), d = conn(p.destino?.conexaoId);
      return `<div class="card"><div class="conn" style="border:0;background:none;padding:0"><div class="badge">${ic('flow', 18)}</div><div class="t"><b>${esc(p.nome)}</b><small>${esc(o?.nome || 'sem origem')} → ${esc(d?.nome || 'sem destino')}</small></div></div>
      <p class="hint" style="margin:10px 0 0">${p.correcoes?.length || 0} correção(ões)${p.cubo?.ativo ? ' · cubo' : ''}</p>
      <div class="actions"><button class="btn sm" data-act="abrir" data-id="${p.id}">${ic('edit', 14)} Abrir</button><button class="btn sm" data-act="dup" data-id="${p.id}">${ic('copy', 14)} Duplicar</button><span style="flex:1"></span><button class="ibtn" data-act="delp" data-id="${p.id}">${ic('trash', 16)}</button></div></div>`; }).join('')}</div>`
      : empty('layers', 'Nenhum processo ainda', 'Crie o primeiro no Gerenciador.')}</div>`;
}
function viewCon() {
  $('#view').innerHTML = head('Conexões', 'Fontes e destinos: bancos, CSV, TXT, JSON e XML. As senhas ficam criptografadas neste computador.', `<button class="btn pri" data-act="newcon">${ic('plus')} Nova conexão</button>`) +
    `<div class="body">${S.conexoes.length ? `<div class="cards">${S.conexoes.map(c => { const t = S.testes[c.id];
      return `<div class="card"><div class="conn" style="border:0;background:none;padding:0"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div></div>
      <div style="margin-top:10px"><span class="chip ${t ? (t.ok ? 'ok' : 'err') : ''}">${t ? esc(t.msg) : 'Não testada'}</span></div>
      <div class="actions"><button class="btn sm" data-act="testcon" data-id="${c.id}">${ic('refresh', 14)} Testar</button><button class="btn sm" data-act="editcon" data-id="${c.id}">${ic('edit', 14)} Editar</button><span style="flex:1"></span><button class="ibtn" data-act="delcon" data-id="${c.id}">${ic('trash', 16)}</button></div></div>`; }).join('')}</div>`
      : empty('plug', 'Nenhuma conexão', 'Cadastre uma fonte de dados para começar.')}</div>`;
}
async function viewHist() {
  S.historico = await call('historico.list');
  const cs = { concluido: 'ok', erro: 'err', cancelado: 'warn' };
  $('#view').innerHTML = head('Histórico', 'Execuções anteriores.', S.historico.length ? `<button class="btn" data-act="limparh">${ic('trash')} Limpar</button>` : '') +
    `<div class="body">${S.historico.length ? `<div class="panel"><div class="grid"><table><thead><tr><th>Início</th><th>Processo</th><th>Status</th><th>Lidas</th><th>Corrigidas</th><th>Duplicadas</th><th>Duração</th><th>Mensagem</th></tr></thead><tbody>${S.historico.map(h =>
      `<tr><td>${esc(new Date(h.inicio).toLocaleString('pt-BR'))}</td><td>${esc(h.nome)}</td><td><span class="chip ${cs[h.status] || ''}">${esc(h.status)}</span></td><td class="num">${h.lidas ?? '-'}</td><td class="num">${h.alteracoes ?? '-'}</td><td class="num">${h.removidas ?? '-'}</td><td>${h.duracaoMs != null ? (h.duracaoMs / 1000).toFixed(1) + ' s' : ''}</td><td>${esc(h.mensagem || '')}</td></tr>`).join('')}</tbody></table></div></div>` : empty('history', 'Sem execuções', 'As execuções aparecem aqui.')}</div>`;
}

/* ---------------------------------------------------------------- modais */
let M = null;
function openModal(m) { M = m; renderModal(); }
function closeModal() { M = null; $('#modal-root').innerHTML = ''; }
function renderModal() {
  if (!M) return;
  $('#modal-root').innerHTML = `<div class="ov"><div class="modal"><header><h2>${M.title}</h2><button class="ibtn" data-act="mclose">${ic('x', 18)}</button></header><div class="mb">${M.body()}</div><footer>${M.footer()}</footer></div></div>`;
}
const confirmar = (msg, ok = 'Confirmar') => new Promise(res => openModal({ title: 'Confirmação', body: () => `<p>${esc(msg)}</p>`,
  footer: () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="mok">${ok}</button>`, ok: () => { closeModal(); res(true); }, cancel: () => res(false) }));

function modalCon(c) {
  const ed = structuredClone(c || { nome: '', tipo: 'db', provider: 'sqlserver', delimitador: ';', encoding: 'utf-8', cabecalho: true, winauth: false });
  const f = (k, l, ph = '', t = '') => `<label class="lbl">${l}</label><input ${t ? `type="${t}"` : ''} data-m="${k}" value="${t === 'password' ? '' : esc(ed[k] ?? '')}" placeholder="${esc(ph)}">`;
  const arq = (l, ext, novo = false) => `<label class="lbl">${l}</label><div class="row"><input data-m="arquivo" value="${esc(ed.arquivo ?? '')}" placeholder="Caminho do arquivo"><button class="btn fit" data-act="arq" data-f="${ext}">${ic('folder', 15)} Escolher</button>${novo ? `<button class="btn fit" data-act="arqnovo" data-f="${ext}" title="Criar um arquivo novo para usar como destino">${ic('plus', 15)} Novo</button>` : ''}</div>`;
  M = { ed, status: '', statusCls: '', title: c ? 'Editar conexão' : 'Nova conexão',
    body: () => {
      const tipos = [['db', 'Banco de dados'], ['xl', 'Excel'], ['csv', 'CSV'], ['txt', 'TXT'], ['json', 'JSON'], ['xml', 'XML']];
      let h = f('nome', 'Nome', 'Ex.: Cliente — produção') + `<label class="lbl">Tipo</label><div class="seg">${tipos.map(([k, v, soon]) => `<button data-act="mtipo" data-v="${k}" class="${ed.tipo === k ? 'on' : ''}" ${soon ? 'disabled' : ''}>${v}${soon ? '<small>EM BREVE</small>' : ''}</button>`).join('')}</div>`;
      if (ed.tipo === 'db') {
        h += `<label class="lbl">Provider</label><div class="prov">${Object.entries(PROV).map(([k, v]) => `<button data-act="mprov" data-v="${k}" class="${ed.provider === k ? 'on' : ''}"><b>${v.sig}</b><small>${v.nome}</small></button>`).join('')}</div>`;
        if (ed.provider === 'sqlite') h += arq('Arquivo do banco', 'Bancos SQLite|*.db;*.sqlite;*.sqlite3|Todos|*.*', true);
        else if (ed.provider === 'access') h += arq('Arquivo do banco (.mdb / .accdb)', 'Access|*.mdb;*.accdb|Todos|*.*') + f('stringConexao', 'ou string de conexão personalizada', 'Provider=Microsoft.ACE.OLEDB.12.0;Data Source=…');
        else {
          const pv = PROV[ed.provider] || {};
          h += f('servidor', 'Servidor', pv.srv || 'localhost') + f('porta', 'Porta', pv.porta || '') + f('banco', pv.bancoLbl || 'Banco de dados');
          if (ed.provider === 'sqlserver') h += `<label class="chk"><input type="checkbox" data-m="winauth" ${ed.winauth ? 'checked' : ''}> Autenticação do Windows</label>`;
          if (!ed.winauth) h += f('usuario', 'Usuário') + `<label class="lbl">Senha</label><input type="password" data-m="senhaNova" placeholder="${ed.temSenha ? '•••••• (mantida se vazio)' : ''}">`;
        }
      } else {
        h += arq('Arquivo', { xl: 'Excel|*.xlsx;*.xlsm|Todos|*.*', csv: 'CSV|*.csv;*.txt|Todos|*.*', txt: 'TXT|*.txt;*.dat|Todos|*.*', json: 'JSON|*.json|Todos|*.*', xml: 'XML|*.xml|Todos|*.*' }[ed.tipo], true) +
          (ed.tipo === 'xl' ? f('planilha', 'Planilha (aba) — vazio = a primeira', 'Ex.: Clientes') : '');
        if (ed.tipo === 'csv' || ed.tipo === 'txt') h += `<div class="row"><div><label class="lbl">Delimitador</label><select data-m="delimitador">${[[';', 'Ponto e vírgula ( ; )'], [',', 'Vírgula ( , )'], ['tab', 'Tabulação'], ['|', 'Pipe ( | )']].map(([k, v]) => `<option value="${k}" ${ed.delimitador === k ? 'selected' : ''}>${v}</option>`).join('')}</select></div>
          <div><label class="lbl">Codificação</label><select data-m="encoding">${[['utf-8', 'UTF-8'], ['latin1', 'Windows-1252 (ANSI)']].map(([k, v]) => `<option value="${k}" ${ed.encoding === k ? 'selected' : ''}>${v}</option>`).join('')}</select></div></div>
          `;
        if (ed.tipo === 'csv' || ed.tipo === 'txt' || ed.tipo === 'xl') h += `<label class="chk"><input type="checkbox" data-m="cabecalho" ${ed.cabecalho !== false ? 'checked' : ''}> A primeira linha contém os nomes das colunas (origem) / grava os nomes das colunas (destino)</label>`;
      }
      return h;
    },
    footer: () => `<button class="btn" data-act="mtest">${ic('refresh')} Testar conexão</button><span class="sp ${M.statusCls}">${esc(M.status)}</span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="msave">${ic('check')} Salvar</button>` };
  renderModal();
}

function modalRegra() {
  const ed = { coluna: '', regra: 'trim', params: {}, ativa: true };
  M = { ed, title: 'Adicionar correção',
    body: () => `<label class="lbl">${ed.regra === 'dedupe' ? 'Colunas-chave' : 'Coluna(s)'}</label><input data-m="coluna" list="cols" value="${esc(ed.coluna)}" placeholder="Nome da coluna — várias separadas por vírgula, * = todas">
      <label class="lbl">Regra</label><select data-m="regra" data-rr="1">${Object.entries(REGRAS).map(([k, v]) => `<option value="${k}" ${ed.regra === k ? 'selected' : ''}>${v.n}</option>`).join('')}</select>
      ${(REGRAS[ed.regra].p || []).map(([k, l]) => `<label class="lbl">${l}</label><input data-mp="${k}" value="${esc(ed.params[k] ?? '')}">`).join('')}`,
    footer: () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="msaver">${ic('check')} Adicionar</button>` };
  renderModal();
}
function modalPick(alvo) {
  openModal({ title: 'Escolher conexão', body: () => `<div class="pick">${S.conexoes.map(c => `<div class="conn" data-act="pick" data-alvo="${alvo}" data-id="${c.id}"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div></div>`).join('') || '<p class="hint">Nenhuma conexão cadastrada.</p>'}</div>`,
    footer: () => `<button class="btn" data-act="newcon">${ic('plus')} Nova conexão</button><span class="sp"></span><button class="btn" data-act="mclose">Fechar</button>` });
}

/* ---------------------------------------------------------------- eventos */
async function recarregar() { S.conexoes = await call('conexoes.list'); renderSide(); }
const A = {
  go: b => go(b.dataset.p),
  tab: b => { S.tab = b.dataset.t; renderRight(); },
  modo: b => { S.modo = b.dataset.m; renderRight(); },
  novo: async () => { if (S.dirty && !await confirmar('Descartar as alterações não salvas?', 'Descartar')) return; S.atual = novoProc(); S.dirty = false; S.preview = null; S.ran = false; S.log = []; S.tab = 'fluxo'; closeModal(); go('gerenciador'); },
  salvar: salvarProc, preview, executar, cancelar: () => call('run.cancel'),
  abrir: b => { S.atual = structuredClone(S.processos.find(p => p.id === b.dataset.id)); S.dirty = false; S.preview = null; S.ran = false; S.tab = 'fluxo'; go('gerenciador'); },
  dup: async b => { const p = structuredClone(S.processos.find(x => x.id === b.dataset.id)); p.id = ''; p.nome += ' (cópia)'; await call('processos.save', p); S.processos = await call('processos.list'); go('processos'); },
  delp: async b => { if (!await confirmar('Excluir este processo?', 'Excluir')) return; await call('processos.delete', { id: b.dataset.id }); S.processos = await call('processos.list'); if (S.atual.id === b.dataset.id) S.atual = novoProc(); go('processos'); },
  addr: modalRegra, addm: () => { const col = $('#medCol').value.trim(), agg = $('#medAgg').value; if (!col && agg !== 'contagem') return toast('Informe a coluna da medida.', 'err'); S.atual.cubo.medidas.push({ coluna: col, agg }); dirty(); renderLeft(); },
  delm: b => { S.atual.cubo.medidas.splice(+b.dataset.i, 1); dirty(); renderLeft(); },
  delr: b => { S.atual.correcoes.splice(+b.dataset.i, 1); dirty(); renderLeft(); renderRight(); },
  togr: b => { const r = S.atual.correcoes[+b.dataset.i]; r.ativa = b.checked; dirty(); renderLeft(); renderRight(); },
  pickcon: b => modalPick(b.dataset.alvo),
  pick: b => { S.atual[b.dataset.alvo].conexaoId = b.dataset.id; closeModal(); dirty(); renderLeft(); renderRight(); },
  newcon: () => modalCon(),
  editcon: b => modalCon(conn(b.dataset.id)),
  delcon: async b => { if (!await confirmar('Excluir esta conexão?', 'Excluir')) return; await call('conexoes.delete', { id: b.dataset.id }); await recarregar(); viewCon(); },
  testcon: async b => { const c = conn(b.dataset.id); S.testes[c.id] = { ok: true, msg: 'Testando…' }; viewCon();
    try { S.testes[c.id] = { ok: true, msg: (await Bridge.call('conexoes.test', c)).mensagem }; } catch (e) { S.testes[c.id] = { ok: false, msg: e.message }; } viewCon(); },
  limparh: async () => { if (await confirmar('Apagar todo o histórico?', 'Apagar')) { await call('historico.clear'); viewHist(); } },
  mclose: () => { M?.cancel?.(); closeModal(); }, mok: () => M?.ok?.(),
  mtipo: b => { M.ed.tipo = b.dataset.v; renderModal(); }, mprov: b => { M.ed.provider = b.dataset.v; renderModal(); },
  arq: async b => { const r = await call('dialog.arquivo', { filtro: b.dataset.f }); if (r) { M.ed.arquivo = r; renderModal(); } },
  arqnovo: async b => { const r = await call('dialog.salvar', { filtro: b.dataset.f }); if (r) { M.ed.arquivo = r; renderModal(); } },
  mtest: async () => { M.status = 'Testando…'; M.statusCls = ''; renderModal();
    try { M.status = (await Bridge.call('conexoes.test', M.ed)).mensagem; M.statusCls = 'ok'; } catch (e) { M.status = e.message; M.statusCls = 'err'; } renderModal(); },
  msave: async () => { if (!M.ed.nome?.trim()) return toast('Informe o nome da conexão.', 'err');
    const novo = await call('conexoes.save', M.ed); await recarregar(); delete S.testes[novo.id]; closeModal(); toast('Conexão salva.'); if (S.page === 'conexoes') viewCon(); else if (S.page === 'gerenciador') renderLeft(); },
  msaver: () => { const e = M.ed;
    if (e.regra === 'dedupe' && !e.coluna.trim()) return toast('Informe as colunas-chave (ou * para a linha inteira).', 'err');
    const r = { id: Math.random().toString(36).slice(2, 8), coluna: e.coluna.trim(), regra: e.regra, params: e.params, ativa: true };
    S.atual.correcoes.push(r); closeModal(); dirty(); renderLeft(); renderRight(); },
};
document.addEventListener('click', e => { const b = e.target.closest('[data-act]'); if (b && b.type !== 'checkbox') A[b.dataset.act]?.(b, e); });
document.addEventListener('change', async e => {
  const el = e.target;
  if (el.dataset.act === 'togr') return A.togr(el);
  if (el.dataset.change === 'abrirproc') { if (!el.value) return; if (S.dirty && !await confirmar('Descartar as alterações não salvas?', 'Descartar')) return renderLeft(); return A.abrir({ dataset: { id: el.value } }); }
  if (el.dataset.m && M) { M.ed[el.dataset.m] = el.type === 'checkbox' ? el.checked : el.value; if (el.dataset.rr || el.dataset.m === 'winauth') renderModal(); return; }
  if (el.dataset.bind && (el.tagName === 'SELECT' || el.type === 'checkbox')) {
    setP(S.atual, el.dataset.bind, el.type === 'checkbox' ? el.checked : el.value); dirty(); if (el.dataset.rr) { renderLeft(); } renderRight();
  }
});
document.addEventListener('input', e => {
  const el = e.target;
  if (el.dataset.mp && M) return void (M.ed.params[el.dataset.mp] = el.value);
  if (el.dataset.m && M && el.tagName !== 'SELECT' && el.type !== 'checkbox') return void (M.ed[el.dataset.m] = el.value);
  if (el.dataset.csv) { setP(S.atual, el.dataset.csv, el.value.split(',').map(s => s.trim()).filter(Boolean)); dirty(); return renderRight(); }
  if (el.dataset.bind && el.tagName !== 'SELECT' && el.type !== 'checkbox') { setP(S.atual, el.dataset.bind, el.dataset.num ? Number(el.value) : el.value); dirty(); }
});
document.addEventListener('keydown', e => { if (e.key === 'Escape' && M) A.mclose(); });

/* ---------------------------------------------------------------- start */
(async () => {
  S.info = await Bridge.call('app.info');
  [S.processos, S.conexoes] = await Promise.all([Bridge.call('processos.list'), Bridge.call('conexoes.list')]);
  S.atual = S.processos[0] ? structuredClone(S.processos[0]) : novoProc();
  if (Bridge.mock) document.title += ' — DEMONSTRAÇÃO';
  go('gerenciador');
})();
})();
