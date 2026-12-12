// Pagina "Minha conta": licenca/versao (RegrasService) e aparencia (temas do UiConfig).
import { chamar, emWebView } from "../bridge.js";
import { app, onApp, emitApp } from "../estado.js";
import { h, trocar } from "../util.js";
import { icone } from "../icones.js";
import { toast, falhou } from "../ui.js";
import { GRUPOS_COR, CORES_DESTAQUE, ESTILOS, corAtual, definirCor, restaurarCores, temPersonalizacao, aplicarEstilo, estiloAtual } from "../tema.js";

const fmtValidade = (iso) => {
    if (!iso) return "—";
    const [a, m, d] = iso.split("-");
    return `${d}/${m}/${a}`;
};

const hostLogs = () => window.chrome?.webview?.hostObjects?.orionLogs ?? null;

async function infoLogs() {
    const p = hostLogs();
    if (!p) {
        if (emWebView) throw new Error("A pasta de logs não está registrada no C# (orionLogs).");
        return { pasta: "C:\\OrionAutomator\\logs", execucao: "C:\\OrionAutomator\\logs\\execucao", diagnostico: "C:\\OrionAutomator\\logs\\diagnostico", ultimo: null, ultimoExiste: false };
    }
    const r = JSON.parse(await p.Info());
    if (r.erro) throw new Error(r.erro);
    return r;
}

async function abrirLog(alvo) {
    const p = hostLogs();
    if (!p) { toast("Disponível apenas no aplicativo.", "aviso", 2500); return; }
    const r = JSON.parse(await p.Abrir(alvo));
    if (r.erro) throw new Error(r.erro);
}

async function copiarTexto(texto) {
    try { await navigator.clipboard.writeText(texto); }
    catch {
        const t = h("textarea", { style: { position: "fixed", opacity: "0" } }, texto);
        document.body.append(t); t.select(); document.execCommand("copy"); t.remove();
    }
    toast("Endereço copiado.", "ok", 1800);
}

export default {
    id: "conta",

    montar(el) {
        let aba = "licenca";
        const corpo = h("div", { class: "pagina-corpo" });
        el.append(
            h("header", { class: "pagina-topo" },
                h("div", null, h("h1", null, "Conta"), h("p", { class: "sub" }, "Licença, versão e aparência do aplicativo.")),
                h("div", { class: "acoes" }, h("button", { class: "btn", onclick: atualizar }, icone("atualizar", 16), "Verificar agora"))),
            corpo);

        async function atualizar() {
            try {
                app.regras = await chamar("conta.obter");
                emitApp("regras", app.regras);
                toast("Licença e versão verificadas.", "ok", 2200);
            } catch (e) { falhou(e); }
        }

        function desenhar() {
            const r = app.regras;
            const dias = r.diasRestantes;

            const estat = (valor, rotulo, nota, cls = "", menor = false) =>
                h("div", { class: `card estat ${cls}` }, h("div", { class: `valor ${menor ? "menor" : ""}` }, valor), h("div", { class: "rotulo" }, rotulo), nota ? h("div", { class: "nota" }, nota) : null);

            const abas = [["licenca", "Licença", "escudo"], ["app", "Aplicativo", "info"], ["logs", "Logs", "pasta"], ["aparencia", "Aparência", "paleta"]];

            trocar(corpo,
                h("div", { class: "estatisticas" },
                    estat(r.versaoAtual, "Versão instalada", r.versaoUltima ? `última: ${r.versaoUltima}` : ""),
                    estat(fmtValidade(r.validade), "Licença válida até", "", !r.licencaValida ? "perigo" : "", true),
                    estat(dias ?? "—", "Dias restantes", dias != null && dias >= 0 ? "contando hoje" : "", dias != null && dias <= 7 ? "aviso" : ""),
                    estat(r.licencaValida ? "Ativa" : "Inválida", "Situação", "", r.licencaValida ? "" : "perigo", true)),
                h("div", { class: "abas", role: "tablist" }, abas.map(([id, rot, ic]) =>
                    h("button", { class: "aba", role: "tab", "aria-selected": aba === id ? "true" : "false", onclick: () => { aba = id; desenhar(); } }, icone(ic, 16), rot))),
                aba === "licenca" ? abaLicenca(r) : aba === "app" ? abaApp(r) : aba === "logs" ? abaLogs() : abaAparencia());
        }

        function abaLicenca(r) {
            const item = (k, v) => h("div", { class: "item" }, h("div", { class: "k" }, k), h("div", { class: "v" }, v || "—"));
            const msgs = [
                r.mensagemBloqueio && ["perigo", r.mensagemBloqueio],
                r.mensagemAviso && ["aviso", r.mensagemAviso],
                r.mensagemVersaoNova && ["info", r.mensagemVersaoNova],
            ].filter(Boolean);

            return h("div", { class: "card card-pad" },
                h("div", { class: "titulo-secao" }, icone("escudo", 14), "Dados da licença"),
                h("div", { class: "conta-grade" },
                    item("Titular", r.titular), item("Validade", fmtValidade(r.validade)),
                    item("Versão instalada", r.versaoAtual), item("Última versão", r.versaoUltima)),
                msgs.length ? h("div", { class: "mensagens" }, msgs.map(([t, m]) => h("div", { class: `mensagem ${t}` }, m))) : null,
                r.versaoNovaDisponivel && r.urlDownload
                    ? h("div", { class: "rodape-acoes" }, h("button", { class: "btn primario", onclick: () => chamar("sistema.abrirUrl", { url: r.urlDownload }).catch(falhou) }, icone("externo", 16), "Abrir página de download"))
                    : null);
        }

        function abaApp(r) {
            const item = (k, v) => h("div", { class: "item" }, h("div", { class: "k" }, k), h("div", { class: "v" }, v));
            return h("div", { class: "card card-pad" },
                h("div", { class: "titulo-secao" }, icone("info", 14), "Aplicativo"),
                h("div", { class: "conta-grade" },
                    item("Produto", "Orion Automator"), item("Versão", r.versaoAtual),
                    item("Interface", "WebView2 (HTML/CSS/JS)"), item("Formato de fluxo", ".uax (XML)")),
                h("div", { class: "mensagens" }, h("div", { class: "mensagem" }, "A interface fica em wwwroot\\ ao lado do executável. Para ajustar o visual sem recompilar, edite esses arquivos ou aponte a variável de ambiente ORION_WWWROOT para a pasta do código-fonte.")));
        }

        function abaLogs() {
            const lista = h("div", { class: "log-lista" }, h("div", { class: "cor-dica" }, "Carregando…"));
            const cartao = h("div", { class: "card card-pad" },
                h("div", { class: "titulo-secao" }, icone("pasta", 14), "Pasta de logs"),
                h("div", { class: "cor-dica" }, "Cada execução gera um arquivo com o mesmo texto do painel \"Registro de execução\". Os arquivos ficam guardados por 30 dias."),
                lista);

            const linha = (rotulo, dica, caminho, alvo, habilitado = true) =>
                h("div", { class: "log-linha" },
                    h("div", { class: "log-info" },
                        h("div", { class: "log-rotulo" }, rotulo, dica ? h("small", null, dica) : null),
                        h("code", { class: "log-caminho", title: caminho ?? "" }, caminho ?? "—")),
                    h("div", { class: "log-acoes" },
                        h("button", { class: "btn pequeno fantasma", title: "Copiar endereço", "aria-label": `Copiar endereço: ${rotulo}`, disabled: !caminho, onclick: () => copiarTexto(caminho) }, icone("copiar", 16)),
                        h("button", { class: "btn pequeno", disabled: !habilitado, onclick: () => abrirLog(alvo).catch(falhou) }, icone("pasta", 16), "Abrir")));

            (async () => {
                try {
                    const i = await infoLogs();
                    trocar(lista,
                        linha("Pasta principal", null, i.pasta, "raiz"),
                        linha("Execuções", "um arquivo por execução, separado por dia", i.execucao, "execucao"),
                        linha("Diagnóstico", "falhas internas e batimento do aplicativo", i.diagnostico, "diagnostico"),
                        linha("Última execução", i.ultimoExiste ? null : "ainda não há log de execução", i.ultimoExiste ? i.ultimo : null, "ultimo", i.ultimoExiste));
                } catch (e) {
                    trocar(lista, h("div", { class: "mensagem perigo" }, e.message ?? String(e)));
                }
            })();

            return cartao;
        }

        function abaAparencia() {
            return h("div", { style: { display: "grid", gap: "16px" } }, cartaoAparencia(), cartaoCores());
        }

        /** Temas e estilos prontos numa lista so: escolher um tema mostra o tema puro; escolher um estilo aplica a paleta por cima. */
        function cartaoAparencia() {
            const t = app.tema;
            const atual = estiloAtual();
            const c = t.cores ?? {};   // cores do tema puro (nao as do estilo ativo)
            const doTema = [c.Fundo ?? "var(--fundo)", c.SuperficieAlt ?? "var(--superficie-alt)", c.Borda ?? "var(--borda)", c.Primaria ?? "var(--primaria)", c.Texto ?? "var(--texto)"];
            const paletaDe = (k) => k ? [k.Fundo, k.SuperficieAlt, k.Borda, k.Primaria, k.Texto].map((v, i) => v ?? doTema[i]) : null;
            const CHAVE = "orion.tema.paletas";
            const lerGuardadas = () => { try { return JSON.parse(localStorage.getItem(CHAVE) || "{}"); } catch { return {}; } };
            const guardadas = lerGuardadas();
            if (c.Fundo && c.Primaria) { guardadas[t.id] = doTema; try { localStorage.setItem(CHAVE, JSON.stringify(guardadas)); } catch { } }
            const MATRIX = ["#000000", "#0a1a0e", "#0f3d1a", "#00ff41", "#d6ffe0"];
            const paletaTema = (x) => paletaDe(x.cores) ?? (x.ativo ? doTema : null) ?? guardadas[x.id] ?? (/matrix/i.test(x.id + x.nome) ? MATRIX : null);
            const faixa = (cores) => cores
                ? h("div", { class: "amostra" }, cores.map((x) => h("i", { style: { background: x } })))
                : h("div", { class: "amostra sem-cores", title: "A paleta aparece depois que você usar este tema uma vez." });

            const cartao = (nome, cores, ativo, aoClicar) =>
                h("button", { class: "tema-card", type: "button", "aria-pressed": ativo ? "true" : "false", onclick: aoClicar },
                    faixa(cores), h("div", { class: "nome" }, nome, ativo ? h("span", { class: "selo ok" }, "ativo") : null));

            return h("div", { class: "card card-pad" },
                h("div", { class: "titulo-secao" }, icone("paleta", 14), "Tema e estilo"),
                h("div", { class: "cor-dica" }, "Escolha um tema ou um estilo pronto. O estilo é uma paleta completa aplicada em todas as telas, inclusive a barra da janela."),
                h("div", { class: "temas" },
                    t.temas.map((x) => cartao(x.nome, paletaTema(x), x.ativo && !atual, () => trocarTema(x))),
                    ESTILOS.map((e) => cartao(e.nome, [e.c.fundo, e.c.superficie, e.c.alt, e.c.primaria, e.c.texto], atual === e.id,
                        () => { aplicarEstilo(e.id); desenhar(); }))),
                t.erro ? h("div", { class: "mensagens" }, h("div", { class: "mensagem aviso" }, "O tema foi carregado com avisos:\n" + t.erro)) : null);
        }

        /** Editor de cores: escolhe e ja ve na hora; fica salvo para o tema ativo. */
        function cartaoCores() {
            const campos = [];   // [variavel, input cor, input hex] para atualizar depois dos atalhos

            const linha = ([variavel, rotulo, dica]) => {
                const cor = h("input", { type: "color", class: "cor-seletor", value: corAtual(variavel), "aria-label": rotulo });
                const txt = h("input", { type: "text", class: "entrada cor-hex", value: corAtual(variavel), maxlength: 7, spellcheck: false, "aria-label": `${rotulo} (hexadecimal)` });
                cor.addEventListener("input", () => { txt.value = cor.value; definirCor(variavel, cor.value); sincronizar(cor); atualizarSelos(); });
                txt.addEventListener("change", () => {
                    let v = txt.value.trim(); if (v && v[0] !== "#") v = "#" + v;
                    if (definirCor(variavel, v)) { cor.value = v.toLowerCase(); txt.value = v.toLowerCase(); sincronizar(cor); atualizarSelos(); }
                    else txt.value = corAtual(variavel);   // invalido: volta ao valor em uso
                });
                campos.push([variavel, cor, txt]);
                return h("label", { class: "cor-linha", title: dica ?? "" }, h("span", { class: "cor-rotulo" }, rotulo, dica ? h("small", null, dica) : null), cor, txt);
            };

            const sincronizar = (exceto) => { for (const [v, c, t] of campos) { if (c === exceto) continue; const x = corAtual(v); c.value = x; t.value = x; } };

            const btnRestaurar = h("button", { class: "btn", onclick: () => { restaurarCores(); toast("Cores originais do tema restauradas.", "ok", 2500); desenhar(); } },
                icone("atualizar", 16), "Restaurar cores do tema");
            const atualizarSelos = () => { btnRestaurar.disabled = !temPersonalizacao(); };
            atualizarSelos();

            const destaques = h("div", { class: "cor-destaques", role: "group", "aria-label": "Cores de destaque prontas" },
                CORES_DESTAQUE.map((c) => h("button", {
                    type: "button", class: "cor-bolinha", style: { background: c }, title: c,
                    onclick: () => { definirCor("--primaria", c); sincronizar(); atualizarSelos(); },
                })));

            const aberto = !estiloAtual() && temPersonalizacao();   // so abre sozinho se a pessoa ja ajustou na mao
            return h("div", { class: "card card-pad" },
                h("details", { class: "cor-ajuste", open: aberto },
                    h("summary", { class: "cor-resumo" }, icone("paleta", 14), "Ajuste fino das cores"),
                    h("div", { class: "cor-dica" }, "Mude cores individuais e veja o resultado na hora. Fica salvo para o tema ativo."),
                    h("div", { class: "cor-bloco" }, h("div", { class: "cor-titulo" }, "Cor de destaque rápida"), destaques),
                    h("div", { class: "cor-grade" }, GRUPOS_COR.map((g) =>
                        h("div", { class: "cor-bloco" }, h("div", { class: "cor-titulo" }, g.titulo), g.itens.map(linha)))),
                    h("div", { class: "rodape-acoes" }, btnRestaurar)));
        }

        async function trocarTema(x) {
            if (x.ativo) { restaurarCores(); desenhar(); return; }   // mesmo tema: tira estilo/ajustes e volta ao tema puro
            restaurarCores(x.id);                                     // o tema novo aparece puro, sem sobras de estilo antigo
            try { await chamar("tema.definir", { id: x.id }); } catch (e) { falhou(e); }   // o C# responde com o evento tema.alterado
        }

        const sair = [onApp("regras", desenhar), onApp("tema", desenhar)];
        desenhar();
        return () => sair.forEach((f) => f());
    },
};