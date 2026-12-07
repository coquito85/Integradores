import { app, catalogoDe } from "../estado.js";
import { h, trocar } from "../util.js";
import { icone } from "../icones.js";
import { TIPOS_FLUXO } from "../editor/modelo.js";

const TIPO_PROP = {
    texto: "Texto", textoLongo: "Texto longo", int: "Número inteiro", numero: "Número", bool: "Sim / Não", lista: "Lista", arquivo: "Arquivo",
};
const PROPS_COMUNS = new Set(["titulo", "descricao", "emerro"]);

const kbd = (...t) => h("span", null, ...t.map((x, i) => [i ? " + " : "", h("kbd", null, x)]).flat());
const lista = (...itens) => h("ul", { class: "aj-lista" }, itens.map((i) => h("li", null, i)));
const p = (...c) => h("p", null, ...c);
const cod = (t) => h("code", null, t);

function tabelaSimples(cabecalho, linhas) {
    return h("div", { class: "card tabela-wrap aj-tab" }, h("table", { class: "tabela" },
        h("thead", null, h("tr", null, cabecalho.map((c) => h("th", null, c)))),
        h("tbody", null, linhas.map((l) => h("tr", null, l.map((c, i) => h("td", { class: i === 0 ? "nome-col" : "" }, c)))))));
}

const SECOES = [
    {
        id: "visao", titulo: "Visão geral", icone: "orbita",
        corpo: () => [
            p("O Orion Automator monta automações como um ", h("b", null, "fluxo"), ": uma sequência de ", h("b", null, "cards"),
                " (ações) ligados por setas. A execução começa no card ", h("b", null, "Início"), " e segue as ligações na ordem indicada."),
            lista(
                [h("b", null, "Fluxos"), " — lista dos seus fluxos recentes, agendamento e criação de novos."],
                [h("b", null, "Editor"), " — onde você desenha o fluxo: escolhe ações, liga os cards e configura as propriedades."],
                [h("b", null, "Histórico"), " — resultado da última execução de cada fluxo."],
                [h("b", null, "Conta"), " — licença, versão e aparência do aplicativo."]),
            p("Cada fluxo é salvo em um arquivo ", cod(".uax"), "."),
        ],
    },
    {
        id: "tipos", titulo: "Tipos de fluxo", icone: "fluxo",
        corpo: () => [
            p("O tipo é escolhido ao criar o fluxo e ", h("b", null, "não pode ser alterado depois"),
                ": cada tipo tem o seu próprio catálogo de ações e a sua forma de executar."),
            tabelaSimples(["Tipo", "Situação", "Para que serve"], TIPOS_FLUXO.map((t) => [
                h("span", { class: "aj-tipo" }, icone(t.icone, 15), t.rotulo),
                t.emBreve ? h("span", { class: "aj-selo breve" }, "Em breve") : h("span", { class: "aj-selo ok" }, "Disponível"),
                t.descricao,
            ])),
        ],
    },
    {
        id: "comecar", titulo: "Criando um fluxo", icone: "mais",
        corpo: () => [
            lista(
                ["Em ", h("b", null, "Fluxos"), ", clique em ", h("b", null, "Novo fluxo"), " e escolha o tipo. Dentro do editor, ", h("b", null, "Novo"), " ou o ", h("b", null, "+"), " das abas abrem outro fluxo do mesmo tipo."],
                ["No painel ", h("b", null, "Ações"), " (à esquerda), arraste uma ação para o canvas ou dê dois cliques. Use a busca para achar rápido."],
                ["Para ligar dois cards, arraste do círculo de saída de um até o outro. Um card pode ter várias saídas: o número na seta é a ordem de execução."],
                ["Clique em um card para editar suas ", h("b", null, "propriedades"), " no painel da direita."],
                ["Clique com o botão direito no card ou na seta para copiar, duplicar, ignorar, definir ponto de pausa ou excluir."],
                [h("b", null, "Salvar"), " grava o arquivo ", cod(".uax"), ". ", h("b", null, "Organizar"), " reposiciona os cards automaticamente."]),
        ],
    },
    {
        id: "executar", titulo: "Executando e depurando", icone: "play",
        corpo: () => [
            lista(
                [h("b", null, "Executar"), " roda o fluxo desde o Início. No menu do card há também ", h("b", null, "Executar a partir daqui"), "."],
                [h("b", null, "Pausar / Retomar"), " e ", h("b", null, "Parar"), " controlam a execução em andamento. Durante a execução o editor fica somente leitura."],
                [h("b", null, "Ponto de pausa"), " (menu do card): a execução pausa ao chegar nele."],
                [h("b", null, "Ignorar"), " (menu do card): o card é pulado sem ser excluído."],
                ["O painel ", h("b", null, "Registro de execução"), " mostra o que cada card fez, incluindo a saída de scripts e os erros."]),
            h("h4", null, "Em caso de erro"),
            p("Todo card tem a propriedade ", h("b", null, "Em caso de erro"), ":"),
            tabelaSimples(["Opção", "O que acontece"], [
                ["Stop", "Interrompe o fluxo no card que falhou (padrão)."],
                ["Continue", "Registra o erro e segue para o próximo card."],
                ["Retry", "Tenta o card novamente, até 3 vezes."],
            ]),
        ],
    },
    {
        id: "variaveis", titulo: "Variáveis e textos", icone: "copiar",
        corpo: () => [
            p("Os campos de texto aceitam variáveis no formato ", cod("{{nome}}"), ". Na execução o Orion troca pelo valor atual."),
            lista(
                ["Crie variáveis com as ações da categoria ", h("b", null, "Variável"), "; muitas ações também gravam o resultado em uma variável (campos “Guardar … em”)."],
                ["Linhas de uma tabela de dados: ", cod("{{tabela[1].campo}}"), " ou ", cod("{{tabela[contador].campo}}"), " (a linha pode ser um número ou outra variável)."],
                ["Variável inexistente vira texto vazio."],
                ["Para segredos (como tokens), prefira variáveis ao invés de gravar o valor no fluxo."]),
        ],
    },
    {
        id: "navegador", titulo: "Navegador: preencher campos", icone: "raio",
        corpo: () => [
            p("Os cards da categoria ", h("b", null, "Navegador"), " agem na janela aberta por ", h("b", null, "Abrir navegador"), " (ou escolhida em ", h("b", null, "Selecionar janela"),
                "). O ", h("b", null, "Digitar no campo"), " espera o campo ficar visível, acha pelo ID ou pelo nome e escreve o texto nele."),
            h("h4", null, "Exemplo: fazer login em um site"),
            lista(
                [h("b", null, "Definir variável"), " ", cod("usuario"), " e outra ", cod("senha"), " com os valores de acesso."],
                [h("b", null, "Abrir navegador"), " com a URL ", cod("https://meusite.com/login"), "."],
                [h("b", null, "Digitar no campo"), ": Localizar por ", h("b", null, "ID HTML"), ", Valor ", cod("email"), ", Texto ", cod("{{usuario}}"), "."],
                [h("b", null, "Digitar no campo"), ": Localizar por ", h("b", null, "ID HTML"), ", Valor ", cod("senha"), ", Texto ", cod("{{senha}}"), ", com ", h("b", null, "Pressionar Enter ao final"), " marcado para enviar o formulário."]),
            h("h4", null, "Como descobrir o ID do campo"),
            lista(
                ["No navegador, aperte ", kbd("F12"), " e clique com o botão direito no campo da página, escolhendo ", h("b", null, "Inspecionar"), "."],
                ["Copie o valor do atributo ", cod("id"), ", por exemplo ", cod("<input id=\"email\">"), " → ", cod("email"), ". Digite sem o ", cod("#"), "; maiúsculas e minúsculas importam."],
                ["Se o campo não tiver ", cod("id"), ", use ", h("b", null, "Nome contém"), " com o rótulo do campo, por exemplo ", cod("Senha"), "."]),
            tabelaSimples(["Localizar por", "Como compara", "Exemplo de Valor"], [
                [h("b", null, "ID HTML"), "Atributo id igual ao Valor, diferenciando maiúsculas. É o mais confiável.", cod("email")],
                [h("b", null, "Nome contém"), "O nome do campo (rótulo, placeholder) contém o Valor, sem diferenciar maiúsculas.", cod("Senha")],
                [h("b", null, "Nome exato"), "O nome do campo é igual ao Valor, sem diferenciar maiúsculas.", cod("Pesquisar")],
            ]),
            h("h4", null, "Quando o campo não recebe o texto"),
            lista(
                [h("b", null, "Modo de digitação"), ": Automático preenche direto (rápido) e, se o campo não aceitar, digita pelo teclado. Troque para ", h("b", null, "Teclado"), " em campos com máscara (CPF, telefone) ou que validam enquanto digita."],
                [h("b", null, "Qual ocorrência"), ": use 2, 3… quando vários campos casam com a busca, como dois campos ", cod("Telefone"), "."],
                [h("b", null, "Tempo limite"), ": aumente em páginas lentas. O campo precisa estar visível; role a página antes se ele estiver fora da tela."],
                [h("b", null, "Limpar antes"), ": marcado, apaga o conteúdo atual antes de digitar. Desmarcado, no modo Automático o texto é acrescentado ao final."]),
            h("h4", null, "Exemplo: preencher um campo para cada linha de um CSV"),
            lista(
                [h("b", null, "Extrair CSV"), " carrega a tabela ", cod("dados"), "."],
                [h("b", null, "For (contador)"), " com variável ", cod("i"), ", De ", cod("1"), " e Até ", cod("{{dados.total}}"), "."],
                ["No corpo do laço, ", h("b", null, "Digitar no campo"), " com Texto ", cod("{{dados[i].Email}}"), " escreve o e-mail da linha atual."]),
        ],
    },
    {
        id: "atalhos", titulo: "Atalhos de teclado", icone: "editor",
        corpo: () => [
            tabelaSimples(["Atalho", "Ação"], [
                [kbd("Ctrl", "S"), "Salvar"], [kbd("Ctrl", "Shift", "S"), "Salvar como…"], [kbd("Ctrl", "O"), "Abrir fluxo"],
                [kbd("Ctrl", "W"), "Fechar a aba"], [kbd("Ctrl", "Tab"), "Próxima aba (com Shift, anterior)"],
                [kbd("Ctrl", "Z"), "Desfazer"], [kbd("Ctrl", "Y"), "Refazer (ou Ctrl+Shift+Z)"],
                [kbd("Ctrl", "C"), "Copiar cards selecionados"], [kbd("Ctrl", "V"), "Colar"], [kbd("Ctrl", "A"), "Selecionar tudo"],
                [kbd("Delete"), "Excluir a seleção"], [kbd("Esc"), "Cancelar / limpar seleção"],
                [kbd("Ctrl", "0"), "Zoom 100%"], [kbd("Ctrl", "B"), "Recolher ou expandir o menu lateral"],
                [kbd("F5"), "Executar (Shift+F5 para parar)"], [kbd("F6"), "Pausar / retomar a execução"], [kbd("F9"), "Ponto de pausa no card selecionado"],
            ]),
        ],
    },
    {
        id: "agenda", titulo: "Agendamento", icone: "calendario",
        corpo: () => [
            p("Em ", h("b", null, "Fluxos"), ", selecione um fluxo e use o painel ", h("b", null, "Agendamento"),
                " para definir data, hora de início e de fim. A ", h("b", null, "Ordem"), " indica a sequência quando vários fluxos são agendados."),
            p("O resultado de cada execução, manual ou agendada, aparece em ", h("b", null, "Histórico"), ". Se o horário passar sem executar, o fluxo aparece como ", h("b", null, "Ignorado"), "."),
        ],
    },
];

function linhaPropriedade(x) {
    const opcoes = x.tipo === "lista" && x.opcoes?.length ? h("div", { class: "aj-ops" }, x.opcoes.join(" · ")) : null;
    const padrao = x.padrao !== "" && x.padrao != null ? h("div", { class: "aj-padrao" }, "Padrão: ", cod(String(x.padrao))) : null;
    const faixa = x.min != null || x.max != null ? h("div", { class: "aj-padrao" }, `Faixa: ${x.min ?? "—"} a ${x.max ?? "—"}`) : null;
    return h("tr", null,
        h("td", { class: "n" }, x.rotulo, x.obrigatorio ? h("span", { class: "aj-obrig", title: "Obrigatório" }, "*") : null),
        h("td", { class: "t" }, TIPO_PROP[x.tipo] ?? x.tipo, opcoes),
        h("td", { class: "d" }, x.descricao || "—", padrao, faixa));
}

function tabelaPropriedades(props) {
    const visiveis = props.filter((x) => !PROPS_COMUNS.has(x.nome.toLowerCase()));
    if (!visiveis.length) return h("p", { class: "aj-nota" }, "Esta ação não tem propriedades além das comuns.");
    const grupos = new Map();
    for (const x of visiveis) { const g = x.categoria || "Geral"; if (!grupos.has(g)) grupos.set(g, []); grupos.get(g).push(x); }

    return h("div", { class: "aj-props" }, [...grupos].map(([grupo, itens]) =>
        h("div", null,
            h("div", { class: "aj-grupo" }, grupo.replace(/^\d+\s*-\s*/, "")),
            h("table", { class: "aj-tabela-prop" }, h("tbody", null, itens.map(linhaPropriedade))))));
}

function cartaoAcao(a) {
    const det = h("details", { class: "aj-acao", dataset: { busca: `${a.rotulo} ${a.descricao} ${a.categoria}`.toLowerCase() } },
        h("summary", null,
            h("span", { class: "aj-acao-ic" }, a.icone || "•"),
            h("span", { class: "aj-acao-txt" }, h("b", null, a.rotulo), h("span", null, a.descricao || "")),
            icone("chevron", 15)),
        h("div", { class: "aj-acao-corpo" }, tabelaPropriedades(a.propriedades ?? [])));
    return det;
}

function catalogoDoTipo(tipo) {
    const cat = catalogoDe(tipo.id);
    const temProprio = !!app.catalogos?.[tipo.id];
    if (tipo.emBreve && !temProprio) return h("div", { class: "card aj-embreve" }, icone(tipo.icone, 30), h("b", null, `${tipo.rotulo} — em breve`),
        h("span", null, "Este tipo ainda está em desenvolvimento e não tem ações disponíveis."));
    if (!cat) return h("p", { class: "aj-nota" }, "Catálogo indisponível no momento.");

    return h("div", null, cat.categorias.map((c) => {
        const acoes = c.itens.filter((i) => i.acao).map((i) => i.acao);
        if (!acoes.length) return null;
        return h("section", { class: "aj-cat", dataset: { cat: c.nome } },
            h("h4", null, h("span", { class: "aj-cat-cor", style: { background: c.cor } }), c.nome, h("small", null, `${acoes.length} ação(ões)`)),
            acoes.map(cartaoAcao));
    }));
}

function secaoCatalogo() {
    let tipoAtual = TIPOS_FLUXO.find((t) => !t.emBreve)?.id ?? "assistida";
    const busca = h("input", { type: "search", class: "aj-busca", placeholder: "Buscar ação…", "aria-label": "Buscar ação" });
    const abas = h("div", { class: "aj-abas", role: "tablist" });
    const corpo = h("div", { class: "aj-cat-corpo" });
    const vazio = h("p", { class: "aj-nota oculto" }, "Nenhuma ação encontrada.");

    function desenhar() {
        abas.classList.toggle("oculto", TIPOS_FLUXO.length < 2);
        trocar(abas, TIPOS_FLUXO.map((t) => h("button", {
            type: "button", role: "tab", class: "aj-aba", "aria-selected": String(t.id === tipoAtual),
            onclick: () => { tipoAtual = t.id; desenhar(); },
        }, icone(t.icone, 14), t.curto, t.emBreve ? h("em", null, "em breve") : null)));
        trocar(corpo, catalogoDoTipo(TIPOS_FLUXO.find((t) => t.id === tipoAtual)));
        filtrar();
    }
    function filtrar() {
        const q = busca.value.trim().toLowerCase();
        let achou = 0;
        corpo.querySelectorAll(".aj-acao").forEach((d) => {
            const ok = !q || d.dataset.busca.includes(q);
            d.classList.toggle("oculto", !ok);
            if (q && ok) d.open = true; else if (!q) d.open = false;
            if (ok) achou++;
        });
        corpo.querySelectorAll(".aj-cat").forEach((s) => s.classList.toggle("oculto", !s.querySelector(".aj-acao:not(.oculto)")));
        vazio.classList.toggle("oculto", !q || achou > 0);
    }
    busca.addEventListener("input", filtrar);

    const el = [
        p("Todas as ações disponíveis em cada tipo de fluxo, geradas direto do catálogo do aplicativo. Clique em uma ação para ver as propriedades. ",
            h("span", { class: "aj-obrig" }, "*"), " = obrigatória."),
        h("div", { class: "aj-barra" }, abas, busca),
        corpo, vazio,
        h("h4", null, "Propriedades comuns a todas as ações"),
        tabelaSimples(["Propriedade", "Para que serve"], [
            ["Nome do card", "Título mostrado no cartão do fluxo."],
            ["Descrição do card", "Nota curta que aparece abaixo do nome no cartão. Se vazia, o cartão mostra o resumo automático da ação."],
            ["Em caso de erro", "Stop, Continue ou Retry (veja “Executando e depurando”)."],
        ]),
    ];
    desenhar();
    return el;
}

export default {
    id: "ajuda",

    montar(el) {
        const todas = [...SECOES.slice(0, 6), { id: "catalogo", titulo: "Catálogo de ações", icone: "raio", corpo: secaoCatalogo }, ...SECOES.slice(6)];
        const corpo = h("div", { class: "aj-conteudo" }, todas.map((s) =>
            h("section", { class: "aj-secao", id: `aj-${s.id}`, "aria-labelledby": `aj-t-${s.id}` },
                h("h2", { id: `aj-t-${s.id}` }, icone(s.icone, 20), s.titulo), s.corpo())));

        const indice = h("nav", { class: "aj-indice", "aria-label": "Nesta página" }, todas.map((s) =>
            h("a", { href: `#aj-${s.id}`, onclick: (e) => { e.preventDefault(); document.getElementById(`aj-${s.id}`)?.scrollIntoView({ behavior: "smooth", block: "start" }); } },
                icone(s.icone, 15), s.titulo)));

        const area = h("div", { class: "pagina-corpo aj-corpo" }, indice, corpo);
        el.append(
            h("header", { class: "pagina-topo" },
                h("div", null, h("h1", null, "Ajuda"), h("p", { class: "sub" }, "Como o Orion Automator funciona: tipos de fluxo, editor, atalhos e todas as ações disponíveis."))),
            area);

        const links = [...indice.querySelectorAll("a")];
        const obs = new IntersectionObserver((ents) => {
            const v = ents.filter((e) => e.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)[0];
            if (v) links.forEach((a) => a.classList.toggle("ativo", a.getAttribute("href") === `#${v.target.id}`));
        }, { root: area, rootMargin: "0px 0px -70% 0px" });
        corpo.querySelectorAll(".aj-secao").forEach((s) => obs.observe(s));
        return () => obs.disconnect();
    },
};