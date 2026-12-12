/* Menu Colunas. Muda só a visualização da grade (Prévia): não altera a origem nem o que a execução grava.
   O layout é guardado por processo neste computador (localStorage). */
window.Colunas = function (ctx) {
    'use strict';
    const { S, A, XL, $, esc, ic, IC, toast, confirmar, openModal, closeModal, renderRight, renderRibbon,
        rbB, rbG, rbC, rbM, rbI, rbH, xlNum, call, conn, dirty, preview, reaplicar, renderLeft, xlSelRange, xlColsSel, xlAutoLargura, xlLargura, RW } = ctx;

    Object.assign(IC, {
        alesq: '<path d="M3 6h18M3 12h11M3 18h15"/>', aldir: '<path d="M3 6h18M10 12h11M6 18h15"/>', alcen: '<path d="M3 6h18M7 12h10M5 18h14"/>',
        mesclar: '<rect x="3" y="5" width="18" height="14" rx="1"/><path d="M7 12h10M10 9l-3 3 3 3M14 9l3 3-3 3"/>',
    });
    IC.pin = '<path d="M12 17v5M9 3h6l-1 6 4 4v2H6v-2l4-4z"/>';
    const CORES = [['Amarelo', '#facc15'], ['Verde', '#22c55e'], ['Azul', '#3b82f6'], ['Rosa', '#ec4899'], ['Laranja', '#f97316'], ['Roxo', '#8b5cf6']];

    const vazio = () => ({ ocultas: [], removidas: [], nomes: {}, cores: {}, centro: [], congelar: '', frzLin: 0, aba: {}, cab1: false, cabLinhas: [], linhasRem: [], cel: {}, mesclas: [], fmt: {} });
    const carregar = id => {
        try { return { ...vazio(), ...JSON.parse((id && localStorage.getItem('da.lay.' + id)) || '{}') }; } catch (e) { return vazio(); }
    };
    const salvar = () => { try { if (S.atual.id) localStorage.setItem('da.lay.' + S.atual.id, JSON.stringify({ ...S.lay, linhasRem: [], cel: {}, mesclas: [] }));   /* cel/mesclas/linhas: só em memória */ } catch (e) { } };
    const nome = c => S.lay.nomes[c] || c;
    const abas = () => [...new Set(Object.values(S.lay.aba))];
    const visivel = c => !S.lay.removidas.includes(c) && (S.lay.aba[c] || '') === S.aba;

    function redesenhar(limparSelecao = true) {
        if (S.aba && !abas().includes(S.aba)) S.aba = '';
        if (limparSelecao) XL.a = XL.f = null;
        salvar(); renderRight(); renderRibbon();
    }
    /* aplica no DOM: nomes, cor, centralização e congelamento */
    function pintar() {
        const t = $('.xl-wrap[data-xl="previa"] table.xl'); if (!t) return;
        const L = S.lay, ths = [...t.querySelectorAll('thead .xl-ch')], hds = [...t.querySelectorAll('thead .xl-hd')], r1 = [...t.querySelectorAll('thead .xl-r1c')];
        const linhas = [...t.querySelectorAll('tbody tr')].map(tr => tr.querySelectorAll('td'));
        const fim = XL.vis.findIndex(ci => XL.cols[ci] === L.congelar);
        let esq = RW;
        XL.vis.forEach((ci, c) => {
            const col = XL.cols[ci], cor = L.cores[col], frz = c <= fim;
            const celulas = [ths[c], hds[c], r1[c], ...linhas.map(l => l[c])];
            /* com cabeçalho: o nome aparece na própria linha de cabeçalho; sem ele, o nome renomeado substitui só a letra */
            const topo = hds[c] || ths[c];
            topo.querySelector('.xl-ct').textContent = hds[c] ? nome(col) : (L.nomes[col] || ths[c].dataset.let);
            topo.title = L.nomes[col] ? `${nome(col)} (original: ${col})` : (hds[c] ? col : ths[c].dataset.let);
            topo.classList.toggle('col-centro', L.centro.includes(col));
            celulas.forEach(el => {
                if (!el) return;
                el.classList.toggle('frz', frz); el.classList.toggle('frz-fim', c === fim);
                el.style.left = frz ? esq + 'px' : '';
                el.style.backgroundColor = cor ? `color-mix(in srgb, ${cor} 28%, var(--card))` : '';
            });
            esq += XL.larg.previa[col] || 140;
        });
        pintarCelulas(linhas);
        /* linhas congeladas: as n primeiras linhas da grade ficam fixas logo abaixo da barra de letras */
        const n = L.frzLin || 0; let topo = t.querySelector('thead')?.offsetHeight || 0;
        t.querySelectorAll('tbody tr').forEach((tr, i) => {
            const f = i < n;
            tr.querySelectorAll('th,td').forEach(el => { el.classList.toggle('frz-r', f); el.classList.toggle('frz-rfim', f && i === n - 1); el.style.top = f ? topo + 'px' : ''; });
            if (f) topo += tr.offsetHeight;
        });
    }

    /* colunas selecionadas na grade; avisa se não houver */
    function selecao() {
        const cols = S.tab === 'previa' && $('.xl-wrap') ? xlColsSel() : [];
        if (!cols.length) toast('Selecione uma ou mais colunas (clique na letra da coluna).', 'err');
        return cols;
    }
    const rodape = (act, rotulo) => () => `<span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="${act}">${ic('check')} ${rotulo}</button>`;

    function congelar() {
        if (S.lay.congelar) { S.lay.congelar = ''; return redesenhar(false); }
        const cols = selecao(); if (!cols.length) return;
        S.lay.congelar = cols.at(-1); redesenhar(false);
    }
    /* congelar linha: fixa no topo as linhas da 1 até a última selecionada (de novo = descongela) */
    function congelarLin() {
        if (S.lay.frzLin) { S.lay.frzLin = 0; return redesenhar(false); }
        const sel = S.tab === 'previa' && $('.xl-wrap') ? xlSelRange() : null;
        if (!sel) return toast('Selecione uma célula ou linha: serão fixas as linhas até ela.', 'err');
        S.lay.frzLin = sel.r2 + 1; redesenhar(false);
    }
    function ocultarMostrar() {
        const sel = S.tab === 'previa' && $('.xl-wrap') ? xlColsSel() : [];
        if (sel.length) { S.lay.ocultas.push(...sel); toast(`${sel.length} coluna(s) oculta(s). Clique em Ocultar/Mostrar sem seleção para reexibir.`); return redesenhar(); }
        const lista = (S.preview?.colunas || []).filter(visivel);
        openModal({
            title: 'Ocultar/Mostrar colunas',
            body: () => `<p class="hint">Marcadas = visíveis.</p><div class="op-cols">${lista.map(c => `<label class="chk"><input type="checkbox" data-colv="${esc(c)}" ${S.lay.ocultas.includes(c) ? '' : 'checked'}> ${esc(nome(c))}</label>`).join('')}</div>`,
            footer: rodape('colok', 'Aplicar'),
        });
    }
    async function remover() {
        const cols = selecao(); if (!cols.length) return;
        if (!await confirmar(`Remover da grade: ${cols.map(nome).join(', ')}? A origem e o destino não mudam.`, 'Remover')) return;
        S.lay.removidas.push(...cols); redesenhar();
    }
    function ajustar(btn) {
        if (!$('.xl-wrap')) return;
        const t = btn?.dataset?.t, s = t === 'todas' ? null : xlSelRange();
        if (t === 'padrao') { XL.larg[XL.kind] = {}; return renderRight(); }
        if (t === 'sel' && !s) return toast('Selecione uma ou mais colunas.', 'err');
        const alvo = s ? XL.vis.slice(s.c1, s.c2 + 1) : XL.vis;
        alvo.forEach(ci => {
            const titulo = nome(XL.cols[ci]).length * 8 + 44;       // nome renomeado também precisa caber
            xlLargura(ci, Math.min(420, Math.max(xlAutoLargura(ci), titulo)));
        });
    }
    function centralizar() {
        const cols = selecao(); if (!cols.length) return;
        const todas = cols.every(c => S.lay.centro.includes(c));
        S.lay.centro = S.lay.centro.filter(c => !cols.includes(c));
        if (!todas) S.lay.centro.push(...cols);
        redesenhar(false);
    }
    let alvo = [];
    function renomear() {
        const cols = selecao(); if (!cols.length) return;
        alvo = [cols[0]];
        openModal({
            title: 'Renomear cabeçalho',
            body: () => `<label class="lbl">Novo nome de “${esc(alvo[0])}” (vazio = nome original)</label><input id="colnome" value="${esc(nome(alvo[0]))}" maxlength="120" autocomplete="off">`,
            footer: rodape('colnomeok', 'Renomear'),
        });
        $('#colnome').select();
    }
    function cor() {
        alvo = selecao(); if (!alvo.length) return;
        openModal({
            title: 'Cor de fundo',
            body: () => `<div class="col-cores">${CORES.map(([n, v]) => `<button data-act="colpintar" data-v="${v}" title="${n}" style="background:${v}"></button>`).join('')}</div>
          <label class="lbl">Outra cor</label><input type="color" id="colcor" value="#22c55e">`,
            footer: () => `<button class="btn" data-act="colpintar" data-v="">Sem cor</button><span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="colpintar">${ic('check')} Aplicar outra cor</button>`,
        });
    }
    function mover() {
        alvo = selecao(); if (!alvo.length) return;
        const destinos = ['', ...abas()].filter(a => a !== S.aba);
        openModal({
            title: 'Mover para aba…',
            body: () => `<p>${alvo.map(c => esc(nome(c))).join(', ')}</p>${destinos.length ? `<div class="col-destinos">${destinos.map(a => `<button class="btn" data-act="colmover" data-v="${esc(a)}">${esc(a || 'Prévia')}</button>`).join('')}</div>` : ''}
          <label class="lbl">Nova aba</label><input id="colaba" value="Aba ${abas().length + 2}" maxlength="40" autocomplete="off">`,
            footer: rodape('colmover', 'Mover para a nova aba'),
        });
    }

    Object.assign(A, {
        colfrz: congelar, linfrz: congelarLin, colocu: ocultarMostrar, colrem: remover, colaj: ajustar, colcen: centralizar, colren: renomear, colcor: cor, colmov: mover,
        coldesf: () => { S.lay.removidas = []; redesenhar(); },
        colok: () => {
            document.querySelectorAll('[data-colv]').forEach(i => {
                const c = i.dataset.colv; S.lay.ocultas = S.lay.ocultas.filter(x => x !== c); if (!i.checked) S.lay.ocultas.push(c);
            });
            closeModal(); redesenhar();
        },
        colnomeok: () => {
            const novo = $('#colnome').value.trim(), c = alvo[0];
            if ((S.preview?.colunas || []).some(x => x !== c && nome(x).toLowerCase() === (novo || c).toLowerCase())) return toast('Já existe uma coluna com esse nome.', 'err');
            if (novo && novo !== c) S.lay.nomes[c] = novo; else delete S.lay.nomes[c];
            closeModal(); redesenhar(false);
        },
        colpintar: b => {
            const v = b.dataset.v ?? $('#colcor').value;
            alvo.forEach(c => { if (v) S.lay.cores[c] = v; else delete S.lay.cores[c]; });
            closeModal(); redesenhar(false);
        },
        colmover: b => {
            const destino = b.dataset.v ?? $('#colaba').value.trim();
            if (b.dataset.v === undefined && (!destino || destino.toLowerCase() === 'prévia')) return toast('Informe um nome para a nova aba.', 'err');
            alvo.forEach(c => { if (destino) S.lay.aba[c] = destino; else delete S.lay.aba[c]; if (S.lay.congelar === c) S.lay.congelar = ''; });
            closeModal(); redesenhar();
        },
        colaba: b => { S.tab = 'previa'; S.aba = b.dataset.v; XL.a = XL.f = null; renderRight(false); renderRibbon(); },
    });

    /* ------------------------------------------------------------------ menu Linhas */
    const fora = () => new Set([...S.lay.linhasRem, ...S.lay.cabLinhas]);
    const indice = ri => S.preview?.indices?.[ri] ?? ri;
    async function atualizar() { XL.a = XL.f = null; salvar(); await reaplicar(); renderRight(); renderRibbon(); }
    function gradePronta() {
        if (S.tab !== 'previa' || !$('.xl-wrap')) { toast('Abra a Prévia com os dados carregados.', 'err'); return false; }
        if (S.filtro) { toast('Limpe o filtro antes desta operação.', 'err'); return false; }
        return true;
    }
    /* A primeira linha da grade vira o nome das colunas e sai dos dados. Cada clique promove a linha seguinte
       (arquivos com título antes do cabeçalho precisam de dois cliques). */
    async function cabecalho() {
        if (!gradePronta()) return;
        if (!S.lay.cab1 && !S.lay.cabLinhas.length) { S.lay.cab1 = true; return atualizar(); }   // 1º clique: a linha 1 (nomes lidos) vira o cabeçalho no lugar de A, B, C…
        const pv = S.preview, ja = fora(), dados = S.modo === 'original' ? pv.original : pv.corrigido;
        const ri = dados.findIndex((_, i) => !ja.has(indice(i))); if (ri < 0) return toast('Não há linhas para usar como cabeçalho.', 'err');
        const usados = new Set(), nomes = {};
        pv.colunas.forEach((col, i) => {
            const base = String(dados[ri][i] ?? '').trim() || nome(col); let n = base, k = 2;    // célula vazia: mantém o nome atual
            while (usados.has(n.toLowerCase())) n = `${base} (${k++})`;
            usados.add(n.toLowerCase()); if (n !== col) nomes[col] = n;
        });
        S.lay.nomes = nomes; S.lay.cabLinhas.push(indice(ri)); await atualizar();
    }
    async function desfazerCabecalho() {
        if (!gradePronta()) return;
        S.lay.cab1 = false; S.lay.cabLinhas = []; S.lay.nomes = {}; await atualizar();
    }
    async function removerLinhas() {
        if (!gradePronta()) return;
        const s = xlSelRange(); if (!s) return toast('Selecione uma ou mais linhas (clique no número da linha).', 'err');
        const linhas = XL.ord.slice(s.r1, s.r2 + 1).map(indice);
        S.lay.linhasRem.push(...linhas); toast(`${linhas.length} linha(s) oculta(s). Use Ocultar/Mostrar > Mostrar todas para reexibir.`); await atualizar();
    }
    Object.assign(A, {
        lincab: cabecalho, lincabdesf: desfazerCabecalho, linrem: removerLinhas,
        lindesf: () => { S.lay.linhasRem = []; return atualizar(); },
    });
    /* ------------------------------------------------------------------ menu Células */
    const chave = (ri, ci) => indice(ri) + '|' + XL.cols[ci];
    function pintarCelulas(linhas) {
        linhas.forEach(l => l.forEach(td => { td.rowSpan = 1; td.colSpan = 1; td.style.display = ''; td.style.textAlign = ''; td.classList.remove('mesclada'); }));
        if (S.filtro) return;                   // linhas filtradas não têm posição conhecida na origem
        const L = S.lay;
        linhas.forEach((l, r) => l.forEach((td, c) => {
            const e = L.cel[chave(XL.ord[r], XL.vis[c])]; if (!e) return;
            if (e.cor) td.style.backgroundColor = `color-mix(in srgb, ${e.cor} 28%, var(--card))`;
            if (e.al) td.style.textAlign = e.al;
        }));
        const posLinha = new Map(XL.ord.map((ri, r) => [indice(ri), r])), posCol = new Map(XL.vis.map((ci, c) => [XL.cols[ci], c]));
        const seguidas = p => p.every(x => x !== undefined) && Math.max(...p) - Math.min(...p) === p.length - 1;
        L.mesclas.forEach(m => {
            const rs = m.linhas.map(x => posLinha.get(x)), cs = m.cols.map(x => posCol.get(x));
            if (!seguidas(rs) || !seguidas(cs)) return;       // classificação/ocultação separou o bloco: não desenha
            const r0 = Math.min(...rs), c0 = Math.min(...cs), a = linhas[r0]?.[c0]; if (!a) return;
            a.rowSpan = rs.length; a.colSpan = cs.length; a.classList.add('mesclada');
            rs.forEach(r => cs.forEach(c => { if (r !== r0 || c !== c0) linhas[r][c].style.display = 'none'; }));
        });
    }
    /* seleção na grade como posições de origem */
    function bloco() {
        if (!gradePronta()) return null;
        const s = xlSelRange(); if (!s) { toast('Selecione uma ou mais células.', 'err'); return null; }
        return { linhas: XL.ord.slice(s.r1, s.r2 + 1).map(indice), cols: XL.vis.slice(s.c1, s.c2 + 1).map(ci => XL.cols[ci]) };
    }
    function marcar(b, prop, valor) {
        b.linhas.forEach(l => b.cols.forEach(c => {
            const k = l + '|' + c, e = S.lay.cel[k] ||= {};
            if (valor) e[prop] = valor; else delete e[prop];
            if (!e.cor && !e.al) delete S.lay.cel[k];
        }));
    }
    const cruza = (m, b) => m.linhas.some(l => b.linhas.includes(l)) && m.cols.some(c => b.cols.includes(c));
    function alinhar(al) { const b = bloco(); if (!b) return; marcar(b, 'al', al); pintar(); }
    let blocoCor = null;
    function corCelulas() {
        blocoCor = bloco(); if (!blocoCor) return;
        openModal({
            title: 'Cor de fundo das células',
            body: () => `<div class="col-cores">${CORES.map(([n, v]) => `<button data-act="celpintar" data-v="${v}" title="${n}" style="background:${v}"></button>`).join('')}</div>
          <label class="lbl">Outra cor</label><input type="color" id="colcor" value="#22c55e">`,
            footer: () => `<button class="btn" data-act="celpintar" data-v="">Sem cor</button><span class="sp"></span><button class="btn" data-act="mclose">Cancelar</button><button class="btn pri" data-act="celpintar">${ic('check')} Aplicar outra cor</button>`,
        });
    }
    function mesclar() {
        const b = bloco(); if (!b) return;
        if (b.linhas.length * b.cols.length < 2) return toast('Selecione pelo menos duas células.', 'err');
        S.lay.mesclas = S.lay.mesclas.filter(m => !cruza(m, b)); S.lay.mesclas.push(b);
        const s = xlSelRange(); XL.a = XL.f = { r: s.r1, c: s.c1 }; redesenhar(false);
    }
    function desmesclar() {
        const b = bloco(); if (!b) return;
        const antes = S.lay.mesclas.length; S.lay.mesclas = S.lay.mesclas.filter(m => !cruza(m, b));
        if (antes === S.lay.mesclas.length) return toast('Não há células mescladas na seleção.', 'err');
        redesenhar(false);
    }
    /* setas do teclado não param em célula coberta por mesclagem */
    function pular(r, c, de) {
        const dr = Math.sign(r - de.r), dc = Math.sign(c - de.c);
        while (XL.cells[r]?.[c]?.style.display === 'none') {
            if (!(dr || dc) || !XL.cells[r + dr]?.[c + dc]) return de;
            r += dr; c += dc;
        }
        return { r, c };
    }

    /* ------------------------------------------------------------------ menu Formatar (por coluna) */
    const FMT = { numero: 'Número', decimal: 'Decimal', moeda: 'Moeda', data: 'Data' };
    function formatar(v, col) {
        const f = S.lay.fmt[col]; if (!f || v == null) return v;
        const s = String(v).trim(); if (!s) return v;
        if (f === 'data') {
            let m = s.match(/^(\d{4})-(\d{2})-(\d{2})/); if (m) return `${m[3]}/${m[2]}/${m[1]}`;
            m = s.match(/^(\d{1,2})[\/.-](\d{1,2})[\/.-](\d{4})/); return m ? `${m[1].padStart(2, '0')}/${m[2].padStart(2, '0')}/${m[3]}` : v;
        }
        const n = xlNum(s.replace(/^R\$\s*/, '')); if (n == null) return v;      // o que não é número fica como está
        if (f === 'moeda') return n.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
        const casas = f === 'decimal' ? 2 : 0;
        return n.toLocaleString('pt-BR', { minimumFractionDigits: casas, maximumFractionDigits: casas });
    }
    function aplicarFormato(tipo) {
        const cols = selecao(); if (!cols.length) return;
        cols.forEach(c => { if (tipo) S.lay.fmt[c] = tipo; else delete S.lay.fmt[c]; });
        redesenhar(false);
    }

    Object.assign(A, {
        celcor: corCelulas, celesq: () => alinhar('left'), celdir: () => alinhar('right'), celcen: () => alinhar('center'),
        celmes: mesclar, celdes: desmesclar,
        celpintar: b => { marcar(blocoCor, 'cor', b.dataset.v ?? $('#colcor').value); closeModal(); pintar(); },
        fmtcol: b => aplicarFormato(b.dataset.v),
    });
    /* ------------------------------------------------------------------ aba Planilha (Colunas + Linhas + Células + Formato)
       Botões pequenos empilhados de 3 em 3, como no Excel; "Desfazer…" só aparece quando há o que desfazer. */
    const ribbon = () => {
        const dis = !S.preview || S.tab !== 'previa' || !!S.busy, L = S.lay, nRem = L.removidas.length, nLin = L.linhasRem.length;
        const b = (act, ico, lbl, tip, o = {}) => rbB(act, ico, lbl, { dis, tip, ...o });
        const m = (ico, lbl, itens, tip, o = {}) => rbM(ico, lbl, itens, { dis, tip, cls: 'fecha', ...o });
        const fm = (v, l, ex, tip) => rbI('fmtcol', l, { a: `data-v="${v}"`, ex, tip });          // só muda a exibição na grade
        const rg = (op, l, ex, tip) => rbI('xlop', l, { a: `data-op="${op}"`, sel: 1, ex, tip });  // vira regra de correção
        return rbG('Colunas',
                rbC(b('colren', 'edit', 'Renomear', 'Renomeia a primeira coluna selecionada'), b('colocu', 'eye', 'Ocultar / Mostrar', 'Com seleção: oculta. Sem seleção: escolhe o que mostrar'), b('colrem', 'trash', 'Remover', 'Tira as colunas selecionadas da grade')),
                rbC(b('colfrz', 'pin', L.congelar ? 'Descongelar' : 'Congelar', 'Fixa as colunas até a selecionada', { on: !!L.congelar }),
                    m('resize', 'Auto ajuste', rbI('colaj', 'Colunas selecionadas', { a: 'data-t="sel"', ico: 'resize' }) + rbI('colaj', 'Todas as colunas', { a: 'data-t="todas"', ico: 'resize' }) + '<hr>' + rbI('colaj', 'Largura padrão', { a: 'data-t="padrao"', ico: 'refresh' }), 'Largura das colunas'),
                    b('colmov', 'layers', 'Mover para aba…', 'Leva as colunas para outra aba da planilha')),
                nRem ? rbC(b('coldesf', 'refresh', `Desfazer remoção (${nRem})`, 'Traz de volta as colunas removidas')) : '')
            + rbG('Linhas',
                rbC(b('lincab', 'table', 'Linha como cabeçalho', 'A linha 1 passa a ser o cabeçalho, no lugar de A, B, C… Cada novo clique promove a linha seguinte'),
                    b('linfrz', 'pin', L.frzLin ? 'Descongelar linha' : 'Congelar linha', 'Fixa no topo as linhas até a linha selecionada', { on: !!L.frzLin }),
                    m('eye', 'Ocultar / Mostrar', rbI('linrem', 'Ocultar linhas selecionadas', { ico: 'x' }) + rbI('lindesf', `Mostrar todas${nLin ? ` (${nLin} oculta${nLin > 1 ? 's' : ''})` : ''}`, { ico: 'eye', a: nLin ? '' : 'disabled' }), 'Oculta as linhas selecionadas ou volta a mostrar as ocultas')),
                L.cab1 || L.cabLinhas.length ? rbC(b('lincabdesf', 'refresh', 'Desfazer cabeçalho', 'Volta aos nomes originais')) : '')
            + rbG('Aparência',
                rbC(m('wand', 'Cor', rbI('colcor', 'Cor da coluna…', { ico: 'wand' }) + rbI('celcor', 'Cor das células…', { ico: 'wand' }), 'Cor de fundo'),
                    m('alesq', 'Alinhar', rbI('celesq', 'Esquerda', { ico: 'alesq' }) + rbI('celcen', 'Centro', { ico: 'alcen' }) + rbI('celdir', 'Direita', { ico: 'aldir' }), 'Alinhamento do conteúdo das células'),
                    m('mesclar', 'Mesclar', rbI('celmes', 'Mesclar células', { ico: 'mesclar' }) + rbI('celdes', 'Desmesclar', { ico: 'table' }), 'Juntar ou separar células')))
            + rbG('Texto, número e data',
                rbC(m('', 'Texto', rbH('Corrigir (vira regra)') + rg('trim', 'Remover espaços', '‹A›', 'Remove espaços das pontas') + rg('upper', 'MAIÚSCULAS', 'ABC') + rg('lower', 'minúsculas', 'abc') + rg('title', 'Nome Próprio', 'Ab Cd'), 'Padronização de texto', { g: 'Ab' }),
                    m('', 'Número', rbH('Exibir na grade') + fm('numero', 'Inteiro', '1.235', 'Inteiro com separador de milhar') + fm('decimal', 'Decimal', '1.234,50', 'Duas casas decimais') + fm('moeda', 'Moeda', 'R$ 1.234,50', 'Real (R$)') + fm('', 'Geral (como está)', '', 'Volta a mostrar o valor como está')
                        + '<hr>' + rbH('Corrigir (vira regra)') + rg('numberbr', 'Número pt-BR → decimal', '1.234,50 → 1234.50') + rg('digits', 'Manter somente dígitos', '12a3 → 123'), 'Formato e correção de números', { g: '123' }),
                    m('', 'Data', rbH('Exibir na grade') + fm('data', 'dd/MM/aaaa', '31/12/2026', 'Mostra a data no padrão brasileiro') + fm('', 'Geral (como está)', '', 'Volta a mostrar o valor como está')
                        + '<hr>' + rbH('Corrigir (vira regra)') + rg('date', 'dd/MM/aaaa → yyyy-MM-dd', '2026-12-31', 'Converte a data para o padrão ISO'), 'Formato e correção de datas', { g: '31/12' })),
                rbC(rbB('xlrm', 'trash', 'Remover duplicados', { dis: 1, a: 'data-t="dup" data-needsel', tip: 'Cria a regra com as colunas selecionadas como chave' }),
                    rbB('xlmais', 'wand', 'Mais correções…', { dis: 1, a: 'data-needsel', tip: 'Substituir texto, regex, valor padrão…' })));
    };
    const botoesAbas = () => abas().map(a => `<button class="stab ${S.tab === 'previa' && S.aba === a ? 'on' : ''}" data-act="colaba" data-v="${esc(a)}">${ic('layers', 14)}${esc(a)}</button>`).join('');

    return { vazio, carregar, salvar, nome, visivel, pintar, ribbon, formatar, pular, fora, botoesAbas };
};
