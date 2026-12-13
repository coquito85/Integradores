(() => {
    'use strict';
    const $ = (s, r = document) => r.querySelector(s);
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const IC = {
        flow: '<rect x="3" y="3" width="6" height="6" rx="1"/><rect x="15" y="15" width="6" height="6" rx="1"/><path d="M6 9v3a3 3 0 0 0 3 3h6"/>',
        layers: '<path d="M12 2l10 5-10 5L2 7z"/><path d="M2 17l10 5 10-5"/><path d="M2 12l10 5 10-5"/>',
        star: '<path d="m12 2.5 2.9 6 6.6.9-4.8 4.6 1.2 6.5L12 17.4l-5.9 3.1 1.2-6.5L2.5 9.4l6.6-.9z"/>',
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
    /* regras sem botão na faixa (as demais ficam nos menus Texto, Número e Data e em Remover duplicados) */
    const REGRAS_AVANC = ['replace', 'regex', 'default'];
    const AGG = { soma: 'Soma', media: 'Média', contagem: 'Contagem', min: 'Mínimo', max: 'Máximo' };
    const MODOS = { append: 'Adicionar registros', replace: 'Substituir tudo (limpa o destino)', upsert: 'Atualizar/Inserir (chave)' };

    const S = {
        cheio: false, lay: null, aba: '', license: null, perfil: {}, page: 'gerenciador', tab: 'previa', rb: 'inicio', rbMin: false, sec: {}, pane: (() => { try { return localStorage.getItem('da.painel') === '1'; } catch (e) { return false; } })(), modo: 'corrigido', processos: [], conexoes: [], historico: [], atual: null, dirty: false,
        preview: null, ran: false, log: [], busy: '', pct: 0, colunas: [], info: {}, testes: {}
    };
    const novoProc = () => ({
        id: '', nome: 'Novo processo', origem: { conexaoId: fixada()?.id || '', objeto: '' }, correcoes: [],
        cubo: { ativo: false, dimensoes: [], medidas: [], linhas: [], colunas: [], valores: [], filtros: [], opc: {} }, destino: { conexaoId: fixada()?.id || '', objeto: '', modo: 'append', chave: '', lote: 1000, conteudo: 'dados' }
    });
    const conn = id => S.conexoes.find(c => c.id === id);
    /* Conexão fixada (estrela): uma só. Vem primeiro nas listas e já entra como origem/destino de processo novo. */
    const fixada = () => S.conexoes.find(c => c.fixada);
    const ordenadas = () => [...S.conexoes].sort((a, b) => (b.fixada ? 1 : 0) - (a.fixada ? 1 : 0));
    const icEstrela = (on, s = 18) => ic('star', s).replace('fill="none"', on ? 'fill="currentColor"' : 'fill="none"');
    const TIPO_NOME = { db: 'Banco de dados', xl: 'Excel', csv: 'CSV', txt: 'TXT', json: 'JSON', xml: 'XML' };
    /* o que o campo "objeto" do destino significa para cada tipo de conexão */
    const objDestino = c => !c ? null : c.tipo === 'db' ? { lbl: 'Tabela de destino', ph: 'Ex.: CLIENTES_TRATADOS', req: true }
        : c.tipo === 'xl' ? { lbl: 'Planilha (aba) de destino', ph: 'Dados (padrão)', req: false } : null;
    /* o destino está completo? (arquivo não precisa de objeto; banco precisa de tabela; upsert precisa de chave) */
    const destOk = p => {
        const dc = conn(p.destino.conexaoId), o = objDestino(dc);
        return !!dc && dc.tipo !== 'online' && (!o?.req || !!p.destino.objeto.trim()) && (p.destino.modo !== 'upsert' || (dc.tipo === 'db' && !!(p.destino.chave || '').trim()));
    };
    const destTxt = p => { const dc = conn(p.destino.conexaoId); return dc ? `${dc.nome}${p.destino.objeto && objDestino(dc) ? ' → ' + p.destino.objeto : ''}` : 'Nenhuma conexão'; };
    const sig = c => c.tipo === 'db' ? (PROV[c.provider]?.sig || 'DB') : c.tipo.toUpperCase();
    const descCon = c => c.tipo === 'db' ? `${PROV[c.provider]?.nome || 'Banco'} · ${c.stringConexao ? 'string de conexão personalizada' : c.servidor || c.arquivo || ''}` : `${c.tipo.toUpperCase()} · ${c.arquivo || c.url || ''}`;
    const getP = (o, p) => p.split('.').reduce((a, k) => a?.[k], o);
    const setP = (o, p, v) => { const k = p.split('.'); const l = k.pop(); k.reduce((a, x) => a[x], o)[l] = v; };
    const fmtN = v => { const n = Number(v); return v !== '' && v != null && isFinite(n) ? n.toLocaleString('pt-BR', { maximumFractionDigits: 4 }) : v; };

    function toast(msg, tipo = '') {
        const d = document.createElement('div'); d.textContent = msg; if (tipo) d.className = tipo; $('#toast').append(d); setTimeout(() => d.remove(), 4500);
    }
    const call = async (a, p) => { try { return await Bridge.call(a, p); } catch (e) { toast(e.message, 'err'); throw e; } };

    /* ---------------------------------------------------------------- shell */
    function renderSide() {
        const it = (k, i, t, n) => `<button class="nav ${S.page === k ? 'on' : ''}" data-act="go" data-p="${k}" title="${t}">${ic(i, 18)}<span>${t}</span>${n != null ? `<span class="n">${n}</span>` : ''}</button>`;
        $('#side').innerHTML = `
    <div class="lat-topo"><button type="button" class="lat-alt" id="latAlt" data-act="latalt" aria-expanded="${!S.latRec}" title="${S.latRec ? 'Expandir' : 'Recolher'} menu (Ctrl+B)">${ic('painelEsq', 19)}</button></div>
    <div class="brand"><div class="logo">{ }</div><div><b>DataAnalyzer</b><small>Integrador · Dados</small></div></div>
    <div class="nav-t">Trabalho</div>
    ${it('gerenciador', 'flow', 'Gerenciador')}${it('consulta', 'db', 'Consulta e Mapeamento')}${it('processos', 'layers', 'Processos', S.processos.length)}${it('conexoes', 'plug', 'Conexões', S.conexoes.length)}${it('historico', 'history', 'Histórico')}
    <button class="acct ${S.page === 'conta' ? 'on' : ''}" id="accountChip" type="button" data-act="go" data-p="conta" title="Minha conta"><div class="av">${esc(iniciais(S.perfil?.nome)) || ic('user', 16)}</div><div class="at"><b>Minha conta</b><small>${esc(S.perfil?.nome || 'Complete o cadastro')}</small></div></button>
    <div class="ver"><span>Versão</span><span>${esc(S.info.versao || '')}</span></div>`;
    }
    function go(p) { S.cheio = false; document.querySelector('.app')?.classList.remove('cheio'); S.page = p; renderSide(); ({ gerenciador: viewGer, consulta: () => CQ.abrir(), processos: viewProc, conexoes: viewCon, historico: viewHist, conta: viewConta })[p](); }
    const head = (t, sub, extra = '') => `<div class="head"><div><h1>${t}</h1><p>${sub}</p></div><div class="sp"></div>${extra}</div>`;

    /* ---------------------------------------------------------------- Gerenciador (editor estilo planilha) */
    const colLetra = i => { let s = ''; for (i++; i > 0; i = Math.floor((i - 1) / 26)) s = String.fromCharCode(65 + (i - 1) % 26) + s; return s; };
    const RBT = [['inicio', 'Início'], ['planilha', 'Planilha'], ['operacoes', 'Análise'], ['cubo', 'Cubo'], ['destino', 'Destino'], ['exibir', 'Exibir']];
    const MODO_CURTO = { append: 'Adicionar', replace: 'Substituir', upsert: 'Atualizar / Inserir' };
    const CONT_NOME = { dados: 'Dados corrigidos', cubo: 'Cubo', ambos: 'Dados e cubo' };
    const RW = 52;   // largura da coluna de números de linha

    function viewGer() {
        $('#view').innerHTML = `<div class="xlapp ${S.pane ? '' : 'nopane'}" id="xlapp">
    <div class="abas" id="abas"></div>
    <div class="xl-title" id="ttl"></div>
    <div class="rb ${S.rbMin ? 'min' : ''}" id="rb"></div>
    <div class="fbar"><div class="namebox" id="nbox"></div><span class="fx-ic">fx</span>
      <div class="fx-val" id="fxval" data-ph="Selecione colunas ou células na grade — as abas Correções e Cubo atuam sobre a seleção."></div><span id="fxorig"></span></div>
    <div id="msgbar"></div>
    <div class="xl-body"><div class="xl-main" id="right"></div><aside class="pane" id="left"></aside></div>
    <div class="sbar" id="foot"></div></div>`;
        document.querySelector('.app')?.classList.toggle('cheio', S.cheio);
        renderAbas(); renderTitle(); renderRibbon(); renderLeft(); renderRight(); renderFoot();
    }
    const connBox = alvo => {
        const c = conn(S.atual[alvo].conexaoId);
        return c ? `<div class="conn"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div><button class="btn sm" data-act="pickcon" data-alvo="${alvo}">${ic('plug', 14)} Alterar</button></div>`
            : `<button class="btn empty-pick" data-act="pickcon" data-alvo="${alvo}">${ic('plug')} Selecionar conexão</button>`;
    };
    const bind = (path, extra = '') => `data-bind="${path}" ${extra}`;

    /* ---- barra de título: nome do processo + andamento das 4 etapas */
    function renderTitle() {
        const el = $('#ttl'); if (!el) return;
        el.innerHTML = `<div class="ttl-ic">${ic('flow', 16)}</div>
    <input class="ttl-name" ${bind('nome')} value="${esc(S.atual.nome)}" title="Nome do processo" spellcheck="false" autocomplete="off">
    <span class="ttl-st" id="ttlst"></span><span class="sp"></span><div class="pipe" id="pipe"></div>`;
        updTitle();
    }
    function updTitle() {
        renderAbas();
        const t = $('#ttlst'); if (!t) return;
        t.className = 'ttl-st' + (S.dirty ? ' dirty' : '');
        t.textContent = S.dirty ? '● Alterações não salvas' : !S.atual.id ? 'Novo — ainda não salvo' : '✓ Salvo';
    }
    function renderPipe() {
        const el = $('#pipe'); if (!el) return;
        el.innerHTML = [['origem', 'Origem'], ['correcoes', 'Correções'], ['cubo', 'Cubo'], ['destino', 'Destino']].map(([k, n], i) => {
            const [c, t] = nodeState(i);
            return `${i ? '<span class="pp-a">›</span>' : ''}<button class="pp ${c}" data-act="secgo" data-k="${k}" title="${n}: ${t}"><i></i>${n}</button>`;
        }).join('');
    }

    function validar() {
        const p = S.atual, oc = conn(p.origem.conexaoId), l = [];
        l.push({ ok: !!oc, req: true, t: oc ? `Origem: ${oc.nome}` : 'Selecione a conexão de origem.' });
        if (oc?.tipo === 'db' && !CQ.definida(p)) l.push({ ok: !!p.origem.objeto.trim(), req: true, t: p.origem.objeto.trim() ? `Objeto: ${p.origem.objeto}` : 'Informe a tabela, view ou SELECT de origem.' });
        l.push({ ok: p.correcoes.length > 0, req: false, t: p.correcoes.length ? `${p.correcoes.filter(r => r.ativa !== false).length} correção(ões) ativa(s).` : 'Nenhuma correção definida (opcional).' });
        if (p.cubo.ativo) l.push({ ok: p.cubo.dimensoes.length + p.cubo.medidas.length > 0, req: true, t: p.cubo.dimensoes.length + p.cubo.medidas.length ? `Cubo: ${p.cubo.dimensoes.length} dimensão(ões), ${p.cubo.medidas.length} medida(s).` : 'Cubo ligado: defina dimensões e/ou medidas.' });
        const dc = conn(p.destino.conexaoId);
        l.push({
            ok: destOk(p), req: false, t: !dc ? 'Destino não definido — a execução só lerá e corrigirá.'
                : !destOk(p) ? (conn(p.destino.conexaoId).tipo === 'online' ? 'Planilha online é somente leitura. Escolha outro destino.' : p.destino.modo === 'upsert' ? (conn(p.destino.conexaoId).tipo !== 'db' ? 'Atualizar/Inserir só funciona com banco de dados.' : 'Modo Atualizar/Inserir: informe a(s) coluna(s)-chave.') : 'Destino: informe a tabela.')
                    : `Destino: ${destTxt(p)}`
        });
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

    /* ---- faixa de opções */
    const rbB = (act, ico, lbl, o = {}) => `<button class="rb-b ${o.big ? 'big' : 'sm'}${o.wide ? ' wide' : ''}${o.on ? ' on' : ''}${o.chk ? ' chk' : ''}${o.pri ? ' pri' : ''}" data-act="${act}" ${o.a || ''} ${o.dis ? 'disabled' : ''} ${o.tip ? `title="${esc(o.tip)}"` : ''}>${o.chk ? `<span class="tk">${o.on ? ic('check', 11) : ''}</span>` : o.g ? `<span class="gl">${o.g}</span>` : ico ? ic(ico, o.big ? 22 : 15) : ''}<span class="lb">${lbl}</span>${o.sub ? `<small>${esc(o.sub)}</small>` : ''}</button>`;
    /* menu suspenso da faixa. o.g = glifo de texto no lugar do ícone; o.cls 'fecha' = fecha ao escolher um item */
    const rbM = (ico, lbl, itens, o = {}) => `<div class="xl-dd rb-dd"><button class="rb-b ${o.big ? 'big' : 'sm'}" data-act="xlmenu" ${o.a || ''} ${o.dis ? 'disabled' : ''} ${o.tip ? `title="${esc(o.tip)}"` : ''}>${ico ? ic(ico, o.big ? 22 : 15) : o.g ? `<span class="gl">${o.g}</span>` : ''}<span class="lb">${lbl} ${ic('caret', 10)}</span></button><div class="xl-menu ${o.cls || ''}">${itens}</div></div>`;
    /* item de menu (rbI) e título de seção dentro do menu (rbH). o.sel = precisa de seleção; o.grid = precisa da grade */
    const rbI = (act, lbl, o = {}) => `<button class="xl-mi" data-act="${act}" ${o.a || ''}${o.sel ? ' data-needsel' : ''}${o.grid ? ' data-needgrid' : ''}${o.sel || o.grid ? ' disabled' : ''} ${o.tip ? `title="${esc(o.tip)}"` : ''}>${o.ico ? ic(o.ico, 15) : o.g ? `<span class="ck gl">${o.g}</span>` : '<span class="ck"></span>'}<span>${lbl}</span>${o.ex ? `<small>${o.ex}</small>` : ''}</button>`;
    const rbH = t => `<div class="xl-mh">${t}</div>`;
    const rbG = (t, ...c) => `<div class="rb-g"><div class="rb-gi">${c.join('')}</div><div class="rb-gt">${t}</div></div>`;
    const rbC = (...c) => `<div class="rb-col">${c.join('')}</div>`;
    const rbExec = () => S.busy === 'exec' ? rbB('cancelar', 'stop', 'Cancelar', { big: 1 }) : rbB('executar', 'play', 'Executar', { big: 1, pri: 1, dis: !!S.busy, tip: 'Salva e roda o processo completo' });
    const SEL = 'data-needsel';

    const rbIn = (lbl, caminho, valor, o = {}) => `<label class="rb-in"><span>${lbl}</span><input ${bind(caminho)} ${o.num ? 'type="number" min="1" data-num="1"' : ''} ${o.list ? 'list="cols"' : ''} value="${esc(valor ?? '')}" placeholder="${esc(o.ph || '')}" spellcheck="false" autocomplete="off"></label>`;
    const regrasLista = p => p.correcoes.map((r, i) => `<div class="rule ${r.ativa === false ? 'off' : ''}"><span class="n">${i + 1}</span>
    <div class="t"><b>${esc(REGRAS[r.regra]?.n || r.regra)}</b><small>${r.regra === 'dedupe' ? 'Chave: ' : 'Coluna: '}${esc(r.coluna || '(todas)')}${r.params && Object.values(r.params).some(Boolean) ? ' · ' + esc(Object.values(r.params).join(' → ')) : ''}</small></div>
    <label class="switch" title="Ativar/desativar"><input type="checkbox" ${r.ativa !== false ? 'checked' : ''} data-act="togr" data-i="${i}"><i></i></label>
    <button class="ibtn" data-act="delr" data-i="${i}" title="Remover">${ic('trash', 15)}</button></div>`).join('');
    const rbRegras = (p, sm) => `<div class="xl-dd rb-dd rb-regras"><button class="rb-b ${sm ? 'sm' : 'big'}" data-act="xlmenu">${ic('list', sm ? 15 : 22)}<span class="lb">Regras (${p.correcoes.length}) ${ic('caret', 10)}</span></button><div class="xl-menu rb-rules">${p.correcoes.length ? regrasLista(p) : '<div class="rb-vazio">Nenhuma correção ainda. Selecione colunas na grade e use os botões desta aba.</div>'}</div></div>`;
    const manterRegras = fn => { const aberto = !!document.querySelector('.rb-regras.open'); fn(); if (aberto) document.querySelector('.rb-regras')?.classList.add('open'); };

    const RIB = {
        inicio() {
            const p = S.atual, oc = conn(p.origem.conexaoId), pv = S.preview, busy = !!S.busy;
            const abrir = S.processos.length ? S.processos.map(x => `<button class="xl-mi ${x.id === p.id ? 'cur' : ''}" data-act="abrirmenu" data-id="${x.id}">${ic('flow', 14)}${esc(x.nome)}</button>`).join('') : '<div class="xl-mi" style="opacity:.6">Nenhum processo salvo</div>';
            return rbG('Arquivo', rbB('novo', 'plus', 'Novo', { big: 1 }), rbB('salvar', 'save', 'Salvar', { big: 1, tip: 'Ctrl+S' }), rbM('folder', 'Abrir', abrir, { big: 1 }), rbB('cbexportar', 'xlsx', 'Exportar Excel', { big: 1, dis: busy, tip: 'Grava todas as abas abertas num único arquivo Excel, uma planilha por aba' }))
                + rbG('Origem', rbB('pickcon', 'plug', 'Conexão', { big: 1, wide: 1, a: 'data-alvo="origem"', sub: oc?.nome || 'Selecionar…', tip: oc?.arquivo || '' }),
                    oc?.tipo === 'db' ? rbC(CQ.definida(p) ? `<span class="rb-note" title="${esc(p.consulta.tabelas.map(t => t.nome).join(', '))}">Consulta visual: ${esc(p.consulta.tabelas.map(t => t.nome).join(', '))}</span>` : rbIn('Tabela, view ou SELECT', 'origem.objeto', p.origem.objeto, { ph: 'Ex.: CLIENTES' }), rbB('qeditor', 'db', 'Editor de consulta', { tip: 'Escolha tabelas, campos, joins, filtros e agrupamentos' })) : oc ? rbC(`<span class="rb-note arq">${esc(oc.arquivo || '')}</span>`) : '')
                + rbG('Dados', rbC(rbB('preview', 'refresh', 'Atualizar', { dis: busy, tip: 'Atualizar dados (F5)' }), rbB('oprest', 'history', 'Restaurar', { dis: busy || !oc, tip: 'Restaurar dados: volta aos dados originais da origem (descarta correções, edições e filtros)' })), rbC(rbB('modo', 'check', 'Corrigido', { a: 'data-m="corrigido"', chk: 1, on: S.modo === 'corrigido', dis: !pv }), rbB('modo', 'check', 'Original', { a: 'data-m="original"', chk: 1, on: S.modo === 'original', dis: !pv || !!S.filtro })))
                + rbG('Editar', rbC(rbB('xlcopy', 'copy', 'Copiar', { a: 'data-needcopy', dis: 1, tip: 'Ctrl+C' }), rbB('xlfind', 'search', 'Pesquisar', { a: 'data-needgrid', dis: 1, tip: 'Ctrl+F' }), rbB('xldesf', 'refresh', 'Descartar edições', { dis: !(p.edicoes || []).length, tip: 'Volta as células editadas à mão para o valor lido/corrigido' })))
                + rbG('Processo', rbExec());
        },
        /* as correções (texto, número, data, duplicados) agora ficam nos menus da aba Planilha (ver Colunas.ribbon) */
        correcoes() {
            const p = S.atual, tot = p.correcoes.length, ativ = p.correcoes.filter(r => r.ativa !== false).length;
            return rbG('Processo', rbC(rbRegras(p, true), rbB('addr', 'plus', 'Adicionar correção'), rbB('limparr', 'trash', 'Limpar todas', { dis: !tot, tip: `${ativ} ativa(s) de ${tot}` })));
        },
        operacoes() { return OPS.ribbon() + CMB.ribbon(); },
        planilha() { return COL.ribbon() + RIB.correcoes(); },
        cubo() { return CB.ribbon(); },
        destino() {
            const d = S.atual.destino, dc = conn(d.conexaoId);
            const it = (k, v, l, cur) => `<button class="xl-mi ${cur === v ? 'cur' : ''}" data-act="setd" data-k="${k}" data-v="${v}"><span class="ck">${cur === v ? ic('check', 13) : ''}</span>${l}</button>`;
            const od = objDestino(dc);
            return rbG('Destino', rbB('pickcon', 'db', 'Conexão', { big: 1, wide: 1, a: 'data-alvo="destino"', sub: dc?.nome || 'Selecionar…', tip: dc?.arquivo || '' }), od ? rbC(rbIn(od.lbl, 'destino.objeto', d.objeto, { ph: od.ph })) : dc ? rbC(`<span class="rb-note arq">${esc(dc.arquivo || '(arquivo não definido)')}</span>`) : '')
                + rbG('Gravar', rbM('wand', CONT_NOME[d.conteudo] || 'Dados', Object.entries(CONT_NOME).map(([k, v]) => it('conteudo', k, v, d.conteudo)).join(''), { big: 1 }))
                + rbG('Modo de gravação', rbM('refresh', MODO_CURTO[d.modo] || d.modo, Object.entries(MODOS).map(([k, v]) => it('modo', k, v, d.modo)).join(''), { big: 1 }), rbC(rbIn('Lote', 'destino.lote', d.lote, { num: 1 }), d.modo === 'upsert' ? rbIn('Chave (separe por vírgula)', 'destino.chave', d.chave || '', { list: 1, ph: 'Ex.: CODIGO' }) : ''))
                + rbG('Campos', rbB('mapear', 'flow', 'Mapear campos', { big: 1, tip: 'Liga cada campo da origem ao campo da tabela de destino' }))
                + rbG('Processo', rbExec());
        },
        exibir() {
            const f = XL.fmt, tg = (k, l) => rbB('xlfmt', '', l, { a: `data-k="${k}"`, chk: 1, on: f[k] });
            return rbG('Grade', rbC(tg('zebra', 'Linhas zebradas'), tg('grade', 'Mostrar grade')), rbC(tg('compacto', 'Linhas compactas'), tg('quebra', 'Quebrar texto')))
                + rbG('Colunas', rbM('resize', 'Colunas', rbI('xlaj', 'Ajustar todas à largura do conteúdo', { ico: 'resize', a: 'data-t="todas"', grid: 1 }) + rbI('xlaj', 'Largura padrão', { ico: 'refresh', a: 'data-t="padrao"', grid: 1 }) + '<hr>' + rbI('xlrm', 'Ocultar selecionadas', { ico: 'x', a: 'data-t="ocultar"', sel: 1 }) + rbI('xlrm', 'Mostrar todas', { ico: 'eye', a: 'data-t="mostrar"', grid: 1 }), { big: 1, cls: 'fecha', tip: 'Largura e visibilidade das colunas' }))
                + rbG('Classificação', rbB('xlaj', 'sort', 'Limpar classificação', { big: 1, a: 'data-t="ordem" data-needgrid', dis: 1 }))
                + rbG('Janela', rbB('panetog', 'list', 'Painel do processo', { big: 1, on: S.pane }), rbB('cheiotog', 'resize', 'Tela cheia', { big: 1, on: S.cheio, tip: 'Esconde o menu lateral (Esc volta)' }));
        },
    };
    function renderRibbon() {
        const el = $('#rb'); if (!el) return;
        el.className = 'rb' + (S.rbMin ? ' min' : '');
        el.innerHTML = `<div class="rb-tabs">${RBT.map(([k, n]) => `<button class="rb-tab ${S.rb === k ? 'on' : ''}" data-act="rbtab" data-t="${k}">${n}</button>`).join('')}<span class="sp"></span>
    <button class="ibtn" data-act="rbmin" title="${S.rbMin ? 'Expandir' : 'Recolher'} a faixa de opções">${ic('caret', 14)}</button></div>
    ${S.rbMin ? '' : `<div class="rb-body">${RIB[S.rb]()}</div>`}`;
        rbFit(); renderPipe(); xlSyncRibbon(); rbObs(el);
    }
    function rbFit() {
        const body = document.querySelector('#rb .rb-body'); if (!body) return;
        const sobra = () => body.scrollWidth > body.clientWidth + 1;
        if (!sobra()) return;
        const gs = [...body.children].filter(g => g.classList.contains('rb-g') && !g.querySelector('.rb-b.pri'));
        for (let i = gs.length - 1; i >= 0 && sobra(); i--) {
            const g = gs[i], gi = g.querySelector('.rb-gi'); if (!gi) continue;
            const t = (g.querySelector('.rb-gt')?.textContent || 'Mais').trim();
            const ICG = { Formatar: 'edit' }, ico = ICG[t] ? ic(ICG[t], 16) : (g.querySelector('.rb-b > svg.ic')?.outerHTML || ic('list', 16));
            const gt = g.querySelector('.rb-gt');
            const pop = document.createElement('div'); pop.className = 'xl-menu rb-gpop'; pop.appendChild(gi);
            const dd = document.createElement('div'); dd.className = 'xl-dd rb-dd rb-gdd';
            dd.innerHTML = `<button class="rb-b big" data-act="xlmenu" title="${esc(t)}">${ico}<span class="lb">${esc(t)} ${ic('caret', 10)}</span></button>`;
            dd.appendChild(pop);
            const wrap = document.createElement('div'); wrap.className = 'rb-gi'; wrap.appendChild(dd);
            g.textContent = ''; g.classList.add('rb-gc'); g.appendChild(wrap);
        }
    }
    let rbRO = null, rbEl = null, rbW = 0, rbTm = 0;
    function rbObs(el) {
        if (typeof ResizeObserver === 'undefined' || rbEl === el) return;
        if (rbRO) rbRO.disconnect();
        rbEl = el; rbW = el.clientWidth;
        rbRO = new ResizeObserver(() => {
            if (Math.abs(el.clientWidth - rbW) < 2) return;
            rbW = el.clientWidth; clearTimeout(rbTm);
            rbTm = setTimeout(() => { if (!document.querySelector('#rb .xl-dd.open')) renderRibbon(); }, 120);
        });
        rbRO.observe(el);
    }

    /* ---- painel do processo (lado direito) */
    function renderLeft() {
        const el = $('#left'); if (!el) return; const top = el.scrollTop, p = S.atual, oc = conn(p.origem.conexaoId);
        const regras = p.correcoes.map((r, i) => `<div class="rule ${r.ativa === false ? 'off' : ''}"><span class="n">${i + 1}</span>
    <div class="t"><b>${esc(REGRAS[r.regra]?.n || r.regra)}</b><small>${r.regra === 'dedupe' ? 'Chave: ' : 'Coluna: '}${esc(r.coluna || '(todas)')}${r.params && Object.values(r.params).some(Boolean) ? ' · ' + esc(Object.values(r.params).join(' → ')) : ''}</small></div>
    <label class="switch" title="Ativar/desativar"><input type="checkbox" ${r.ativa !== false ? 'checked' : ''} data-act="togr" data-i="${i}"><i></i></label>
    <button class="ibtn" data-act="delr" data-i="${i}" title="Remover">${ic('trash', 15)}</button></div>`).join('');
        const sec = (k, i, nome, corpo, extra = '') => {
            const open = S.sec[k] !== false, [c, t] = nodeState(i);
            return `<section class="pn-s ${open ? 'open' : ''}"><div class="pn-sh"><button class="pn-sb-btn" data-act="sec" data-k="${k}">${ic('caret', 13)}<span class="num">${i + 1}</span><b>${nome}</b><span class="chip ${c}">${t}</span></button>${extra}</div>${open ? `<div class="pn-sb">${corpo}</div>` : ''}</section>`;
        };
        const dc = conn(p.destino.conexaoId), od = objDestino(dc);
        el.innerHTML = `<datalist id="cols">${S.colunas.map(c => `<option value="${esc(c)}">`).join('')}</datalist>
  <div class="pn-h"><b>${ic('flow', 15)} Painel do processo</b><span class="sp"></span><button class="ibtn" data-act="panetog" title="Fechar painel">${ic('x', 16)}</button></div>

  ${sec('origem', 0, 'Origem', `<label class="lbl">Conexão</label>${connBox('origem')}
    ${oc?.tipo === 'db' && CQ.definida(p) ? `<p class="hint" style="margin:10px 0">Consulta visual: ${esc(p.consulta.tabelas.map(t => t.nome).join(', '))}</p><button class="btn" data-act="go" data-p="consulta">${ic('edit', 15)} Editar consulta</button>` : oc?.tipo === 'db' ? `<button class="btn" data-act="go" data-p="consulta" style="margin-top:10px">${ic('db', 15)} Editor de consulta</button><label class="lbl">Tabela, view ou SELECT</label><input ${bind('origem.objeto')} value="${esc(p.origem.objeto)}" placeholder="Ex.: CLIENTES  ou  SELECT * FROM CLIENTES WHERE ATIVO = 1">` : oc ? `<p class="hint" style="margin:10px 0 0">Arquivo: ${esc(oc.arquivo)}</p>` : ''}`)}

  ${sec('correcoes', 1, 'Correções', `<p class="hint">${p.correcoes.length ? 'Aplicadas na ordem abaixo, linha a linha. Para criar uma, selecione colunas na grade e use a aba Correções.' : 'Sem correções: os dados passam sem alteração.'}</p>${regras}
    <button class="btn" data-act="addr">${ic('plus', 15)} Adicionar correção</button>`)}

  ${sec('cubo', 2, 'Cubo', CB.painel(),
            `<label class="switch sw" title="Ligar/desligar o cubo"><input type="checkbox" ${bind('cubo.ativo')} data-rr="1" ${p.cubo.ativo ? 'checked' : ''}><i></i></label>`)}

  ${sec('destino', 3, 'Destino', `<label class="lbl">Conexão</label>${connBox('destino')}
    ${od ? `<label class="lbl">${od.lbl}</label><input ${bind('destino.objeto')} value="${esc(p.destino.objeto)}" placeholder="${esc(od.ph)}">`
                    : dc ? `<p class="hint" style="margin:10px 0 0">Arquivo: ${esc(dc.arquivo || '(não definido)')}</p>` : ''}
    <div class="row"><div><label class="lbl">Gravar</label><select ${bind('destino.conteudo')} data-rr="1">${Object.entries(CONT_NOME).map(([k, v]) => `<option value="${k}" ${p.destino.conteudo === k ? 'selected' : ''}>${v}</option>`).join('')}</select></div>
    <div><label class="lbl">Lote</label><input type="number" min="1" ${bind('destino.lote')} data-num="1" value="${p.destino.lote}"></div></div>
    ${p.destino.conteudo === 'ambos' ? '<p class="hint" style="margin-top:8px">Dados e cubo: o cubo vai para “tabela_CUBO” (banco), “aba_CUBO” (Excel) ou “arquivo_cubo” (CSV/TXT/JSON/XML).</p>' : ''}
    <label class="lbl">Modo</label><select ${bind('destino.modo')} data-rr="1">${Object.entries(MODOS).map(([k, v]) => `<option value="${k}" ${p.destino.modo === k ? 'selected' : ''}>${v}</option>`).join('')}</select>
    ${p.destino.modo === 'upsert' ? `<label class="lbl">Coluna(s)-chave (separadas por vírgula)</label><input ${bind('destino.chave')} list="cols" value="${esc(p.destino.chave || '')}" placeholder="Ex.: CODIGO">
      <p class="hint" style="margin-top:8px">Atualiza a linha com a mesma chave; se não existir, insere. Só para banco de dados.</p>` : ''}
    ${p.destino.modo === 'replace' ? '<p class="hint" style="margin-top:8px">A tabela/arquivo/aba é esvaziado e regravado. No banco, tudo na mesma transação: se falhar, nada é perdido.</p>' : ''}`)}`;
        el.scrollTop = top;
    }

    /* ---- planilha: abas de baixo + conteúdo de cada aba */
    const blankSheet = (i, t, d, b) => {
        const L = Array.from({ length: 18 }, (_, k) => colLetra(k));
        return `<div class="xl-blank"><table class="xl"><colgroup><col style="width:${RW}px">${L.map(() => '<col style="width:104px">').join('')}</colgroup>
    <thead><tr class="xl-l"><th class="xl-corner"></th>${L.map(l => `<th class="xl-ch">${l}</th>`).join('')}</tr></thead>
    <tbody>${Array.from({ length: 60 }, (_, r) => `<tr><th class="xl-rn">${r + 1}</th>${L.map(() => '<td></td>').join('')}</tr>`).join('')}</tbody></table>
    <div class="blank-msg"><div class="blank-card">${ic(i, 30)}<h4>${t}</h4><p>${d}</p>${b ? `<button class="btn pri" data-act="${b[0]}" ${b[3] || ''}>${ic(b[1], 15)} ${b[2]}</button>` : ''}</div></div></div>`;
    };
    function renderRight(keep = true) {
        const el = $('#right'); if (!el) return; const p = S.atual, pv = S.preview, oc = conn(p.origem.conexaoId);
        $('.fbar')?.classList.toggle('oculta', S.tab !== 'previa');   // barra de fórmulas/seleção só faz sentido na grade da Prévia
        const sv = $('.xl-scroll'); if (keep && sv) XL.scroll = { t: sv.scrollTop, l: sv.scrollLeft }; if (!keep) XL.scroll = null;
        let body = '';
        const folhas = pv && pv.colunas[0] === COL_FOLHA ? [...new Set(pv.corrigido.map(r => r[0]))] : [];
        if (folhas.length && !folhas.includes(S.folha)) S.folha = folhas[0];   // nunca mostra as abas juntas
        if (S.tab === 'previa') {
            if (!pv) body = blankSheet('eye', 'Nenhum dado carregado', oc ? 'Leia a origem para ver os dados. As células alteradas pelas correções ficam destacadas.' : 'Escolha a conexão de origem para começar.',
                oc ? ['preview', 'refresh', 'Atualizar dados'] : ['pickcon', 'plug', 'Escolher origem', 'data-alvo="origem"']);
            else if (S.filtro) body = xlHtml('previa', pv.colunas, OPS.linhas(), {});
            else {
                const dados = S.modo === 'original' ? pv.original : pv.corrigido;
                body = xlHtml('previa', pv.colunas, dados, { chg: (r, c) => r >= 0 && S.modo === 'corrigido' && dados[r][c] !== pv.original[r][c], tip: (r, c) => 'Original: ' + (pv.original[r][c] ?? '(nulo)'), editavel: S.modo === 'corrigido', edt: (r, c) => XL.edSet.has(xlChaveEd(r, c)) });
            }
        } else if (S.tab === 'cubo') {
            body = CB.html();
        } else if (S.tab === 'fluxo') {
            const dc = conn(p.destino.conexaoId);
            const nodes = [['db', 'Origem', oc ? `${oc.nome}${p.origem.objeto && oc.tipo !== 'online' ? ' · ' + p.origem.objeto : ''}` : 'Nenhuma conexão'],
            ['wand', 'Correções', `${p.correcoes.filter(r => r.ativa !== false).length} regra(s) ativa(s)`],
            ['cube', 'Cubo', p.cubo.ativo ? `${p.cubo.dimensoes.length} dim. · ${p.cubo.medidas.length} medida(s)` : 'Não será gerado'],
            ['db', 'Destino', destTxt(p)]];
            body = `<div class="doc"><div class="panel"><div class="flow">${nodes.map((n, i) => {
                const [c, t] = nodeState(i);
                return (i ? `<span class="arr">${ic('arrow', 18)}</span>` : '') + `<div class="node ${t === 'Desativado' ? 'off' : ''}"><div class="ico">${ic(n[0], 22)}</div><b>${n[1]}</b><small>${esc(n[2])}</small><span class="chip ${c}">${t}</span></div>`;
            }).join('')}</div>
      <ul class="todo">${validar().map(v => `<li class="${v.ok ? 'ok' : ''}">${ic(v.ok ? 'check' : 'alert', 16)}<span>${esc(v.t)}</span></li>`).join('')}</ul></div></div>`;
        } else {
            body = `<div class="doc"><div class="panel">${S.log.length ? `<div class="log">${S.log.map(l => `<div class="${l.nivel}"><time>${l.hora}</time>${esc(l.msg)}</div>`).join('')}</div>` : empty('list', 'Nenhuma execução ainda', 'O andamento do processo aparece aqui em tempo real.')}</div></div>`;
        }
        const n = { previa: pv && pv.corrigido.length - COL.fora().size, cubo: CB.contagem(), log: S.log.length };
        const T = (k, i, t) => `<button class="stab ${S.tab === k ? 'on' : ''}" data-act="tab" data-t="${k}">${ic(i, 14)}${t}${n[k] ? `<span class="n">${n[k].toLocaleString('pt-BR')}</span>` : ''}</button>`;
        el.innerHTML = `<div class="sheet">${body}</div><div class="stabs">${folhas.length ? '' : `<button class="stab ${S.tab === 'previa' && !S.aba ? 'on' : ''}" data-act="colaba" data-v="">${ic('eye', 14)}Prévia${n.previa ? `<span class="n">${n.previa.toLocaleString('pt-BR')}</span>` : ''}</button>`}${folhas.map(f => `<button class="stab ${S.tab === 'previa' && !S.aba && S.folha === f ? 'on' : ''}" data-act="folha" data-v="${esc(f)}">${esc(f)}<span class="n">${pv.corrigido.filter(r => r[0] === f).length}</span></button>`).join('')}${COL.botoesAbas()}${T('cubo', 'cube', 'Cubo')}${T('fluxo', 'flow', 'Fluxo')}${T('log', 'list', 'Log')}</div>`;
        const av = S.tab === 'previa' && pv?.avisos?.length ? pv.avisos : [];
        $('#msgbar').innerHTML = (S.tab === 'previa' && S.filtro && pv ? OPS.barraFiltro() : '') + av.map(a => `<div class="msg">${ic('alert', 15)}${esc(a)}</div>`).join('');
        xlMontar();
    }
    const empty = (i, t, d) => `<div class="empty">${ic(i, 30)}<h4>${t}</h4><p>${d}</p></div>`;

    /* ---- barra de fórmulas: referência da seleção (A2, B3:D10) e conteúdo da célula ativa */
    function renderFormula() {
        const nb = $('#nbox'), fx = $('#fxval'), fo = $('#fxorig'); if (!nb) return;
        const s = $('.xl-wrap') ? xlSelRange() : null;
        if (!s) { nb.textContent = ''; fx.textContent = ''; fx.title = ''; fx.contentEditable = 'false'; fo.innerHTML = ''; return; }
        const ref = (r, c) => colLetra(XL.vis[c]) + (r + XL.base);
        nb.textContent = s.r1 === s.r2 && s.c1 === s.c2 ? ref(s.r1, s.c1) : `${ref(s.r1, s.c1)}:${ref(s.r2, s.c2)}`;
        const ri = XL.ord[XL.f.r], ci = XL.vis[XL.f.c], v = XL.rows[ri]?.[ci];
        fx.textContent = v == null ? '' : XL.kind === 'previa' ? String(v) : xlTxt(ri, ci); fx.title = XL.cols[ci] || '';
        fx.contentEditable = XL.editavel && !S.busy ? 'plaintext-only' : 'false';
        fo.innerHTML = XL.opt.chg?.(ri, ci) ? `<span class="chip warn">${esc(XL.opt.tip(ri, ci))}</span>` : `<span class="chip">${esc((XL.kind === 'previa' ? COL.nome(XL.cols[ci]) : XL.cols[ci]) || '')}</span>`;
    }

    function renderFoot() {
        const el = $('#foot'); if (!el) return; const run = S.busy === 'exec', pv = S.preview;
        const st = run ? (S.log.at(-1)?.msg || 'Executando…') : S.busy === 'prev' ? 'Lendo dados…' : S.dirty || !S.atual.id ? '' : 'Pronto';     // “não salvo” já aparece ao lado do nome do processo
        el.innerHTML = `<span class="st ${S.dirty && !S.busy ? 'dirty' : ''}">${esc(st)}</span>${run ? `<div class="bar"><i style="width:${S.pct}%"></i></div>` : ''}<span class="sp"></span><span id="xlstatus"></span>
    ${pv ? `<span class="chip">${pv.lidas.toLocaleString('pt-BR')} lidas</span><span class="chip warn">${pv.alteracoes} células corrigidas</span><span class="chip">${pv.removidas} duplicadas removidas</span>` : ''}`;
        xlStatus(); updTitle();
    }
    function setCheio(v) {
        S.cheio = !!v;
        document.querySelector('.app')?.classList.toggle('cheio', S.cheio);
        renderRibbon();
    }
    const dirty = () => { S.dirty = true; renderFoot(); renderRibbon(); };

    /* ---------------------------------------------------------------- ações do processo */
    const derivada = () => { if (!S.atual.derivado) return false; toast('Esta aba é o resultado de uma mesclagem e não é salva como processo. Use Exportar Excel para guardar.', 'err'); return true; };
    async function salvarProc() {
        if (derivada()) return;
        S.atual = await call('processos.save', S.atual); COL.salvar(); S.processos = await call('processos.list'); S.dirty = false;
        renderSide(); renderLeft(); renderFoot(); renderRibbon(); toast('Processo salvo.');
    }
    function falhaOrigem() { const v = validar().find(x => x.req && !x.ok); return v?.t; }
    async function preview() {
        if (S.atual.derivado) return toast('Resultado de mesclagem: para atualizar, refaça em Análise › Mesclar consultas.', 'err');
        const f = falhaOrigem(); if (f) { S.tab = 'fluxo'; renderRight(); return toast(f, 'err'); }
        S.busy = 'prev'; renderFoot(); renderRibbon();
        try { S.preview = await call('run.preview', { processo: S.atual }); S.colunas = S.preview.colunas; if (S.tab !== 'cubo') S.tab = 'previa'; S.busy = ''; await OPS.reaplicar(); }
        catch { /* toast já exibido */ } finally { S.busy = ''; renderLeft(); renderRight(); renderFoot(); renderRibbon(); }
    }
    async function executar() {
        if (derivada()) return;
        const f = falhaOrigem(); if (f) { S.tab = 'fluxo'; renderRight(); return toast(f, 'err'); }
        if (S.dirty || !S.atual.id) await salvarProc();
        S.busy = 'exec'; S.filtro = null; S.pct = 0; S.log = []; S.ran = false; S.tab = 'log'; XL.a = XL.f = null; renderRight(false); renderFoot(); renderRibbon();
        try { S.preview = await call('run.execute', { processo: S.atual }); S.colunas = S.preview.colunas; S.ran = true; toast('Processo concluído.'); }
        catch { S.log.push({ hora: new Date().toLocaleTimeString('pt-BR'), msg: 'Execução interrompida.', nivel: 'erro' }); }
        finally { S.busy = ''; S.historico = await call('historico.list'); renderRight(); renderFoot(); renderRibbon(); renderLeft(); }
    }
    Bridge.on('run.progress', d => { S.pct = d.pct; S.log.push(d); if (S.page === 'gerenciador') { renderFoot(); renderPipe(); if (S.tab === 'log' || S.tab === 'fluxo') renderRight(); const l = $('.log'); if (l) l.scrollTop = l.scrollHeight; } });

    /* ---------------------------------------------------------------- Processos / Conexões / Histórico */
    function viewProc() {
        $('#view').innerHTML = head('Processos', 'Fluxos cadastrados: origem, correções, cubo e destino.', `<button class="btn pri" data-act="novo">${ic('plus')} Novo processo</button>`) +
            `<div class="body">${S.processos.length ? `<div class="cards">${S.processos.map(p => {
                const o = conn(p.origem?.conexaoId), d = conn(p.destino?.conexaoId);
                return `<div class="card"><div class="conn" style="border:0;background:none;padding:0"><div class="badge">${ic('flow', 18)}</div><div class="t"><b>${esc(p.nome)}</b><small>${esc(o?.nome || 'sem origem')} → ${esc(d?.nome || 'sem destino')}</small></div></div>
      <p class="hint" style="margin:10px 0 0">${p.correcoes?.length || 0} correção(ões)${p.cubo?.ativo ? ' · cubo' : ''}</p>
      <div class="actions"><button class="btn sm" data-act="abrir" data-id="${p.id}">${ic('edit', 14)} Abrir</button><button class="btn sm" data-act="dup" data-id="${p.id}">${ic('copy', 14)} Duplicar</button><span style="flex:1"></span><button class="ibtn" data-act="delp" data-id="${p.id}">${ic('trash', 16)}</button></div></div>`;
            }).join('')}</div>`
                : empty('layers', 'Nenhum processo ainda', 'Crie o primeiro no Gerenciador.')}</div>`;
    }
    function viewCon() {
        $('#view').innerHTML = head('Conexões', 'Fontes e destinos: bancos, CSV, TXT, JSON e XML. As senhas ficam criptografadas neste computador.', `<button class="btn pri" data-act="newcon">${ic('plus')} Nova conexão</button>`) +
            `<div class="body">${S.conexoes.length ? `<div class="cards">${ordenadas().map(c => {
                const t = S.testes[c.id];
                return `<div class="card ${c.fixada ? 'fixa' : ''}"><button class="ibtn estrela ${c.fixada ? 'on' : ''}" data-act="fixcon" data-id="${c.id}" title="${c.fixada ? 'Conexão fixada: clique para desafixar' : 'Fixar esta conexão (vem primeiro e já entra nos processos novos)'}" aria-pressed="${!!c.fixada}">${icEstrela(c.fixada)}</button><div class="conn" style="border:0;background:none;padding:0;padding-right:34px"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div></div>
      <div style="margin-top:10px"><span class="chip ${t ? (t.ok ? 'ok' : 'err') : ''}">${t ? esc(t.msg) : 'Não testada'}</span>${c.fixada ? ' <span class="chip fix">Fixada</span>' : ''}</div>
      <div class="actions"><button class="btn sm" data-act="testcon" data-id="${c.id}">${ic('refresh', 14)} Testar</button><button class="btn sm" data-act="editcon" data-id="${c.id}">${ic('edit', 14)} Editar</button><span style="flex:1"></span><button class="ibtn" data-act="delcon" data-id="${c.id}">${ic('trash', 16)}</button></div></div>`;
            }).join('')}</div>`
                : empty('plug', 'Nenhuma conexão', 'Cadastre uma fonte de dados para começar.')}</div>`;
    }
    async function viewHist() {
        S.historico = await call('historico.list');
        const cs = { concluido: 'ok', erro: 'err', cancelado: 'warn' };
        $('#view').innerHTML = head('Histórico', 'Execuções anteriores.', `<button class="btn" data-act="logabrir" data-alvo="ultimo">${ic('search')} Último log</button><button class="btn" data-act="logabrir" data-alvo="execucao">${ic('folder')} Logs de execução</button><button class="btn" data-act="logabrir" data-alvo="diagnostico">${ic('alert')} Diagnóstico</button>` + (S.historico.length ? `<button class="btn" data-act="limparh">${ic('trash')} Limpar</button>` : '')) +
            `<div class="body">${S.historico.length ? `<div class="panel"><div class="grid"><table><thead><tr><th>Início</th><th>Processo</th><th>Status</th><th>Lidas</th><th>Corrigidas</th><th>Duplicadas</th><th>Duração</th><th>Mensagem</th><th>Log</th></tr></thead><tbody>${S.historico.map(h =>
                `<tr><td>${esc(new Date(h.inicio).toLocaleString('pt-BR'))}</td><td>${esc(h.nome)}</td><td><span class="chip ${cs[h.status] || ''}">${esc(h.status)}</span></td><td class="num">${h.lidas ?? '-'}</td><td class="num">${h.alteracoes ?? '-'}</td><td class="num">${h.removidas ?? '-'}</td><td>${h.duracaoMs != null ? (h.duracaoMs / 1000).toFixed(1) + ' s' : ''}</td><td>${esc(h.mensagem || '')}</td><td>${h.log ? `<button class="btn sm" data-act="logabrir" data-alvo="arquivo" data-arq="${esc(h.log)}" title="${esc(h.log)}">${ic('search', 14)} Ver</button>` : ''}</td></tr>`).join('')}</tbody></table></div></div>` : empty('history', 'Sem execuções', 'As execuções aparecem aqui.')}</div>`;
    }

    /* ---------------------------------------------------------------- modais */
    let M = null;
    function openModal(m) { M = m; renderModal(); }
    function closeModal() { M = null; $('#modal-root').innerHTML = ''; }
    function renderModal() {
        if (!M) return;
        $('#modal-root').innerHTML = `<div class="ov"><div class="modal"><header><h2>${M.title}</h2><button class="ibtn" data-act="mclose">${ic('x', 18)}</button></header><div class="mb">${M.body()}</div><footer>${M.footer()}</footer></div></div>`;
    }
    const confirmar = (msg, ok = 'Confirmar') => new Promise(res => openModal({
        title: 'Confirmação', body: () => `<p>${esc(msg)}</p>`,
        footer: () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="mok">${ok}</button>`, ok: () => { closeModal(); res(true); }, cancel: () => res(false)
    }));

    function modalCon(c) {
        const ed = structuredClone(c || { nome: '', tipo: 'db', provider: 'sqlserver', delimitador: ';', encoding: 'utf-8', cabecalho: true, winauth: false });
        const f = (k, l, ph = '', t = '') => `<label class="lbl">${l}</label><input ${t ? `type="${t}"` : ''} data-m="${k}" value="${t === 'password' ? '' : esc(ed[k] ?? '')}" placeholder="${esc(ph)}">`;
        const arq = (l, ext, novo = false) => `<label class="lbl">${l}</label><div class="row"><input data-m="arquivo" value="${esc(ed.arquivo ?? '')}" placeholder="Caminho do arquivo"><button class="btn fit" data-act="arq" data-f="${ext}">${ic('folder', 15)} Escolher</button>${novo ? `<button class="btn fit" data-act="arqnovo" data-f="${ext}" title="Criar um arquivo novo para usar como destino">${ic('plus', 15)} Novo</button>` : ''}</div>`;
        M = {
            ed, status: '', statusCls: '', title: c ? 'Editar conexão' : 'Nova conexão',
            body: () => {
                const tipos = [['db', 'Banco de dados'], ['xl', 'Excel'], ['online', 'Planilha online'], ['csv', 'CSV'], ['txt', 'TXT'], ['json', 'JSON'], ['xml', 'XML']];
                let h = f('nome', 'Nome', 'Ex.: Cliente — produção') + `<label class="lbl">Tipo</label><div class="seg">${tipos.map(([k, v, soon]) => `<button data-act="mtipo" data-v="${k}" class="${ed.tipo === k ? 'on' : ''}" ${soon ? 'disabled' : ''}>${v}${soon ? '<small>EM BREVE</small>' : ''}</button>`).join('')}</div>`;
                if (ed.tipo === 'db') {
                    h += `<label class="lbl">Provider</label><div class="prov">${Object.entries(PROV).map(([k, v]) => `<button data-act="mprov" data-v="${k}" class="${ed.provider === k ? 'on' : ''}" ${S.info.providersDesativados?.includes(k) ? 'disabled title="Disponível somente na versão de 32 bits (x86)"' : ''}><b>${v.sig}</b><small>${v.nome}</small></button>`).join('')}</div>`;
                    if (ed.provider === 'sqlite') h += arq('Arquivo do banco', 'Bancos SQLite|*.db;*.sqlite;*.sqlite3|Todos|*.*', true);
                    else if (ed.provider === 'access') h += arq('Arquivo do banco (.mdb / .accdb)', 'Access|*.mdb;*.accdb|Todos|*.*') + f('stringConexao', 'ou string de conexão personalizada', 'Provider=Microsoft.ACE.OLEDB.12.0;Data Source=…');
                    else {
                        const pv = PROV[ed.provider] || {};
                        h += f('servidor', 'Servidor', pv.srv || 'localhost') + f('porta', 'Porta', pv.porta || '') + f('banco', pv.bancoLbl || 'Banco de dados');
                        if (ed.provider === 'sqlserver') h += `<label class="chk"><input type="checkbox" data-m="winauth" ${ed.winauth ? 'checked' : ''}> Autenticação do Windows</label>`;
                        if (!ed.winauth) h += f('usuario', 'Usuário') + `<label class="lbl">Senha</label><input type="password" data-m="senhaNova" placeholder="${ed.temSenha ? '•••••• (mantida se vazio)' : ''}">`;
                    }
                } else if (ed.tipo === 'online') {
                    h += f('url', 'Link do Google Sheets ou Excel Online', 'https://docs.google.com/spreadsheets/d/…') +
                        f('planilha', 'Planilha (aba) — vazio = a primeira', 'Ex.: Backlog') +
                        `<p class="hint">Somente leitura. O link precisa permitir “Qualquer pessoa com o link”. Use “Testar conexão” para ver as abas.</p>` +
                        `<label class="chk"><input type="checkbox" data-m="cabecalho" ${ed.cabecalho !== false ? 'checked' : ''}> A primeira linha contém os nomes das colunas</label>`;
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
            footer: () => `<button class="btn" data-act="mtest">${ic('refresh')} Testar conexão</button><span class="sp ${M.statusCls}">${esc(M.status)}</span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="msave">${ic('check')} Salvar</button>`
        };
        renderModal();
    }

    function modalRegra(col = '') {
        const ed = { coluna: typeof col === 'string' ? col : '', regra: 'replace', params: {}, ativa: true };
        M = {
            ed, title: 'Adicionar correção',
            body: () => `<label class="lbl">${ed.regra === 'dedupe' ? 'Colunas-chave' : 'Coluna(s)'}</label><input data-m="coluna" list="cols" value="${esc(ed.coluna)}" placeholder="Nome da coluna — várias separadas por vírgula, * = todas">
      <label class="lbl">Regra</label><select data-m="regra" data-rr="1">${REGRAS_AVANC.map(k => `<option value="${k}" ${ed.regra === k ? 'selected' : ''}>${REGRAS[k].n}</option>`).join('')}</select>
      <p class="hint">Espaços, maiúsculas, número, data e duplicados ficam nos menus da aba Planilha.</p>
      ${(REGRAS[ed.regra].p || []).map(([k, l]) => `<label class="lbl">${l}</label><input data-mp="${k}" value="${esc(ed.params[k] ?? '')}">`).join('')}`,
            footer: () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="msaver">${ic('check')} Adicionar</button>`
        };
        renderModal();
    }
    function modalPick(alvo, todas = false) {
        const fx = fixada(), so = fx && !todas;           // com uma conexão fixada, só ela aparece (até pedir "Mostrar todas")
        const lista = so ? [fx] : ordenadas();
        openModal({
            title: 'Escolher conexão', body: () => `<div class="pick">${lista.map(c => `<div class="conn" data-act="pick" data-alvo="${alvo}" data-id="${c.id}"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div>${c.fixada ? `<span class="fx" title="Conexão fixada">${icEstrela(true, 16)}</span>` : ''}</div>`).join('') || '<p class="hint">Nenhuma conexão cadastrada.</p>'}</div>`,
            footer: () => `<button class="btn" data-act="newcon">${ic('plus')} Nova conexão</button>${so && S.conexoes.length > 1 ? `<button class="btn" data-act="pickall" data-alvo="${alvo}">Mostrar todas (${S.conexoes.length})</button>` : ''}<span class="sp"></span>${alvo === 'destino' && S.atual.destino.conexaoId ? `<button class="btn" data-act="semdest">Sem destino</button>` : ''}<button class="btn" data-act="mclose">Fechar</button>`
        });
    }

    /* ---------------------------------------------------------------- eventos */
    async function recarregar() { S.conexoes = await call('conexoes.list'); renderSide(); }
    const A = {
        go: b => go(b.dataset.p),
        tab: b => { S.tab = b.dataset.t; XL.a = XL.f = null; renderRight(false); renderRibbon(); },
        modo: b => { S.modo = b.dataset.m; renderRight(); renderRibbon(); },
        novo: () => { closeModal(); abaNova(); },
        salvar: salvarProc, preview, executar, cancelar: () => call('run.cancel'),
        abrir: b => abrirProc(b.dataset.id),
        abair: b => abaTrocar(+b.dataset.i), abafechar: (b, e) => { e.stopPropagation(); abaFechar(+b.dataset.i); },
        dup: async b => { const p = structuredClone(S.processos.find(x => x.id === b.dataset.id)); p.id = ''; p.nome += ' (cópia)'; await call('processos.save', p); S.processos = await call('processos.list'); go('processos'); },
        delp: async b => { if (!await confirmar('Excluir este processo?', 'Excluir')) return; await call('processos.delete', { id: b.dataset.id }); S.processos = await call('processos.list'); for (let k = S.abas.length - 1; k >= 0; k--) if (abaProc(k).id === b.dataset.id) await abaFechar(k, true); go('processos'); },
        cheioOn: () => setCheio(true), cheioOff: () => setCheio(false),
        addr: () => modalRegra(),
        qeditor: () => { CQ.passo('consulta'); go('consulta'); },
        mapear: () => { CQ.passo('mapa'); go('consulta'); },
        delr: b => { manterRegras(() => { S.atual.correcoes.splice(+b.dataset.i, 1); dirty(); }); renderLeft(); renderRight(); },
        togr: b => { const r = S.atual.correcoes[+b.dataset.i]; r.ativa = b.checked; manterRegras(dirty); renderLeft(); renderRight(); },
        pickcon: b => modalPick(b.dataset.alvo),
        pickall: b => modalPick(b.dataset.alvo, true),
        fixcon: async b => {
            const c = conn(b.dataset.id); if (!c) return;
            const ligar = !c.fixada;
            try {
                // só uma fixada por vez: tira a estrela da anterior antes de marcar esta
                for (const o of S.conexoes.filter(x => x.fixada && x.id !== c.id)) await call('conexoes.save', { ...o, fixada: false });
                await call('conexoes.save', { ...c, fixada: ligar });
            } catch { return; }
            await recarregar();
            if (ligar) {   // completa o que estiver vazio no processo aberto
                const p = S.atual, id = c.id;
                if (p && !p.origem.conexaoId) p.origem.conexaoId = id;
                if (p && !p.destino.conexaoId) p.destino.conexaoId = id;
            }
            viewCon();
            toast(ligar ? `"${c.nome}" fixada: ela vem primeiro e já entra nos processos novos.` : 'Conexão desafixada.');
        },
        pick: b => { if (b.dataset.alvo === 'origem' && S.atual.origem.conexaoId !== b.dataset.id) { S.lay = COL.vazio(); S.aba = ''; COL.salvar(); } S.atual[b.dataset.alvo].conexaoId = b.dataset.id; closeModal(); dirty(); renderLeft(); renderRight(); if (S.page === 'consulta') CQ.abrir(); },
        folha: b => { S.folha = b.dataset.v; S.aba = ''; S.tab = 'previa'; XL.a = XL.f = null; renderRight(false); renderRibbon(); },
        semdest: () => { S.atual.destino.conexaoId = ''; closeModal(); dirty(); renderLeft(); renderRight(); },
        newcon: () => modalCon(),
        editcon: b => modalCon(conn(b.dataset.id)),
        delcon: async b => { if (!await confirmar('Excluir esta conexão?', 'Excluir')) return; await call('conexoes.delete', { id: b.dataset.id }); await recarregar(); viewCon(); },
        testcon: async b => {
            const c = conn(b.dataset.id); S.testes[c.id] = { ok: true, msg: 'Testando…' }; viewCon();
            try { S.testes[c.id] = { ok: true, msg: (await Bridge.call('conexoes.test', c)).mensagem }; } catch (e) { S.testes[c.id] = { ok: false, msg: e.message }; } viewCon();
        },
        logabrir: async b => { try { await Bridge.call('logs.abrir', { alvo: b.dataset.alvo, arquivo: b.dataset.arq || '' }); } catch (e) { toast(e.message, 'err'); } },
        limparh: async () => { if (await confirmar('Apagar todo o histórico e os arquivos de log?', 'Apagar')) { await call('historico.clear'); await call('logs.limpar'); viewHist(); } },
        mclose: () => { M?.cancel?.(); closeModal(); }, mok: () => M?.ok?.(),
        mtipo: b => { M.ed.tipo = b.dataset.v; renderModal(); }, mprov: b => { M.ed.provider = b.dataset.v; renderModal(); },
        arq: async b => { const r = await call('dialog.arquivo', { filtro: b.dataset.f }); if (r) { M.ed.arquivo = r; renderModal(); } },
        arqnovo: async b => { const r = await call('dialog.salvar', { filtro: b.dataset.f }); if (r) { M.ed.arquivo = r; renderModal(); } },
        mtest: async () => {
            M.status = 'Testando…'; M.statusCls = ''; renderModal();
            try { M.status = (await Bridge.call('conexoes.test', M.ed)).mensagem; M.statusCls = 'ok'; } catch (e) { M.status = e.message; M.statusCls = 'err'; } renderModal();
        },
        msave: async () => {
            if (!M.ed.nome?.trim()) return toast('Informe o nome da conexão.', 'err');
            const novo = await call('conexoes.save', M.ed); await recarregar(); delete S.testes[novo.id]; closeModal(); toast('Conexão salva.'); if (S.page === 'conexoes') viewCon(); else if (S.page === 'gerenciador') { renderLeft(); renderRibbon(); } else if (S.page === 'consulta') CQ.abrir();
        },
        msaver: () => {
            const e = M.ed;
            if (e.regra === 'dedupe' && !e.coluna.trim()) return toast('Informe as colunas-chave (ou * para a linha inteira).', 'err');
            const r = { id: Math.random().toString(36).slice(2, 8), coluna: e.coluna.trim(), regra: e.regra, params: e.params, ativa: true };
            S.atual.correcoes.push(r); closeModal(); dirty(); renderLeft(); renderRight();
        },
    };
    Object.assign(A, {
        rbtab: b => { S.rb = b.dataset.t; S.rbMin = false; renderRibbon(); },
        rbmin: () => { S.rbMin = !S.rbMin; renderRibbon(); },
        sec: b => { S.sec[b.dataset.k] = S.sec[b.dataset.k] === false; renderLeft(); },
        secgo: b => { S.sec[b.dataset.k] = true; S.rb = { origem: 'inicio', correcoes: 'planilha' }[b.dataset.k] || b.dataset.k; S.rbMin = false; renderRibbon(); renderLeft(); },
        panetog: () => { S.pane = !S.pane; try { localStorage.setItem('da.painel', S.pane ? '1' : '0'); } catch (e) { } $('#xlapp')?.classList.toggle('nopane', !S.pane); renderRibbon(); },
        cheiotog: () => setCheio(!S.cheio),
        cubotog: () => { const c = S.atual.cubo; c.ativo = !c.ativo; dirty(); renderLeft(); renderRight(); },
        cubover: () => { S.tab = 'cubo'; XL.a = XL.f = null; renderRight(false); },
        cubolimpar: async () => { if (!await confirmar('Limpar linhas, colunas, filtros e valores do cubo?', 'Limpar')) return; CB.limpar(); dirty(); renderLeft(); renderRight(); },
        limparr: async () => { if (!await confirmar('Remover todas as correções do processo?', 'Remover')) return; S.atual.correcoes = []; dirty(); renderLeft(); renderRight(); },
        setd: b => { xlFechaMenus(); S.atual.destino[b.dataset.k] = b.dataset.v; dirty(); renderLeft(); renderRight(); },
        abrirmenu: b => { xlFechaMenus(); abrirProc(b.dataset.id); },
        xlcopy: () => xlCopiar(),
    });
    document.addEventListener('click', e => { const b = e.target.closest('[data-act]'); if (b && b.type !== 'checkbox') { if (b.dataset.act !== 'xlmenu' && b.closest('.xl-menu.fecha')) xlFechaMenus(); A[b.dataset.act]?.(b, e); } });
    document.addEventListener('change', async e => {
        const el = e.target;
        if (el.dataset.act === 'togr') return A.togr(el);
        if (el.dataset.change === 'abrirproc') { if (!el.value) return; if (S.dirty && !await confirmar('Descartar as alterações não salvas?', 'Descartar')) return renderLeft(); return A.abrir({ dataset: { id: el.value } }); }
        if (el.dataset.m && M) { M.ed[el.dataset.m] = el.type === 'checkbox' ? el.checked : el.value; if (el.dataset.rr || el.dataset.m === 'winauth') renderModal(); return; }
        if (el.dataset.bind && el.tagName === 'INPUT' && el.type !== 'checkbox' && el.closest('#rb')) { renderRibbon(); renderLeft(); return; }
        if (el.dataset.bind && (el.tagName === 'SELECT' || el.type === 'checkbox')) {
            setP(S.atual, el.dataset.bind, el.type === 'checkbox' ? el.checked : el.value); dirty(); if (el.dataset.rr) { renderLeft(); } renderRight();
        }
    });
    document.addEventListener('input', e => {
        const el = e.target;
        if (el.dataset.mp && M) return void (M.ed.params[el.dataset.mp] = el.value);
        if (el.dataset.m && M && el.tagName !== 'SELECT' && el.type !== 'checkbox') return void (M.ed[el.dataset.m] = el.value);
        if (el.dataset.csv) { setP(S.atual, el.dataset.csv, el.value.split(',').map(s => s.trim()).filter(Boolean)); dirty(); return renderRight(); }
        if (el.dataset.bind && el.tagName !== 'SELECT' && el.type !== 'checkbox') {
            setP(S.atual, el.dataset.bind, el.dataset.num ? Number(el.value) : el.value);
            if (el.closest('#rb')) { S.dirty = true; renderFoot(); renderLeft(); } else dirty();
        }
    });
    document.addEventListener('keydown', e => {
        if (e.key !== 'Escape') return;
        if (M) A.mclose();
        else if (S.cheio && !document.querySelector('.xl-dd.open') && e.target.id !== 'xlq') setCheio(false);
    });

    document.addEventListener('keydown', e => {
        if (S.page === 'consulta' && !M && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); return salvarProc(); }
        if (S.page !== 'gerenciador' || M) return;
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); salvarProc(); }
        else if (e.key === 'F5') { e.preventDefault(); if (!S.busy) preview(); }
    });

    /* ---------------------------------------------------------------- conta / licença (mesmo padrão do GenerateJS) */
    function h(tag, attrs, ...kids) {
        const el = document.createElement(tag);
        for (const [k, v] of Object.entries(attrs || {})) {
            if (v === null || v === undefined || v === false) continue;
            if (k === 'class') el.className = v;
            else if (k === 'text') el.textContent = v;
            else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
            else if (v === true) el.setAttribute(k, '');
            else el.setAttribute(k, v);
        }
        const add = k => {
            if (Array.isArray(k)) k.forEach(add);
            else if (k instanceof Node) el.appendChild(k);
            else if (k !== null && k !== undefined && k !== false) el.appendChild(document.createTextNode(String(k)));
        };
        kids.forEach(add);
        return el;
    }
    Object.assign(IC, {
        shield: '<path d="M12 3 5 6v6c0 4.5 3 7.5 7 9 4-1.5 7-4.5 7-9V6z"/><path d="m9 12 2 2 4-4"/>',
        info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>',
        user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c0-4 3.6-7 8-7s8 3 8 7"/>',
        file: '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5"/>',
        search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>',
        palette: '<circle cx="13.5" cy="6.5" r="1"/><circle cx="17.5" cy="10.5" r="1"/><circle cx="8.5" cy="7.5" r="1"/><circle cx="6.5" cy="12.5" r="1"/><path d="M12 2a10 10 0 0 0 0 20c1.1 0 2-.9 2-2 0-.5-.2-1-.5-1.3-.3-.4-.5-.8-.5-1.3 0-1.1.9-2 2-2H17a5 5 0 0 0 5-5c0-4.9-4.5-8.4-10-8.4z"/>',
        star: '<path d="m12 2.5 2.9 6 6.6.9-4.8 4.6 1.2 6.5L12 17.4l-5.9 3.1 1.2-6.5L2.5 9.4l6.6-.9z"/>',
    });
    function icon(name, size = '') {
        const px = size === 'sm' ? 15 : size === 'lg' ? 28 : 16;
        const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        s.setAttribute('viewBox', '0 0 24 24'); s.setAttribute('width', px); s.setAttribute('height', px);
        s.setAttribute('fill', 'none'); s.setAttribute('stroke', 'currentColor'); s.setAttribute('stroke-width', '2');
        s.setAttribute('stroke-linecap', 'round'); s.setAttribute('stroke-linejoin', 'round');
        s.setAttribute('class', 'ic'); s.setAttribute('aria-hidden', 'true');
        s.innerHTML = IC[name] || '';
        return s;
    }

    const CONTATO = { exibicao: '(31) 99720-0734', numero: '31997200734' };
    const NOME_APP = 'DataAnalyzer';

    const QR = (() => {
        const ECC_POR_BLOCO = [0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30];
        const NUM_BLOCOS = [0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25];
        const rawModulos = v => {
            let r = (16 * v + 128) * v + 64;
            if (v >= 2) {
                const n = Math.floor(v / 7) + 2;
                r -= (25 * n - 10) * n - 55;
                if (v >= 7) r -= 36;
            }
            return r;
        };
        const dadosCw = v => Math.floor(rawModulos(v) / 8) - ECC_POR_BLOCO[v] * NUM_BLOCOS[v];

        const gfMul = (x, y) => {
            let z = 0;
            for (let i = 7; i >= 0; i--) {
                z = (z << 1) ^ ((z >>> 7) * 0x11D);
                z ^= ((y >>> i) & 1) * x;
            }
            return z;
        };
        const rsDivisor = grau => {
            const r = new Array(grau).fill(0);
            r[grau - 1] = 1;
            let raiz = 1;
            for (let i = 0; i < grau; i++) {
                for (let j = 0; j < r.length; j++) {
                    r[j] = gfMul(r[j], raiz);
                    if (j + 1 < r.length) r[j] ^= r[j + 1];
                }
                raiz = gfMul(raiz, 2);
            }
            return r;
        };
        const rsResto = (dados, div) => {
            const r = div.map(() => 0);
            for (const b of dados) {
                const f = b ^ r.shift();
                r.push(0);
                div.forEach((c, i) => { r[i] ^= gfMul(c, f); });
            }
            return r;
        };
        const bit = (x, i) => ((x >>> i) & 1) !== 0;

        function codificar(texto) {
            const bytes = Array.from(new TextEncoder().encode(texto));
            let ver = 1;
            for (; ; ver++) {
                if (ver > 40) throw new Error('Texto grande demais para o QR code.');
                if (4 + (ver <= 9 ? 8 : 16) + bytes.length * 8 <= dadosCw(ver) * 8) break;
            }
            const bits = [];
            const put = (val, n) => { for (let i = n - 1; i >= 0; i--) bits.push((val >>> i) & 1); };
            put(4, 4);
            put(bytes.length, ver <= 9 ? 8 : 16);
            bytes.forEach(b => put(b, 8));
            const cap = dadosCw(ver) * 8;
            put(0, Math.min(4, cap - bits.length));
            put(0, (8 - bits.length % 8) % 8);
            for (let pad = 0xEC; bits.length < cap; pad ^= 0xEC ^ 0x11) put(pad, 8);
            const dados = [];
            for (let i = 0; i < bits.length; i += 8) {
                let v = 0;
                for (let j = 0; j < 8; j++) v = (v << 1) | bits[i + j];
                dados.push(v);
            }

            const nb = NUM_BLOCOS[ver], eccLen = ECC_POR_BLOCO[ver];
            const raw = Math.floor(rawModulos(ver) / 8);
            const curtos = nb - raw % nb, lenCurto = Math.floor(raw / nb);
            const div = rsDivisor(eccLen);
            const blocos = [];
            for (let i = 0, k = 0; i < nb; i++) {
                const d = dados.slice(k, k + lenCurto - eccLen + (i < curtos ? 0 : 1));
                k += d.length;
                const ecc = rsResto(d, div);
                if (i < curtos) d.push(0);
                blocos.push(d.concat(ecc));
            }
            const tudo = [];
            for (let i = 0; i < blocos[0].length; i++)
                blocos.forEach((b, j) => { if (i !== lenCurto - eccLen || j >= curtos) tudo.push(b[i]); });

            const n = ver * 4 + 17;
            const mod = Array.from({ length: n }, () => new Array(n).fill(false));
            const fun = Array.from({ length: n }, () => new Array(n).fill(false));
            const setF = (x, y, v) => { mod[y][x] = v; fun[y][x] = true; };

            for (let i = 0; i < n; i++) { setF(6, i, i % 2 === 0); setF(i, 6, i % 2 === 0); }
            const finder = (cx, cy) => {
                for (let dy = -4; dy <= 4; dy++)
                    for (let dx = -4; dx <= 4; dx++) {
                        const d = Math.max(Math.abs(dx), Math.abs(dy)), x = cx + dx, y = cy + dy;
                        if (x >= 0 && x < n && y >= 0 && y < n) setF(x, y, d !== 2 && d !== 4);
                    }
            };
            finder(3, 3); finder(n - 4, 3); finder(3, n - 4);
            let pos = [];
            if (ver > 1) {
                const na = Math.floor(ver / 7) + 2;
                const passo = ver === 32 ? 26 : Math.ceil((ver * 4 + 4) / (na * 2 - 2)) * 2;
                pos = [6];
                for (let p = n - 7; pos.length < na; p -= passo) pos.splice(1, 0, p);
            }
            pos.forEach((x, i) => pos.forEach((y, j) => {
                if ((i === 0 && j === 0) || (i === 0 && j === pos.length - 1) || (i === pos.length - 1 && j === 0)) return;
                for (let dy = -2; dy <= 2; dy++)
                    for (let dx = -2; dx <= 2; dx++) setF(x + dx, y + dy, Math.max(Math.abs(dx), Math.abs(dy)) !== 1);
            }));

            const formato = m => {
                const d = (1 << 3) | m;
                let r = d;
                for (let i = 0; i < 10; i++) r = (r << 1) ^ ((r >>> 9) * 0x537);
                const b = ((d << 10) | r) ^ 0x5412;
                for (let i = 0; i <= 5; i++) setF(8, i, bit(b, i));
                setF(8, 7, bit(b, 6)); setF(8, 8, bit(b, 7)); setF(7, 8, bit(b, 8));
                for (let i = 9; i < 15; i++) setF(14 - i, 8, bit(b, i));
                for (let i = 0; i < 8; i++) setF(n - 1 - i, 8, bit(b, i));
                for (let i = 8; i < 15; i++) setF(8, n - 15 + i, bit(b, i));
                setF(8, n - 8, true);
            };
            formato(0);
            if (ver >= 7) {
                let r = ver;
                for (let i = 0; i < 12; i++) r = (r << 1) ^ ((r >>> 11) * 0x1F25);
                const b = (ver << 12) | r;
                for (let i = 0; i < 18; i++) {
                    const a = n - 11 + i % 3, c = Math.floor(i / 3);
                    setF(a, c, bit(b, i)); setF(c, a, bit(b, i));
                }
            }

            let k = 0;
            for (let dir = n - 1; dir >= 1; dir -= 2) {
                if (dir === 6) dir = 5;
                for (let v = 0; v < n; v++)
                    for (let j = 0; j < 2; j++) {
                        const x = dir - j, y = ((dir + 1) & 2) === 0 ? n - 1 - v : v;
                        if (!fun[y][x] && k < tudo.length * 8) { mod[y][x] = bit(tudo[k >>> 3], 7 - (k & 7)); k++; }
                    }
            }

            const mascara = m => {
                for (let y = 0; y < n; y++)
                    for (let x = 0; x < n; x++) {
                        let inv;
                        switch (m) {
                            case 0: inv = (x + y) % 2 === 0; break;
                            case 1: inv = y % 2 === 0; break;
                            case 2: inv = x % 3 === 0; break;
                            case 3: inv = (x + y) % 3 === 0; break;
                            case 4: inv = (Math.floor(x / 3) + Math.floor(y / 2)) % 2 === 0; break;
                            case 5: inv = x * y % 2 + x * y % 3 === 0; break;
                            case 6: inv = (x * y % 2 + x * y % 3) % 2 === 0; break;
                            default: inv = ((x + y) % 2 + x * y % 3) % 2 === 0;
                        }
                        if (!fun[y][x] && inv) mod[y][x] = !mod[y][x];
                    }
            };
            const penalidade = () => {
                let p = 0;
                const linhas = [], cols = [];
                for (let i = 0; i < n; i++) {
                    linhas.push(mod[i].map(v => (v ? '1' : '0')).join(''));
                    cols.push(mod.map(l => (l[i] ? '1' : '0')).join(''));
                }
                for (const s of linhas.concat(cols)) {
                    const runs = s.match(/0+|1+/g);
                    runs.forEach(r => { if (r.length >= 5) p += 3 + r.length - 5; });
                    p += 40 * ((s.match(/(?=10111010000)/g) || []).length + (s.match(/(?=00001011101)/g) || []).length);
                }
                for (let y = 0; y < n - 1; y++)
                    for (let x = 0; x < n - 1; x++)
                        if (mod[y][x] === mod[y][x + 1] && mod[y][x] === mod[y + 1][x] && mod[y][x] === mod[y + 1][x + 1]) p += 3;
                const escuros = linhas.join('').split('1').length - 1;
                p += Math.floor(Math.abs(escuros * 20 - n * n * 10) / (n * n)) * 10;
                return p;
            };
            let melhor = 0, menor = Infinity;
            for (let m = 0; m < 8; m++) {
                mascara(m); formato(m);
                const p = penalidade();
                if (p < menor) { menor = p; melhor = m; }
                mascara(m);
            }
            mascara(melhor); formato(melhor);
            return mod.map(l => l.map(v => (v ? '1' : '0')).join(''));
        }
        return { codificar };
    })();

    function qrSvg(rows, px) {
        const q = 4, n = rows.length, t = n + q * 2;
        let d = '';
        rows.forEach((linha, y) => {
            let x = 0;
            while (x < n) {
                if (linha[x] === '1') {
                    let w = 1;
                    while (x + w < n && linha[x + w] === '1') w++;
                    d += `M${x + q} ${y + q}h${w}v1h-${w}z`;
                    x += w;
                } else x++;
            }
        });
        const wrap = h('div', { class: 'qr', title: 'QR code do WhatsApp do suporte' });
        wrap.innerHTML = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${t} ${t}" width="${px}" height="${px}" shape-rendering="crispEdges" role="img" aria-label="QR code do WhatsApp do suporte"><rect width="${t}" height="${t}" fill="#fff"/><path d="${d}" fill="#000"/></svg>`;
        return wrap;
    }

    async function copiarTexto(texto) {
        try { await navigator.clipboard.writeText(texto); }
        catch (e) {
            const t = document.createElement('textarea');
            t.value = texto; document.body.appendChild(t); t.select(); document.execCommand('copy'); t.remove();
        }
    }

    function qrWhats(codigo) {
        const p = S.perfil || {};
        const dados = [];
        if (p.nome) dados.push(`Cliente: ${p.nome}`);
        if (p.responsavel) dados.push(`Responsável: ${p.responsavel}`);
        if (p.contato) dados.push(`Contato: ${p.contato}`);
        const saudacao = `Olá, preciso de uma licença do ${NOME_APP}.`;
        const tentativas = [
            { texto: [saudacao, '', ...dados, '', 'Código de solicitação:', codigo].join('\n'), completo: true },
            { texto: [...dados, 'Código:', codigo].join('\n'), completo: true },
            { texto: [saudacao, '', ...dados].join('\n'), completo: false },
        ];
        const base = `https://wa.me/55${CONTATO.numero}?text=`;
        for (const t of tentativas) {
            try { return { rows: QR.codificar(base + encodeURIComponent(t.texto)), completo: t.completo }; } catch (e) { }
        }
        return null;
    }

    function contatoBloco(codigo) {
        const q = codigo ? qrWhats(codigo) : null;
        return h('div', { class: 'lock-contato' + (q ? ' com-qr' : '') },
            q ? qrSvg(q.rows, 240) : null,
            h('div', { class: 'lock-contato-txt' },
                h('b', { text: 'Suporte pelo WhatsApp' }),
                h('span', { class: 'mono', text: CONTATO.exibicao }),
                h('button', { class: 'btn sm', onclick: async () => { await copiarTexto(CONTATO.numero); toast('Número copiado.', 'ok'); } }, 'Copiar número'),
                q ? h('small', {
                    text: q.completo
                        ? 'Escaneie com a câmera do celular: o WhatsApp abre com cliente, responsável e código já escritos.'
                        : 'Escaneie para abrir o WhatsApp. O código é grande demais para o QR: use “Copiar código” e cole na conversa.'
                }) : null));
    }

    /* ---------------------------------------------------------------- bloqueio por licença */
    function applyLicenseLock() {
        const L = S.license;
        const bloqueado = !L || !L.valid;
        const app = document.querySelector('.app');
        if (app) app.inert = bloqueado;
        let el = document.getElementById('lockScreen');
        if (!bloqueado) { if (el) el.remove(); return; }
        if (!el) {
            el = h('div', { id: 'lockScreen', class: 'lock', role: 'alertdialog', 'aria-modal': 'true' });
            document.body.appendChild(el);
        }
        lockMostrar(el, 'inicio');
    }

    function lockMostrar(el, tela, codigo) {
        const L = S.license;
        const perfil = S.perfil || {};

        if (tela === 'solicitar') {
            const rascunho = { nome: perfil.nome || '', cns: perfil.cns || '', responsavel: perfil.responsavel || '', contato: perfil.contato || '' };
            const campos = {};
            let gerar;
            const campo = (id, rotulo) => {
                const inp = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false' });
                inp.value = rascunho[id];
                inp.oninput = () => { rascunho[id] = inp.value; };
                inp.onkeydown = e => { if (e.key === 'Enter' && gerar) gerar.click(); };
                campos[id] = inp;
                return h('div', { class: 'field' }, h('label', { text: rotulo }), inp);
            };
            gerar = h('button', {
                class: 'btn pri',
                onclick: async () => {
                    if (!rascunho.nome.trim()) { toast('Informe o nome do cliente.', 'err'); campos.nome.focus(); return; }
                    try {
                        S.perfil = await call('profile.save', { ...rascunho, cargo: perfil.cargo || '' });
                        renderSide();
                        const r = await call('license.request', {
                            nome: S.perfil.nome, cns: S.perfil.cns, responsavel: S.perfil.responsavel, email: S.perfil.contato,
                        });
                        S.perfil = await call('profile.get');
                        lockMostrar(el, 'codigo', r.code);
                    } catch (err) { /* toast já exibido por call() */ }
                }
            }, icon('shield', 'sm'), 'Gerar código');
            const daLicenca = L && L.nome ? h('button', {
                class: 'btn',
                onclick: () => {
                    const r = L.responsavel || {};
                    const dados = { nome: L.nome, cns: L.cns, responsavel: r.nome, contato: r.email };
                    for (const [k, v] of Object.entries(dados)) { if (!v) continue; rascunho[k] = v; campos[k].value = v; }
                }
            }, 'Usar dados da licença') : null;
            el.replaceChildren(h('div', { class: 'lock-card lock-form' },
                h('h2', { text: 'Solicitar licença' }),
                h('p', { text: 'Confira os dados do cadastro. Eles ficam salvos na tela Conta e são usados no pedido. O código gerado identifica este computador e deve ser enviado ao fornecedor.' }),
                campo('nome', 'Nome do cliente *'),
                h('div', { class: 'lock-grid' }, campo('cns', 'Documento (CNPJ, CNS...)'), campo('responsavel', 'Responsável')),
                campo('contato', 'E-mail ou telefone de contato'),
                h('div', { class: 'lock-actions' },
                    h('button', { class: 'btn', onclick: () => lockMostrar(el, 'inicio') }, 'Voltar'),
                    daLicenca,
                    gerar)));
            (rascunho.nome ? gerar : campos.nome).focus();
            return;
        }

        if (tela === 'codigo') {
            const saida = h('textarea', { rows: 5, class: 'mono' });
            saida.readOnly = true;
            saida.value = codigo;
            el.replaceChildren(h('div', { class: 'lock-card lock-form' },
                h('h2', { text: 'Código de solicitação' }),
                h('p', { text: 'Copie o código e envie ao fornecedor pelo WhatsApp. Quando receber o arquivo .lic, volte aqui e use “Importar licença”.' }),
                saida,
                h('div', { class: 'lock-actions' },
                    h('button', {
                        class: 'btn pri',
                        onclick: async () => { saida.select(); await copiarTexto(saida.value); toast('Código copiado.', 'ok'); }
                    }, icon('copy', 'sm'), 'Copiar código'),
                    h('button', {
                        class: 'btn',
                        onclick: async () => {
                            const nome = 'solicitacao-' + ((perfil.nome || 'cliente').replace(/[^\w\-]+/g, '_').slice(0, 40)) + '.req';
                            try {
                                const p = await call('license.saveRequest', { name: nome, content: codigo });
                                if (p) toast('Solicitação salva. Envie o arquivo ao fornecedor.', 'ok');
                            } catch (err) { /* toast já exibido */ }
                        }
                    }, 'Salvar arquivo (.req)')),
                h('div', { class: 'lock-actions' },
                    h('button', { class: 'btn sm', onclick: () => lockMostrar(el, 'solicitar') }, 'Editar dados'),
                    h('button', { class: 'btn sm', onclick: () => lockMostrar(el, 'inicio') }, 'Já tenho a licença')),
                contatoBloco(codigo)));
            saida.focus(); saida.select();
            return;
        }

        el.replaceChildren(h('div', { class: 'lock-card' },
            h('div', { class: 'lock-ico' }, icon('shield', 'lg')),
            h('h2', { text: 'Licença do cliente necessária' }),
            h('p', { text: (L && L.message) || 'Nenhuma licença do cliente importada.' }),
            h('p', { class: 'muted', text: 'Importe o arquivo .lic enviado pelo fornecedor ou gere um código de solicitação para pedir uma nova licença. Até lá, nenhuma tela pode ser usada ou editada.' }),
            h('div', { class: 'lock-actions' },
                h('button', { class: 'btn pri', onclick: importLicense }, icon('save', 'sm'), 'Importar licença'),
                h('button', { class: 'btn', onclick: () => lockMostrar(el, 'solicitar') }, icon('shield', 'sm'), 'Gerar código de solicitação')),
            contatoBloco()));
    }

    async function importLicense() {
        try {
            const veioDoBloqueio = !!document.getElementById('lockScreen');
            const r = await call('license.import');
            if (!r) return;
            S.license = r;
            applyLicenseLock();
            renderSide();
            if (S.page === 'conta') viewConta();
            else if (r.valid && veioDoBloqueio) go('gerenciador');
            if (r.valid) toast(`Licença de “${r.nome}” importada.`, 'ok');
            else toast(r.message || 'Licença inválida.', 'err');
        } catch (err) { /* toast já exibido */ }
    }
    A.implic = importLicense;

    /* ---------------------------------------------------------------- tela Conta */
    const CONTA_CAMPOS = ['nome', 'cns', 'responsavel', 'cargo', 'contato'];
    let CT = null;
    let contaAba = 'cadastro';

    function iniciais(nome) {
        const w = String(nome || '').split(/\s+/).filter(x => /[\p{L}\p{N}]/u.test(x));
        if (!w.length) return '';
        return (w.length === 1 ? w[0].slice(0, 2) : w[0][0] + w[w.length - 1][0]).toUpperCase();
    }
    const contaSujo = () => CONTA_CAMPOS.some(k => (CT.draft[k] || '').trim() !== (S.perfil[k] || '').trim());
    function contaAtualizar() {
        const sujo = contaSujo();
        CT.aviso.hidden = !sujo; CT.pontoAba.hidden = !sujo; CT.desfazer.disabled = !sujo; CT.salvar.disabled = !sujo;
    }
    function contaUsarLicenca() {
        const L = S.license || {}, r = L.responsavel || {};
        const dados = { nome: L.nome, cns: L.cns, responsavel: r.nome, cargo: r.cargo, contato: r.email };
        for (const [k, v] of Object.entries(dados)) { if (!v) continue; CT.draft[k] = v; CT.inputs[k].value = v; }
        contaAtualizar();
    }
    async function salvarConta() {
        if (!CT || !contaSujo()) return;
        const d = CT.draft;
        if (!d.nome.trim()) { toast('Informe o nome do cliente.', 'err'); CT.inputs.nome.focus(); return; }
        try {
            S.perfil = await call('profile.save', { nome: d.nome, cns: d.cns, responsavel: d.responsavel, cargo: d.cargo, contato: d.contato });
            renderSide(); viewConta(); toast('Conta salva.', 'ok');
        } catch (err) { /* toast já exibido */ }
    }

    function viewConta() {
        $('#view').innerHTML = head('Conta', 'Dados do cadastro, licença, vigência e modelos contratados.',
            `<button class="btn" data-act="implic">${ic('save')} Importar licença</button>`) + '<div class="body" id="contaBody"></div>';
        renderConta();
    }

    function renderConta() {
        const p = S.perfil || {}, L = S.license || {};
        const draft = {};
        CONTA_CAMPOS.forEach(k => { draft[k] = p[k] || ''; });
        CT = { draft, inputs: {} };

        const val = v => (v || v === 0 ? h('span', { text: String(v) }) : h('span', { class: 'muted', text: '—' }));
        const card = (titulo, ico, ...filhos) => h('div', { class: 'card lv-card' }, h('h3', {}, icon(ico, 'sm'), titulo), ...filhos);
        const campo = (id, rotulo, classe) => {
            const inp = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false' });
            inp.value = draft[id];
            inp.oninput = () => { draft[id] = inp.value; contaAtualizar(); };
            inp.onkeydown = e => { if (e.key === 'Enter') salvarConta(); };
            CT.inputs[id] = inp;
            return h('div', { class: 'field ' + (classe || '') }, h('label', { text: rotulo }), inp);
        };

        CT.aviso = h('span', { class: 'chip warn', text: 'alterações não salvas', hidden: true });
        CT.desfazer = h('button', { class: 'btn', onclick: viewConta }, 'Desfazer');
        CT.salvar = h('button', { class: 'btn pri', onclick: salvarConta }, icon('save', 'sm'), 'Salvar');

        const idCliente = p.clienteId || '';
        const inpId = h('input', { type: 'text', readonly: true, spellcheck: 'false', class: 'mono', placeholder: 'Gerado na 1ª solicitação de licença', title: 'Chave única do cadastro: não se repete e não muda ao editar os dados.' });
        inpId.value = idCliente;
        inpId.onfocus = () => inpId.select();
        const campoId = h('div', { class: 'field wide' }, h('label', { text: 'Identificador do cliente' }),
            h('div', { class: 'ct-id-row' }, inpId,
                h('button', { class: 'btn', type: 'button', disabled: !idCliente, title: 'Copiar identificador', onclick: async () => { await copiarTexto(idCliente); toast('Identificador copiado.', 'ok'); } }, icon('copy', 'sm'))));

        const formulario = card('Dados do cadastro', 'user',
            h('div', { class: 'ct-grid' }, campoId,
                campo('nome', 'Nome do cliente *', 'wide'), campo('cns', 'Documento (CNPJ, CNS...)'), campo('responsavel', 'Responsável'),
                campo('cargo', 'Cargo'), campo('contato', 'E-mail ou telefone de contato')),
            h('p', { class: 'hint', text: 'Ficam salvos neste computador e preenchem o pedido de licença.' }),
            h('div', { class: 'ct-actions' },
                L.nome ? h('button', { class: 'btn', onclick: contaUsarLicenca }, icon('shield', 'sm'), 'Usar dados da licença') : null,
                h('span', { class: 'spacer' }), CT.desfazer, CT.salvar));
        formulario.querySelector('h3').append(CT.aviso);

        const info = S.info || {};
        const linhaInfo = (k, v) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }), h('span', { class: 'v mono', text: v || '—' }));
        const archTxt = info.arquitetura === 'x86' ? 'x86 (32 bits)' : info.arquitetura === 'x64' ? 'x64 (64 bits)' : info.arquitetura || '';
        const execucao = card('Execução', 'info',
            linhaInfo('Versão', info.versao), linhaInfo('Ambiente', info.ambiente), linhaInfo('Arquitetura do aplicativo', archTxt),
            linhaInfo('Sistema operacional', info.sistema64 === undefined ? '' : info.sistema64 ? '64 bits' : '32 bits'));
        const aparencia = painelAparencia();

        const lic = licenseView();
        const cabecalho = h('div', { class: 'lv ct-head' }, ...lic.resumo.filter(Boolean));
        cabecalho.hidden = !cabecalho.children.length;
        const paineis = {
            cadastro: h('div', { class: 'lv ct-panel' }, formulario),
            licenca: h('div', { class: 'lv ct-panel' }, lic.detalhe, contaHistoricoPainel()),
            aplicativo: h('div', { class: 'lv ct-panel' }, execucao),
            aparencia: h('div', { class: 'lv ct-panel' }, aparencia),
        };
        CT.pontoAba = h('span', { class: 'chip warn', text: '!', hidden: true, title: 'Alterações não salvas' });
        const abas = [['cadastro', 'Cadastro', 'user'], ['licenca', 'Licença', 'shield'], ['aplicativo', 'Aplicativo', 'info'], ['aparencia', 'Aparência', 'palette']];
        const botoes = {};
        const mostrar = k => {
            contaAba = k;
            for (const [id, painel] of Object.entries(paineis)) { painel.hidden = id !== k; botoes[id].classList.toggle('on', id === k); }
            if (k === 'licenca') contaHistoricoCarregar();
        };
        const barra = h('div', { class: 'tabs' }, ...abas.map(([k, titulo, ico]) => {
            botoes[k] = h('button', { class: 'tab', type: 'button', onclick: () => mostrar(k) }, icon(ico, 'sm'), titulo, k === 'cadastro' ? CT.pontoAba : null);
            return botoes[k];
        }));
        $('#contaBody').replaceChildren(h('div', { class: 'ct' }, cabecalho, barra, ...Object.values(paineis)));
        mostrar(contaAba);
        contaAtualizar();
    }

    /* ---------------------------------------------------------------- aparência (temas, estilos e ajuste fino) */
    function painelAparencia() {
        const T = window.Tema;
        const box = h('div', { class: 'lv' });
        const faixa = c => Array.isArray(c)
            // "Automático": metade claro | metade escuro, porque segue o modo do Windows (não é igual ao Clássico)
            ? h('div', { class: 'amostra dupla' }, c.map(p => h('div', { class: 'meia' }, [p.fundo, p.superficie, p.primaria, p.texto].map(x => h('i', { style: `background:${x}` })))))
            : h('div', { class: 'amostra' }, [c.fundo, c.superficie, c.alt, c.primaria, c.texto].map(x => h('i', { style: `background:${x}` })));
        const cartao = (nome, cores, ativo, aoClicar) => h('button', { class: 'tema-card', type: 'button', 'aria-pressed': ativo ? 'true' : 'false', onclick: aoClicar },
            faixa(cores), h('div', { class: 'nome' }, nome, ativo ? h('span', { class: 'chip ok', text: 'ativo' }) : null));

        function desenhar() {
            const atual = T.estiloAtual();
            const auto = [
                { fundo: '#eef2f9', superficie: '#ffffff', primaria: '#1560bd', texto: '#0f1b33' },   // Windows no modo claro
                { fundo: '#0f1624', superficie: '#161f31', primaria: '#3b82f6', texto: '#e6ebf5' },   // Windows no modo escuro
            ];
            const cartoes = h('div', { class: 'card' },
                h('h3', {}, icon('palette', 'sm'), 'Tema e estilo'),
                h('div', { class: 'hint', text: 'Escolha um estilo pronto: é uma paleta completa aplicada em todas as telas, inclusive a barra da janela. “Automático” segue o modo claro/escuro do Windows.' }),
                h('div', { class: 'temas' },
                    cartao('Automático (Windows)', auto, atual === 'auto', () => { T.automatico(); desenhar(); }),
                    ...T.ESTILOS.map(e => cartao(e.nome, e.c, atual === e.id, () => { T.aplicarEstilo(e.id); desenhar(); }))));
            box.replaceChildren(cartoes, cartaoCores(desenhar));
        }

        function cartaoCores(redesenhar) {
            const campos = [];
            const sincronizar = exceto => { for (const [v, c, t] of campos) { if (c === exceto) continue; const x = T.corAtual(v); c.value = x; t.value = x; } };
            const btn = h('button', { class: 'btn', onclick: () => { T.automatico(); toast('Cores automáticas restauradas.', 'ok'); redesenhar(); } }, icon('refresh', 'sm'), 'Voltar ao automático');
            const selos = () => { btn.disabled = !T.temPersonalizacao(); };
            const linha = ([variavel, rotulo, dica]) => {
                const cor = h('input', { type: 'color', class: 'cor-seletor', value: T.corAtual(variavel), 'aria-label': rotulo });
                const txt = h('input', { type: 'text', class: 'mono cor-hex', value: T.corAtual(variavel), maxlength: 7, spellcheck: 'false', 'aria-label': rotulo + ' (hexadecimal)' });
                cor.addEventListener('input', () => { txt.value = cor.value; T.definirCor(variavel, cor.value); sincronizar(cor); selos(); });
                txt.addEventListener('change', () => {
                    let v = txt.value.trim(); if (v && v[0] !== '#') v = '#' + v;
                    if (T.definirCor(variavel, v)) { cor.value = v.toLowerCase(); txt.value = v.toLowerCase(); sincronizar(cor); selos(); } else txt.value = T.corAtual(variavel);
                });
                campos.push([variavel, cor, txt]);
                return h('label', { class: 'cor-linha', title: dica || '' }, h('span', { class: 'cor-rotulo' }, rotulo, dica ? h('small', { text: dica }) : null), cor, txt);
            };
            selos();
            const destaques = h('div', { class: 'cor-destaques', role: 'group', 'aria-label': 'Cores de destaque prontas' },
                T.CORES_DESTAQUE.map(c => h('button', { type: 'button', class: 'cor-bolinha', style: `background:${c}`, title: c, onclick: () => { T.definirCor('--pri', c); sincronizar(); selos(); } })));
            return h('div', { class: 'card' },
                h('details', { class: 'cor-ajuste', open: T.estiloAtual() === 'custom' },
                    h('summary', { class: 'cor-resumo' }, icon('palette', 'sm'), 'Ajuste fino das cores'),
                    h('div', { class: 'hint', text: 'Mude cores individuais e veja o resultado na hora. Fica salvo neste computador.' }),
                    h('div', { class: 'cor-bloco' }, h('div', { class: 'cor-titulo', text: 'Cor de destaque rápida' }), destaques),
                    h('div', { class: 'cor-grade' }, T.GRUPOS_COR.map(g => h('div', { class: 'cor-bloco' }, h('div', { class: 'cor-titulo', text: g.titulo }), g.itens.map(linha)))),
                    h('div', { class: 'ct-actions' }, btn)));
        }
        desenhar();
        return box;
    }

    /* ---------------------------------------------------------------- histórico de contratos */
    const CH = { itens: null, busca: '', painel: null };
    const dataBr = d => (d ? String(d).slice(0, 10).split('-').reverse().join('/') : '');
    const moedaBr = v => (v == null ? '—' : Number(v).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }));
    const licHistStatus = s => ({ ativa: ['ok', 'Ativa'], expirada: ['err', 'Expirada'], futura: ['warn', 'Futura'], substituida: ['', 'Substituída'] }[s] || ['', s || '—']);
    const licHistPagamento = x => ({ isento: ['', 'Isento'], pago: ['ok', 'Pago'], pendente: ['warn', 'Pendente'], atraso: ['err', 'Em atraso'] }[x.pagamento] || null);
    function licHistDescricao(x) {
        const comp = x.competencia ? ` · competência ${x.competencia.split('-').reverse().join('/')}` : '';
        return (x.tipoServico || 'Licença de uso') + comp;
    }
    function licHistVigencia(x) {
        const ini = dataBr(x.validoDe || x.emitidoEm), fim = dataBr(x.validade);
        if (!ini && !fim) return 'Sem vigência definida';
        return `${ini || '—'} a ${fim || '—'}` + (x.dias ? ` · ${x.dias} dia(s)` : '');
    }
    function contaHistoricoPainel() { CH.painel = h('div', { class: 'hl' }); return CH.painel; }
    async function contaHistoricoCarregar() {
        if (!CH.painel) return;
        try { CH.itens = await call('license.history'); } catch (err) { CH.itens = []; }
        contaHistoricoDesenhar();
    }
    function contaHistoricoDesenhar() {
        const box = CH.painel;
        if (!box) return;
        const itens = CH.itens || [];
        if (!itens.length) {
            box.replaceChildren(h('div', { class: 'empty card' }, icon('history', 'lg'), h('h4', { text: 'Nenhuma licença registrada' }),
                h('p', { text: 'Cada licença (.lic) importada passa a aparecer aqui, com vigência, valor e situação.' })));
            return;
        }
        const corpo = h('tbody');
        const contagem = h('span', { class: 'muted' });
        const pintar = () => {
            const q = CH.busca.trim().toLowerCase();
            const lista = !q ? itens : itens.filter(x => [licHistDescricao(x), licHistVigencia(x), x.nome, x.cns, x.tipoServico, licHistStatus(x.status)[1],
            (licHistPagamento(x) || [])[1], dataBr(x.emitidoEm), moedaBr(x.valorMensal), (x.prestadora || {}).nome].join(' ').toLowerCase().includes(q));
            contagem.textContent = q ? `${lista.length} de ${itens.length}` : `${itens.length} registro(s)`;
            if (!lista.length) { corpo.replaceChildren(h('tr', {}, h('td', { colspan: 5, class: 'hl-vazio', text: 'Nenhum contrato encontrado para essa busca.' }))); return; }
            corpo.replaceChildren(...lista.map(x => {
                const [cls, rotulo] = licHistStatus(x.status), pg = licHistPagamento(x);
                return h('tr', {},
                    h('td', { class: 'mono', text: dataBr(x.emitidoEm || x.importadoEm) }),
                    h('td', { class: 'hl-desc' }, h('b', { text: licHistDescricao(x) }), h('small', { class: 'muted', text: licHistVigencia(x) })),
                    h('td', { class: 'hl-val' }, h('span', { text: moedaBr(x.valorMensal) }),
                        x.valorMensalFuturo != null ? h('small', { class: 'muted', text: `futuro ${moedaBr(x.valorMensalFuturo)}` }) : null),
                    h('td', { class: 'hl-st' }, h('span', { class: 'chip ' + (pg ? pg[0] : cls), text: pg ? pg[1] : rotulo }),
                        pg ? h('small', { class: 'muted', text: 'Licença ' + rotulo.toLowerCase() }) : null),
                    h('td', { class: 'hl-doc' }, h('button', { class: 'btn sm ghost', type: 'button', title: 'Ver detalhes do contrato', onclick: () => contaHistoricoDetalhe(x) }, icon('file', 'sm'))));
            }));
        };
        const busca = h('input', { type: 'text', placeholder: 'Buscar…', 'aria-label': 'Buscar no histórico', value: CH.busca, oninput: () => { CH.busca = busca.value; pintar(); } });
        pintar();
        box.replaceChildren(h('div', { class: 'card hl-card' },
            h('div', { class: 'hl-top' }, h('h3', {}, icon('history', 'sm'), 'Histórico de contratos de licença'),
                h('div', { class: 'hl-tools' }, contagem, h('label', { class: 'hl-search' }, icon('search', 'sm'), busca))),
            h('div', { class: 'grid' }, h('table', {},
                h('thead', {}, h('tr', {}, ...['Data', 'Descrição', 'Valor', 'Status', ''].map(x => h('th', { text: x })))), corpo))));
    }

    function contaHistoricoDetalhe(x) {
        const dlg = $('#dlgLic');
        const val = v => (v ? h('span', { text: v }) : h('span', { class: 'muted', text: '—' }));
        const row = (k, v, mono) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }), h('span', { class: 'v' + (mono ? ' mono' : '') }, val(v)));
        const [cls, rotulo] = licHistStatus(x.status), pg = licHistPagamento(x), prest = x.prestadora || {}, ids = x.layouts || [];
        dlg.replaceChildren(
            h('div', { class: 'dlg-head' }, h('h2', { text: 'Contrato de licença' }),
                h('button', { class: 'ibtn', type: 'button', onclick: () => dlg.close() }, icon('x'))),
            h('div', { class: 'dlg-body' },
                h('div', { class: 'hl-det-top' }, h('b', { text: licHistDescricao(x) }), h('span', { class: 'chip ' + (pg ? pg[0] : cls), text: pg ? pg[1] : rotulo })),
                row('Cliente', x.nome), row('CNS / CNPJ', x.cns, true), row('Tipo de serviço', x.tipoServico),
                row('Valor mensal', x.valorMensal != null ? moedaBr(x.valorMensal) : ''),
                row('Valor mensal futuro', x.valorMensalFuturo != null ? moedaBr(x.valorMensalFuturo) : ''),
                row('Situação do pagamento', pg ? pg[1] : ''), row('Vencimento', dataBr(x.vencimentoPagamento)), row('Pago em', dataBr(x.pagoEm)),
                row('Situação da licença', rotulo), row('Solicitada em', dataBr(x.solicitadoEm)), row('Emitida em', dataBr(x.emitidoEm)),
                row('Vigência', licHistVigencia(x)), row('Competência', x.competencia ? x.competencia.split('-').reverse().join('/') : ''),
                row('Prestadora', prest.nome), row('CNPJ da prestadora', prest.cnpj, true), row('Responsável', prest.responsavel),
                row('Registrada neste computador em', dataBr(x.importadoEm)),
                h('div', { class: 'lbl', style: 'margin:12px 0 6px', text: `Modelos contratados (${ids.length})` }),
                ids.length
                    ? h('div', { class: 'lv-models' }, ...ids.map(id => h('div', { class: 'lv-model' }, h('div', { class: 'ico' }, icon('check', 'sm')), h('div', {}, h('b', { class: 'mono', text: id })))))
                    : h('div', { class: 'muted', text: 'Nenhum modelo liberado por esta licença.' })),
            h('div', { class: 'dlg-foot' }, h('div', { class: 'spacer' }), h('button', { class: 'btn', type: 'button', onclick: () => dlg.close() }, 'Fechar')));
        dlg.showModal();
    }

    /* ---------------------------------------------------------------- resumo da licença (cartões, barra, vigência) */
    function licenseView() {
        const L = S.license;
        if (!L) return { resumo: [], detalhe: [] };
        const br = d => (d ? d.split('-').reverse().join('/') : '');
        const val = v => (v ? h('span', { text: v }) : h('span', { class: 'muted', text: '—' }));
        const row = (k, v, mono) => h('div', { class: 'lv-row' }, h('span', { class: 'k', text: k }), h('span', { class: 'v' + (mono ? ' mono' : '') }, val(v)));
        const card = (titulo, ico, ...linhas) => h('div', { class: 'card lv-card' }, h('h3', {}, icon(ico, 'sm'), titulo), ...linhas);

        const ok = !!L.valid, restantes = L.diasRestantes, contratados = L.diasContratados || 0;
        const vencendo = ok && !L.bypass && restantes != null && restantes <= 30;
        const tom = L.bypass ? 'warn' : !ok ? 'err' : 'warn';

        let aviso = null;
        if (!ok || L.bypass) aviso = h('div', { class: 'lv-alert ' + tom }, icon(L.bypass ? 'info' : 'alert'), h('span', { text: L.message }));
        else if (vencendo) aviso = h('div', { class: 'lv-alert warn' }, icon('alert'),
            h('span', { text: restantes === 0 ? 'A licença vence hoje. Solicite a renovação ao fornecedor.' : `A licença vence em ${restantes} dia(s). Solicite a renovação ao fornecedor.` }));

        const stat = (rotulo, valor, nota, cls) => h('div', { class: 'lv-stat card' },
            h('span', { class: 'n ' + (cls || ''), text: valor }), h('span', { class: 'r', text: rotulo }), nota ? h('span', { class: 'nt', text: nota }) : null);
        const stats = h('div', { class: 'lv-stats' },
            stat('Dias contratados', contratados > 0 ? String(contratados) : '—', contratados > 0 ? '' : 'sem prazo definido'),
            stat('Dias restantes', restantes != null ? String(restantes) : '—', restantes != null ? 'contando hoje' : 'sem validade', vencendo ? 'warn' : ''),
            stat('Dias de uso', String(L.diasDeUso || 0), L.primeiroAcesso ? `desde ${br(L.primeiroAcesso)}` : ''),
            stat('Último acesso', L.ultimoAcesso ? br(L.ultimoAcesso) : '—', ''));

        let barra = null;
        if (contratados > 0 && restantes != null) {
            const pct = Math.max(0, Math.min(100, Math.round(restantes / contratados * 100)));
            barra = h('div', { class: 'card lv-prog' },
                h('div', { class: 'lv-prog-top' }, h('b', { text: 'Tempo restante da licença' }), h('span', { class: 'muted', text: `${restantes} de ${contratados} dia(s) · ${pct}%` })),
                h('div', { class: 'lv-bar ' + (vencendo ? 'warn' : 'ok'), role: 'progressbar', 'aria-valuenow': pct, 'aria-valuemin': 0, 'aria-valuemax': 100 }, h('i', { style: `width:${pct}%` })),
                h('div', { class: 'lv-prog-ends' }, h('span', { text: br(L.validoDe || L.emitidoEm) }), h('span', { text: br(L.validade) })));
        }

        const prest = L.prestadora || {};
        const detalhes = h('div', { class: 'lv-grid' },
            card('Datas', 'history', row('Solicitada em', br(L.solicitadoEm)), row('Emitida em', br(L.emitidoEm)), row('Válida de', br(L.validoDe)),
                row('Válida até', br(L.validade)), row('Competência', L.competencia ? L.competencia.split('-').reverse().join('/') : '')),
            card('Emitida por', 'star', row('Prestadora', prest.nome), row('CNPJ', prest.cnpj, true), row('Responsável', prest.responsavel), row('Tipo de serviço', L.tipoServico)));

        const ids = L.layouts || [];
        const modelos = h('div', { class: 'card lv-card' }, h('h3', {}, icon('layers', 'sm'), `Modelos contratados (${ids.length})`),
            ids.length
                ? h('div', { class: 'lv-models' }, ...ids.map(id => h('div', { class: 'lv-model' }, h('div', { class: 'ico' }, icon('check', 'sm')),
                    h('div', {}, h('b', { class: 'mono', text: id })), h('span', { class: 'chip ok', text: 'liberado' }))))
                : h('div', { class: 'muted', text: 'Nenhum modelo liberado por esta licença.' }));

        return { resumo: [aviso, stats, barra], detalhe: [detalhes, modelos] };
    }


    /* ---------------------------------------------------------------- grade estilo planilha (Prévia e Cubo) */
    const XL = {
        kind: '', cols: [], rows: [], opt: {}, vis: [], ord: [], cells: [], ro: false,
        a: null, f: null, arrasto: false, redim: null, scroll: null,
        hidden: { previa: [], cubo: [] }, larg: { previa: {}, cubo: {} }, sort: { previa: null, cubo: null },
        fmt: { zebra: false, grade: true, compacto: false, quebra: false },
        busca: { aberta: false, q: '', hits: [], i: -1 },
    };
    try { Object.assign(XL.fmt, JSON.parse(localStorage.getItem('da.xl') || '{}')); } catch (e) { }
    const XL_OPS = {
        trim: 'Remover espaços das pontas', upper: 'MAIÚSCULAS', lower: 'minúsculas', title: 'Nome Próprio',
        digits: 'Manter somente dígitos', numberbr: 'Número pt-BR → decimal', date: 'Data dd/MM/yyyy → yyyy-MM-dd',
    };
    Object.assign(IC, { resize: '<path d="M21 3l-7 7M3 21l7-7M14 3h7v7M10 21H3v-7"/>', caret: '<path d="M6 9l6 6 6-6"/>', sort: '<path d="M7 4v16M3 16l4 4 4-4M17 20V4M13 8l4-4 4 4"/>' });

    const xlNum = v => {
        if (v == null) return null;
        const s = String(v).trim(); if (!s) return null;
        if (/^-?\d{1,3}(\.\d{3})+(,\d+)?$/.test(s)) return parseFloat(s.replace(/\./g, '').replace(',', '.'));
        if (/^-?\d+,\d+$/.test(s)) return parseFloat(s.replace(',', '.'));
        if (/^-?\d+(\.\d+)?$/.test(s)) return parseFloat(s);
        return null;
    };
    const xlTxt = (ri, ci) => { const v = XL.rows[ri][ci]; if (v == null) return ''; return XL.opt.fmt ? String(XL.opt.fmt(v, ci) ?? '') : String(v); };

    function xlOrdenar() {
        const n = XL.rows.length, ord = Array.from({ length: n }, (_, i) => i), s = XL.sort[XL.kind];
        if (s) {
            ord.sort((x, y) => {
                const a = XL.rows[x][s.ci], b = XL.rows[y][s.ci];
                if (a == null || a === '') return (b == null || b === '') ? 0 : 1;   // vazios sempre no fim
                if (b == null || b === '') return -1;
                const na = xlNum(a), nb = xlNum(b);
                const r = na != null && nb != null ? na - nb : String(a).localeCompare(String(b), 'pt-BR', { numeric: true, sensitivity: 'base' });
                return s.dir === 'asc' ? r : -r;
            });
        }
        XL.ord = ord;
    }

    const COL_FOLHA = 'Aba da planilha';   // mesmo nome gerado pelo SourceReader
    /** Há cabeçalho no lugar de A, B, C…? Automático quando a conexão diz que a 1ª linha tem os nomes. */
    S.temCab = () => {
        if (S.lay.cab1 || S.lay.cabLinhas.length > 0) return true;
        const c = conn(S.atual.origem.conexaoId);
        return !S.lay.semCab && ['online', 'xl', 'csv', 'txt'].includes(c?.tipo) && c.cabecalho !== false;
    };
    const xlOcultas = k => k === 'previa' ? S.lay.ocultas : XL.hidden[k];

    function xlHtml(kind, cols, rows, opt = {}) {
        if (kind === 'previa') opt = { ...opt, fmt: (v, ci) => COL.formatar(v, cols[ci]) };
        XL.kind = kind; XL.cols = cols; XL.rows = rows; XL.opt = opt; XL.ro = !!opt.somenteLeitura; XL.editavel = !!opt.editavel;
        XL.edSet = new Set(kind === 'previa' ? (S.atual.edicoes || []).map(e => e.linha + '|' + e.coluna) : []);
        const folha = kind === 'previa' && !S.aba && cols[0] === COL_FOLHA && rows.some(r => r[0] === S.folha) ? S.folha : '';
        const daFolha = folha ? rows.filter(r => r[0] === folha) : null;
        XL.vis = cols.map((_, i) => i).filter(i => !xlOcultas(kind).includes(cols[i]) && (kind !== 'previa' || COL.visivel(cols[i]))
            && (!folha || (i > 0 && daFolha.some(r => r[i] != null))));   // só as colunas que a guia usa
        if (XL.sort[kind] && !XL.vis.includes(XL.sort[kind].ci)) XL.sort[kind] = null;
        xlOrdenar();
        /* linha 1 = nomes lidos da origem: linha comum, selecionável e copiável como as demais (índice -1; só leitura).
           Some quando ela vira o cabeçalho. */
        XL.r1 = kind === 'previa' && !S.temCab();
        if (XL.r1) { rows[-1] = cols; XL.ord.unshift(-1); } else delete rows[-1];
        if (kind === 'previa' && !S.filtro) { const fora = COL.fora(); if (fora.size) XL.ord = XL.ord.filter(ri => !fora.has(S.preview?.indices?.[ri] ?? ri)); }
        if (folha) XL.ord = XL.ord.filter(ri => ri < 0 || rows[ri][0] === folha);
        const w = ci => XL.larg[kind][cols[ci]] || 140;
        const total = RW + XL.vis.reduce((s, ci) => s + w(ci), 0);
        const busca = `<div class="xl-find" ${XL.busca.aberta ? '' : 'hidden'}>${ic('search', 14)}<input type="text" id="xlq" placeholder="Pesquisar nos dados…" value="${esc(XL.busca.q)}" autocomplete="off">
    <span class="xl-hits" id="xlhits"></span><button class="ibtn" data-act="xlprev" title="Anterior (Shift+Enter)">▲</button><button class="ibtn" data-act="xlnext" title="Próximo (Enter)">▼</button><button class="ibtn" data-act="xlclose">${ic('x', 15)}</button></div>`;
        /* A linha 1 é uma linha comum (os nomes lidos da origem). Só vira cabeçalho, no lugar de A, B, C…, quando o usuário pede. */
        const cabUsada = kind === 'previa' && S.temCab();
        XL.topo = cabUsada; XL.base = cabUsada ? 2 + S.lay.cabLinhas.length : 1;
        const sortBtn = ci => { const s = XL.sort[kind]; return `<button class="xl-so ${s && s.ci === ci ? 'on' : ''}" data-act="xlsort" data-ci="${ci}" title="Classificar">${s && s.ci === ci ? (s.dir === 'asc' ? '▲' : '▼') : ic('sort', 12)}</button>`; };
        const letras = XL.vis.map(ci => `<th class="xl-ch" data-ci="${ci}" data-let="${colLetra(ci)}"><span class="xl-ct">${colLetra(ci)}</span>${sortBtn(ci)}<i class="xl-rs" data-ci="${ci}"></i></th>`).join('');
        const nomes = XL.vis.map(ci => {
            const s = XL.sort[kind], num = opt.numFrom != null && ci >= opt.numFrom;
            return `<th class="${XL.topo ? 'xl-ch ' : ''}xl-hd ${num ? 'num' : ''}" data-ci="${ci}" title="${esc(cols[ci])}"><span class="xl-ct">${esc(cols[ci])}</span>
      <button class="xl-so ${s && s.ci === ci ? 'on' : ''}" data-act="xlsort" data-ci="${ci}" title="Classificar">${s && s.ci === ci ? (s.dir === 'asc' ? '▲' : '▼') : ic('sort', 12)}</button>${XL.topo ? `<i class="xl-rs" data-ci="${ci}"></i>` : ''}</th>`;
        }).join('');
        const corpo = XL.ord.map((ri, r) => `<tr class="${ri < 0 ? 'xl-r1' : ''}"><th class="xl-rn" data-r="${r}">${r + XL.base}</th>${XL.vis.map((ci, c) => {
            const v = rows[ri][ci], ch = opt.chg && opt.chg(ri, ci), ed = opt.edt && opt.edt(ri, ci), num = opt.numFrom != null ? ci >= opt.numFrom : v != null && xlNum(v) != null;
            return `<td data-r="${r}" data-c="${c}" class="${ch ? 'chg' : ''} ${ed ? 'edt' : ''} ${v == null ? 'nul' : ''} ${num ? 'num' : ''}" ${ed ? `title="${esc('Editada manualmente · ' + opt.tip(ri, ci))}"` : ch && opt.tip ? `title="${esc(opt.tip(ri, ci))}"` : ''}>${v == null ? 'nulo' : esc(opt.fmt ? opt.fmt(v, ci) : v)}</td>`;
        }).join('')}</tr>`).join('');
        return `<div class="xl-wrap" data-xl="${kind}">${busca}<div class="xl-scroll" tabindex="0">
    <table class="xl ${kind !== 'previa' || S.lay.frzLin ? 'frz-lin' : ''} ${XL.fmt.zebra ? 'zebra' : ''} ${XL.fmt.grade ? '' : 'nogrid'} ${XL.fmt.compacto ? 'compact' : ''} ${XL.fmt.quebra ? 'wrap' : ''}" style="width:${total}px">
      <colgroup><col style="width:${RW}px">${XL.vis.map(ci => `<col data-ci="${ci}" style="width:${w(ci)}px">`).join('')}</colgroup>
      <thead>${XL.topo ? `<tr class="xl-h topo"><th class="xl-corner" data-act="xlall" title="Selecionar tudo"></th>${nomes}</tr>` : `<tr class="xl-l"><th class="xl-corner" data-act="xlall" title="Selecionar tudo"></th>${letras}</tr>`}</thead><tbody>${corpo}</tbody></table></div></div>`;
    }

    /* chamado depois de renderRight(): liga as células, restaura rolagem/seleção */
    function xlMontar() {
        const sc = $('.xl-scroll'); if (!sc) { XL.cells = []; XL.a = XL.f = null; xlSyncRibbon(); renderFormula(); xlStatus(); return; }
        XL.cells = [...sc.querySelectorAll('tbody tr')].map(tr => [...tr.querySelectorAll('td')]);
        if (XL.scroll) { sc.scrollTop = XL.scroll.t; sc.scrollLeft = XL.scroll.l; }
        const nr = XL.ord.length, nc = XL.vis.length;
        if (XL.a && (XL.a.r >= nr || XL.a.c >= nc || XL.f.r >= nr || XL.f.c >= nc)) XL.a = XL.f = null;
        COL.pintar(); xlPintar(); xlBuscar(true);
    }
    function xlSelRange() {
        if (!XL.a) return null;
        return { r1: Math.min(XL.a.r, XL.f.r), r2: Math.max(XL.a.r, XL.f.r), c1: Math.min(XL.a.c, XL.f.c), c2: Math.max(XL.a.c, XL.f.c) };
    }
    function xlColsSel() { const s = xlSelRange(); if (!s) return []; const n = []; for (let c = s.c1; c <= s.c2; c++) n.push(XL.cols[XL.vis[c]]); return n; }
    /* liga/desliga os botões da faixa de opções conforme a seleção na grade */
    function xlSyncRibbon() {
        const g = $('.xl-wrap'), s = g ? xlSelRange() : null, busy = !!S.busy;
        document.querySelectorAll('#rb [data-needsel]').forEach(b => { b.disabled = busy || !g || XL.ro || !s; });
        document.querySelectorAll('#rb [data-needcopy]').forEach(b => { b.disabled = !g || !s; });
        document.querySelectorAll('#rb [data-needgrid]').forEach(b => { b.disabled = !g; });
    }
    function xlPintar() {
        const wrap = $('.xl-wrap'); xlSyncRibbon(); if (!wrap) return;
        wrap.querySelectorAll('.sel,.sel-a,.hl').forEach(e => e.classList.remove('sel', 'sel-a', 'hl'));
        const s = xlSelRange();
        if (s) {
            for (let r = s.r1; r <= s.r2; r++) { const row = XL.cells[r]; if (!row) continue; for (let c = s.c1; c <= s.c2; c++) row[c]?.classList.add('sel'); }
            XL.cells[XL.f.r]?.[XL.f.c]?.classList.add('sel-a');
            const ths = wrap.querySelectorAll('thead .xl-ch'), nms = wrap.querySelectorAll('thead .xl-hd'), rns = wrap.querySelectorAll('tbody .xl-rn');
            for (let c = s.c1; c <= s.c2; c++) { ths[c]?.classList.add('hl'); nms[c]?.classList.add('hl'); }
            for (let r = s.r1; r <= s.r2; r++) rns[r]?.classList.add('hl');
        }
        xlStatus(); renderFormula();
    }
    function xlStatus() {
        const el = $('#xlstatus'); if (!el) return;
        if (!$('.xl-wrap')) { el.innerHTML = ''; return; }
        const s = xlSelRange(), nr = XL.ord.length - (XL.ord[0] < 0 ? 1 : 0), ocultas = xlOcultas(XL.kind).length;
        let t = `<span>${nr.toLocaleString('pt-BR')} linha(s) · ${XL.vis.length} coluna(s)${ocultas ? ` · ${ocultas} oculta(s)` : ''}</span>`;
        if (s) {
            const nl = s.r2 - s.r1 + 1, nc = s.c2 - s.c1 + 1;
            if (nl * nc > 1) {
                let n = 0, soma = 0, cont = 0;
                for (let r = s.r1; r <= s.r2; r++) for (let c = s.c1; c <= s.c2; c++) { const ri = XL.ord[r], ci = XL.vis[c]; if (XL.rows[ri][ci] != null && String(XL.rows[ri][ci]).trim() !== '') cont++; const v = xlNum(XL.rows[ri][ci]); if (v != null) { n++; soma += v; } }
                const f = x => x.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
                t += `<span>Seleção: ${nl} × ${nc}</span><span>Contagem: ${cont}</span>` + (n ? `<span>Soma: ${f(soma)}</span><span>Média: ${f(soma / n)}</span>` : '');
            }
        }
        el.innerHTML = t;
    }
    function xlVer(r, c) {
        const sc = $('.xl-scroll'), td = XL.cells[r]?.[c]; if (!sc || !td) return;
        const hd = sc.querySelector('thead').offsetHeight, lw = RW;
        if (td.offsetTop - hd < sc.scrollTop) sc.scrollTop = td.offsetTop - hd;
        else if (td.offsetTop + td.offsetHeight > sc.scrollTop + sc.clientHeight) sc.scrollTop = td.offsetTop + td.offsetHeight - sc.clientHeight;
        if (td.offsetLeft - lw < sc.scrollLeft) sc.scrollLeft = td.offsetLeft - lw;
        else if (td.offsetLeft + td.offsetWidth > sc.scrollLeft + sc.clientWidth) sc.scrollLeft = td.offsetLeft + td.offsetWidth - sc.clientWidth;
    }
    function xlSel(a, f, rolar = true) { XL.a = a; XL.f = f; xlPintar(); if (rolar) xlVer(f.r, f.c); }

    /* ---- pesquisar */
    function xlBuscar(manter) {
        const B = XL.busca, q = B.q.trim().toLowerCase();
        XL.cells.forEach(row => row.forEach(td => td.classList.remove('hit', 'hit-cur')));
        B.hits = [];
        if (q) XL.ord.forEach((ri, r) => XL.vis.forEach((ci, c) => { if (xlTxt(ri, ci).toLowerCase().includes(q)) { B.hits.push([r, c]); XL.cells[r][c].classList.add('hit'); } }));
        if (!manter || B.i >= B.hits.length) B.i = B.hits.length ? 0 : -1;
        xlHit(false);
    }
    function xlHit(ir) {
        const B = XL.busca, el = $('#xlhits');
        XL.cells.forEach(row => row.forEach(td => td.classList.remove('hit-cur')));
        if (el) el.textContent = B.q.trim() ? (B.hits.length ? `${B.i + 1} de ${B.hits.length}` : 'nada encontrado') : '';
        if (B.i < 0 || !B.hits[B.i]) return;
        const [r, c] = B.hits[B.i]; XL.cells[r][c].classList.add('hit-cur');
        if (ir) xlSel({ r, c }, { r, c });
    }
    function xlPasso(d) { const B = XL.busca; if (!B.hits.length) return; B.i = (B.i + d + B.hits.length) % B.hits.length; xlHit(true); }
    function xlAbrirBusca() {
        if (!$('.xl-wrap')) return;
        XL.busca.aberta = true; $('.xl-find').hidden = false;
        const i = $('#xlq'); i.focus(); i.select();
    }

    /* ---- largura das colunas */
    let _cv; const xlMedir = (txt, fonte) => { _cv ??= document.createElement('canvas').getContext('2d'); _cv.font = fonte; return _cv.measureText(txt).width; };
    function xlAutoLargura(ci) {
        let m = xlMedir(XL.cols[ci], '600 12px "Segoe UI",sans-serif') + 44;
        for (let r = 0; r < Math.min(XL.rows.length, 300); r++) m = Math.max(m, xlMedir(xlTxt(r, ci), '13px "Segoe UI",sans-serif') + 24);
        return Math.round(Math.max(60, Math.min(420, m)));
    }
    function xlLargura(ci, px) {
        XL.larg[XL.kind][XL.cols[ci]] = px;
        const col = $(`.xl col[data-ci="${ci}"]`); if (col) col.style.width = px + 'px';
        const t = $('table.xl'); if (t) t.style.width = (RW + XL.vis.reduce((s, i) => s + (XL.larg[XL.kind][XL.cols[i]] || 140), 0)) + 'px';
        COL.pintar();
    }

    /* ---- ações que viram Correções / Cubo do processo */
    async function xlCorrecao(regra, params = {}) {
        const cols = xlColsSel(); if (!cols.length) return toast('Selecione uma ou mais colunas.', 'err');
        if (!S.atual.origem.conexaoId) return toast('Selecione a conexão de origem.', 'err');
        S.atual.correcoes.push({ id: Math.random().toString(36).slice(2, 8), coluna: cols.join(', '), regra, params, ativa: true });
        dirty(); renderLeft(); await preview();
        toast(`${REGRAS[regra]?.n || regra}: ${cols.join(', ')}`, 'ok');
    }
    async function xlAgrupar(tipo) {
        const cols = tipo === 'contagem' ? [] : xlColsSel(); if (tipo !== 'contagem' && !cols.length) return toast('Selecione uma ou mais colunas.', 'err');
        CB.agrupar(tipo, cols);
        dirty(); renderLeft(); S.tab = 'cubo'; XL.a = XL.f = null; renderRight(false);   // o cubo é calculado aqui no navegador: não precisa reler a origem
    }
    function xlCopiar() {
        const s = xlSelRange(); if (!s) return;
        const linhas = [];
        if (s.r1 === 0 && s.r2 === XL.ord.length - 1) linhas.push(XL.vis.slice(s.c1, s.c2 + 1).map(ci => XL.kind === 'previa' ? COL.nome(XL.cols[ci]) : XL.cols[ci]).join('\t'));   // colunas inteiras: leva o cabeçalho
        for (let r = s.r1; r <= s.r2; r++) { const l = []; for (let c = s.c1; c <= s.c2; c++) l.push(xlTxt(XL.ord[r], XL.vis[c]).replace(/[\t\r\n]+/g, ' ')); linhas.push(l.join('\t')); }
        copiarTexto(linhas.join('\r\n')).then(() => toast(`${(s.r2 - s.r1 + 1) * (s.c2 - s.c1 + 1)} célula(s) copiada(s).`, 'ok'));
    }
    const xlFechaMenus = () => document.querySelectorAll('.xl-dd.open').forEach(e => e.classList.remove('open'));
    const xlPosMenu = (b, mn) => {
        const r = b.getBoundingClientRect();
        mn.style.position = 'fixed';
        mn.style.top = (r.bottom + 4) + 'px';
        mn.style.maxHeight = Math.max(160, innerHeight - r.bottom - 16) + 'px';
        mn.style.overflowY = 'auto';
        mn.style.left = Math.max(8, Math.min(r.left, innerWidth - mn.offsetWidth - 8)) + 'px';
    };
    document.addEventListener('wheel', e => {
        const rb = e.target.closest && e.target.closest('.rb-body');
        if (!rb || rb.scrollWidth <= rb.clientWidth || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;
        if (e.target.closest('.xl-menu')) return;
        rb.scrollLeft += e.deltaY; e.preventDefault();
    }, { passive: false });
    document.addEventListener('scroll', e => { if (e.target.classList && e.target.classList.contains('rb-body')) xlFechaMenus(); }, true);

    Object.assign(A, {
        xlmenu: b => { const dd = b.closest('.xl-dd'), abre = !dd.classList.contains('open'), pai = dd.parentElement && dd.parentElement.closest('.xl-dd'); document.querySelectorAll('.xl-dd.open').forEach(e => { if (e !== pai) e.classList.remove('open'); }); const mn = dd.querySelector('.xl-menu'); if (abre && mn) { dd.classList.add('open'); if (dd.closest('.rb-body')) xlPosMenu(b, mn); } },
        xlop: b => { xlFechaMenus(); xlCorrecao(b.dataset.op, b.dataset.op === 'date' ? { formato: 'dd/MM/yyyy' } : {}); },
        xlmais: () => { xlFechaMenus(); modalRegra(xlColsSel().join(', ')); },
        xlagr: b => { xlFechaMenus(); xlAgrupar(b.dataset.t); },
        xlfind: () => { xlFechaMenus(); xlAbrirBusca(); },
        xlprev: () => xlPasso(-1), xlnext: () => xlPasso(1),
        xlclose: () => { XL.busca.aberta = false; $('.xl-find').hidden = true; },
        xlall: () => { if (XL.vis.length && XL.ord.length) xlSel({ r: 0, c: 0 }, { r: XL.ord.length - 1, c: XL.vis.length - 1 }, false); },
        xlsort: b => {
            const ci = +b.dataset.ci, s = XL.sort[XL.kind];
            XL.sort[XL.kind] = !s || s.ci !== ci ? { ci, dir: 'asc' } : s.dir === 'asc' ? { ci, dir: 'desc' } : null;
            XL.a = XL.f = null; renderRight();
        },
        xlfmt: b => { XL.fmt[b.dataset.k] = !XL.fmt[b.dataset.k]; try { localStorage.setItem('da.xl', JSON.stringify(XL.fmt)); } catch (e) { } XL.scroll = { t: $('.xl-scroll')?.scrollTop || 0, l: $('.xl-scroll')?.scrollLeft || 0 }; renderRight(); renderRibbon(); },
        xlaj: b => {
            xlFechaMenus(); const t = b.dataset.t;
            if (t === 'todas') XL.vis.forEach(ci => xlLargura(ci, xlAutoLargura(ci)));
            else if (t === 'sel') { const s = xlSelRange(); if (s) for (let c = s.c1; c <= s.c2; c++) xlLargura(XL.vis[c], xlAutoLargura(XL.vis[c])); }
            else if (t === 'padrao') { XL.larg[XL.kind] = {}; renderRight(); }
            else if (t === 'ordem') { XL.sort[XL.kind] = null; XL.a = XL.f = null; renderRight(); }
        },
        xlrm: b => {
            xlFechaMenus(); const t = b.dataset.t;
            if (t === 'dup') xlCorrecao('dedupe');
            else if (t === 'ocultar') { xlOcultas(XL.kind).push(...xlColsSel()); COL.salvar(); XL.a = XL.f = null; renderRight(); }
            else if (t === 'mostrar') { if (XL.kind === 'previa') { S.lay.ocultas = []; COL.salvar(); } else XL.hidden[XL.kind] = []; XL.a = XL.f = null; renderRight(); }
        },
    });

    /* ---- edição de células (Prévia, modo Corrigido): vira "edicoes" do processo e vale também na execução */
    const xlChaveEd = (ri, ci) => ((S.preview?.indices?.[ri] ?? ri) + '|' + XL.cols[ci]);
    function xlPodeEditar(avisar) {
        if (XL.kind !== 'previa' || !$('.xl-wrap') || !S.preview) return false;
        if (!XL.editavel) { if (avisar) toast(S.filtro ? 'Limpe o filtro para editar as células.' : 'Para editar, troque a visualização para “Corrigido”.', 'err'); return false; }
        return !S.busy;
    }
    function xlRepintar(r, c) {
        const td = XL.cells[r]?.[c]; if (!td) return;
        const ri = XL.ord[r], ci = XL.vis[c], v = XL.rows[ri][ci], ed = XL.edSet.has(xlChaveEd(ri, ci)), ch = XL.opt.chg?.(ri, ci);
        td.textContent = v == null ? 'nulo' : String(XL.opt.fmt ? XL.opt.fmt(v, ci) : v);
        td.classList.remove('editing'); td.classList.toggle('nul', v == null); td.classList.toggle('edt', ed); td.classList.toggle('chg', !!ch);
        td.classList.toggle('num', v != null && xlNum(v) != null);
        if (ed) td.title = 'Editada manualmente · ' + XL.opt.tip(ri, ci); else if (ch) td.title = XL.opt.tip(ri, ci); else td.removeAttribute('title');
    }
    function xlGravarCelula(r, c, valor) {
        const ri = XL.ord[r], ci = XL.vis[c], atual = XL.rows[ri][ci];
        if (ri < 0) return false;                      // linha 1 (nomes lidos): só leitura
        if ((atual ?? null) === (valor ?? null)) { xlRepintar(r, c); return false; }
        const linha = S.preview.indices?.[ri] ?? ri, coluna = XL.cols[ci], lista = S.atual.edicoes ||= [];
        const k = lista.find(e => e.linha === linha && e.coluna === coluna);
        if (k) k.valor = valor; else lista.push({ linha, coluna, valor });
        XL.rows[ri][ci] = valor; XL.edSet.add(linha + '|' + coluna);
        xlRepintar(r, c); dirty();
        return true;
    }
    function xlEditarAbrir(r, c, inicial) {
        if (!xlPodeEditar(true)) return;
        if (XL.ord[r] < 0) return toast('A linha 1 mostra os nomes lidos da origem e não pode ser editada.', 'err');
        xlEditarFechar(true);
        const td = XL.cells[r]?.[c]; if (!td) return;
        const atual = XL.rows[XL.ord[r]][XL.vis[c]], inp = document.createElement('input');
        inp.className = 'xl-edit'; inp.spellcheck = false; inp.autocomplete = 'off'; inp.value = inicial ?? atual ?? '';
        td.classList.add('editing'); td.textContent = ''; td.append(inp);
        XL.ed = { r, c, inp };
        inp.focus();
        if (inicial == null) inp.select(); else inp.setSelectionRange(inp.value.length, inp.value.length);
        inp.addEventListener('keydown', ev => {
            ev.stopPropagation();
            if (ev.key === 'Enter') { ev.preventDefault(); xlEditarFechar(true, { r: ev.shiftKey ? -1 : 1, c: 0 }); }
            else if (ev.key === 'Tab') { ev.preventDefault(); xlEditarFechar(true, { r: 0, c: ev.shiftKey ? -1 : 1 }); }
            else if (ev.key === 'Escape') { ev.preventDefault(); xlEditarFechar(false); }
        });
        inp.addEventListener('blur', () => { if (XL.ed?.inp === inp) xlEditarFechar(true); });
    }
    function xlEditarFechar(salvar, mover) {
        const e = XL.ed; if (!e) return; XL.ed = null;
        if (salvar) xlGravarCelula(e.r, e.c, e.inp.value === '' ? null : e.inp.value); else xlRepintar(e.r, e.c);
        if (!mover) return;
        const r = Math.max(0, Math.min(XL.ord.length - 1, e.r + mover.r)), c = Math.max(0, Math.min(XL.vis.length - 1, e.c + mover.c));
        xlSel({ r, c }, { r, c }); $('.xl-scroll')?.focus({ preventScroll: true });
    }
    function xlFormulaConfirmar() {
        const fx = $('#fxval'), s = XL.f; if (!fx || !s || !xlPodeEditar(true)) return;
        if (XL.ord[s.r] < 0) return;
        const t = fx.textContent.replace(/[\r\n]+/g, ' ');
        if (xlGravarCelula(s.r, s.c, t === '' ? null : t)) renderFormula();
    }
    function xlLimparSelecao() {
        const s = xlSelRange(); if (!s || !xlPodeEditar(true)) return;
        let n = 0; for (let r = s.r1; r <= s.r2; r++) for (let c = s.c1; c <= s.c2; c++) if (xlGravarCelula(r, c, null)) n++;
        renderFormula(); if (n) toast(`${n} célula(s) esvaziada(s).`, 'ok');
    }
    document.addEventListener('keydown', e => {
        if (e.target.id !== 'fxval' || !XL.f) return;
        if (e.key === 'Enter') { e.preventDefault(); xlFormulaConfirmar(); $('.xl-scroll')?.focus({ preventScroll: true }); }
        else if (e.key === 'Escape') { e.preventDefault(); renderFormula(); $('.xl-scroll')?.focus({ preventScroll: true }); }
    });
    Object.assign(A, {
        xldesf: async () => {
            const n = (S.atual.edicoes || []).length; if (!n) return;
            if (!await confirmar(`Descartar as ${n} edição(ões) manual(is) deste processo?`, 'Descartar')) return;
            S.atual.edicoes = []; dirty(); await preview();
        },
    });

    /* ---- mouse e teclado da grade */
    document.addEventListener('mousedown', e => {
        if (!e.target.closest('.xl-dd')) xlFechaMenus();
        if (e.target.classList?.contains('xl-edit')) return;
        if (XL.ed) xlEditarFechar(true);
        if (document.activeElement?.id === 'fxval' && !e.target.closest('#fxval')) xlFormulaConfirmar();
        const rs = e.target.closest('.xl-rs');
        if (rs) { const ci = +rs.dataset.ci; XL.redim = { ci, x: e.clientX, w: XL.larg[XL.kind][XL.cols[ci]] || 140 }; e.preventDefault(); return; }
        const sc = e.target.closest('.xl-scroll'); if (!sc) return;
        if (e.target.closest('.xl-so')) return;
        const sh = e.shiftKey && XL.a;
        const td = e.target.closest('td[data-r]'), ch = e.target.closest('.xl-ch,.xl-hd'), rn = e.target.closest('.xl-rn');
        if (td) { const p = { r: +td.dataset.r, c: +td.dataset.c }; xlSel(sh ? XL.a : p, p, false); XL.arrasto = 'cel'; }
        else if (ch) { const c = XL.vis.indexOf(+ch.dataset.ci), last = XL.ord.length - 1; if (last < 0) return; xlSel(sh ? { r: 0, c: XL.a.c } : { r: 0, c }, { r: last, c }, false); XL.arrasto = 'col'; }
        else if (rn) { const r = +rn.dataset.r, last = XL.vis.length - 1; xlSel(sh ? { r: XL.a.r, c: 0 } : { r, c: 0 }, { r, c: last }, false); XL.arrasto = 'lin'; }
        else return;
        sc.focus({ preventScroll: true }); e.preventDefault();
    });
    document.addEventListener('mouseover', e => {
        if (!XL.arrasto || XL.redim) return;
        const td = e.target.closest('td[data-r]'), ch = e.target.closest('.xl-ch,.xl-hd'), rn = e.target.closest('.xl-rn');
        if (XL.arrasto === 'cel' && td) xlSel(XL.a, { r: +td.dataset.r, c: +td.dataset.c }, false);
        else if (XL.arrasto === 'col' && ch) xlSel(XL.a, { r: XL.ord.length - 1, c: XL.vis.indexOf(+ch.dataset.ci) }, false);
        else if (XL.arrasto === 'lin' && rn) xlSel(XL.a, { r: +rn.dataset.r, c: XL.vis.length - 1 }, false);
    });
    document.addEventListener('mousemove', e => { if (XL.redim) xlLargura(XL.redim.ci, Math.max(50, Math.round(XL.redim.w + e.clientX - XL.redim.x))); });
    document.addEventListener('mouseup', () => { XL.arrasto = false; XL.redim = null; });
    document.addEventListener('dblclick', e => {
        const rs = e.target.closest('.xl-rs'); if (rs) return xlLargura(+rs.dataset.ci, xlAutoLargura(+rs.dataset.ci));
        const td = e.target.closest('td[data-r]');
        if (td && !td.classList.contains('editing')) xlEditarAbrir(+td.dataset.r, +td.dataset.c);
    });
    document.addEventListener('input', e => { if (e.target.id === 'xlq') { XL.busca.q = e.target.value; xlBuscar(false); if (XL.busca.hits.length) xlHit(true); } });
    document.addEventListener('keydown', e => {
        if (S.page !== 'gerenciador' || !$('.xl-wrap') || M) return;
        const alvo = e.target, digitando = alvo.tagName === 'INPUT' || alvo.tagName === 'SELECT' || alvo.tagName === 'TEXTAREA' || alvo.isContentEditable;
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'f' && (S.tab === 'previa' || S.tab === 'cubo')) { e.preventDefault(); return xlAbrirBusca(); }
        if (alvo.id === 'xlq') {
            if (e.key === 'Enter') { e.preventDefault(); xlPasso(e.shiftKey ? -1 : 1); }
            else if (e.key === 'Escape') A.xlclose();
            return;
        }
        if (digitando) return;
        if (e.key === 'Escape') { xlFechaMenus(); return; }
        if (!XL.a && !['a'].includes(e.key.toLowerCase())) { if (e.key.startsWith('Arrow') && XL.ord.length && XL.vis.length && alvo.closest?.('.xl-scroll')) { xlSel({ r: 0, c: 0 }, { r: 0, c: 0 }); e.preventDefault(); } return; }
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'a') { if (alvo.closest?.('.xl-scroll')) { e.preventDefault(); A.xlall(); } return; }
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'c') { if (XL.a) { e.preventDefault(); xlCopiar(); } return; }
        if (!e.ctrlKey && !e.metaKey && !e.altKey && alvo.closest?.('.xl-scroll')) {
            if (e.key === 'F2' || e.key === 'Enter') { e.preventDefault(); return xlEditarAbrir(XL.f.r, XL.f.c); }
            if (e.key === 'Delete' || e.key === 'Backspace') { e.preventDefault(); return xlLimparSelecao(); }
            if (e.key.length === 1) { e.preventDefault(); return xlEditarAbrir(XL.f.r, XL.f.c, e.key); }
        }
        const nr = XL.ord.length - 1, nc = XL.vis.length - 1; let { r, c } = XL.f, d = true;
        if (e.key === 'ArrowDown') r = Math.min(nr, r + 1); else if (e.key === 'ArrowUp') r = Math.max(0, r - 1);
        else if (e.key === 'ArrowRight') c = Math.min(nc, c + 1); else if (e.key === 'ArrowLeft') c = Math.max(0, c - 1);
        else if (e.key === 'PageDown') r = Math.min(nr, r + 15); else if (e.key === 'PageUp') r = Math.max(0, r - 15);
        else if (e.key === 'Home') c = 0; else if (e.key === 'End') c = nc; else d = false;
        if (!d) return;
        if (e.ctrlKey && e.key === 'Home') { r = 0; c = 0; } else if (e.ctrlKey && e.key === 'End') { r = nr; c = nc; }
        ({ r, c } = COL.pular(r, c, XL.f)); e.preventDefault(); xlSel(e.shiftKey ? XL.a : { r, c }, { r, c });
    });


    /* ---------------------------------------------------------------- abas de processos (vários processos abertos ao mesmo tempo) */
    /* O estado da aba ATIVA vive em S (S.atual, S.preview…); as inativas guardam um instantâneo em abas[i].snap. */
    let uidSeq = 0; const novoUid = () => 'a' + (++uidSeq);
    S.abas = [{ uid: novoUid(), snap: null }]; S.ai = 0;
    const vazioAba = () => ({ atual: novoProc(), dirty: false, preview: null, ran: false, log: [], tab: 'previa', colunas: [], modo: 'corrigido', filtro: null, lay: COL.vazio(), aba: '', fech: new Set() });
    const guardarAba = () => ({ atual: S.atual, dirty: S.dirty, preview: S.preview, ran: S.ran, log: S.log, tab: S.tab, colunas: S.colunas, modo: S.modo, filtro: S.filtro, lay: S.lay, aba: S.aba, fech: CB.fech() });
    function restaurarAba(n) {
        S.atual = n.atual; S.dirty = n.dirty; S.preview = n.preview; S.ran = n.ran; S.log = n.log; S.tab = n.tab; S.colunas = n.colunas; S.modo = n.modo; S.filtro = n.filtro; S.lay = n.lay; S.aba = n.aba;
        CB.fech(n.fech); CB.fecharPop(); XL.a = XL.f = null; XL.scroll = null;
    }
    const abaProc = i => (i === S.ai ? S.atual : S.abas[i].snap.atual);
    const abaSuja = i => (i === S.ai ? S.dirty : S.abas[i].snap.dirty);
    const abaOcupado = () => { if (S.busy) { toast('Aguarde o término da leitura/execução para trocar de aba.', 'err'); return true; } return false; };
    function renderAbas() {
        const el = $('#abas'); if (!el) return;
        el.innerHTML = S.abas.map((a, i) => `<div class="aba ${i === S.ai ? 'on' : ''}" data-act="abair" data-i="${i}" title="${esc(abaProc(i).nome)}">${abaSuja(i) ? '<i class="ad" title="Alterações não salvas"></i>' : ''}<span class="t">${esc(abaProc(i).nome || 'Sem nome')}</span><button type="button" class="ax" data-act="abafechar" data-i="${i}" title="Fechar aba">${ic('x', 12)}</button></div>`).join('')
            + `<button type="button" class="aba-mais" data-act="novo" title="Novo processo (nova aba)">${ic('plus', 15)}</button>`;
    }
    function abaTrocar(i) {
        if (i === S.ai) return go('gerenciador');
        if (abaOcupado()) return;
        S.abas[S.ai].snap = guardarAba(); S.ai = i; restaurarAba(S.abas[i].snap); S.abas[i].snap = null; go('gerenciador');
    }
    function abaNova(snap) {
        if (abaOcupado()) return;
        S.abas[S.ai].snap = guardarAba(); S.abas.push({ uid: novoUid(), snap: null }); S.ai = S.abas.length - 1; restaurarAba(snap || vazioAba()); go('gerenciador');
    }
    function abrirProc(id) {
        const k = S.abas.findIndex((_, j) => abaProc(j).id === id);
        if (k >= 0) return abaTrocar(k);
        const orig = S.processos.find(p => p.id === id); if (!orig) return;
        const sn = { ...vazioAba(), atual: structuredClone(orig), lay: COL.carregar(orig.id) };
        if (!S.atual.id && !S.dirty && !S.preview) { restaurarAba(sn); go('gerenciador'); }   // aba nova e intocada: reaproveita
        else abaNova(sn);
    }
    async function abaFechar(i, forcar) {
        if (i === S.ai && abaOcupado()) return;
        if (abaSuja(i) && !forcar && !await confirmar(`Fechar “${abaProc(i).nome}” sem salvar as alterações?`, 'Fechar')) return;
        if (S.abas.length === 1) restaurarAba(vazioAba());
        else {
            const ativa = i === S.ai; S.abas.splice(i, 1);
            if (ativa) { S.ai = Math.min(i, S.abas.length - 1); restaurarAba(S.abas[S.ai].snap); S.abas[S.ai].snap = null; }
            else if (i < S.ai) S.ai--;
        }
        if (S.page === 'gerenciador') go('gerenciador'); else renderAbas();
    }
    document.addEventListener('auxclick', e => { if (e.button === 1) { const a = e.target.closest('.aba'); if (a) { e.preventDefault(); abaFechar(+a.dataset.i); } } });

    /* ---------------------------------------------------------------- menu lateral: recolher para só ícones (lembra a escolha; Ctrl+B) */
    Object.assign(IC, { painelEsq: '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M9 4v16"/>' });
    const CHAVE_LAT = 'da.lateral';
    function aplicarLateral(rec, gravar = true) {
        S.latRec = rec; document.querySelector('.app')?.classList.toggle('lateral-recolhida', rec);
        const b = $('#latAlt'); if (b) { b.title = `${rec ? 'Expandir' : 'Recolher'} menu (Ctrl+B)`; b.setAttribute('aria-expanded', String(!rec)); }
        if (gravar) { try { localStorage.setItem(CHAVE_LAT, rec ? 'recolhida' : 'expandida'); } catch (e) { } }
    }
    try { S.latRec = localStorage.getItem(CHAVE_LAT) === 'recolhida'; } catch (e) { S.latRec = false; }
    aplicarLateral(S.latRec, false);
    A.latalt = () => aplicarLateral(!S.latRec);
    document.addEventListener('keydown', e => {
        if (!(e.ctrlKey || e.metaKey) || e.shiftKey || e.altKey || e.key.toLowerCase() !== 'b' || M) return;
        e.preventDefault(); A.latalt();
    });

    /* ---------------------------------------------------------------- cubo dinâmico (js/cubo.js) */
    const CB = CuboDinamico({ S, A, XL, $, esc, ic, IC, xlNum, toast, dirty, renderLeft, renderRight, renderRibbon, openModal, copiarTexto, rbB, rbG, rbC, rbM, SEL, blankSheet });

    const OPS = Operacoes({ S, A, XL, $, esc, ic, IC, xlNum, call, toast, dirty, conn, preview, confirmar, openModal, closeModal, renderLeft, renderRight, renderRibbon, renderFoot, rbB, rbG, rbC, novoLayout: () => COL.vazio(), salvarLayout: () => COL.salvar(), linhasFora: () => COL.fora(), nomeCol: c => COL.nome(c) });

    const COL = Colunas({ S, A, XL, $, esc, ic, IC, toast, confirmar, openModal, closeModal, renderRight, renderRibbon, rbB, rbG, rbC, rbM, rbI, rbH, xlNum, call, conn, dirty, preview, reaplicar: () => OPS.reaplicar(), renderLeft, xlSelRange, xlColsSel, xlAutoLargura, xlLargura, RW });
    S.lay = COL.vazio();

    /* mesclar consultas entre abas + exportar todas as abas para um único .xlsx (js/combinar.js) */
    const CMB = Combinar({ S, A, esc, ic, IC, toast, openModal, closeModal, rbB, rbG, rbC, abaNova, vazioAba, novoProc });

    const CQ = EditorConsulta({ S, A, $, esc, ic, call, toast, dirty, conn, descCon, sig, go, executar });

    /* ---------------------------------------------------------------- start */
    const iniciar = cmd => new Promise((res, rej) => {   // só na abertura: sem resposta em 20 s vira erro visível
        const t = setTimeout(() => rej(new Error(cmd + ': o C# não respondeu')), 20000);
        Bridge.call(cmd).then(r => { clearTimeout(t); res(r); }, e => { clearTimeout(t); rej(new Error(cmd + ': ' + e.message)); });
    });
    (async () => {
        try {
            S.info = await iniciar('app.info');
            [S.processos, S.conexoes, S.license, S.perfil] = await Promise.all(['processos.list', 'conexoes.list', 'license.get', 'profile.get'].map(iniciar));
            /* Ao abrir o programa: com uma conexão fixada (estrela), começa um processo novo já ligado a ela, em vez de reabrir o
               primeiro processo salvo (que guarda a conexão antiga, ex.: um Excel). Os salvos continuam em Processos / Abrir. */
            S.atual = fixada() || !S.processos[0] ? novoProc() : structuredClone(S.processos[0]);
            S.lay = COL.carregar(S.atual.id);
            if (Bridge.mock) document.title += ' — DEMONSTRAÇÃO';
            go('gerenciador');
            applyLicenseLock();
            window.Tema?.janela();
            /* Já abre com os dados na grade: com conexão fixada, os dela; sem fixada, os do processo reaberto. Só se a origem estiver completa e a licença válida. */
            if ((S.license?.valid || S.license?.bypass) && S.atual.origem.conexaoId && !falhaOrigem()) preview();
        } catch (e) {
            console.error(e);
            $('#view').innerHTML = `<div class="body"><div class="panel"><h3>Não foi possível carregar a tela</h3><pre style="white-space:pre-wrap;user-select:text">${esc(e.stack || e.message)}</pre></div></div>`;
        }
    })();
})();
