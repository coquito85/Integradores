// Ponte SIMULADA para desenvolver a interface no navegador (abra wwwroot/index.html via um servidor estatico,
// ex.: `python -m http.server` dentro de wwwroot). So e carregada quando NAO ha WebView2 (ver bridge.js).
// Os dados abaixo imitam os DTOs reais do C# (Ponte\Dtos.cs); nao tem efeito no aplicativo publicado.

const cat = (id, rotulo, icone, executor, cor, categoria, resumo, props, disponivel = true, descricao = "") =>
({ id, rotulo, icone, executor, resumo, descricao: descricao || rotulo, cor, categoria, disponivel, propriedades: props });

const P = (nome, rotulo, tipo, padrao, extra = {}) =>
({ nome, rotulo, tipo, padrao, opcoes: [], min: null, max: null, categoria: "Geral", descricao: "", filtro: "", obrigatorio: false, ...extra });
const TITULO = P("titulo", "Título", "texto", "", { categoria: "Identificação", descricao: "Nome exibido no cartão (opcional)." });
const EMERRO = P("emErro", "Em caso de erro", "lista", "Parar", { opcoes: ["Parar", "Continuar"], categoria: "Execução", descricao: "O que fazer se este passo falhar." });
const VEL = P("velocidade", "Velocidade", "int", "10", { min: 0, max: 100, categoria: "Movimento", descricao: "0 = instantâneo." });

const TI = "#f59e0b", MOUSE = "#38bdf8", TECLADO = "#a78bfa", FLUXO = "#00ff41";
const acoes = [
    cat("inicio", "Início", "▶", "fluxo.inicio", FLUXO, "Fluxo", "", [TITULO]),
    cat("fim", "Fim", "⏹", "fluxo.fim", FLUXO, "Fluxo", "", [TITULO]),
    cat("aguardar", "Aguardar", "⏱", "fluxo.aguardar", FLUXO, "Fluxo", "{tempoMs} ms", [TITULO, P("tempoMs", "Tempo (ms)", "int", "1000", { min: 0, max: 3600000, obrigatorio: true, categoria: "Espera" }), EMERRO]),
    cat("comentario", "Comentário", "💬", "fluxo.comentario", FLUXO, "Fluxo", "{texto}", [TITULO, P("texto", "Texto", "textoLongo", "")]),
    // Condições: 1ª saída = ✓ Sim, 2ª saída = ✗ Não (Else If liga na 2ª do If)
    cat("if", "If / Else", "?", "fluxo.if", FLUXO, "Fluxo", "{valorA} {operador} {valorB}", [TITULO,
        P("valorA", "Valor A", "texto", "", { obrigatorio: true }),
        P("operador", "Operador", "lista", "igual a", { opcoes: ["igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a", "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"] }), P("valorB", "Valor B", "texto", "")]),
    cat("elseif", "Else If", "?:", "fluxo.elseif", FLUXO, "Fluxo", "{valorA} {operador} {valorB}", [TITULO,
        P("valorA", "Valor A", "texto", "", { obrigatorio: true }),
        P("operador", "Operador", "lista", "igual a", { opcoes: ["igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a", "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"] }), P("valorB", "Valor B", "texto", "")]),
    // Laços: 1ª saída = ↻ corpo, 2ª saída = ➜ depois (ver Acoes.Lacos.xml)
    cat("for", "For  (contador)", "↻", "laco.for", FLUXO, "Fluxo", "{variavel}: {de} → {ate} (passo {passo})", [TITULO,
        P("variavel", "Variável do contador", "texto", "i", { obrigatorio: true }), P("de", "De", "texto", "1", { obrigatorio: true }),
        P("ate", "Até (inclusive)", "texto", "10", { obrigatorio: true }), P("passo", "Passo", "texto", "1", { obrigatorio: true }),
        P("maxIteracoes", "Máximo de repetições", "int", "100000", { min: 0, max: 100000000 }), P("intervaloMs", "Intervalo (ms)", "int", "0", { min: 0, max: 3600000 })]),
    cat("while", "While  (condição)", "⟳", "laco.while", FLUXO, "Fluxo", "{modo} {valorA} {operador} {valorB}", [TITULO,
        P("modo", "Repetir", "lista", "Enquanto", { opcoes: ["Enquanto", "Até que"] }), P("valorA", "Valor A", "texto", "", { obrigatorio: true }),
        P("operador", "Operador", "lista", "igual a", { opcoes: ["igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a", "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"] }), P("valorB", "Valor B", "texto", ""),
        P("contadorVar", "Contador de voltas (variável)", "texto", ""),
        P("maxIteracoes", "Máximo de repetições", "int", "1000", { min: 0, max: 100000000 }), P("intervaloMs", "Intervalo (ms)", "int", "0", { min: 0, max: 3600000 })]),
    cat("foreach", "ForEach  (lista)", "∀", "laco.foreach", FLUXO, "Fluxo", "Para cada {itemVar} em {listaVar}{lista}", [TITULO,
        P("listaVar", "Lista de origem (variável)", "texto", ""), P("lista", "Lista", "textoLongo", ""),
        P("separador", "Separador", "lista", "Vírgula", { opcoes: ["Vírgula", "Ponto e vírgula", "Quebra de linha", "Barra vertical", "Tabulação", "Espaço", "Personalizado"] }),
        P("separadorTexto", "Separador personalizado", "texto", ""), P("itemVar", "Variável do item", "texto", "item", { obrigatorio: true }),
        P("indiceVar", "Variável da posição", "texto", "indice"), P("aparar", "Remover espaços das pontas", "bool", "True"), P("ignorarVazios", "Ignorar itens vazios", "bool", "True"),
        P("maxIteracoes", "Máximo de repetições", "int", "100000", { min: 0, max: 100000000 }), P("intervaloMs", "Intervalo (ms)", "int", "0", { min: 0, max: 3600000 })]),
    cat("proximo", "Próximo loop", "⏭", "laco.proximo", FLUXO, "Fluxo", "Quando: {operador} {valorA} {valorB}", [TITULO,
        P("valorA", "Valor A", "texto", ""), P("operador", "Operador", "lista", "sempre", { opcoes: ["sempre", "igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a", "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"] }), P("valorB", "Valor B", "texto", "")]),
    cat("sair", "Sair do loop", "✕", "laco.sair", FLUXO, "Fluxo", "Quando: {operador} {valorA} {valorB}", [TITULO,
        P("valorA", "Valor A", "texto", ""), P("operador", "Operador", "lista", "sempre", { opcoes: ["sempre", "igual a", "diferente de", "maior que", "maior ou igual a", "menor que", "menor ou igual a", "contém", "não contém", "começa com", "termina com", "está vazio", "não está vazio"] }), P("valorB", "Valor B", "texto", "")]),
    cat("clique", "Clique", "🖱", "mouse.clique", MOUSE, "Mouse", "{botao} em ({X}, {Y})", [TITULO,
        P("X", "X", "int", "0", { categoria: "Posição", obrigatorio: true }), P("Y", "Y", "int", "0", { categoria: "Posição", obrigatorio: true }),
        P("botao", "Botão", "lista", "Esquerdo", { opcoes: ["Esquerdo", "Direito", "Meio"], categoria: "Clique" }),
        P("cliques", "Cliques", "int", "1", { min: 1, max: 10, categoria: "Clique" }), VEL, EMERRO]),
    cat("mover", "Mover mouse", "↗", "mouse.mover", MOUSE, "Mouse", "para ({X}, {Y})", [TITULO, P("X", "X", "int", "0", { obrigatorio: true }), P("Y", "Y", "int", "0", { obrigatorio: true }), VEL, EMERRO]),
    cat("arrastar", "Arrastar", "✋", "mouse.arrastar", MOUSE, "Mouse", "({DeX},{DeY}) → ({ParaX},{ParaY})", [TITULO, P("DeX", "De X", "int", "0"), P("DeY", "De Y", "int", "0"), P("ParaX", "Para X", "int", "0"), P("ParaY", "Para Y", "int", "0"), VEL, EMERRO]),
    cat("digitar", "Digitar texto", "⌨", "teclado.digitar", TECLADO, "Teclado", "{texto}", [TITULO, P("texto", "Texto", "textoLongo", "", { obrigatorio: true }), P("atraso", "Atraso (ms)", "int", "20", { min: 0, max: 2000 }), EMERRO]),
    cat("tecla", "Tecla / atalho", "⌥", "teclado.tecla", TECLADO, "Teclado", "{ctrl}{shift}{alt}{tecla}", [TITULO, P("tecla", "Tecla", "texto", "Enter", { obrigatorio: true }), P("ctrl", "Ctrl", "bool", "False"), P("shift", "Shift", "bool", "False"), P("alt", "Alt", "bool", "False"), EMERRO]),
    cat("extrairCsv", "Extrair CSV", "▤", "dados.csv", "#0E7C86", "Extração de Dados", "{variavel} ← {arquivo}", [TITULO,
        P("variavel", "Nome da tabela (variável)", "texto", "dados", { obrigatorio: true }), P("arquivo", "Arquivo", "arquivo", "", { obrigatorio: true }),
        P("separador", "Separador", "lista", "Auto", { opcoes: ["Auto", ";", ",", "Tab"] }), P("cabecalho", "Primeira linha é cabeçalho", "bool", "True"),
        P("campos", "Campos escolhidos", "texto", ""), P("filtros", "Condições (filtro de linhas)", "textoLongo", ""), P("semDuplicadas", "Remover duplicadas", "bool", "False"),
        P("maxLinhas", "Máximo de linhas", "int", "0"), EMERRO]),
    cat("ps", "PowerShell", "PS", "ti.powershell", TI, "Scripts", "{arquivo}", [TITULO,
        P("origem", "Origem", "lista", "Arquivo", { opcoes: ["Arquivo", "Inline"], obrigatorio: true }), P("script", "Script (.ps1 ou comando)", "textoLongo", "", { obrigatorio: true }),
        P("argumentos", "Argumentos", "texto", ""), P("pasta", "Pasta de trabalho", "texto", ""), P("timeoutS", "Timeout (s)", "int", "300", { min: 1, max: 86400 }), P("saidaVar", "Guardar saída em (variável)", "texto", ""), EMERRO]),
    cat("bat", "BAT / CMD", "▮", "ti.bat", TI, "Scripts", "{arquivo}", [TITULO,
        P("arquivo", "Arquivo .bat/.cmd ou comando", "textoLongo", "", { obrigatorio: true }), P("argumentos", "Argumentos", "texto", ""), P("pasta", "Pasta de trabalho", "texto", ""), P("timeoutS", "Timeout (s)", "int", "300", { min: 1, max: 86400 }), P("saidaVar", "Guardar saída em (variável)", "texto", ""), EMERRO]),
    cat("ocr", "Ler texto da tela", "🔎", "tela.ocr", "#fb923c", "Tela", "", [TITULO], false),
];
const ehTI = (a) => a.categoria === "Scripts" || a.categoria === "Windows";
const montar = (lista) => {
    const m = {};
    for (const a of lista) (m[a.categoria] ??= { nome: a.categoria, cor: a.cor, itens: [] }).itens.push({ grupo: null, acao: a });
    return Object.values(m);
};
// RPA assistido: tudo menos TI. Automacao de TI: categorias proprias + blocos neutros (Fluxo), como o C# monta com AcoesTI.xml + Acoes.xml.
const catalogo = () => ({ categorias: montar(acoes.filter((a) => !ehTI(a))), erro: null });
const catalogoTI = () => ({ categorias: [...montar(acoes.filter(ehTI)), ...montar(acoes.filter((a) => a.categoria === "Fluxo"))], erro: null });

const temas = { matrix: ["Matrix", true], classico: ["Clássico (claro)", false] };
const CORES = {
    matrix: {},
    classico: {
        Fundo: "#f4f6f8", Superficie: "#ffffff", SuperficieAlt: "#eef1f5", Borda: "#d5dbe3", Primaria: "#0b7a3b", PrimariaHover: "#0e9448", PrimariaPressionada: "#075c2c",
        PrimariaSuave: "#e3f4ea", TextoSobrePrimaria: "#ffffff", Texto: "#1b2430", TextoSecundario: "#5b6776", TextoDesabilitado: "#a5afbc", PerigoSuave: "#fde8ec", CanvasFundo: "#fafbfc", CanvasGrade: "#e8ecf1", CanvasGradeForte: "#d6dce5"
    },
};
let temaId = "matrix";
const dtoTema = () => ({
    id: temaId, nome: temas[temaId][0], escuro: temas[temaId][1], fonteUi: "Segoe UI", erro: null,
    cores: CORES[temaId], metricas: { RaioBotao: 10, RaioCard: 12 },
    temas: Object.entries(temas).map(([id, [nome]]) => ({ id, nome, embutido: true, ativo: id === temaId })),
});

const regras = () => ({
    titular: "DESENVOLVIMENTO", versaoAtual: "1.0.0", versaoUltima: "1.0.2", validade: "2027-11-29", diasRestantes: 362,
    licencaValida: true, versaoObrigatoriaPendente: false, avisoLicenca: false, versaoNovaDisponivel: true,
    mensagemBloqueio: null, mensagemAviso: null, mensagemVersaoNova: "Nova versão 1.0.2 disponível.", urlDownload: "https://example.com/orion",
    aviso: "Nova versão 1.0.2 disponível.", nivel: "info",
    permissoes: Object.fromEntries(["NovoFluxo", "AbrirArquivo", "Chat", "AbrirRecente", "AbrirNoEditor", "Pip", "Remover", "Agendar", "Nuvem"].map((f) => [f, { ok: true, motivo: null }])),
});

const no = (id, acao, x, y, proximo, valores = {}) => ({ id, acao, x, y, proximo, valores });
const fluxoExemplo = (caminho) => ({
    nome: caminho.split(/[\\/]/).pop().replace(/\.uax$/, ""), caminho,
    tipo: recentes.find((x) => x.caminho === caminho)?.tipo ?? "assistida",
    nos: [
        no("a1", "inicio", 40, 40, "a2", { titulo: "" }),
        no("a2", "clique", 40, 144, "a3", { X: "640", Y: "360", botao: "Esquerdo", cliques: "1", velocidade: "10", emErro: "Parar" }),
        no("a3", "aguardar", 40, 248, "a4", { tempoMs: "800" }),
        no("a4", "digitar", 40, 352, "a5", { texto: "Olá, Orion!", atraso: "20" }),
        no("a5", "tecla", 40, 456, "a6", { tecla: "Enter", ctrl: "True" }),
        no("a6", "fim", 40, 560, null, {}),
    ],
});

const agora = Date.now(), min = 60000;
const iso = (t) => new Date(t - new Date().getTimezoneOffset() * min).toISOString().slice(0, 19);
let recentes = [
    { caminho: "C:\\Fluxos\\Cadastro de clientes.uax", tipo: "assistida", agenda: { ordem: 1, agendado: true, dataExecucao: iso(agora + 90 * min), dataFim: iso(agora + 100 * min), ultimoInicio: iso(agora - 26 * 60 * min), ultimoFim: iso(agora - 26 * 60 * min + 74000), duracaoSegundos: 74, ultimoStatus: "Sucesso", ultimoErro: false, ultimoDetalhe: "12 etapas", ignoradoEm: null } },
    { caminho: "C:\\Fluxos\\Importar planilha.uax", tipo: "automacaoTI", agenda: { ordem: 2, agendado: false, dataExecucao: null, dataFim: null, ultimoInicio: iso(agora - 3 * 60 * min), ultimoFim: iso(agora - 3 * 60 * min + 31000), duracaoSegundos: 31, ultimoStatus: "Erro", ultimoErro: true, ultimoDetalhe: "Janela 'Excel' não encontrada", ignoradoEm: null } },
    { caminho: "D:\\Backup\\Relatório mensal.uax", tipo: "automacaoTI", agenda: null },
].map((r) => ({ ...r, nome: r.caminho.split(/[\\/]/).pop().replace(/\.uax$/, ""), pasta: r.caminho.replace(/[\\/][^\\/]*$/, ""), existe: !r.caminho.startsWith("D:") }));

let execTimer = null, pausado = false;

export function instalar(receber) {
    const emitir = (evento, dados) => setTimeout(() => receber({ evento, dados }), 0);

    const canais = {
        "sistema.iniciar": () => ({ tema: dtoTema(), regras: regras(), catalogo: catalogo(), catalogoTI: catalogoTI() }),
        "sistema.sujo": () => null,
        "sistema.abrirUrl": () => null,
        "sistema.lerImagem": () => ({ dados: "data:image/svg+xml;utf8," + encodeURIComponent("<svg xmlns='http://www.w3.org/2000/svg' width='120' height='60'><rect width='120' height='60' rx='8' fill='#2a6'/><text x='60' y='36' font-size='14' text-anchor='middle' fill='#fff'>exemplo</text></svg>") }),
        "sistema.escolherArquivo": () => ({ caminho: "C:\\Arquivos\\exemplo.txt" }),
        "tema.obter": () => dtoTema(),
        "tema.definir": ({ id }) => { temaId = id; emitir("tema.alterado", dtoTema()); return null; },
        "tema.recarregar": () => { emitir("tema.alterado", dtoTema()); return null; },
        "tema.criarPersonalizado": () => ({ caminho: "C:\\Users\\voce\\AppData\\Roaming\\Orion\\Temas\\Meu tema.xml" }),
        "tema.abrirPasta": () => null,
        "conta.obter": () => regras(),
        "conta.permite": () => ({ ok: true, motivo: null }),
        "catalogo.obter": (d) => (d?.tipo === "automacaoTI" ? catalogoTI() : catalogo()),
        "fluxos.recentes": () => recentes,
        "fluxos.novo": () => null,
        "fluxos.escolher": () => ({ caminho: "C:\\Fluxos\\Cadastro de clientes.uax" }),
        "fluxos.abrir": ({ caminho }) => fluxoExemplo(caminho),
        "fluxos.salvar": ({ fluxo, caminho }) => (recentes.forEach((x) => { if (x.caminho === caminho) x.tipo = fluxo.tipo; }), { caminho: caminho || `C:\\Fluxos\\${fluxo.nome}.uax`, nome: fluxo.nome }),
        "fluxos.remover": ({ caminho }) => { recentes = recentes.filter((r) => r.caminho !== caminho); return null; },
        "fluxos.agenda.obter": ({ caminho }) => {
            const r = recentes.find((x) => x.caminho === caminho), d = new Date(agora + 10 * min);
            return { ordem: r?.agenda?.ordem ?? 3, data: iso(d).slice(0, 10), horaIni: iso(d).slice(11), horaFim: iso(d.getTime() + 10 * min).slice(11), agendado: !!r?.agenda?.agendado, historico: r?.agenda ?? null };
        },
        "fluxos.agenda.salvar": () => null,
        "chat.abrir": () => ({ mensagem: "O assistente de IA ainda não foi conectado nesta versão." }),
        "nuvem.acao": () => ({ mensagem: "Integração de nuvem ainda não configurada neste projeto." }),
        "fluxos.pip": () => ({ mensagem: "Execução em Picture in Picture ainda não foi implementada." }),
        "dados.previa": ({ filtros }) => {   // amostra fixa; aplica so filtros simples para testar a tela
            const colunas = ["Cliente", "Cidade", "Valor", "Status"];
            let linhas = [["Ana", "Belo Horizonte", "1.250,00", "Ativo"], ["Bruno", "Contagem", "980,50", "Inativo"], ["Carla", "Betim", "2.400,00", "Ativo"], ["Diego", "Belo Horizonte", "310,00", "Ativo"]];
            const lidas = linhas.length;
            for (const l of (filtros || "").split("\n").filter(Boolean)) {
                const [col, op, ...r] = l.split("|"), i = colunas.indexOf(col), v = r.join("|").toLowerCase();
                if (i < 0) continue;
                linhas = linhas.filter((x) => op === "igual a" ? x[i].toLowerCase() === v : op === "contém" ? x[i].toLowerCase().includes(v) : op === "diferente de" ? x[i].toLowerCase() !== v : true);
            }
            return { colunas, linhas, lidas, filtradas: linhas.length, aviso: null, erro: null };
        },
        "captura.posicao": () => ({ x: 200 + Math.round(Math.random() * 800), y: 150 + Math.round(Math.random() * 500) }),
        "execucao.estado": () => ({ emExecucao: !!execTimer, pausado }),
        "execucao.pausar": () => { pausado = true; emitir("execucao.estado", { emExecucao: true, pausado }); return null; },
        "execucao.retomar": () => { pausado = false; emitir("execucao.estado", { emExecucao: true, pausado }); return null; },
        "execucao.parar": () => { fim("⛔ Execução interrompida pelo usuário."); return null; },
        "execucao.iniciar": ({ fluxo, inicioId }) => {
            const ordem = []; const m = new Map(fluxo.nos.map((n) => [n.id, n]));
            const fila = [inicioId ? m.get(inicioId) : fluxo.nos.find((x) => x.acao === "inicio")];
            while (fila.length) {   // em largura, seguindo todas as saidas na ordem
                const n = fila.shift();
                if (!n || ordem.includes(n)) continue;
                if (!/true/i.test(n.valores?._ignorado ?? "")) ordem.push(n);
                fila.push(...(n.proximos ?? []).map((id) => m.get(id)));
            }
            let i = 0; pausado = false;
            const hora = () => new Date().toTimeString().slice(0, 8);
            const log = (mensagem) => emitir("execucao.log", { mensagem, hora: hora() });
            emitir("execucao.estado", { emExecucao: true, pausado: false });
            log(`▶ Iniciando "${fluxo.nome}" (${ordem.length} passos)`);
            const passo = () => {
                if (pausado) return;
                if (i > 0) emitir("execucao.no", { id: ordem[i - 1].id, estado: "sucesso" });
                if (i >= ordem.length) return fim("✓ Fluxo concluído.");
                const n = ordem[i++];
                emitir("execucao.no", { id: n.id, estado: "executando" });
                log(`  ${i}. ${n.acao}`);
            };
            execTimer = setInterval(passo, 600);
            return null;
        },
    };

    function fim(msg) {
        clearInterval(execTimer); execTimer = null; pausado = false;
        emitir("execucao.log", { mensagem: msg, hora: new Date().toTimeString().slice(0, 8) });
        emitir("execucao.estado", { emExecucao: false, pausado: false });
    }

    return (msg) => {
        const f = canais[msg.canal];
        setTimeout(() => {
            if (!f) return receber({ id: msg.id, ok: false, erro: `Canal desconhecido: '${msg.canal}'.` });
            try { receber({ id: msg.id, ok: true, dados: f(msg.dados ?? undefined) ?? null }); }
            catch (e) { receber({ id: msg.id, ok: false, erro: e.message }); }
        }, 20);
    };
}