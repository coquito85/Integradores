// Gerador de codigo C# a partir do fluxo aberto (aba "Codigo C#" do painel inferior).
// Roda 100% no navegador: le o modelo (modelo.js) e monta um programa C# independente, equivalente ao fluxo.
// Acoes sem equivalente direto viram um bloco "TODO" com as propriedades configuradas (nada e perdido).
import { valor, destinos, inicioDe, tituloNo, ehIgnorado, temPausa, ehCondicao, ehElseIf, ehLaco, tipoDe } from "./modelo.js";

// ── Auxiliares emitidos no fim do arquivo gerado ───────────────────────────────
const AUXILIARES = String.raw`
    // ───────────────────────── Auxiliares (suporte ao fluxo) ─────────────────────────
    internal static class Aux
    {
        public static readonly Dictionary<string, string> V = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex Var = new(@"\{\{\s*([^{}]+?)\s*\}\}");

        // Troca {{variavel}} pelo valor atual
        public static string R(string t) => Var.Replace(t ?? "", m => V.TryGetValue(m.Groups[1].Value, out var v) ? v : "");

        public static int Num(string t, int padrao = 0) =>
            int.TryParse((t ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : padrao;

        private static bool Dbl(string s, out double d) =>
            double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d);

        public static bool Cond(string a, string op, string b)
        {
            bool ambos = Dbl(a, out var x) & Dbl(b, out var y);
            var cmp = StringComparison.OrdinalIgnoreCase;
            switch ((op ?? "").Trim().ToLowerInvariant())
            {
                case "sempre": return true;
                case "igual a": return ambos ? x == y : string.Equals(a, b, cmp);
                case "diferente de": return ambos ? x != y : !string.Equals(a, b, cmp);
                case "maior que": return ambos && x > y;
                case "maior ou igual a": return ambos && x >= y;
                case "menor que": return ambos && x < y;
                case "menor ou igual a": return ambos && x <= y;
                case "contém": return (a ?? "").IndexOf(b ?? "", cmp) >= 0;
                case "não contém": return (a ?? "").IndexOf(b ?? "", cmp) < 0;
                case "começa com": return (a ?? "").StartsWith(b ?? "", cmp);
                case "termina com": return (a ?? "").EndsWith(b ?? "", cmp);
                case "está vazio": return string.IsNullOrWhiteSpace(a);
                case "não está vazio": return !string.IsNullOrWhiteSpace(a);
                default: throw new NotSupportedException("Operador desconhecido: " + op);
            }
        }

        public static IEnumerable<string> Itens(string texto, string sep, bool aparar, bool ignorarVazios)
        {
            texto = (texto ?? "").Replace("\r\n", "\n");
            foreach (var parte in texto.Split(new[] { sep }, StringSplitOptions.None))
            {
                var item = aparar ? parte.Trim() : parte;
                if (ignorarVazios && item.Length == 0) continue;
                yield return item;
            }
        }

        // ── Mouse ──
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint dados, UIntPtr extra);

        private static (uint baixo, uint cima) Botao(string b) => (b ?? "").ToLowerInvariant() switch
        {
            "direito" => (0x0008u, 0x0010u),
            "meio" => (0x0020u, 0x0040u),
            _ => (0x0002u, 0x0004u),
        };

        public static void Mover(int x, int y, int velocidade)
        {
            SetCursorPos(x, y);
            Thread.Sleep(Math.Max(0, velocidade));
        }

        public static void Clique(int x, int y, string botao, int cliques, int velocidade)
        {
            Mover(x, y, velocidade);
            var (baixo, cima) = Botao(botao);
            for (int i = 0; i < Math.Max(1, cliques); i++)
            {
                mouse_event(baixo, 0, 0, 0, UIntPtr.Zero);
                mouse_event(cima, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(40);
            }
        }

        public static void Arrastar(int deX, int deY, int paraX, int paraY, int velocidade)
        {
            Mover(deX, deY, velocidade);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            Mover(paraX, paraY, velocidade);
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
        }

        // ── Teclado ──
        public static void Digitar(string texto, int atraso)
        {
            foreach (char c in texto ?? "")
            {
                SendKeys.SendWait("+^%~(){}[]".IndexOf(c) >= 0 ? "{" + c + "}" : c.ToString());
                if (atraso > 0) Thread.Sleep(atraso);
            }
        }

        public static void Tecla(string tecla, bool ctrl, bool shift, bool alt)
        {
            string t = (tecla ?? "").Trim();
            string k = t.ToLowerInvariant() switch
            {
                "enter" => "{ENTER}", "tab" => "{TAB}", "esc" or "escape" => "{ESC}", "backspace" => "{BACKSPACE}",
                "delete" or "del" => "{DELETE}", "home" => "{HOME}", "end" => "{END}", "pageup" => "{PGUP}", "pagedown" => "{PGDN}",
                "up" => "{UP}", "down" => "{DOWN}", "left" => "{LEFT}", "right" => "{RIGHT}", "space" or "espaço" => " ",
                _ => t.Length > 1 ? "{" + t.ToUpperInvariant() + "}" : t,
            };
            SendKeys.SendWait((ctrl ? "^" : "") + (shift ? "+" : "") + (alt ? "%" : "") + k);
        }
    }
`;

// ── Utilitarios de texto C# ────────────────────────────────────────────────────
/** Texto -> literal de string C# ("..."). */
const cs = (t) => '"' + String(t ?? "").replace(/\\/g, "\\\\").replace(/"/g, '\\"').replace(/\r/g, "\\r").replace(/\n/g, "\\n").replace(/\t/g, "\\t") + '"';
/** Texto que pode ter {{variaveis}}: R("...") ; sem variaveis, literal direto. */
const rs = (t) => (/\{\{/.test(t ?? "") ? `R(${cs(t)})` : cs(t));
/** Inteiro: literal se for numero puro, senao Num(R("...")). */
const ni = (t, padrao = 0) => (/^\s*-?\d+\s*$/.test(t ?? "") ? String(parseInt(t, 10)) : `Num(${rs(t)}${padrao ? ", " + padrao : ""})`);
const bo = (t) => (String(t ?? "").toLowerCase() === "true" ? "true" : "false");
const comentario1 = (t) => String(t ?? "").replace(/\s+/g, " ").trim();

const SEPARADORES = { "Vírgula": ",", "Ponto e vírgula": ";", "Quebra de linha": "\n", "Barra vertical": "|", "Tabulação": "\t", "Espaço": " " };

/** Gera o programa C#. Devolve { texto, linhas }. */
export function gerarCodigo(fluxo, cat) {
    const saida = [];
    const L = (nivel, t = "") => saida.push(t ? "    ".repeat(nivel) + t : "");
    const agora = new Date();
    const p2 = (n) => String(n).padStart(2, "0");
    const carimbo = `${p2(agora.getDate())}/${p2(agora.getMonth() + 1)}/${agora.getFullYear()} ${p2(agora.getHours())}:${p2(agora.getMinutes())}:${p2(agora.getSeconds())}`;

    L(0, "// ============================================================");
    L(0, `// Gerado por Orion Automator — ${carimbo}`);
    L(0, `// Projeto: ${comentario1(fluxo?.nome)}`);
    if (fluxo) L(0, `// Tipo: ${tipoDe(fluxo).rotulo}`);
    L(0, "// ============================================================");
    L(0);
    for (const u of ["System", "System.Collections.Generic", "System.Globalization", "System.Linq", "System.Runtime.InteropServices",
        "System.Text.RegularExpressions", "System.Threading", "System.Windows.Forms"]) L(0, `using ${u};`);
    L(0, "using static FluxoGerado.Aux;");
    L(0);
    L(0, "namespace FluxoGerado");
    L(0, "{");
    L(1, "internal static class Programa");
    L(1, "{");
    L(2, "[STAThread]");
    L(2, "private static void Main()");
    L(2, "{");

    const inicio = fluxo ? inicioDe(fluxo, cat) : null;
    if (!inicio) {
        L(3, "// O fluxo está vazio: adicione um nó de Início e ligue as ações.");
    } else {
        const emitidos = new Set();
        let contador = 0;
        const exec = (no) => cat.buscar(no.acao)?.executor ?? "";

        const emitirCadeia = (no, nivel) => { while (no) no = emitirNo(no, nivel); };

        /** Emite as continuacoes "normais" do no (todas as saidas em ordem). Devolve a proxima se for uma so (loop sem recursao). */
        const seguir = (no, nivel) => {
            const d = destinos(fluxo, no);
            if (d.length <= 1) return d[0] ?? null;
            for (const x of d) emitirCadeia(x, nivel);
            return null;
        };

        const comErro = (no, nivel, escrever) => {
            const politica = valor(no, "emErro").toLowerCase();
            if (politica === "continuar" || politica === "continue") {
                L(nivel, "try");
                L(nivel, "{");
                escrever(nivel + 1);
                L(nivel, "}");
                L(nivel, `catch (Exception ex) { Console.WriteLine("Erro ignorado em '${tituloNo(cat.buscar(no.acao), no).replace(/["\\]/g, "")}': " + ex.Message); }`);
            } else escrever(nivel);
        };

        const condicao = (no) => `Cond(${rs(valor(no, "valorA"))}, ${cs(valor(no, "operador", "igual a"))}, ${rs(valor(no, "valorB"))})`;

        const emitirIf = (no, nivel, prefixo = "") => {
            emitidos.add(no.id);
            const d = destinos(fluxo, no);
            L(nivel, `${prefixo}if (${condicao(no)})`);
            L(nivel, "{");
            if (d[0]) emitirCadeia(d[0], nivel + 1); else L(nivel + 1, "// (sem ação na saída ✓ Sim)");
            L(nivel, "}");
            const nao = d[1];
            if (!nao) return;
            if (ehElseIf(cat, nao) && !emitidos.has(nao.id) && !ehIgnorado(nao)) {
                L(nivel, `// ${comentario1(tituloNo(cat.buscar(nao.acao), nao))}`);
                emitirIf(nao, nivel, "else ");
            } else {
                L(nivel, "else");
                L(nivel, "{");
                emitirCadeia(nao, nivel + 1);
                L(nivel, "}");
            }
        };

        const emitirLaco = (no, nivel) => {
            const d = destinos(fluxo, no);
            const id = ++contador;
            const max = parseInt(valor(no, "maxIteracoes", "0"), 10) || 0;
            const intervalo = parseInt(valor(no, "intervaloMs", "0"), 10) || 0;
            const guarda = (n) => { if (max > 0) L(n, `if (++voltas${id} > ${max}) throw new InvalidOperationException("Limite de ${max} repetições atingido.");`); };
            const pausa = (n) => { if (intervalo > 0) L(n, `Thread.Sleep(${intervalo});`); };
            const corpo = (n) => { if (d[0]) emitirCadeia(d[0], n); else L(n, "// (laço sem corpo)"); };
            if (max > 0) L(nivel, `int voltas${id} = 0;`);

            switch (exec(no)) {
                case "laco.for": {
                    const v = valor(no, "variavel", "i");
                    L(nivel, `for (int c${id} = ${ni(valor(no, "de", "1"))}; c${id} <= ${ni(valor(no, "ate", "10"))}; c${id} += ${ni(valor(no, "passo", "1"), 1)})`);
                    L(nivel, "{");
                    guarda(nivel + 1);
                    L(nivel + 1, `V[${cs(v)}] = c${id}.ToString();`);
                    corpo(nivel + 1);
                    pausa(nivel + 1);
                    L(nivel, "}");
                    break;
                }
                case "laco.while": {
                    const negar = valor(no, "modo", "Enquanto").toLowerCase().startsWith("até");
                    const cv = valor(no, "contadorVar").trim();
                    L(nivel, `while (${negar ? "!" : ""}${condicao(no)})`);
                    L(nivel, "{");
                    guarda(nivel + 1);
                    if (cv) L(nivel + 1, `V[${cs(cv)}] = ${max > 0 ? `voltas${id}` : `(${id}).ToString()`}.ToString();`);
                    corpo(nivel + 1);
                    pausa(nivel + 1);
                    L(nivel, "}");
                    break;
                }
                default: { // laco.foreach
                    const origemVar = valor(no, "listaVar").trim();
                    const origem = origemVar ? `V.TryGetValue(${cs(origemVar)}, out var lista${id}) ? lista${id} : ""` : rs(valor(no, "lista"));
                    const sepNome = valor(no, "separador", "Vírgula");
                    const sep = sepNome === "Personalizado" ? valor(no, "separadorTexto") : SEPARADORES[sepNome] ?? ",";
                    const idx = valor(no, "indiceVar").trim();
                    L(nivel, `int i${id} = 0;`);
                    L(nivel, `foreach (var item${id} in Itens(${origem}, ${cs(sep)}, ${bo(valor(no, "aparar", "True"))}, ${bo(valor(no, "ignorarVazios", "True"))}))`);
                    L(nivel, "{");
                    guarda(nivel + 1);
                    L(nivel + 1, `V[${cs(valor(no, "itemVar", "item"))}] = item${id};`);
                    if (idx) L(nivel + 1, `V[${cs(idx)}] = (++i${id}).ToString();`); else L(nivel + 1, `i${id}++;`);
                    corpo(nivel + 1);
                    pausa(nivel + 1);
                    L(nivel, "}");
                }
            }
            return d[1] ?? null;   // 2ª saída = "depois": segue ao terminar
        };

        /** Emite um no; devolve o proximo da cadeia (ou null). */
        const emitirNo = (no, nivel) => {
            const def = cat.buscar(no.acao);
            const titulo = comentario1(tituloNo(def, no));
            if (emitidos.has(no.id)) { L(nivel, `// ↩ "${titulo}" já foi gerado acima`); return null; }
            emitidos.add(no.id);

            if (ehIgnorado(no)) { L(nivel, `// ⊘ ${titulo} (ignorado)`); return seguir(no, nivel); }

            const desc = comentario1(valor(no, "descricao"));
            L(nivel, `// ${titulo}${desc ? " — " + desc : ""}`);
            if (temPausa(no)) { L(nivel, `Console.WriteLine("⏸ Ponto de pausa: ${titulo.replace(/["\\]/g, "")} — pressione Enter para continuar."); Console.ReadLine();`); }

            const v = (n, p = "") => valor(no, n, p);
            switch (exec(no)) {
                case "fluxo.inicio": return seguir(no, nivel);
                case "fluxo.fim": L(nivel, "return;"); return null;
                case "fluxo.comentario": { for (const ln of v("texto").split(/\r?\n/)) L(nivel, `// ${ln}`); return seguir(no, nivel); }
                case "fluxo.aguardar": comErro(no, nivel, (n) => L(n, `Thread.Sleep(${ni(v("tempoMs", "1000"))});`)); return seguir(no, nivel);

                case "fluxo.if": case "fluxo.elseif": emitirIf(no, nivel); return null;
                case "laco.for": case "laco.while": case "laco.foreach": return emitirLaco(no, nivel);
                case "laco.proximo": case "laco.sair": {
                    const palavra = exec(no) === "laco.sair" ? "break" : "continue";
                    if (v("operador", "sempre").toLowerCase() === "sempre") L(nivel, `${palavra};`);
                    else L(nivel, `if (${condicao(no)}) ${palavra};`);
                    return seguir(no, nivel);
                }

                case "mouse.clique": comErro(no, nivel, (n) => L(n, `Clique(${ni(v("X"))}, ${ni(v("Y"))}, ${cs(v("botao", "Esquerdo"))}, ${ni(v("cliques", "1"), 1)}, ${ni(v("velocidade", "10"))});`)); return seguir(no, nivel);
                case "mouse.mover": comErro(no, nivel, (n) => L(n, `Mover(${ni(v("X"))}, ${ni(v("Y"))}, ${ni(v("velocidade", "10"))});`)); return seguir(no, nivel);
                case "mouse.arrastar": comErro(no, nivel, (n) => L(n, `Arrastar(${ni(v("DeX"))}, ${ni(v("DeY"))}, ${ni(v("ParaX"))}, ${ni(v("ParaY"))}, ${ni(v("velocidade", "10"))});`)); return seguir(no, nivel);
                case "teclado.digitar": comErro(no, nivel, (n) => L(n, `Digitar(${rs(v("texto"))}, ${ni(v("atraso", "20"))});`)); return seguir(no, nivel);
                case "teclado.tecla": comErro(no, nivel, (n) => L(n, `Tecla(${rs(v("tecla", "Enter"))}, ${bo(v("ctrl"))}, ${bo(v("shift"))}, ${bo(v("alt"))});`)); return seguir(no, nivel);

                default: {   // sem equivalente direto: guarda a configuracao em comentario para nao perder nada
                    L(nivel, `// TODO: "${comentario1(def?.rotulo ?? no.acao)}" (${exec(no) || no.acao}) ainda não tem equivalente em C# gerado.`);
                    for (const [k, val] of Object.entries(no.valores)) {
                        if (k.startsWith("_") || k.toLowerCase() === "titulo" || !String(val).trim()) continue;
                        L(nivel, `//   ${k} = ${comentario1(val)}`);
                    }
                    return seguir(no, nivel);
                }
            }
        };

        emitirCadeia(inicio, 3);
        // Nos soltos (nao alcancados a partir do Inicio) ficam fora do programa
        const soltos = fluxo.nos.filter((n) => !emitidos.has(n.id));
        if (soltos.length) {
            L(3);
            L(3, `// ${soltos.length} card(s) fora da sequência (não ligados ao Início) não foram gerados:`);
            for (const n of soltos) L(3, `//   • ${comentario1(tituloNo(cat.buscar(n.acao), n))}`);
        }
    }

    L(2, "}");
    L(1, "}");
    saida.push(...AUXILIARES.replace(/^\n/, "").replace(/\s+$/, "").split("\n"));
    L(0, "}");

    return { texto: saida.join("\n") + "\n", linhas: saida.length };
}

// ── Realce de sintaxe (DOM puro, sem innerHTML) ────────────────────────────────
const PALAVRAS = new Set(["using", "namespace", "internal", "private", "public", "static", "readonly", "class", "void", "int", "string", "bool", "var", "new",
    "if", "else", "for", "foreach", "while", "in", "break", "continue", "return", "try", "catch", "throw", "switch", "case", "default", "out", "true", "false", "null", "uint", "double", "is", "and", "or"]);
const RE_TOKEN = /(\/\/.*$)|("(?:\\.|[^"\\])*")|(\b\d+(?:\.\d+)?u?\b)|([A-Za-zÀ-ÿ_]\w*)/g;

/** Uma linha de codigo -> nos de texto/spans (cl-com, cl-str, cl-num, cl-kw, cl-tipo). */
export function realcarLinha(linha, criar) {
    const out = [];
    let ult = 0;
    for (const m of linha.matchAll(RE_TOKEN)) {
        if (m.index > ult) out.push(linha.slice(ult, m.index));
        const [t, com, str, num, id] = m;
        if (com) out.push(criar("cl-com", t));
        else if (str) out.push(criar("cl-str", t));
        else if (num) out.push(criar("cl-num", t));
        else if (PALAVRAS.has(id)) out.push(criar("cl-kw", t));
        else if (/^[A-Z]/.test(id) && linha[m.index + t.length] === "(") out.push(criar("cl-fn", t));
        else out.push(t);
        ult = m.index + t.length;
    }
    if (ult < linha.length) out.push(linha.slice(ult));
    return out;
}
