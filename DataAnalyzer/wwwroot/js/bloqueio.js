/* Bloqueio de tela enquanto dados são lidos/processados.
   Envolve Bridge.call: toda ação "pesada" (ler arquivo, conectar ao banco, listar tabelas/colunas, montar a prévia,
   carregar todas as linhas) abre um bloqueio total da tela e só o fecha quando a resposta chegou — com sucesso ou erro.
   A execução completa ('run.execute') fica de fora de propósito: ela já tem barra de progresso e botão Cancelar. */
(function () {
    if (!window.Bridge) return;

    const MSG = {
        'run.preview': ['Lendo os dados…', 'Carregando a origem e aplicando as correções'],
        'cubo.dados': ['Carregando todas as linhas…', 'Isso pode levar alguns instantes em bases grandes'],
        'conexoes.test': ['Conectando…', 'Testando a conexão'],
        'conexoes.tabelas': ['Conectando ao banco…', 'Listando as tabelas disponíveis'],
        'conexoes.colunas': ['Lendo a estrutura…', 'Buscando as colunas da tabela']
    };
    const ATRASO_VISUAL = 150;      // o bloqueio de cliques é imediato; o aviso só aparece se demorar (evita piscar em chamadas rápidas)

    let ativos = 0, el = null, timer = 0, desde = 0, tick = 0, fila = [];
    const BLOQ = ['keydown', 'keypress', 'keyup', 'wheel', 'contextmenu'];
    const barra = e => { if (e.type === 'keydown' && e.key === 'Tab') { e.preventDefault(); } e.stopPropagation(); e.preventDefault(); };

    function montar() {
        el = document.createElement('div');
        el.id = 'bloqueio'; el.setAttribute('role', 'alertdialog'); el.setAttribute('aria-modal', 'true'); el.setAttribute('aria-live', 'polite'); el.setAttribute('aria-busy', 'true');
        el.innerHTML = '<div class="bq-card"><div class="bq-spin" aria-hidden="true"></div><div class="bq-txt"><b class="bq-t"></b><small class="bq-s"></small></div></div>';
        document.body.append(el);
    }
    function texto() {
        const [t, s] = fila.length ? fila[fila.length - 1] : ['Processando…', ''];
        el.querySelector('.bq-t').textContent = t; el.querySelector('.bq-s').textContent = s;
    }
    function abrir(acao) {
        if (!el) montar();
        fila.push(MSG[acao] || ['Processando…', '']);
        if (ativos++) { texto(); return; }
        desde = Date.now();
        el.classList.remove('vis'); el.classList.add('on');
        document.documentElement.classList.add('bloqueado');
        if (document.activeElement && document.activeElement !== document.body) document.activeElement.blur();
        BLOQ.forEach(t => window.addEventListener(t, barra, true));
        texto();
        timer = setTimeout(() => el.classList.add('vis'), ATRASO_VISUAL);
        // tempo decorrido, para o usuário saber que não travou
        tick = setInterval(() => {
            const s = Math.floor((Date.now() - desde) / 1000);
            if (s >= 3) { const [, sub] = fila[fila.length - 1] || []; el.querySelector('.bq-s').textContent = (sub ? sub + ' · ' : '') + s + 's'; }
        }, 1000);
    }
    function fechar(acao) {
        const i = fila.lastIndexOf(MSG[acao] || fila[fila.length - 1]); if (i >= 0) fila.splice(i, 1); else fila.pop();
        if (--ativos > 0) { texto(); return; }
        ativos = 0; clearTimeout(timer); clearInterval(tick);
        BLOQ.forEach(t => window.removeEventListener(t, barra, true));
        document.documentElement.classList.remove('bloqueado');
        el.classList.remove('on', 'vis');
    }

    const original = window.Bridge.call;
    window.Bridge.call = function (acao, payload) {
        if (!MSG[acao]) return original.call(window.Bridge, acao, payload);
        abrir(acao);
        let p;
        try { p = Promise.resolve(original.call(window.Bridge, acao, payload)); } catch (e) { fechar(acao); throw e; }
        return p.finally(() => fechar(acao));
    };
})();
