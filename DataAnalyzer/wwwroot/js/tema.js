/* Tema do DataAnalyzer: estilos prontos (paleta completa) + ajuste fino de cores. Roda no <head>, antes da 1ª pintura.
   Tudo vira variáveis CSS inline em <html> (vencem o :root do app.css) e fica salvo em localStorage ("da.tema").
   Estilo "auto" = sem sobreposição: o app.css decide (claro/escuro conforme o Windows). */
(function () {
    'use strict';
    const CHAVE = 'da.tema';
    const ehHex = v => /^#[0-9a-f]{6}$/i.test(v || '');
    const rgb = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
    const hex = a => '#' + a.map(n => Math.round(Math.max(0, Math.min(255, n))).toString(16).padStart(2, '0')).join('');
    const misturar = (a, b, t) => { const x = rgb(a), y = rgb(b); return hex(x.map((v, i) => v + (y[i] - v) * t)); };
    const lum = h => { const [r, g, b] = rgb(h).map(v => v / 255); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };

    /* paleta {fundo, superficie, alt, borda, primaria, texto, secundario} -> variáveis do app.css */
    function varsDe(c) {
        const escuro = lum(c.fundo) <= 0.5;
        return {
            '--bg': c.fundo, '--card': c.superficie, '--field': c.alt, '--line': c.borda,
            '--field-line': misturar(c.borda, c.texto, 0.08),
            '--txt': c.texto, '--mut': c.secundario,
            '--pri': c.primaria, '--pri-h': misturar(c.primaria, '#ffffff', 0.25),
            '--pri-soft': misturar(c.fundo, c.primaria, 0.14),
            '--on-pri': lum(c.primaria) > 0.55 ? '#000000' : '#ffffff',
            '--ok': escuro ? '#4ade80' : '#15803d', '--ok-soft': escuro ? '#14301f' : '#dcfce7',
            '--warn': escuro ? '#facc15' : '#a16207', '--warn-soft': escuro ? '#3a3010' : '#fef3c7',
            '--err': escuro ? '#f87171' : '#b91c1c', '--err-soft': escuro ? '#3a1717' : '#fee2e2',
            '--chg': escuro ? '#4a3f10' : '#fff3bf',
        };
    }
    const estilo = (id, nome, c) => ({ id, nome, c, vars: varsDe(c) });

    const ESTILOS = [
        estilo('classico', 'Clássico (cinza)', { fundo: '#ececec', superficie: '#fafafa', alt: '#e0e0e0', borda: '#bcbcbc', primaria: '#0a4d9c', texto: '#1a1a1a', secundario: '#5c5c5c' }),
        estilo('grafite', 'Grafite (escuro)', { fundo: '#111214', superficie: '#191b21', alt: '#232733', borda: '#313748', primaria: '#4d9bff', texto: '#e8ecf4', secundario: '#93a0b8' }),
        estilo('matrix', 'Matrix (verde escuro)', { fundo: '#020a04', superficie: '#06140a', alt: '#0a1a0e', borda: '#0f3d1a', primaria: '#00ff41', texto: '#d6ffe0', secundario: '#6fbf84' }),
        estilo('oceano', 'Oceano', { fundo: '#0b1220', superficie: '#111a2e', alt: '#18243d', borda: '#26364f', primaria: '#38bdf8', texto: '#e6eefb', secundario: '#8aa0bf' }),
        estilo('ametista', 'Ametista', { fundo: '#110d1c', superficie: '#181327', alt: '#221b36', borda: '#342a4f', primaria: '#a78bfa', texto: '#ece8fa', secundario: '#a39bc4' }),
        estilo('ambar', 'Âmbar', { fundo: '#14100a', superficie: '#1c1710', alt: '#271f14', borda: '#3d3220', primaria: '#f59e0b', texto: '#f5ecde', secundario: '#b8a587' }),
        estilo('rose', 'Rosé', { fundo: '#1a0e14', superficie: '#22131b', alt: '#2e1a25', borda: '#472838', primaria: '#f472b6', texto: '#fbe9f2', secundario: '#c79ab2' }),
        estilo('contraste', 'Contraste alto', { fundo: '#000000', superficie: '#0a0a0a', alt: '#151515', borda: '#5a5a5a', primaria: '#ffd60a', texto: '#ffffff', secundario: '#cfcfcf' }),
        estilo('neve', 'Neve', { fundo: '#f4f6fa', superficie: '#ffffff', alt: '#eef1f6', borda: '#d8dee8', primaria: '#2563eb', texto: '#1b2430', secundario: '#5b6776' }),
        estilo('menta', 'Menta', { fundo: '#f1f7f4', superficie: '#ffffff', alt: '#e8f1ec', borda: '#cfdfd6', primaria: '#0f9d6b', texto: '#17261f', secundario: '#567064' }),
        // inspirados nos papéis de parede do Windows Vista: verde-azulado com brilho verde/amarelo e azul com brilho ciano
        estilo('aurora', 'Vista Aurora (verde-azulado)', { fundo: '#06262b', superficie: '#0b343a', alt: '#11454c', borda: '#1f6f6a', primaria: '#4be07a', texto: '#e9fbf2', secundario: '#8fcbbd' }),
        estilo('aero', 'Vista Aero (azul)', { fundo: '#061a4d', superficie: '#0b2670', alt: '#123589', borda: '#2755c0', primaria: '#38d4ff', texto: '#ecf4ff', secundario: '#a0bdf2' }),
        estilo('vista', 'Windows Vista', { fundo: '#cfe0f4', superficie: '#f4f8fd', alt: '#e1ecf8', borda: '#8fb0d6', primaria: '#2f78c8', texto: '#0e1c2e', secundario: '#45617f' }),
    ];

    /* [variável, rótulo, dica] por grupo: o que aparece em Conta › Aparência › Ajuste fino */
    const GRUPOS_COR = [
        { titulo: 'Destaque', itens: [['--pri', 'Cor principal', 'Botões, links e itens selecionados'], ['--on-pri', 'Texto sobre a cor principal', 'Texto dentro dos botões de cor principal']] },
        {
            titulo: 'Fundos', itens: [['--bg', 'Fundo da janela', 'Fundo geral, atrás de tudo'], ['--card', 'Painéis', 'Painéis, menus e barras'],
            ['--field', 'Campos e cartões', 'Acompanha “Painéis” sozinho'], ['--line', 'Bordas', 'Acompanha “Painéis” sozinho']]
        },
        { titulo: 'Texto', itens: [['--txt', 'Texto', 'Texto principal'], ['--mut', 'Texto secundário', 'Legendas e textos de apoio']] },
    ];
    const CORES_DESTAQUE = ['#1560bd', '#3b82f6', '#8b5cf6', '#ec4899', '#ef4444', '#f59e0b', '#10b981', '#00ff41'];

    let S = { estilo: 'auto', vars: {}, manual: [] };   // vars = variáveis aplicadas por cima do app.css
    try { const g = JSON.parse(localStorage.getItem(CHAVE) || 'null'); if (g && g.vars) S = { estilo: g.estilo || 'auto', vars: g.vars, manual: g.manual || [] }; } catch (e) { }
    const raiz = document.documentElement;
    let aplicadas = [];

    const gravar = () => { try { localStorage.setItem(CHAVE, JSON.stringify(S)); } catch (e) { } };

    function aplicar() {
        aplicadas.forEach(n => raiz.style.removeProperty(n)); aplicadas = [];
        raiz.style.removeProperty('color-scheme');
        const v = S.vars;
        for (const [n, c] of Object.entries(v)) { raiz.style.setProperty(n, c); aplicadas.push(n); }
        if (v['--bg']) raiz.style.colorScheme = lum(v['--bg']) > 0.5 ? 'light' : 'dark';
        agendarJanela();
    }

    function paraHex(valor) {
        const c = document.createElement('canvas').getContext('2d');
        c.fillStyle = '#000000'; c.fillStyle = (valor || '').trim();
        return ehHex(c.fillStyle) ? c.fillStyle : null;
    }
    const corAtual = v => paraHex(getComputedStyle(raiz).getPropertyValue(v)) || '#000000';

    /* barra de título/borda da janela são do Windows: avisa o C# (ação "janela.cores"; se não existir, ignora) */
    let tmr = 0;
    function agendarJanela() {
        clearTimeout(tmr);
        tmr = setTimeout(() => {
            if (!window.Bridge || Bridge.mock) return;
            try {
                Promise.resolve(Bridge.call('janela.cores', {
                    escuro: lum(corAtual('--bg')) <= 0.5, fundo: corAtual('--bg'), texto: corAtual('--txt'), borda: corAtual('--line'),
                })).catch(() => { });
            } catch (e) { }
        }, 80);
    }

    function aplicarEstilo(id) {
        const e = ESTILOS.find(x => x.id === id);
        if (!e) return false;
        S = { estilo: id, vars: { ...e.vars }, manual: [] };
        aplicar(); gravar(); return true;
    }
    function automatico() { S = { estilo: 'auto', vars: {}, manual: [] }; aplicar(); gravar(); }

    function definirCor(variavel, valor) {
        if (!ehHex(valor)) return false;
        // primeira mexida a partir do "auto": parte do que está valendo agora
        if (!Object.keys(S.vars).length) for (const g of GRUPOS_COR) for (const [v] of g.itens) S.vars[v] = corAtual(v);
        const o = S.vars; o[variavel] = valor.toLowerCase();
        const manual = new Set(S.manual); manual.add(variavel);
        aplicar();
        if (variavel === '--pri') {
            const p = corAtual('--pri');
            o['--pri-h'] = misturar(p, '#ffffff', 0.25);
            if (!manual.has('--on-pri')) o['--on-pri'] = lum(p) > 0.55 ? '#000000' : '#ffffff';
        }
        if (variavel === '--pri' || variavel === '--bg') o['--pri-soft'] = misturar(corAtual('--bg'), corAtual('--pri'), 0.14);
        if (variavel === '--card' || variavel === '--txt') {
            const sup = corAtual('--card'), tx = corAtual('--txt');
            if (!manual.has('--field')) o['--field'] = misturar(sup, tx, 0.07);
            if (!manual.has('--line')) { o['--line'] = misturar(sup, tx, 0.2); }
        }
        if (variavel === '--line' || variavel === '--card' || variavel === '--txt') o['--field-line'] = misturar(corAtual('--line'), corAtual('--txt'), 0.08);
        S.manual = [...manual]; S.estilo = 'custom';
        aplicar(); gravar(); return true;
    }

    aplicar();
    window.Tema = {
        ESTILOS, GRUPOS_COR, CORES_DESTAQUE, corAtual, definirCor, aplicarEstilo, automatico,
        estiloAtual: () => S.estilo,
        temPersonalizacao: () => Object.keys(S.vars).length > 0,
        janela: agendarJanela,
    };
})();