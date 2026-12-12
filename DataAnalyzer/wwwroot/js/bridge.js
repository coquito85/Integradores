/* Ponte com o C#. Dentro do WebView2 usa chrome.webview; no navegador comum cai num MOCK (dados de demonstração). */
(function () {
    const real = !!(window.chrome && window.chrome.webview);
    const handlers = {};
    const on = (ev, fn) => (handlers[ev] = handlers[ev] || []).push(fn);
    const emit = (ev, d) => (handlers[ev] || []).forEach(f => f(d));

    if (real) {
        const pend = {}; let seq = 0;
        chrome.webview.addEventListener('message', e => {
            const m = e.data;
            if (m.event) return emit(m.event, m.data);
            const p = pend[m.id];
            if (!p) {   // id 0 = o C# não conseguiu ler a mensagem: falha tudo que está esperando, com o motivo
                if (!m.ok && !m.id) Object.keys(pend).forEach(k => { pend[k].rej(new Error(m.error || 'Mensagem não reconhecida pelo C#')); delete pend[k]; });
                return;
            }
            delete pend[m.id];
            m.ok ? p.res(m.data) : p.rej(new Error(m.error || 'Erro desconhecido'));
        });
        window.Bridge = {
            mock: false, on,
            call: (action, payload) => new Promise((res, rej) => {
                const id = ++seq; pend[id] = { res, rej };
                chrome.webview.postMessage({ id, cmd: action, args: payload || {} });
            })
        };
        return;
    }

    /* ------------------------------ MOCK ------------------------------ */
    const ls = (k, d) => { try { return JSON.parse(localStorage.getItem('mock.' + k)) ?? d; } catch { return d; } };
    const save = (k, v) => localStorage.setItem('mock.' + k, JSON.stringify(v));
    const uid = () => Math.random().toString(36).slice(2, 10);
    let con = ls('con', [{ id: 'c1', nome: 'Clientes (CSV demonstração)', tipo: 'csv', arquivo: 'C:\\dados\\clientes.csv', delimitador: ';', encoding: 'utf-8', cabecalho: true },
    { id: 'c2', nome: 'CONECTAR CARTORIO1', tipo: 'db', provider: 'access', stringConexao: 'Provider=...', temSenha: false }]);
    let proc = ls('proc', []), hist = ls('hist', []);

    const COLS = ['Nome', 'CPF', 'Cidade', 'UF', 'Valor', 'Nascimento'];
    const DADOS = [
        ['  joão silva ', '123.456.789-00', 'Belo Horizonte', 'mg', '1.234,50', '05/03/1980'],
        ['MARIA SOUZA', '987.654.321-00', 'contagem', 'MG', '980,00', '12/11/1991'],
        ['ana  lima', '111.222.333-44', 'Betim ', 'mg', '15,90', '30/01/1975'],
        ['Pedro Alves', '555.666.777-88', 'São Paulo', 'sp', '2.500,00', '22/07/1988'],
        ['pedro alves', '555.666.777-88', 'São Paulo', 'SP', '2.500,00', '22/07/1988'],
        ['Carla Dias', '', 'Rio de Janeiro', 'rj', '', '09/09/1969'],
        ['  lucas pinto', '222.333.444-55', 'Niterói', 'RJ', '310,25', '14/02/2000'],
        ['Julia Costa', '333.444.555-66', 'belo horizonte', 'mg', '4.100,00', '01/12/1994'],
    ];
    /* Dados extras SÓ do modo demonstração (~240 linhas, com ruído de caixa/espaços) para o cubo ter o que cruzar. */
    (() => {
        let seed = 20261209; const rnd = () => (seed = (seed * 1664525 + 1013904223) % 4294967296) / 4294967296, pick = a => a[Math.floor(rnd() * a.length)];
        const nomes = ['Ana', 'Bruno', 'Carlos', 'Daniela', 'Eduardo', 'Fernanda', 'Gustavo', 'Helena', 'Igor', 'Juliana', 'Kleber', 'Larissa', 'Marcos', 'Natália', 'Otávio', 'Patrícia', 'Rafael', 'Sabrina', 'Tiago', 'Valéria'];
        const sob = ['Silva', 'Souza', 'Lima', 'Alves', 'Costa', 'Pereira', 'Rocha', 'Dias', 'Ribeiro', 'Martins', 'Barros', 'Nunes'];
        const locais = [['Belo Horizonte', 'MG'], ['Contagem', 'MG'], ['Betim', 'MG'], ['Uberlândia', 'MG'], ['São Paulo', 'SP'], ['Campinas', 'SP'], ['Santos', 'SP'],
        ['Rio de Janeiro', 'RJ'], ['Niterói', 'RJ'], ['Curitiba', 'PR'], ['Londrina', 'PR'], ['Salvador', 'BA'], ['Goiânia', 'GO']];
        const d2 = n => String(n).padStart(2, '0'), ruido = t => { const r = rnd(); return r < .08 ? t.toLowerCase() : r < .14 ? t.toUpperCase() : r < .2 ? '  ' + t + ' ' : t; };
        const brl = n => n.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        for (let i = 0; i < 240; i++) {
            const [cid, uf] = pick(locais), cpf = Array.from({ length: 11 }, () => Math.floor(rnd() * 10)).join('').replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, '$1.$2.$3-$4');
            const v = rnd() < .05 ? '' : brl(10 + Math.pow(rnd(), 2.2) * 6000);
            DADOS.push([ruido(`${pick(nomes)} ${pick(sob)}`), cpf, ruido(cid), ruido(uf), v, `${d2(1 + Math.floor(rnd() * 28))}/${d2(1 + Math.floor(rnd() * 12))}/${1955 + Math.floor(rnd() * 50)}`]);
        }
    })();
    const num = v => { const n = parseFloat(String(v ?? '').replace(/[R$\s.]/g, '').replace(',', '.')); return isNaN(n) ? null : n; };
    const regra = (t, v, p = {}) => {
        if (v == null) return t === 'default' ? p.valor ?? '' : v;
        switch (t) {
            case 'trim': return v.trim(); case 'upper': return v.toUpperCase(); case 'lower': return v.toLowerCase();
            case 'title': return v.toLowerCase().replace(/(^|\s)\S/g, s => s.toUpperCase());
            case 'replace': return p.de ? v.split(p.de).join(p.para ?? '') : v;
            case 'default': return v.trim() === '' ? (p.valor ?? '') : v;
            case 'digits': return v.replace(/\D/g, '');
            case 'numberbr': { const n = num(v); return n == null ? v : String(n); }
            case 'date': { const m = v.match(/^(\d\d)\/(\d\d)\/(\d{4})$/); return m ? `${m[3]}-${m[2]}-${m[1]}` : v; }
            default: return v;
        }
    };
    function rodar(p) {
        const orig = DADOS.map(r => r.slice()), cor = DADOS.map(r => r.slice()), avisos = [];
        const regras = (p.correcoes || []).filter(r => r.ativa !== false);
        const alvos = r => !r.coluna || r.coluna === '*' ? COLS.map((_, i) => i)
            : r.coluna.split(',').map(s => s.trim()).filter(Boolean).map(n => { const i = COLS.findIndex(c => c.toLowerCase() === n.toLowerCase()); if (i < 0) avisos.push(`Coluna '${n}' não existe na origem.`); return i; }).filter(i => i >= 0);
        cor.forEach(l => regras.filter(r => r.regra !== 'dedupe').forEach(r => alvos(r).forEach(i => l[i] = regra(r.regra, l[i], r.params))));
        (p.edicoes || []).forEach(e => { const i = COLS.findIndex(c => c.toLowerCase() === String(e.coluna).toLowerCase()); if (i >= 0 && cor[e.linha]) cor[e.linha][i] = e.valor; });
        let removidas = 0, O = orig, C = cor, IX = DADOS.map((_, k) => k);
        regras.filter(r => r.regra === 'dedupe').forEach(r => {
            const ch = alvos(r), seen = new Set(), no = [], nc = [], ni = [];
            C.forEach((l, k) => { const key = ch.map(i => l[i]).join('\u001f'); if (seen.has(key)) removidas++; else { seen.add(key); nc.push(l); no.push(O[k]); ni.push(IX[k]); } }); O = no; C = nc; IX = ni;
        });
        let alt = 0; C.forEach((l, k) => l.forEach((v, i) => { if (v !== O[k][i]) alt++; }));
        const out = { colunas: COLS, original: O, corrigido: C, lidas: DADOS.length, removidas, alteracoes: alt, avisos, indices: IX };
        const cb = p.cubo;
        if (cb && cb.ativo && ((cb.dimensoes || []).length || (cb.medidas || []).length)) {
            const di = (cb.dimensoes || []).map(d => COLS.findIndex(c => c.toLowerCase() === d.toLowerCase())).filter(i => i >= 0);
            const g = new Map(); C.forEach(l => { const k = di.map(i => l[i]).join('|'); (g.get(k) || g.set(k, { d: di.map(i => l[i]), l: [] }).get(k)).l.push(l); });
            const ms = (cb.medidas || []).map(m => ({ ...m, i: COLS.findIndex(c => c.toLowerCase() === (m.coluna || '').toLowerCase()) }));
            const R = { soma: 'Soma', media: 'Média', min: 'Mínimo', max: 'Máximo', contagem: 'Contagem' };
            out.cubo = {
                colunas: [...di.map(i => COLS[i]), ...ms.map(m => m.agg === 'contagem' && m.i < 0 ? 'Contagem' : `${R[m.agg]} de ${m.coluna}`)],
                linhas: [...g.values()].sort((a, b) => a.d.join().localeCompare(b.d.join())).map(x => [...x.d, ...ms.map(m => {
                    if (m.agg === 'contagem') return String(x.l.length);
                    const ns = x.l.map(l => parseFloat(l[m.i])).filter(n => !isNaN(n)); if (!ns.length) return null;
                    const s = ns.reduce((a, b) => a + b, 0);
                    return String(m.agg === 'media' ? s / ns.length : m.agg === 'min' ? Math.min(...ns) : m.agg === 'max' ? Math.max(...ns) : s);
                })])
            };
        }
        return out;
    }
    const wait = ms => new Promise(r => setTimeout(r, ms));
    const hoje = () => new Date().toISOString().slice(0, 10);
    let perfil = ls('perfil', { clienteId: 'CLI-A681-1265-311F-096E', nome: 'DESENVOLVIMENTO', cns: '166546546546', responsavel: 'MARCOS', cargo: '', contato: '' });
    const perfilOut = () => ({ clienteId: perfil.clienteId || '', nome: perfil.nome || '', cns: perfil.cns || '', responsavel: perfil.responsavel || '', cargo: perfil.cargo || '', contato: perfil.contato || '', atualizadoEm: perfil.atualizadoEm || '', completo: !!perfil.nome, maquina: 'ABCD-1234-EF56-7890-ABCD' });
    const dias = (a, b) => Math.round((new Date(b) - new Date(a)) / 864e5);
    const licenca = () => {
        const ini = '2026-11-29', fim = '2027-11-29', t = hoje();
        return {
            valid: true, bypass: false, message: 'Licença válida.', nome: perfil.nome, cns: perfil.cns, responsavel: { nome: perfil.responsavel, cargo: perfil.cargo, email: perfil.contato },
            solicitadoEm: ini, emitidoEm: ini, validoDe: ini, validade: fim, competencia: '2026-11', tipoServico: 'Anual', layouts: ['DATAANALYZER'],
            prestadora: { nome: 'BETA ANALYTICS', cnpj: '61.646.453/0001-84', responsavel: 'Melqui Serrano Arimuya' },
            diasContratados: dias(ini, fim), diasRestantes: Math.max(0, dias(t, fim) + 1), diasDeUso: Math.max(0, dias(ini, t)), primeiroAcesso: ini, ultimoAcesso: t
        };
    };
    const api = {

        /* ---- conta / licença (mock) ---- */
        'profile.get': () => perfilOut(),
        'profile.save': a => {
            if (!(a.nome || '').trim()) throw new Error('Informe o nome do cliente.');
            perfil = { ...perfil, nome: a.nome.trim(), cns: (a.cns || '').trim(), responsavel: (a.responsavel || '').trim(), cargo: (a.cargo || '').trim(), contato: (a.contato || '').trim(), atualizadoEm: hoje() };
            save('perfil', perfil); return perfilOut();
        },
        'license.get': () => (/lock/.test(location.search) && !ls('licimp', false)) ? { valid: false, bypass: false, message: 'Nenhuma licença do cliente importada.', layouts: [] } : licenca(),
        'license.import': () => { save('licimp', true); return licenca(); },
        'license.request': () => {
            if (!perfil.clienteId) { const hex = Array.from(crypto.getRandomValues(new Uint8Array(8)), b => b.toString(16).padStart(2, '0')).join('').toUpperCase(); perfil.clienteId = 'CLI-' + hex.match(/.{4}/g).join('-'); save('perfil', perfil); }
            return { clienteId: perfil.clienteId, code: 'DAN1-eyJub21lIjoiQ2xpZW50ZSBkZSBleGVtcGxvIn0', maquina: 'ABCD-1234-EF56-7890-ABCD' };
        },
        'license.saveRequest': a => { const u = URL.createObjectURL(new Blob([a.content], { type: 'text/plain' })); const l = document.createElement('a'); l.href = u; l.download = a.name; l.click(); URL.revokeObjectURL(u); return a.name; },
        'license.history': () => {
            const pr = { nome: 'BETA ANALYTICS', cnpj: '61.646.453/0001-84', responsavel: 'Melqui Serrano Arimuya' };
            return [{ id: 'a1', importadoEm: '2026-11-29', nome: 'DESENVOLVIMENTO', cns: '166546546546', competencia: '2026-11', solicitadoEm: '2026-11-29', emitidoEm: '2026-11-29', validoDe: '2026-11-29', validade: '2027-11-29', dias: 366, prestadora: pr, layouts: ['DATAANALYZER'], tipoServico: 'Anual', valorMensal: 150, valorMensalFuturo: 180, pagamento: 'pago', vencimentoPagamento: '2026-11-30', pagoEm: '2026-11-29', status: 'ativa' },
            { id: 'a2', importadoEm: '2026-10-28', nome: 'DESENVOLVIMENTO', cns: '166546546546', competencia: '2026-10', solicitadoEm: '2026-10-27', emitidoEm: '2026-10-28', validoDe: '2026-10-28', validade: '2026-11-27', dias: 31, prestadora: pr, layouts: ['DATAANALYZER'], tipoServico: 'Teste', valorMensal: 0, valorMensalFuturo: 150, pagamento: 'isento', status: 'expirada' }];
        },
        'app.info': () => ({ versao: '1.0.0', ambiente: 'DEMONSTRAÇÃO', usuario: 'mock', mock: true, arquitetura: 'x64', sistema64: true, providersDesativados: ['access'] }),
        'processos.list': () => proc,
        'processos.save': p => { if (!p.id) p.id = uid(); const i = proc.findIndex(x => x.id === p.id); i < 0 ? proc.push(p) : proc[i] = p; save('proc', proc); return p; },
        'processos.delete': p => { proc = proc.filter(x => x.id !== p.id); save('proc', proc); },
        'conexoes.list': () => con,
        'conexoes.save': c => { if (!c.id) c.id = uid(); if (c.senhaNova) c.temSenha = true; delete c.senhaNova; const i = con.findIndex(x => x.id === c.id); i < 0 ? con.push(c) : con[i] = c; save('con', con); return c; },
        'conexoes.delete': p => { con = con.filter(x => x.id !== p.id); save('con', con); },
        'logs.abrir': () => null, 'logs.limpar': () => ({ apagados: 0 }), 'logs.info': () => ({}),
        'conexoes.tabelas': () => ['CLIENTES', 'PEDIDOS', 'CIDADES'].map(nome => ({ esquema: '', nome })),
        'conexoes.colunas': a => ({
            CLIENTES: [['ID', 'numero'], ['NOME', 'texto'], ['CIDADE_ID', 'numero'], ['CADASTRO', 'data'], ['ATIVO', 'logico']],
            PEDIDOS: [['ID', 'numero'], ['CLIENTE_ID', 'numero'], ['EMISSAO', 'data'], ['VALOR', 'numero'], ['STATUS', 'texto']],
            CIDADES: [['ID', 'numero'], ['NOME', 'texto'], ['UF', 'texto']],
        }[a.nome] || [['CODIGO', 'numero'], ['DESCRICAO', 'texto']]).map(([nome, tipo]) => ({ nome, tipo, nativo: tipo })),
        'consulta.sql': () => 'SELECT … (o SQL real é gerado pelo aplicativo)',
        'conexoes.test': async () => { await wait(500); return { mensagem: 'Conexão simulada · OK (modo demonstração)' }; },
        'dialog.arquivo': () => prompt('Caminho do arquivo (demonstração):', 'C:\\dados\\arquivo.csv'),
        'dialog.salvar': () => prompt('Caminho do arquivo de destino (demonstração):', 'C:\\saida\\resultado.csv'),
        'dialog.pasta': () => prompt('Pasta:', 'C:\\saida'),
        'run.preview': async p => { await wait(400); const r = rodar(p.processo); r.original = r.original.slice(0, 200); r.corrigido = r.corrigido.slice(0, 200); r.indices = r.indices.slice(0, 200); return r; },   // como o C#: prévia limitada a 200 linhas
        'cubo.dados': async p => { await wait(500); const r = rodar(p.processo), n = p.limite || 1e9; r.original = []; r.corrigido = r.corrigido.slice(0, n); return r; },                                                                                      // todas as linhas corrigidas
        'run.execute': async p => {
            const t0 = Date.now(), steps = [[5, 'Lendo a origem…'], [40, 'Aplicando correções…'], [70, 'Montando o cubo…'], [85, 'Gravando no destino (simulado)…'], [95, 'Destino gravado (simulação — modo demonstração).', 'ok']];
            for (const [pct, msg, nivel] of steps) { await wait(450); emit('run.progress', { pct, msg, nivel: nivel || 'info', hora: new Date().toLocaleTimeString('pt-BR') }); }
            const r = rodar(p.processo); await wait(300); emit('run.progress', { pct: 100, msg: 'Concluído.', nivel: 'ok', hora: new Date().toLocaleTimeString('pt-BR') });
            hist.push({ id: uid(), nome: p.processo.nome, inicio: new Date(t0).toISOString(), status: 'concluido', lidas: r.lidas, alteracoes: r.alteracoes, removidas: r.removidas, duracaoMs: Date.now() - t0, mensagem: 'Concluído (simulado)' }); save('hist', hist);
            return r;
        },
        'run.cancel': () => null,
        'historico.list': () => [...hist].reverse(),
        'historico.clear': () => { hist = []; save('hist', hist); },
    };
    window.Bridge = { mock: true, on, call: async (a, p) => { const f = api[a]; if (!f) throw new Error('Ação desconhecida: ' + a); return JSON.parse(JSON.stringify((await f(p)) ?? null)); } };
})();