/* Operações sobre os dados: filtro avançado, restaurar, contar duplicados, tabela dinâmica, encoding e análise inteligente.
   Tudo roda no navegador. O que precisa valer na execução vira regra em "correcoes", que o C# já conhece. */
window.Operacoes = function (ctx) {
    'use strict';
    const { S, A, XL, $, esc, ic, IC, xlNum, call, toast, dirty, conn, preview, confirmar,
        openModal, closeModal, renderLeft, renderRight, renderRibbon, renderFoot, rbB, rbG, rbC } = ctx;

    Object.assign(IC, {
        filter: '<path d="M3 4h18l-7 8v6l-4 2v-8z"/>',
        table: '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 10h18M9 4v16"/>',
    });

    const MAX_TELA = 2000;                          // máximo de linhas filtradas desenhadas na grade
    const txt = v => v == null ? '' : String(v);
    const n0 = n => n.toLocaleString('pt-BR');
    const novaRegra = (regra, coluna, params = {}) => ({ id: Math.random().toString(36).slice(2, 8), coluna, regra, params, ativa: true });

    /* Todas as linhas ('cubo.dados'). Se não der, cai na prévia e marca como parcial. bruto = sem correções. */
    async function dados(bruto) {
        if (S.busy) { toast('Aguarde o término da operação em andamento.', 'err'); return null; }
        if (!S.preview) await preview();
        const pv = S.preview, proc = S.atual; if (!pv) return null;
        const processo = bruto ? { ...proc, correcoes: [], edicoes: [] } : proc;
        let linhas, colunas = pv.colunas;
        try {
            const r = await window.Bridge.call('cubo.dados', { processo, limite: 1000000, somenteCorrigido: true });
            linhas = r.corrigido; colunas = r.colunas || colunas;
            const fora = ctx.linhasFora(); if (fora.size && r.indices) linhas = linhas.filter((_, k) => !fora.has(r.indices[k]));
        } catch (e) { const fora = ctx.linhasFora(); linhas = (bruto ? pv.original : pv.corrigido).filter((_, k) => !fora.has(pv.indices?.[k] ?? k)); }
        if (S.atual !== proc) return null;          // trocou de aba durante a leitura
        const total = (bruto ? pv.lidas : pv.lidas - (pv.removidas || 0)) - ctx.linhasFora().size;
        return { colunas, linhas, total, parcial: linhas.length < total };
    }
    const avisoParcial = d => d.parcial ? `<p class="hint op-warn">Atenção: analisadas apenas ${n0(d.linhas.length)} de ${n0(d.total)} linhas.</p>` : '';
    const rodape = (extra = '') => `${extra}<span class="sp"></span><button class="btn" data-act="mclose">Fechar</button>`;

    /* ------------------------------------------------------------------ filtro avançado */
    const OPS_F = {
        contem: 'contém', naocontem: 'não contém', igual: 'é igual a', diferente: 'é diferente de', comeca: 'começa com', termina: 'termina com',
        maior: 'maior que', menor: 'menor que', entre: 'está entre', vazio: 'está vazio', naovazio: 'não está vazio',
    };
    const dataNum = v => {
        const s = txt(v).trim(); let m = s.match(/^(\d{2})\/(\d{2})\/(\d{4})$/); if (m) return +(m[3] + m[2] + m[1]);
        m = s.match(/^(\d{4})-(\d{2})-(\d{2})/); return m ? +(m[1] + m[2] + m[3]) : null;
    };
    function comparar(a, b) {
        const da = dataNum(a), db = dataNum(b); if (da != null && db != null) return da - db;
        const na = xlNum(a), nb = xlNum(b); if (na != null && nb != null) return na - nb;
        return txt(a).localeCompare(txt(b), 'pt-BR', { sensitivity: 'base' });
    }
    function atende(v, c) {
        const s = txt(v).toLocaleLowerCase('pt-BR'), q = txt(c.val).toLocaleLowerCase('pt-BR'), vazio = !s.trim();
        switch (c.op) {
            case 'contem': return s.includes(q); case 'naocontem': return !s.includes(q);
            case 'igual': return s === q; case 'diferente': return s !== q;
            case 'comeca': return s.startsWith(q); case 'termina': return s.endsWith(q);
            case 'maior': return !vazio && comparar(v, c.val) > 0; case 'menor': return !vazio && comparar(v, c.val) < 0;
            case 'entre': return !vazio && comparar(v, c.val) >= 0 && comparar(v, c.val2) <= 0;
            case 'vazio': return vazio; case 'naovazio': return !vazio;
            default: return true;
        }
    }
    function filtrar(d, f) {
        const idx = f.conds.map(c => d.colunas.indexOf(c.col));
        if (idx.some(i => i < 0)) return null;
        const t = (c, k, l) => atende(l[idx[k]], c);
        return { ...f, linhas: d.linhas.filter(l => f.junta === 'ou' ? f.conds.some((c, k) => t(c, k, l)) : f.conds.every((c, k) => t(c, k, l))), total: d.linhas.length, parcial: d.parcial };
    }
    function mostrarFiltro(f) {
        S.filtro = f; S.tab = 'previa'; S.modo = 'corrigido'; XL.a = XL.f = null; renderRight(false); renderRibbon(); renderFoot();
    }
    async function reaplicar() {                    // depois de reler a origem
        if (!S.filtro) return;
        const d = await dados(false); if (!d || !S.filtro) return;
        S.filtro = filtrar(d, S.filtro); renderRight(false); renderRibbon();
    }

    let F = null;                                   // estado do modal de filtro
    function corpoFiltro() {
        const opt = (lista, cur) => lista.map(([k, v]) => `<option value="${esc(k)}" ${k === cur ? 'selected' : ''}>${esc(v)}</option>`).join('');
        return `<label class="lbl">Mostrar as linhas que atendam</label><select data-fj>${opt([['e', 'TODAS as condições (E)'], ['ou', 'QUALQUER condição (OU)']], F.junta)}</select>
      ${F.conds.map((c, i) => `<div class="op-cond" data-i="${i}"><select data-fk="col">${opt(F.d.colunas.map(n => [n, ctx.nomeCol(n)]), c.col)}</select>
        <select data-fk="op">${opt(Object.entries(OPS_F), c.op)}</select>
        ${c.op === 'vazio' || c.op === 'naovazio' ? '' : `<input data-fk="val" value="${esc(c.val)}" placeholder="Valor">`}
        ${c.op === 'entre' ? `<input data-fk="val2" value="${esc(c.val2)}" placeholder="até">` : ''}
        <button class="ibtn" data-act="opfdel" data-i="${i}" title="Remover condição" ${F.conds.length === 1 ? 'disabled' : ''}>${ic('trash', 15)}</button></div>`).join('')}
      <button class="btn sm" data-act="opfadd">${ic('plus', 14)} Adicionar condição</button>${avisoParcial(F.d)}
      <p class="hint">O filtro só muda o que aparece na grade: não altera a origem nem o que será gravado no destino.</p>`;
    }
    function janelaFiltro() {
        openModal({
            title: 'Filtro avançado', body: corpoFiltro,
            footer: () => rodape(S.filtro ? '<button class="btn" data-act="opflimpar">Limpar filtro</button>' : '').replace('>Fechar</button>', `>Cancelar</button><button class="btn pri" data-act="opfaplicar">${ic('check')} Filtrar</button>`),
        });
    }
    async function filtro() {
        const d = await dados(false); if (!d) return;
        const nova = () => ({ col: d.colunas[0], op: 'contem', val: '', val2: '' });
        const atual = S.filtro && S.filtro.conds.every(c => d.colunas.includes(c.col)) ? S.filtro : null;
        F = { d, nova, junta: atual?.junta || 'e', conds: atual ? atual.conds.map(c => ({ ...c })) : [nova()] };
        janelaFiltro();
    }
    const limparFiltro = () => { S.filtro = null; XL.a = XL.f = null; renderRight(false); renderRibbon(); };

    /* ------------------------------------------------------------------ restaurar dados */
    async function restaurar() {
        const p = S.atual, ne = (p.edicoes || []).length, nr = p.correcoes.length;
        if (!await confirmar(`Voltar aos dados originais da origem? Serão descartadas ${nr} correção(ões) e ${ne} edição(ões) manual(is), além do filtro, da classificação e das mudanças nas colunas. Cubo e destino são mantidos.`, 'Restaurar')) return;
        p.correcoes = []; p.edicoes = []; S.filtro = null; S.modo = 'corrigido';
        S.lay = ctx.novoLayout(); S.aba = ''; ctx.salvarLayout(); XL.sort.previa = null; XL.a = XL.f = null;
        dirty(); renderLeft(); S.tab = 'previa'; await preview();
    }

    /* ------------------------------------------------------------------ contar duplicados */
    let D = null;
    function calcDup() {
        const idx = D.d.colunas.map((n, i) => D.cols.has(n) ? i : -1).filter(i => i >= 0), g = new Map();
        if (idx.length) D.d.linhas.forEach(l => {
            const vals = idx.map(i => D.solto ? txt(l[i]).trim().replace(/\s+/g, ' ').toLocaleLowerCase('pt-BR') : l[i]);
            const k = JSON.stringify(vals), x = g.get(k);
            if (x) x.linhas.push(l); else g.set(k, { vals: idx.map(i => l[i]), linhas: [l] });
        });
        D.idx = idx;
        D.grupos = [...g.values()].filter(x => x.linhas.length > 1).sort((a, b) => b.linhas.length - a.linhas.length);
    }
    function corpoDup() {
        calcDup();
        const sobra = D.grupos.reduce((s, x) => s + x.linhas.length - 1, 0);
        return `<label class="lbl">Comparar pelas colunas</label><div class="op-cols">${D.d.colunas.map(n => `<label class="chk"><input type="checkbox" data-dc="${esc(n)}" ${D.cols.has(n) ? 'checked' : ''}> ${esc(ctx.nomeCol(n))}</label>`).join('')}</div>
      <label class="chk"><input type="checkbox" data-ds ${D.solto ? 'checked' : ''}> Ignorar maiúsculas e espaços extras</label>
      <p><b>${n0(D.grupos.length)}</b> valor(es) repetido(s) · <b>${n0(sobra)}</b> linha(s) excedente(s) em ${n0(D.d.linhas.length)} analisadas.</p>
      ${D.grupos.length ? `<div class="op-tab"><table><thead><tr>${D.idx.map(i => `<th>${esc(ctx.nomeCol(D.d.colunas[i]))}</th>`).join('')}<th>Vezes</th></tr></thead><tbody>${D.grupos.slice(0, 200).map(x => `<tr>${x.vals.map(v => `<td>${esc(v)}</td>`).join('')}<td><b>${x.linhas.length}</b></td></tr>`).join('')}</tbody></table></div>` : ''}
      ${D.grupos.length > 200 ? '<p class="hint">Mostrando os 200 mais repetidos.</p>' : ''}${D.solto ? '<p class="hint">Para remover, desmarque “Ignorar maiúsculas e espaços” ou padronize antes com as correções de texto.</p>' : ''}${avisoParcial(D.d)}`;
    }
    async function duplicados() {
        const d = await dados(false); if (!d) return;
        D = { d, cols: new Set(d.colunas), solto: false };
        openModal({
            title: 'Contar duplicados', body: corpoDup,
            footer: () => rodape(D.grupos.length ? `<button class="btn" data-act="opdver">${ic('filter', 15)} Ver linhas na grade</button>${D.solto ? '' : `<button class="btn pri" data-act="opdrem">${ic('trash', 15)} Remover duplicados</button>`}` : ''),
        });
    }

    /* ------------------------------------------------------------------ tabela dinâmica (é o cubo) */
    async function dinamica() {
        if (!S.preview) await preview();
        if (!S.preview) return;
        S.tab = 'cubo'; S.rb = 'cubo'; XL.a = XL.f = null; renderRight(false); renderRibbon();
    }

    /* ------------------------------------------------------------------ encoding */
    const CP1252 = { '€': 0x80, '‚': 0x82, 'ƒ': 0x83, '„': 0x84, '…': 0x85, '†': 0x86, '‡': 0x87, 'ˆ': 0x88, '‰': 0x89, 'Š': 0x8A, '‹': 0x8B, 'Œ': 0x8C, 'Ž': 0x8E, '‘': 0x91, '’': 0x92, '“': 0x93, '”': 0x94, '•': 0x95, '–': 0x96, '—': 0x97, '˜': 0x98, '™': 0x99, 'š': 0x9A, '›': 0x9B, 'œ': 0x9C, 'ž': 0x9E, 'Ÿ': 0x9F };
    const MOJI = new RegExp(`[\\u00C2-\\u00F4][\\u0080-\\u00BF${Object.keys(CP1252).join('')}]{1,3}`, 'g');
    const utf8 = new TextDecoder('utf-8', { fatal: true });
    function decodificar(seq) {                     // "Ã£" -> "ã"; devolve null se não for UTF-8 lido errado
        const b = [...seq].map(c => CP1252[c] ?? c.charCodeAt(0)), n = b[0] >= 0xF0 ? 4 : b[0] >= 0xE0 ? 3 : 2;
        if (b.length < n) return null;
        try { return { de: seq.slice(0, n), para: utf8.decode(new Uint8Array(b.slice(0, n))) }; } catch (e) { return null; }
    }
    function acharEncoding(d) {
        const seqs = new Map(); let perdidos = 0, exemplos = [];
        d.linhas.forEach(l => l.forEach(v => {
            const s = txt(v); if (s.includes('\uFFFD')) perdidos++;
            let achou = false;
            for (const m of s.match(MOJI) || []) {
                const r = decodificar(m); if (!r) continue;
                const x = seqs.get(r.de) || { ...r, n: 0 }; x.n++; seqs.set(r.de, x); achou = true;
            }
            if (achou && exemplos.length < 8) exemplos.push(s);
        }));
        return { seqs: [...seqs.values()].sort((a, b) => b.n - a.n), perdidos, exemplos };
    }
    const consertar = (s, seqs) => seqs.reduce((t, x) => t.split(x.de).join(x.para), s);
    let E = null;
    async function encoding() {
        const d = await dados(true); if (!d) return;
        const r = acharEncoding(d), c = conn(S.atual.origem.conexaoId), arquivo = c && (c.tipo === 'csv' || c.tipo === 'txt');
        const ja = new Set(S.atual.correcoes.filter(x => x.regra === 'replace' && x.ativa !== false).map(x => x.params?.de));
        const novas = r.seqs.filter(x => !ja.has(x.de));
        const trocar = !arquivo ? null : r.perdidos && c.encoding !== 'latin1' ? 'latin1' : r.seqs.length && c.encoding === 'latin1' ? 'utf-8' : null;
        E = { c, novas, trocar };
        openModal({
            title: 'Corrigir Encoding (UTF-8)',
            body: () => `${!r.seqs.length && !r.perdidos ? '<p>Nenhum problema de codificação encontrado.</p>' : ''}
        ${trocar ? `<p class="hint op-warn">A conexão “${esc(c.nome)}” lê o arquivo como <b>${trocar === 'utf-8' ? 'Windows-1252' : 'UTF-8'}</b>, e os dados indicam que o correto é <b>${trocar === 'utf-8' ? 'UTF-8' : 'Windows-1252'}</b>. Essa é a melhor correção (vale para todos os processos que usam a conexão).</p>` : ''}
        ${r.exemplos.length ? `<div class="op-tab"><table><thead><tr><th>Como está</th><th>Como fica</th></tr></thead><tbody>${r.exemplos.map(s => `<tr><td>${esc(s)}</td><td>${esc(consertar(s, r.seqs))}</td></tr>`).join('')}</tbody></table></div>` : ''}
        ${r.seqs.length ? `<p class="hint">${novas.length ? `Serão criadas ${novas.length} regra(s) “Substituir texto” no início das correções: ${novas.map(x => `${esc(x.de)} → ${esc(x.para)}`).join(', ')}.` : 'As regras para corrigir estes casos já estão no processo.'}</p>` : ''}
        ${r.perdidos && !trocar ? `<p class="hint op-warn">${n0(r.perdidos)} célula(s) têm o caractere “\uFFFD”: o texto original se perdeu na leitura e não dá para recuperar por substituição. Confira a codificação da origem.</p>` : ''}${avisoParcial(d)}`,
            footer: () => rodape(`${trocar ? `<button class="btn pri" data-act="openctroca">Ler como ${trocar === 'utf-8' ? 'UTF-8' : 'Windows-1252'}</button>` : ''}${novas.length ? `<button class="btn ${trocar ? '' : 'pri'}" data-act="openccorr">${ic('wand', 15)} Corrigir por regras</button>` : ''}`),
        });
    }

    /* ------------------------------------------------------------------ análise inteligente */
    function digitoOk(s) {                          // CPF (11) ou CNPJ (14)
        const d = s.replace(/\D/g, ''); if ((d.length !== 11 && d.length !== 14) || /^(\d)\1+$/.test(d)) return false;
        const dv = n => {
            let soma = 0; for (let i = 0; i < n; i++) soma += +d[i] * (d.length === 11 ? n + 1 - i : ((n - 1 - i) % 8) + 2);
            const r = soma % 11; return r < 2 ? 0 : 11 - r;
        };
        return dv(d.length - 2) === +d[d.length - 2] && dv(d.length - 1) === +d[d.length - 1];
    }
    function analisar(d) {
        const colunas = d.colunas.map((nome, i) => {
            const todos = d.linhas.map(l => txt(l[i])), v = todos.filter(s => s.trim()), t = v.map(s => s.trim());
            const quase = fn => t.length && t.filter(fn).length / t.length >= .9;
            const doc = /cpf|cnpj/i.test(nome);
            const tipo = doc ? 'CPF/CNPJ' : quase(s => dataNum(s) != null) ? 'Data' : quase(s => !/^0\d/.test(s) && xlNum(s) != null) ? 'Número' : 'Texto';
            const exatos = new Set(t), soltos = new Set(t.map(s => s.toLocaleLowerCase('pt-BR').replace(/\s+/g, ' ')));
            return {
                nome, tipo, vazios: todos.length - v.length, distintos: exatos.size,
                espacos: v.filter(s => s !== s.trim()).length, variantes: tipo === 'Texto' ? exatos.size - soltos.size : 0,
                virgula: tipo === 'Número' ? t.filter(s => s.includes(',')).length : 0,
                dataBr: tipo === 'Data' ? t.filter(s => /^\d{2}\/\d{2}\/\d{4}$/.test(s)).length : 0,
                docRuim: doc ? t.filter(s => !digitoOk(s)).length : 0,
                curto: t.every(s => s.length <= 2),
            };
        });
        const sug = [], tem = (regra, col) => S.atual.correcoes.some(r => r.regra === regra && r.ativa !== false && (r.coluna === '*' || r.coluna.split(',').map(s => s.trim()).includes(col)));
        const propor = (regra, lista, texto, params) => {
            const cols = lista.map(c => c.nome).filter(n => !tem(regra, n));
            if (cols.length) sug.push({ texto: `${texto}: ${cols.join(', ')}`, regra: novaRegra(regra, cols.join(', '), params) });
        };
        propor('trim', colunas.filter(c => c.espacos), 'Remover espaços nas pontas');
        propor('upper', colunas.filter(c => c.variantes && c.curto), 'Padronizar siglas em MAIÚSCULAS');
        propor('title', colunas.filter(c => c.variantes && !c.curto), 'Padronizar grafia como Nome Próprio');
        propor('numberbr', colunas.filter(c => c.virgula), 'Converter número pt-BR para decimal');
        propor('date', colunas.filter(c => c.dataBr), 'Converter datas para yyyy-MM-dd', { formato: 'dd/MM/yyyy' });
        const repetidas = d.linhas.length - new Set(d.linhas.map(l => JSON.stringify(l))).size;
        if (repetidas && !tem('dedupe', d.colunas[0])) sug.push({ texto: `Remover ${n0(repetidas)} linha(s) idêntica(s)`, regra: novaRegra('dedupe', '*') });
        return { colunas, sug, repetidas, enc: acharEncoding(d) };
    }
    let N = null;
    async function analise() {
        const d = await dados(false); if (!d) return;
        N = { d, ...analisar(d) };
        const pct = n => d.linhas.length ? (n / d.linhas.length).toLocaleString('pt-BR', { style: 'percent', maximumFractionDigits: 1 }) : '0%';
        const obs = c => [c.espacos && `${n0(c.espacos)} com espaços nas pontas`, c.variantes && `${n0(c.variantes)} grafia(s) duplicada(s)`, c.docRuim && `${n0(c.docRuim)} documento(s) inválido(s)`].filter(Boolean).join(' · ') || '—';
        openModal({
            title: 'Análise Inteligente',
            body: () => `<p>${n0(d.linhas.length)} linha(s) · ${d.colunas.length} coluna(s) · ${n0(N.repetidas)} linha(s) idêntica(s)</p>
        <div class="op-tab"><table><thead><tr><th>Coluna</th><th>Tipo</th><th>Vazios</th><th>Distintos</th><th>Observações</th></tr></thead><tbody>${N.colunas.map(c => `<tr><td><b>${esc(ctx.nomeCol(c.nome))}</b></td><td>${c.tipo}</td><td>${pct(c.vazios)}</td><td>${n0(c.distintos)}</td><td>${esc(obs(c))}</td></tr>`).join('')}</tbody></table></div>
        <label class="lbl">Sugestões</label>${N.sug.map((s, i) => `<div class="op-sug"><span>${esc(s.texto)}</span><button class="btn sm" data-act="opaplicar" data-i="${i}">Aplicar</button></div>`).join('')}
        ${N.enc.seqs.length || N.enc.perdidos ? '<div class="op-sug"><span>Há problemas de codificação de caracteres</span><button class="btn sm" data-act="openc">Ver</button></div>' : ''}
        ${!N.sug.length && !N.enc.seqs.length && !N.enc.perdidos ? '<p class="hint">Nenhuma correção sugerida.</p>' : ''}${avisoParcial(d)}`,
            footer: () => rodape(),
        });
    }

    /* ------------------------------------------------------------------ faixa de opções e ações */
    const ribbon = () => {
        const dis = !!S.busy || !S.atual.origem.conexaoId, b = (act, ico, lbl, tip, o = {}) => rbB(act, ico, lbl, { big: 1, dis, tip, ...o });
        return rbG('Filtrar', b('opfiltro', 'filter', 'Filtro avançado', 'Várias condições com E / OU', { on: !!S.filtro }), b('oprest', 'history', 'Restaurar dados', 'Volta aos dados originais da origem'))
            + rbG('Resumir', b('opdup', 'copy', 'Contar duplicados', 'Valores repetidos e quantas vezes aparecem'), b('opdin', 'table', 'Tabela dinâmica…', 'Abre o cubo dinâmico'))
            + rbG('Inteligência', b('openc', 'wand', 'Corrigir Encoding (UTF-8)', 'Corrige acentos quebrados, como Ã£ → ã'), b('opanalise', 'search', 'Análise Inteligente', 'Perfil das colunas e sugestões de correção'));
    };

    Object.assign(A, {
        opfiltro: filtro, oprest: restaurar, opdup: duplicados, opdin: dinamica, openc: encoding, opanalise: analise,
        opfadd: () => { F.conds.push(F.nova()); janelaFiltro(); },
        opfdel: b => { F.conds.splice(+b.dataset.i, 1); janelaFiltro(); },
        opflimpar: () => { closeModal(); limparFiltro(); },
        opfaplicar: () => { const f = filtrar(F.d, { junta: F.junta, conds: F.conds }); closeModal(); mostrarFiltro(f); },
        opdver: () => {
            const linhas = D.grupos.flatMap(x => x.linhas), rotulo = 'Somente linhas duplicadas';
            closeModal(); mostrarFiltro({ rotulo, junta: 'e', conds: [], linhas, total: D.d.linhas.length, parcial: D.d.parcial });
        },
        opdrem: async () => {
            const cols = D.cols.size === D.d.colunas.length ? '*' : [...D.cols].join(', ');
            closeModal(); S.atual.correcoes.push(novaRegra('dedupe', cols)); dirty(); renderLeft(); await preview(); toast('Regra “Remover duplicados” adicionada.', 'ok');
        },
        openccorr: async () => {
            S.atual.correcoes.unshift(...E.novas.map(x => novaRegra('replace', '*', { de: x.de, para: x.para })));
            closeModal(); dirty(); renderLeft(); await preview(); toast('Regras de codificação adicionadas.', 'ok');
        },
        openctroca: async () => {
            const nova = { ...E.c, encoding: E.trocar }; closeModal();
            await call('conexoes.save', nova); S.conexoes = await call('conexoes.list'); renderLeft(); await preview(); toast('Codificação da conexão alterada.', 'ok');
        },
        opaplicar: async b => {
            const s = N.sug[+b.dataset.i]; closeModal(); S.atual.correcoes.push(s.regra); dirty(); renderLeft(); await preview(); await analise();
        },
    });
    // um filtro "somente duplicados" não tem condições: ao reler a origem ele é descartado
    const reaplicarSeguro = async () => { if (S.filtro && !S.filtro.conds.length) { limparFiltro(); return; } await reaplicar(); };
    A.opfbarra = limparFiltro;

    document.addEventListener('change', e => {
        const el = e.target;
        if (el.matches('[data-fj]')) F.junta = el.value;
        else if (el.dataset.fk === 'col' || el.dataset.fk === 'op') { F.conds[+el.closest('.op-cond').dataset.i][el.dataset.fk] = el.value; janelaFiltro(); }
        else if (el.dataset.dc !== undefined || el.matches('[data-ds]')) {
            if (el.dataset.dc !== undefined) el.checked ? D.cols.add(el.dataset.dc) : D.cols.delete(el.dataset.dc); else D.solto = el.checked;
            const mb = $('#modal-root .mb'), ft = $('#modal-root footer'), top = mb.scrollTop;
            mb.innerHTML = corpoDup(); mb.scrollTop = top;
            ft.innerHTML = rodape(D.grupos.length ? `<button class="btn" data-act="opdver">${ic('filter', 15)} Ver linhas na grade</button>${D.solto ? '' : `<button class="btn pri" data-act="opdrem">${ic('trash', 15)} Remover duplicados</button>`}` : '');
        }
    });
    document.addEventListener('input', e => { const k = e.target.dataset.fk; if (k === 'val' || k === 'val2') F.conds[+e.target.closest('.op-cond').dataset.i][k] = e.target.value; });

    const barraFiltro = () => {
        const f = S.filtro;
        return `<div class="msg">${ic('filter', 15)}<span>${esc(f.rotulo || 'Filtro ativo')}: ${n0(f.linhas.length)} de ${n0(f.total)} linha(s)${f.linhas.length > MAX_TELA ? ` — mostrando as primeiras ${n0(MAX_TELA)}` : ''}${f.parcial ? ' (análise parcial)' : ''}. Somente visualização.</span> <button class="btn sm" data-act="opfbarra">Limpar filtro</button></div>`;
    };
    return { ribbon, barraFiltro, reaplicar: reaplicarSeguro, linhas: () => S.filtro.linhas.slice(0, MAX_TELA) };
};
