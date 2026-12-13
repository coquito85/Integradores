window.EditorConsulta = function (ctx) {
    'use strict';
    const { S, $, esc, ic, call, toast, dirty, conn, descCon, sig, executar } = ctx;
    const TIPOS = { numero: '123', data: '31/12', texto: 'Abc', logico: 'V/F', binario: 'BIN', outro: '?' };
    const AGGS = [['', '—'], ['agrupar', 'Agrupar'], ['count', 'Contar'], ['countd', 'Contar distintos'], ['sum', 'Somar'], ['avg', 'Média'], ['min', 'Mínimo'], ['max', 'Máximo']];
    const OPS = [['=', '='], ['<>', '≠'], ['>', '>'], ['>=', '≥'], ['<', '<'], ['<=', '≤'], ['contem', 'contém'], ['comeca', 'começa com'], ['lista', 'na lista (a|b|c)'], ['vazio', 'é vazio'], ['preenchido', 'preenchido']];
    const JOINS = [['inner', 'INNER'], ['left', 'LEFT'], ['right', 'RIGHT'], ['full', 'FULL']];
    const V = { passo: 'consulta', aba: 'campos', busca: '', buscaD: '', trocando: false, tabO: {}, tabD: {}, sql: '', res: null, carregando: false };
    let arrasto = null;
    const CHAVE_LATERAL = 'cq.lateral';
    try { V.recolhida = localStorage.getItem(CHAVE_LATERAL) === '1'; } catch { }

    const uid = () => Math.random().toString(36).slice(2, 8);
    const full = t => (t.esquema ? t.esquema + '.' : '') + t.nome;
    const opts = (l, v) => l.map(([k, n]) => `<option value="${k}" ${k === (v || '') ? 'selected' : ''}>${n}</option>`).join('');
    const tipo = t => `<em class="cq-tp ${t}">${TIPOS[t] || '?'}</em>`;
    const P = () => S.atual;
    const oc = () => conn(P().origem.conexaoId);
    const dc = () => conn(P().destino.conexaoId);
    const banco = () => oc()?.tipo === 'db';
    const definida = p => !!p.consulta?.tabelas?.length && p.consulta.conexaoId === p.origem.conexaoId;
    const chaveMapa = () => `${P().destino.conexaoId}|${P().destino.objeto}`;
    const folhas = () => oc()?.tipo === 'online';
    /** As abas que estão no quadro são as que a origem lê. */
    const sincronizarAbas = () => {
        if (!folhas()) return;
        const q = P().consulta;
        const abas = q.tabelas.map(t => t.nome), aba = id => tab(id).nome;
        const joins = q.joins.map(j => ({ tipo: j.tipo, a: aba(j.a.t), ac: j.a.c, b: aba(j.b.t), bc: j.b.c }));
        P().origem.objeto = !abas.length ? '' : joins.length ? 'juncao:' + JSON.stringify({ abas, joins }) : 'abas:' + abas.join('/');
        dirty();
    };
    const tab = id => P().consulta.tabelas.find(t => t.id === id);
    const nomeSaida = c => c.alias || c.c;

    function preparar() {
        const p = P();
        if (!p.consulta || p.consulta.conexaoId !== p.origem.conexaoId)
            p.consulta = { conexaoId: p.origem.conexaoId, tabelas: [], joins: [], campos: [], filtros: [], distinct: false };
        p.destino.mapa ||= [];
        p.destino.campos ||= [];
        if (p.destino.mapaChave !== chaveMapa()) { p.destino.mapa = []; p.destino.campos = []; p.destino.mapaChave = chaveMapa(); }
    }

    async function lista(cache, id) {
        if (id && !cache[id]) cache[id] = await call('conexoes.tabelas', { conexaoId: id });
        return cache[id] || [];
    }

    async function abrir() {
        preparar();
        V.sql = ''; V.res = null; V.tabO = {}; V.tabD = {}; V.buscaD = ''; V.trocando = false; V.erroD = ''; V.carregandoD = null;
        render();
        const p = P();
        try {
            await lista(V.tabO, p.origem.conexaoId);
            if (folhas() && p.consulta.tabelas.some(t => !t.nome)) p.consulta.tabelas = [];   // cartão antigo, com tudo junto
            if (oc() && !banco() && !p.consulta.tabelas.length) {
                const qtd = folhas() ? (V.tabO[p.origem.conexaoId] || []).length : 1;
                for (let i = 0; i < qtd; i++) await addTabela(i, false);
            }
        } catch { }
        // O destino só é consultado no passo 2 (Mapeamento): no passo 1 só a origem importa,
        // e um destino indisponível (ex.: Access em app 64 bits) não pode gerar erro aqui.
        if (V.passo === 'mapa') await carregarListaDestino();
        if (S.page === 'consulta') render();
    }

    /** Lista as tabelas do destino sem toast: a falha aparece dentro do painel do destino. */
    async function carregarListaDestino() {
        const p = P(), id = p.destino.conexaoId;
        if (!id || V.tabD[id] || V.carregandoD === id) return;
        V.carregandoD = id; V.erroD = '';
        render();
        try {
            V.tabD[id] = await Bridge.call('conexoes.tabelas', { conexaoId: id });
            if (dc() && !p.destino.campos.length) await carregarDestino();
        } catch (e) { V.tabD[id] = []; V.erroD = e.message || String(e); }
        if (V.carregandoD === id) V.carregandoD = null;
        if (S.page === 'consulta') render();
    }

    async function addTabela(i, marcar = true) {
        const p = P(), q = p.consulta, t = V.tabO[p.origem.conexaoId][i];
        if (!t || (folhas() && q.tabelas.some(x => x.nome === t.nome))) return;
        const cols = await call('conexoes.colunas', { conexaoId: p.origem.conexaoId, esquema: t.esquema || '', nome: t.nome });
        let n = 1;
        while (q.tabelas.some(x => x.alias === 't' + n)) n++;
        const nova = { id: uid(), nome: t.nome, esquema: t.esquema, alias: 't' + n, cols, x: 16 + q.tabelas.length * 310, y: 16 };
        q.tabelas.push(nova);
        sincronizarAbas();
        if (banco() && marcar) cols.forEach(c => marcarCampo(nova, c.nome, true));
        if (marcar) mudou();
    }

    function marcarCampo(t, nome, on) {
        const q = P().consulta, i = q.campos.findIndex(c => c.t === t.id && c.c === nome);
        if (!on) { if (i >= 0) q.campos.splice(i, 1); return; }
        if (i >= 0) return;
        let alias = '';
        if (q.campos.some(c => nomeSaida(c).toLowerCase() === nome.toLowerCase())) {
            alias = `${nome}_${t.nome}`;
            let k = 2;
            while (q.campos.some(c => nomeSaida(c) === alias)) alias = `${nome}_${t.nome}${k++}`;
        }
        q.campos.push({ t: t.id, c: nome, tipo: t.cols.find(c => c.nome === nome).tipo, agg: '', alias, ordem: '' });
    }

    function saidas() {
        const p = P(), q = p.consulta;
        if (banco() && q.campos.length) return q.campos.map(c => ({ nome: nomeSaida(c), tipo: ['count', 'countd', 'sum', 'avg'].includes(c.agg) ? 'numero' : c.tipo }));
        if (q.tabelas.length) return q.tabelas[0].cols;
        return (S.preview?.colunas || []).map(nome => ({ nome, tipo: 'texto' }));
    }

    function mudou() { sincronizarAbas();
        V.sql = ''; V.res = null; S.preview = null; S.colunas = [];
        const nomes = new Set(saidas().map(s => s.nome));
        P().destino.mapa = P().destino.mapa.filter(m => nomes.has(m.de));
        dirty(); render();
    }

    async function carregarDestino() {
        const p = P(), d = dc();
        if (!d) return;
        const lst = V.tabD[d.id] || [];
        const nome = d.tipo === 'db' ? p.destino.objeto : p.destino.objeto || (d.tipo === 'xl' ? 'Dados' : '');
        const t = lst.find(x => full(x) === nome);
        if (d.tipo === 'db' && !t) return;
        try { p.destino.campos = await Bridge.call('conexoes.colunas', { conexaoId: d.id, esquema: t?.esquema || '', nome: t?.nome || nome }); }
        catch (e) { if (d.tipo === 'db') toast(e.message, 'err'); }
    }

    function render() {
        if (S.page !== 'consulta') return;
        const canvas = $('.cq-canvas'), mapa = $('.cq-map');
        const rol = [canvas?.scrollLeft, canvas?.scrollTop, mapa?.scrollTop, $('.cq-lista')?.scrollTop];
        $('#view').innerHTML = `<div class="cq">
    <div class="head"><div><h1>Consulta e Mapeamento</h1><p>${esc(P().nome)}</p></div><div class="sp"></div>
      <div class="cq-passos"><button data-q="passo" data-v="consulta" class="${V.passo === 'consulta' ? 'on' : ''}">1 · Consulta</button><button data-q="passo" data-v="mapa" class="${V.passo === 'mapa' ? 'on' : ''}">2 · Mapeamento</button></div>
      <button class="btn" data-act="salvar">${ic('save', 15)} Salvar</button><button class="btn pri" data-q="executar">${ic('play', 15)} Executar</button></div>
    ${V.passo === 'consulta' ? telaConsulta() : telaMapa()}</div>`;
        const c = $('.cq-canvas'), m = $('.cq-map'), l = $('.cq-lista');
        if (c) { c.scrollLeft = rol[0] || 0; c.scrollTop = rol[1] || 0; }
        if (m) m.scrollTop = rol[2] || 0;
        if (l) l.scrollTop = rol[3] || 0;
        linhas();
    }

    const caixaCon = (c, alvo) => c
        ? `<div class="conn"><div class="badge">${sig(c)}</div><div class="t"><b>${esc(c.nome)}</b><small>${esc(descCon(c))}</small></div><button class="btn sm" data-act="pickcon" data-alvo="${alvo}">Alterar</button></div>`
        : `<button class="btn empty-pick" data-act="pickcon" data-alvo="${alvo}">${ic('plug')} Selecionar conexão</button>`;

    function telaConsulta() {
        const p = P(), q = p.consulta, todas = V.tabO[p.origem.conexaoId] || [];
        const itens = todas.map((t, i) => [t, i]).filter(([t]) => full(t).toLowerCase().includes(V.busca.toLowerCase()))
            .map(([t, i]) => `<button class="cq-item" data-q="add" data-i="${i}" title="Adicionar à consulta">${ic('db', 14)}<span>${esc(full(t))}</span>${ic('plus', 13)}</button>`).join('');
        const cards = q.tabelas.map(t => {
            const marcados = q.campos.filter(c => c.t === t.id).length;
            return `<div class="cq-card" data-t="${t.id}" style="left:${t.x}px;top:${t.y}px">
      <header>${banco() ? `<input type="checkbox" data-q="todos" data-t="${t.id}" ${marcados === t.cols.length ? 'checked' : ''}>` : ''}<b>${esc(full(t))}</b><small>${esc(t.alias)}</small><button class="ibtn" data-q="deltab" data-t="${t.id}">${ic('x', 13)}</button></header>
      ${t.cols.map(c => `<div class="cq-f" data-port="q" data-t="${t.id}" data-c="${esc(c.nome)}" title="${esc(c.nativo || c.tipo)}">${banco() ? `<input type="checkbox" data-q="campo" data-t="${t.id}" data-c="${esc(c.nome)}" ${q.campos.some(x => x.t === t.id && x.c === c.nome) ? 'checked' : ''}>` : ''}<span>${esc(c.nome)}</span>${tipo(c.tipo)}</div>`).join('')}</div>`;
        }).join('');
        const dica = V.recolhida ? 'Expandir painel de tabelas' : 'Recolher painel de tabelas';
        return `<div class="cq-q ${V.recolhida ? 'recolhida' : ''}">
    <aside class="cq-side"><div class="cq-topo"><button type="button" class="lat-alt" data-q="lateral" aria-expanded="${!V.recolhida}" title="${dica}">${ic('painelEsq', 19)}</button></div>${caixaCon(oc(), 'origem')}
      <input data-q="busca" placeholder="Filtrar tabelas…" value="${esc(V.busca)}">
      <div class="cq-lista">${itens || `<p class="hint">${oc() ? 'Nenhuma tabela.' : 'Escolha a conexão de origem.'}</p>`}</div></aside>
    <section class="cq-main">
      <div class="cq-canvas">${cards || `<p class="cq-vazio">Clique em uma tabela à esquerda. ${banco() ? 'Para fazer um join, arraste um campo até o campo de outra tabela.' : ''}</p>`}<svg class="cq-svg"></svg><div class="cq-pills"></div></div>
      ${banco() ? painel() : ''}</section></div>`;
    }

    function painel() {
        const q = P().consulta;
        const abas = [['campos', `Campos (${q.campos.length})`], ['filtros', `Filtros (${q.filtros.length})`], ['sql', 'SQL'], ['res', 'Resultado']];
        let corpo = '';
        if (V.aba === 'campos') corpo = q.campos.length ? `<table class="cq-tb"><thead><tr><th>Tabela</th><th>Campo</th><th>Apelido</th><th>Agrupar / calcular</th><th>Ordem</th><th></th></tr></thead><tbody>${q.campos.map((c, i) => `<tr>
      <td>${esc(tab(c.t)?.nome)}</td><td>${esc(c.c)} ${tipo(c.tipo)}</td><td><input data-q="c.alias" data-i="${i}" value="${esc(c.alias)}" placeholder="${esc(c.c)}"></td>
      <td><select data-q="c.agg" data-i="${i}">${opts(AGGS, c.agg)}</select></td><td><select data-q="c.ordem" data-i="${i}">${opts([['', '—'], ['asc', 'A → Z'], ['desc', 'Z → A']], c.ordem)}</select></td>
      <td class="cq-ac"><button class="ibtn" data-q="sobe" data-i="${i}" title="Subir">↑</button><button class="ibtn" data-q="desce" data-i="${i}" title="Descer">↓</button><button class="ibtn" data-q="delcampo" data-i="${i}">${ic('trash', 14)}</button></td></tr>`).join('')}</tbody></table>` : '<p class="hint">Marque os campos nas tabelas.</p>';
        if (V.aba === 'filtros') {
            const todos = q.tabelas.flatMap(t => t.cols.map(c => [`${t.id}\u001f${c.nome}`, `${t.nome}.${c.nome}`]));
            corpo = q.filtros.map((f, i) => `<div class="row cq-filtro">
      ${i ? `<select class="fit" data-q="f.e" data-i="${i}">${opts([['e', 'E'], ['ou', 'OU']], f.e)}</select>` : '<span class="fit cq-onde">Onde</span>'}
      <select data-q="f.campo" data-i="${i}">${opts(todos.map(([k, n]) => [esc(k), esc(n)]), esc(`${f.t}\u001f${f.c}`))}</select>
      <select data-q="f.agg" data-i="${i}">${opts(AGGS.filter(a => a[0] !== 'agrupar'), f.agg)}</select>
      <select data-q="f.op" data-i="${i}">${opts(OPS, f.op)}</select>
      <input data-q="f.valor" data-i="${i}" value="${esc(f.valor)}" ${['vazio', 'preenchido'].includes(f.op) ? 'disabled' : ''} placeholder="${f.tipo === 'data' ? 'dd/mm/aaaa' : 'valor'}">
      <button class="ibtn fit" data-q="delfiltro" data-i="${i}">${ic('trash', 14)}</button></div>`).join('')
                + `<button class="btn sm" data-q="addfiltro" ${q.tabelas.length ? '' : 'disabled'}>${ic('plus', 13)} Filtro</button>`;
        }
        if (V.aba === 'sql') corpo = `<pre class="cq-sql">${esc(V.sql || 'Adicione uma tabela para gerar o SQL.')}</pre>`;
        if (V.aba === 'res') corpo = V.carregando ? '<p class="hint">Consultando…</p>' : V.res ? `<table class="cq-tb"><thead><tr>${V.res.colunas.map(c => `<th>${esc(c)}</th>`).join('')}</tr></thead><tbody>${V.res.corrigido.slice(0, 50).map(l => `<tr>${l.map(v => `<td>${esc(v ?? '(nulo)')}</td>`).join('')}</tr>`).join('')}</tbody></table>` : '<p class="hint">Sem resultado.</p>';
        return `<div class="cq-painel"><div class="cq-abas">${abas.map(([k, n]) => `<button data-q="aba" data-v="${k}" class="${V.aba === k ? 'on' : ''}">${n}</button>`).join('')}<span class="sp"></span>
    <label class="chk"><input type="checkbox" data-q="distinct" ${q.distinct ? 'checked' : ''}> DISTINCT (sem repetidos)</label></div><div class="cq-corpo">${corpo}</div></div>`;
    }

    function telaMapa() {
        const p = P(), d = p.destino, c = dc(), src = saidas();
        const tabelas = V.tabD[d.conexaoId] || [];
        const comTabela = c && (c.tipo === 'db' || c.tipo === 'xl');
        const livres = c && !tabelas.some(t => c.tipo === 'db' && full(t) === d.objeto);
        const escolhida = !comTabela || (!!d.objeto && !V.trocando);
        const esq = src.map(f => {
            const n = d.mapa.filter(m => m.de === f.nome).length;
            return `<div class="cq-f cq-o ${n ? 'on' : ''}" data-port="o" data-c="${esc(f.nome)}"><span>${esc(f.nome)}</span>${tipo(f.tipo)}<i></i></div>`;
        }).join('');
        const dir = d.campos.map((f, i) => {
            const m = d.mapa.find(x => x.para === f.nome);
            return `<div class="cq-f cq-d ${m ? 'on' : ''}" data-port="d" data-c="${esc(f.nome)}"><i></i><span>${esc(f.nome)}</span>${tipo(f.tipo)}${livres ? `<button class="ibtn" data-q="deldest" data-i="${i}">${ic('x', 12)}</button>` : ''}</div>`;
        }).join('');
        return `<div class="cq-barra"><button class="btn sm" data-q="auto">${ic('wand', 13)} Mapear por nome</button><button class="btn sm" data-q="limpar">Limpar ligações</button>
      <span class="hint">Arraste um campo da origem até o campo do destino. Clique na linha para remover.</span><span class="sp"></span><span class="chip">${d.mapa.length} de ${d.campos.length} ligados</span></div>
    <div class="cq-map">
      <div class="cq-col"><h3>Origem · resultado da consulta</h3>${caixaCon(oc(), 'origem')}<div class="cq-campos">${esq || '<p class="hint">Monte a consulta no passo 1.</p>'}</div></div>
      <div class="cq-col"><h3>Destino</h3>${caixaCon(c, 'destino')}
        ${comTabela ? seletor(c, d) : ''}
        ${escolhida ? `<div class="row"><select data-q="modo">${opts([['append', 'Adicionar registros'], ['replace', 'Substituir tudo'], ['upsert', 'Atualizar/Inserir']], d.modo)}</select>${d.modo === 'upsert' ? `<input data-q="chave" value="${esc(d.chave)}" placeholder="Coluna(s)-chave">` : ''}</div>
        <div class="cq-campos">${dir}</div>
        ${livres ? `<div class="row"><input id="cq-novo" placeholder="Nome do novo campo"><button class="btn fit" data-q="addcampo">${ic('plus', 13)}</button><button class="btn fit" data-q="copiar">Copiar da origem</button></div>` : ''}` : ''}</div>
      <svg class="cq-svg"></svg></div>`;
    }

    function seletor(c, d) {
        const todas = V.tabD[d.conexaoId];
        const nome = c.tipo === 'db' ? 'tabela' : 'aba';
        if (d.objeto && !V.trocando) {
            const nova = !(todas || []).some(t => full(t) === d.objeto);
            return `<div class="cq-sel">${ic('db', 16)}<div><small>${nova ? `Nova ${nome}` : `${nome} de destino`}</small><b>${esc(d.objeto)}</b></div><button class="btn sm" data-q="trocar">Trocar ${nome}</button></div>${V.erroD ? `<p class="hint" style="color:#b91c1c">${esc(V.erroD)}</p>` : ''}`;
        }
        const itens = (todas || []).filter(t => full(t).toLowerCase().includes(V.buscaD.toLowerCase()))
            .map(t => `<button class="cq-item ${full(t) === d.objeto ? 'on' : ''}" data-q="escolher" data-v="${esc(full(t))}">${ic('db', 14)}<span>${esc(full(t))}</span></button>`).join('');
        return `<div class="cq-escolha">
    ${V.erroD ? `<p class="hint" style="color:#b91c1c">${esc(V.erroD)}</p>` : `<small>${todas ? `${todas.length} ${nome}(s) encontrada(s). Selecione a que vai receber os dados.` : 'Carregando…'}</small>`}
    <input data-q="buscaD" placeholder="Filtrar…" value="${esc(V.buscaD)}">
    <div class="cq-destinos">${itens || '<p class="hint">Nada encontrado.</p>'}</div>
    <div class="row"><input id="cq-nova" placeholder="ou digite o nome de uma nova ${nome}"><button class="btn fit" data-q="novatab">Criar</button></div></div>`;
    }

    async function escolher(nome) {
        const d = P().destino;
        if (nome !== d.objeto || !d.campos.length) {
            d.objeto = nome; d.mapa = []; d.campos = []; d.mapaChave = chaveMapa();
            dirty(); await carregarDestino();
        }
        V.trocando = false; V.buscaD = ''; render();
    }

    function ponto(el, base, lado) {
        const r = el.getBoundingClientRect(), b = base.getBoundingClientRect();
        return { x: (lado ? r.right : r.left) - b.left + base.scrollLeft, y: r.top + r.height / 2 - b.top + base.scrollTop };
    }
    const curva = (a, b, da = 1, db = -1) => `M${a.x},${a.y} C${a.x + 60 * da},${a.y} ${b.x + 60 * db},${b.y} ${b.x},${b.y}`;
    const acha = (raiz, port, c, t) => [...raiz.querySelectorAll(`[data-port="${port}"]`)].find(e => e.dataset.c === c && (!t || e.dataset.t === t));

    function linhas() {
        const base = $('.cq-canvas') || $('.cq-map'); if (!base) return;
        const svg = base.querySelector('.cq-svg'), q = P().consulta, d = P().destino;
        svg.style.width = svg.style.height = '0';
        const w = base.scrollWidth, h = base.scrollHeight;
        svg.style.width = w + 'px'; svg.style.height = h + 'px';
        let out = '', pills = '';
        if (base.classList.contains('cq-canvas')) {
            q.joins.forEach((j, i) => {
                const a = acha(base, 'q', j.a.c, j.a.t), b = acha(base, 'q', j.b.c, j.b.t); if (!a || !b) return;
                const inv = tab(j.a.t).x > tab(j.b.t).x, p1 = ponto(a, base, !inv), p2 = ponto(b, base, inv);
                out += `<path d="${curva(p1, p2, inv ? -1 : 1, inv ? 1 : -1)}"/>`;
                pills += `<div class="cq-pill" style="left:${(p1.x + p2.x) / 2}px;top:${(p1.y + p2.y) / 2}px"><select data-q="join" data-i="${i}">${opts(JOINS, j.tipo)}</select><button data-q="deljoin" data-i="${i}">×</button></div>`;
            });
            base.querySelector('.cq-pills').innerHTML = pills;
        } else {
            const tipos = Object.fromEntries(saidas().map(s => [s.nome, s.tipo]));
            d.mapa.forEach((m, i) => {
                const a = acha(base, 'o', m.de), b = acha(base, 'd', m.para); if (!a || !b) return;
                const alvo = d.campos.find(c => c.nome === m.para)?.tipo;
                const alerta = alvo && alvo !== 'texto' && alvo !== tipos[m.de];
                out += `<path class="${alerta ? 'alerta' : ''}" d="${curva(ponto(a, base, true), ponto(b, base, false))}" data-q="dellig" data-i="${i}"><title>${esc(m.de)} → ${esc(m.para)}${alerta ? ' (tipos diferentes: será convertido na gravação)' : ''}</title></path>`;
            });
        }
        svg.innerHTML = out;
    }

    function ligar(de, para) {
        const d = P().destino;
        d.mapa = d.mapa.filter(m => m.para !== para);
        d.mapa.push({ de, para });
        const ordem = d.campos.map(c => c.nome);
        d.mapa.sort((a, b) => ordem.indexOf(a.para) - ordem.indexOf(b.para));
        d.mapaChave = chaveMapa();
    }

    async function atualizarAba() {
        if (!banco() || !definida(P())) { V.sql = ''; return; }
        if (V.aba === 'sql' && !V.sql) {
            try { V.sql = await Bridge.call('consulta.sql', { processo: P() }); } catch (e) { V.sql = e.message; }
            render();
        }
        if (V.aba === 'res' && !V.res && !V.carregando) {
            V.carregando = true; render();
            try { V.res = await call('run.preview', { processo: P() }); } catch { }
            V.carregando = false; render();
        }
    }

    const acoes = {
        trocar: () => { V.trocando = true; render(); },
        escolher: b => escolher(b.dataset.v),
        novatab: () => {
            const nome = $('#cq-nova').value.trim();
            if (!nome) return;
            const igual = (V.tabD[P().destino.conexaoId] || []).find(t => full(t).toLowerCase() === nome.toLowerCase());
            return escolher(igual ? full(igual) : nome);
        },
        lateral: () => {
            V.recolhida = !V.recolhida;
            try { localStorage.setItem(CHAVE_LATERAL, V.recolhida ? '1' : '0'); } catch { }
            render();
        },
        passo: b => { V.passo = b.dataset.v; render(); if (V.passo === 'mapa') carregarListaDestino(); },
        aba: b => { V.aba = b.dataset.v; render(); atualizarAba(); },
        executar: () => {
            if (P().destino.conexaoId && !P().destino.mapa.length) toast('Nenhum campo ligado: a gravação vai casar os campos pelo nome.');
            ctx.go('gerenciador'); executar();
        },
        add: async b => {
            if (!banco() && P().consulta.tabelas.length) P().consulta.tabelas = [];
            try { await addTabela(+b.dataset.i); } catch { }
        },
        deltab: b => {
            const q = P().consulta, id = b.dataset.t;
            q.tabelas = q.tabelas.filter(t => t.id !== id);
            q.campos = q.campos.filter(c => c.t !== id);
            q.filtros = q.filtros.filter(f => f.t !== id);
            q.joins = q.joins.filter(j => j.a.t !== id && j.b.t !== id);
            sincronizarAbas();
            mudou();
        },
        deljoin: b => { P().consulta.joins.splice(+b.dataset.i, 1); mudou(); },
        delcampo: b => { P().consulta.campos.splice(+b.dataset.i, 1); mudou(); },
        sobe: b => mover(+b.dataset.i, -1),
        desce: b => mover(+b.dataset.i, 1),
        addfiltro: () => { const t = P().consulta.tabelas[0], c = t.cols[0]; P().consulta.filtros.push({ t: t.id, c: c.nome, tipo: c.tipo, agg: '', op: '=', valor: '', e: 'e' }); mudou(); },
        delfiltro: b => { P().consulta.filtros.splice(+b.dataset.i, 1); mudou(); },
        auto: () => {
            const norm = s => s.normalize('NFD').replace(/[^a-z0-9]/gi, '').toLowerCase(), src = saidas();
            P().destino.campos.forEach(c => {
                const s = src.find(x => norm(x.nome) === norm(c.nome));
                if (s && !P().destino.mapa.some(m => m.para === c.nome)) ligar(s.nome, c.nome);
            });
            dirty(); render();
        },
        limpar: () => { P().destino.mapa = []; dirty(); render(); },
        dellig: b => { P().destino.mapa.splice(+b.dataset.i, 1); dirty(); render(); },
        deldest: b => { const d = P().destino, [c] = d.campos.splice(+b.dataset.i, 1); d.mapa = d.mapa.filter(m => m.para !== c.nome); dirty(); render(); },
        addcampo: () => {
            const nome = $('#cq-novo').value.trim(), d = P().destino;
            if (!nome || d.campos.some(c => c.nome.toLowerCase() === nome.toLowerCase())) return;
            d.campos.push({ nome, tipo: 'texto' }); dirty(); render();
        },
        copiar: () => {
            const d = P().destino;
            saidas().forEach(s => { if (!d.campos.some(c => c.nome === s.nome)) d.campos.push({ nome: s.nome, tipo: s.tipo }); ligar(s.nome, s.nome); });
            dirty(); render();
        },
    };

    function mover(i, d) {
        const l = P().consulta.campos, j = i + d;
        if (j < 0 || j >= l.length) return;
        [l[i], l[j]] = [l[j], l[i]];
        mudou();
    }

    async function alterar(el) {
        const k = el.dataset.q, q = P().consulta, d = P().destino, i = +el.dataset.i;
        if (k === 'campo') { marcarCampo(tab(el.dataset.t), el.dataset.c, el.checked); return mudou(); }
        if (k === 'todos') { const t = tab(el.dataset.t); t.cols.forEach(c => marcarCampo(t, c.nome, el.checked)); return mudou(); }
        if (k === 'distinct') { q.distinct = el.checked; return mudou(); }
        if (k === 'join') { q.joins[i].tipo = el.value; return mudou(); }
        if (k.startsWith('c.')) {
            const c = q.campos[i], antes = nomeSaida(c);
            c[k.slice(2)] = el.value.trim();
            d.mapa.forEach(m => { if (m.de === antes) m.de = nomeSaida(c); });
            return mudou();
        }
        if (k === 'f.campo') { const [t, c] = el.value.split('\u001f'); Object.assign(q.filtros[i], { t, c, tipo: tab(t).cols.find(x => x.nome === c).tipo }); return mudou(); }
        if (k.startsWith('f.')) { q.filtros[i][k.slice(2)] = el.value; return mudou(); }
        if (k === 'modo' || k === 'chave') { d[k] = el.value; dirty(); return render(); }
    }

    document.addEventListener('click', e => {
        const b = e.target.closest('.cq [data-q]');
        if (b && !['INPUT', 'SELECT'].includes(b.tagName)) acoes[b.dataset.q]?.(b);
    });
    document.addEventListener('change', async e => {
        if (!e.target.closest('.cq') || !e.target.dataset.q || e.target.dataset.q === 'busca' || e.target.dataset.q === 'buscaD') return;
        await alterar(e.target);
        atualizarAba();
    });
    document.addEventListener('input', e => {
        const k = e.target.dataset.q;
        if (k !== 'busca' && k !== 'buscaD') return;
        V[k] = e.target.value; render();
        const i = $(`.cq [data-q="${k}"]`); i.focus(); i.setSelectionRange(i.value.length, i.value.length);
    });
    document.addEventListener('pointerdown', e => {
        if (e.button || !e.target.closest('.cq') || e.target.closest('input,select,button')) return;
        const cab = e.target.closest('.cq-card header'), porta = e.target.closest('[data-port]');
        if (cab) { const t = tab(cab.parentElement.dataset.t); arrasto = { t, el: cab.parentElement, dx: e.clientX - t.x, dy: e.clientY - t.y }; }
        else if (porta && porta.dataset.port !== 'd' && (porta.dataset.port === 'o' || banco())) arrasto = { porta };
        else return;
        e.preventDefault();
    });
    document.addEventListener('pointermove', e => {
        if (!arrasto) return;
        if (arrasto.t) {
            const { t, el } = arrasto;
            t.x = Math.max(0, e.clientX - arrasto.dx); t.y = Math.max(0, e.clientY - arrasto.dy);
            el.style.left = t.x + 'px'; el.style.top = t.y + 'px';
            return linhas();
        }
        const base = $('.cq-canvas') || $('.cq-map'), svg = base.querySelector('.cq-svg'), r = base.getBoundingClientRect();
        linhas();
        const a = ponto(arrasto.porta, base, true), b = { x: e.clientX - r.left + base.scrollLeft, y: e.clientY - r.top + base.scrollTop };
        svg.insertAdjacentHTML('beforeend', `<path class="temp" d="${curva(a, b)}"/>`);
    });
    document.addEventListener('pointerup', e => {
        if (!arrasto) return;
        const { t, porta } = arrasto; arrasto = null;
        if (t) return dirty();
        const alvo = document.elementFromPoint(e.clientX, e.clientY)?.closest('[data-port]');
        if (porta.dataset.port === 'o' && alvo?.dataset.port === 'd') { ligar(porta.dataset.c, alvo.dataset.c); dirty(); return render(); }
        if (porta.dataset.port === 'q' && alvo?.dataset.port === 'q' && alvo.dataset.t !== porta.dataset.t) {
            P().consulta.joins.push({ tipo: 'inner', a: { t: porta.dataset.t, c: porta.dataset.c }, b: { t: alvo.dataset.t, c: alvo.dataset.c } });
            mudou(); return atualizarAba();
        }
        linhas();
    });
    window.addEventListener('resize', () => { if (S.page === 'consulta') linhas(); });

    return { abrir, definida, passo: v => { V.passo = v; } };
};