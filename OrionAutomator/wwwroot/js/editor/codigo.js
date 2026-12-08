// Gerador de código C# a partir do fluxo aberto (a aba "</> Código C#" do editor, igual à do UIAutomator antigo).
// O código segue a MESMA lógica do motor (FluxoController.cs): normal → 1ª saída; If/Else If → 1ª = Sim, 2ª = Não;
// laços → porta ↻ = corpo, ✓ = depois, ✗ = depois de um "Sair do loop"; Início/Fim; ignorado e ponto de pausa; "Em caso de erro" (Parar / Continuar / Tentar de novo).
// Ações que ainda não têm tradução própria saem como uma chamada genérica Acao("executor", {propriedades}) — nunca inventamos código.
import { valor, buscar, tituloNo, ehIgnorado, temPausa, ehLaco, ehCondicao, ehElseIf, tipoDe, inicioDe, numerarNos, descricaoNo } from "./modelo.js";

const RE_REF = /\{no:([0-9A-Za-z_]+)\.([A-Za-z_]\w*)\}/g;
const lit = (s) => '"' + String(s ?? "").replace(/\\/g, "\\\\").replace(/"/g, '\\"').replace(/\r/g, "\\r").replace(/\n/g, "\\n").replace(/\t/g, "\\t") + '"';
const com = (s) => String(s ?? "").replace(/\s+/g, " ").trim();
const dois = (n) => String(n).padStart(2, "0");
const dataHora = (d) => `${dois(d.getDate())}/${dois(d.getMonth() + 1)}/${d.getFullYear()} ${dois(d.getHours())}:${dois(d.getMinutes())}:${dois(d.getSeconds())}`;

// ── Utilitários que o código gerado leva junto (só entram os que o fluxo usa) ───────────────────────────────
const raw = String.raw;
const AJUDAS = {
    Vars: { dentro: true, linhas: raw`static readonly Dictionary<string, string> Vars = new(StringComparer.OrdinalIgnoreCase);` },
    R: { dentro: true, usings: ["System.Text.RegularExpressions"], deps: ["Vars"], linhas: raw`// Troca {{variavel}} pelo valor atual da variável.
static string R(string texto) =>
    Regex.Replace(texto ?? "", @"\{\{\s*([^{}]+?)\s*\}\}", m => Vars.TryGetValue(m.Groups[1].Value, out var v) ? v : "");` },
    Int: { dentro: true, usings: ["System.Globalization"], linhas: raw`static int Int(string s) =>
    int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;` },
    Avaliar: { dentro: true, usings: ["System.Globalization"], linhas: raw`static bool Avaliar(string a, string op, string b)
{
    a ??= ""; b ??= "";
    var c = StringComparison.OrdinalIgnoreCase;
    bool Num(string s, out double d) => double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d);

    switch ((op ?? "").Trim().ToLowerInvariant())
    {
        case "sempre": return true;
        case "igual a": return Num(a, out var x) && Num(b, out var y) ? x == y : a.Trim().Equals(b.Trim(), c);
        case "diferente de": return !Avaliar(a, "igual a", b);
        case "maior que": return Num(a, out var x1) && Num(b, out var y1) && x1 > y1;
        case "maior ou igual a": return Num(a, out var x2) && Num(b, out var y2) && x2 >= y2;
        case "menor que": return Num(a, out var x3) && Num(b, out var y3) && x3 < y3;
        case "menor ou igual a": return Num(a, out var x4) && Num(b, out var y4) && x4 <= y4;
        case "contém": return a.Contains(b, c);
        case "não contém": return !a.Contains(b, c);
        case "começa com": return a.StartsWith(b, c);
        case "termina com": return a.EndsWith(b, c);
        case "está vazio": return string.IsNullOrWhiteSpace(a);
        case "não está vazio": return !string.IsNullOrWhiteSpace(a);
        default: throw new NotSupportedException($"Operador desconhecido: {op}");
    }
}` },
    Dividir: { dentro: true, linhas: raw`static List<string> Dividir(string texto, string separador, bool aparar, bool ignorarVazios)
{
    var itens = new List<string>();
    foreach (var parte in (texto ?? "").Split(separador))
    {
        var item = aparar ? parte.Trim() : parte;
        if (ignorarVazios && item.Length == 0) continue;
        itens.Add(item);
    }
    return itens;
}` },
    Aleatorio: { dentro: true, linhas: raw`static int Aleatorio(int min, int max)
{
    if (min > max) (min, max) = (max, min);
    return Random.Shared.Next(min, max + 1);   // sorteia de min a max, incluindo os dois extremos
}` },
    Pausar: { dentro: true, linhas: raw`static void Pausar(string motivo)
{
    Log("⏸ " + motivo);
    Console.WriteLine("Pressione ENTER para retomar...");
    Console.ReadLine();
}` },
    Tentar: { dentro: true, linhas: raw`static async Task TentarAsync(int vezes, Func<Task> acao)
{
    for (int t = 1; ; t++)
    {
        try { await acao(); return; }
        catch (Exception ex) when (t < vezes)
        {
            Log($"  ❌ {ex.Message}  (tentativa {t}/{vezes})");
            await Task.Delay(500);
        }
    }
}` },
    Acao: { dentro: true, linhas: raw`// Ações sem tradução automática: implemente aqui (ou use o motor do Orion para executá-las).
static Task Acao(string executor, Dictionary<string, string> propriedades) =>
    throw new NotImplementedException($"A ação '{executor}' ainda não tem implementação neste código gerado.");` },
    Mouse: { dentro: false, usings: ["System.Runtime.InteropServices", "System.Threading"], linhas: raw`static class Mouse
{
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    struct POINT { public int X, Y; }

    const uint ESQ = 0x0002, ESQ_SOBE = 0x0004, DIR = 0x0008, DIR_SOBE = 0x0010, MEIO = 0x0020, MEIO_SOBE = 0x0040;

    // velocidade 0 = instantâneo; quanto maior, mais devagar o ponteiro anda.
    public static void Mover(int x, int y, int velocidade)
    {
        GetCursorPos(out var p);
        int passos = Math.Max(1, velocidade) * 2;
        for (int i = 1; i <= passos && velocidade > 0; i++)
        {
            SetCursorPos(p.X + (x - p.X) * i / passos, p.Y + (y - p.Y) * i / passos);
            Thread.Sleep(5);
        }
        SetCursorPos(x, y);
    }

    static (uint, uint) Botao(string botao) => botao switch
    {
        "Direito" => (DIR, DIR_SOBE),
        "Meio" => (MEIO, MEIO_SOBE),
        _ => (ESQ, ESQ_SOBE)
    };

    public static void Clique(int x, int y, string botao, int cliques, int velocidade)
    {
        Mover(x, y, velocidade);
        var (desce, sobe) = Botao(botao);
        for (int i = 0; i < Math.Max(1, cliques); i++)
        {
            mouse_event(desce, 0, 0, 0, UIntPtr.Zero);
            mouse_event(sobe, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
        }
    }

    public static void Arrastar(int deX, int deY, int paraX, int paraY, int velocidade)
    {
        Mover(deX, deY, velocidade);
        mouse_event(ESQ, 0, 0, 0, UIntPtr.Zero);
        Mover(paraX, paraY, velocidade);
        mouse_event(ESQ_SOBE, 0, 0, 0, UIntPtr.Zero);
    }
}` },
    Imagem: { dentro: false, usings: ["System.Drawing", "System.Drawing.Imaging", "System.IO", "System.Threading", "System.Windows.Forms"], linhas: raw`// Procura uma imagem na tela (ou dentro de um arquivo de "origem"). Precisa dos pacotes NuGet OpenCvSharp4 e
// OpenCvSharp4.runtime.win e de <UseWindowsForms>true</UseWindowsForms>. "confianca" (1-100) é a correlação normalizada mínima.
// Tenta de novo a cada 100 ms até o tempo limite acabar (0 = uma tentativa só). Devolve o CENTRO da imagem encontrada.
static class Imagem
{
    public static bool Procurar(string arquivo, int confianca, int timeoutMs, string origem, out int x, out int y)
    {
        x = y = 0;
        if (!File.Exists(arquivo)) throw new FileNotFoundException("Imagem não encontrada: " + arquivo);
        using var modelo = OpenCvSharp.Cv2.ImRead(arquivo, OpenCvSharp.ImreadModes.Color);
        if (modelo.Empty()) throw new InvalidOperationException("Não foi possível abrir a imagem: " + arquivo);

        double minimo = Math.Clamp(confianca, 1, 100) / 100.0;
        var limite = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMs));
        do
        {
            int dx = 0, dy = 0;
            using var cena = string.IsNullOrWhiteSpace(origem)
                ? Capturar(out dx, out dy)
                : OpenCvSharp.Cv2.ImRead(origem, OpenCvSharp.ImreadModes.Color);

            if (cena.Width >= modelo.Width && cena.Height >= modelo.Height)
            {
                using var resultado = new OpenCvSharp.Mat();
                OpenCvSharp.Cv2.MatchTemplate(cena, modelo, resultado, OpenCvSharp.TemplateMatchModes.CCoeffNormed);
                OpenCvSharp.Cv2.MinMaxLoc(resultado, out double _, out double melhor, out OpenCvSharp.Point _, out OpenCvSharp.Point local);
                if (melhor >= minimo)
                {
                    x = dx + local.X + modelo.Width / 2;
                    y = dy + local.Y + modelo.Height / 2;
                    return true;
                }
            }
            Thread.Sleep(100);
        } while (DateTime.UtcNow < limite);
        return false;
    }

    static OpenCvSharp.Mat Capturar(out int dx, out int dy)
    {
        var tela = SystemInformation.VirtualScreen;   // todos os monitores
        dx = tela.Left; dy = tela.Top;
        using var bmp = new Bitmap(tela.Width, tela.Height);
        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(tela.Left, tela.Top, 0, 0, bmp.Size);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return OpenCvSharp.Cv2.ImDecode(ms.ToArray(), OpenCvSharp.ImreadModes.Color);
    }
}` },
    Navegador: { dentro: false, usings: ["System.Diagnostics", "System.Runtime.InteropServices", "System.Threading", "System.Windows.Forms"], linhas: raw`// Traz a janela de um navegador para a frente e escolhe a aba com Ctrl+1 … Ctrl+8 (Ctrl+9 = última aba).
// O motor do Orion escolhe a aba por UI Automation; aqui, abas além da 8ª só são alcançadas pela última (Ctrl+9).
static class Navegador
{
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

    static string Processo(string navegador) => navegador.Trim().ToLowerInvariant() switch
    {
        "edge" or "microsoft edge" => "msedge",
        "google chrome" => "chrome",
        var nome => nome
    };

    // janela: 1 = a primeira da lista (de cima para baixo); aba: 1 = primeira aba, 0 = não mexe nas abas.
    public static bool Selecionar(string navegador, int janela, int aba)
    {
        string processo = Processo(navegador);
        var janelas = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            try
            {
                if (Process.GetProcessById((int)pid).ProcessName.Equals(processo, StringComparison.OrdinalIgnoreCase)) janelas.Add(h);
            }
            catch { /* processo já terminou */ }
            return true;
        }, IntPtr.Zero);

        if (janela < 1 || janela > janelas.Count) return false;
        var hwnd = janelas[janela - 1];
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9);   // SW_RESTORE
        SetForegroundWindow(hwnd);
        Thread.Sleep(300);
        if (aba >= 1) SendKeys.SendWait("^" + (aba > 8 ? 9 : aba));
        return true;
    }
}` },
    Teclado: { dentro: false, usings: ["System.Threading", "System.Windows.Forms"], linhas: raw`// Usa System.Windows.Forms.SendKeys (o projeto precisa de <UseWindowsForms>true</UseWindowsForms>).
static class Teclado
{
    public static void Digitar(string texto, int atrasoMs)
    {
        foreach (char ch in texto ?? "")
        {
            if (ch == '\r') continue;
            string s = ch == '\n' ? "{ENTER}" : "+^%~(){}[]".IndexOf(ch) >= 0 ? "{" + ch + "}" : ch.ToString();
            SendKeys.SendWait(s);
            if (atrasoMs > 0) Thread.Sleep(atrasoMs);
        }
    }

    public static void Enviar(string teclas) => SendKeys.SendWait(teclas);
}` },
};
const ORDEM_AJUDAS = ["Vars", "R", "Int", "Avaliar", "Dividir", "Aleatorio", "Pausar", "Tentar", "Acao", "Mouse", "Teclado", "Imagem", "Navegador"];

// ── Teclas especiais → formato do SendKeys ──────────────────────────────────────────────────────────────────
const TECLAS = {
    enter: "{ENTER}", return: "{ENTER}", tab: "{TAB}", esc: "{ESC}", escape: "{ESC}", backspace: "{BACKSPACE}", delete: "{DELETE}", del: "{DELETE}",
    insert: "{INSERT}", home: "{HOME}", end: "{END}", pageup: "{PGUP}", pgup: "{PGUP}", pagedown: "{PGDN}", pgdn: "{PGDN}",
    up: "{UP}", down: "{DOWN}", left: "{LEFT}", right: "{RIGHT}", space: " ", espaço: " ", espaco: " ",
};
function teclaSendKeys(t) {
    const nome = String(t ?? "").trim(), baixo = nome.toLowerCase();
    if (!nome) return "";
    if (TECLAS[baixo]) return TECLAS[baixo];
    if (/^f([1-9]|1[0-6])$/.test(baixo)) return `{${baixo.toUpperCase()}}`;
    if (nome.length === 1) return "+^%~(){}[]".includes(nome) ? `{${nome}}` : nome.toLowerCase();
    return `{${nome.toUpperCase()}}`;
}

const SEPARADORES = { "vírgula": ",", "virgula": ",", "ponto e vírgula": ";", "ponto e virgula": ";", "quebra de linha": "\n", "barra vertical": "|", "tabulação": "\t", "tabulacao": "\t", "espaço": " ", "espaco": " " };

// ── Gerador ─────────────────────────────────────────────────────────────────────────────────────────────────
class Gerador {
    constructor(fluxo, cat) {
        this.f = fluxo; this.cat = cat;
        this.out = []; this.ind = 2;
        this.n = 0; this.lacos = 0; this.pilha = [];   // pilha: laços abertos (o "Sair do loop" marca o da ponta)
        this.usa = new Set(); this.im = 0;   // im: contador para nomes únicos das variáveis locais dos cards de imagem
        this.alcancados = new Set();
        this.num = numerarNos(fluxo, cat);
    }

    l(t = "") { this.out.push(t ? "    ".repeat(this.ind) + t : ""); }
    usar(...nomes) { for (const n of nomes) { this.usa.add(n); for (const d of AJUDAS[n]?.deps ?? []) this.usa.add(d); } }

    // ── Identificação do card (o mesmo número do selo no canvas e do registro de execução) ──
    rot(no, titulo) { const n = this.num.get(no.id); return n ? `#${n} ${com(titulo)}` : com(titulo); }
    entrar(no, titulo) { this.l(`No(${lit(this.rot(no, titulo))});`); }   // marca o card em execução + registra "▶ #n Título"
    nomeVar(no, prop) { return valor(no, prop).trim().replace(/^\{\{\s*|\s*\}\}$/g, "").trim(); }

    // ── Valores ──
    bruto(no, nome) {   // {no:id.Prop} (valor vindo de outro card) vira o valor configurado nesse card
        return valor(no, nome).replace(RE_REF, (_, id, p) => { const o = buscar(this.f, id); return o ? valor(o, p) : ""; });
    }
    expr(no, nome) {
        const v = this.bruto(no, nome);
        if (/\{\{/.test(v)) { this.usar("R"); return `R(${lit(v)})`; }
        return lit(v);
    }
    inteiro(no, nome, padrao = "0") {
        const v = this.bruto(no, nome).trim();
        if (v === "") return padrao;
        if (/^[+-]?\d+$/.test(v)) return String(parseInt(v, 10));
        this.usar("Int");
        return /\{\{/.test(v) ? (this.usar("R"), `Int(R(${lit(v)}))`) : `Int(${lit(v)})`;
    }
    bool(no, nome) { const v = valor(no, nome).trim().toLowerCase(); return v === "true" || v === "1"; }
    condicao(no) {
        this.usar("Avaliar");
        return `Avaliar(${this.expr(no, "valorA")}, ${lit(valor(no, "operador", "igual a"))}, ${this.expr(no, "valorB")})`;
    }
    seguinte(no) {
        if (ehLaco(this.cat, no)) return buscar(this.f, no.ramos?.ok);   // depois do laço: porta ✓
        if (ehCondicao(this.cat, no)) return buscar(this.f, no.ramos?.sim);
        return buscar(this.f, no.proximos[0]);
    }

    // ── Cadeia de cards (equivale a ExecutarCadeiaAsync) ──
    cadeia(no, vistos) {
        while (no) {
            const def = this.cat.buscar(no.acao);
            const titulo = tituloNo(def, no);

            if (vistos.has(no.id)) {
                this.l(`// ⚠ '${this.rot(no, titulo)}' já foi alcançado nesta sequência (ciclo): o motor interrompe aqui.`);
                this.l(`throw new Exception(${lit(`Ciclo detectado: o card ${this.rot(no, titulo)} foi alcançado duas vezes. Para repetir passos use um card de laço (For, While, ForEach).`)});`);
                return;
            }
            vistos.add(no.id); this.alcancados.add(no.id);

            this.l();
            const desc = descricaoNo(no);
            this.l(`// ${this.rot(no, titulo)}${desc ? " — " + com(desc) : ""}`);

            if (!def) {
                this.l(`throw new Exception(${lit(`Card ${this.rot(no, titulo)}: ação '${no.acao}' não existe no catálogo.`)});`);
                return;
            }
            if (ehIgnorado(no)) { this.l("// ⊘ card ignorado (não executa)"); no = this.seguinte(no); continue; }
            if (temPausa(no)) { this.usar("Pausar"); this.l(`Pausar(${lit(`Ponto de pausa em '${titulo}'`)});`); }

            const exec = def.executor;
            if (exec === "fluxo.inicio") { this.l("// ▶ início do fluxo"); no = this.seguinte(no); continue; }
            if (exec === "fluxo.fim") { this.l("return;   // fim do fluxo"); return; }
            if (exec === "fluxo.comentario") {
                for (const linha of this.bruto(no, "texto").split(/\r?\n/)) this.l("// " + com(linha));
                no = this.seguinte(no); continue;
            }
            if (ehCondicao(this.cat, no)) { this.condicaoIf(no, def, titulo, vistos, false); return; }
            if (ehLaco(this.cat, no)) { if (this.laco(no, def, titulo, vistos)) return; no = this.seguinte(no); continue; }
            if (exec === "laco.proximo" || exec === "laco.sair") {
                const sempre = valor(no, "operador", "sempre").trim().toLowerCase() === "sempre";
                const verbo = exec === "laco.sair" ? "break" : "continue";
                this.entrar(no, titulo);
                if (this.lacos === 0) {
                    this.l(`throw new Exception(${lit(`'${this.rot(no, titulo)}' só funciona dentro de um laço: ligue-o ao corpo (↻) de um For, While ou ForEach.`)});`);
                    return;
                }
                const marca = exec === "laco.sair" && this.pilha.at(-1)?.erro ? `interrompido${this.pilha.at(-1).k} = true; ` : "";   // laço com a porta ✗ ligada
                if (sempre) { if (marca) this.l(marca.trim()); this.l(`${verbo};`); return; }   // o que viria depois nunca roda
                this.l(`if (${this.condicao(no)}) ${marca ? `{ ${marca}${verbo}; }` : `${verbo};`}`);
                no = this.seguinte(no); continue;
            }

            this.acaoComum(no, def, exec, titulo);
            if (exec === "imagem.existe" && no.proximos.length > 1) { this.ramosImagem(no, titulo, vistos); return; }   // o motor escolhe a saída pelo resultado
            no = this.seguinte(no);
        }
    }

    // ── Ações comuns (com "Em caso de erro") ──
    acaoComum(no, def, exec, titulo) {
        const cmds = this.comandos(no, def, exec);
        const pol = valor(no, "emErro", "Parar").trim().toLowerCase();
        this.entrar(no, titulo);

        if (/retry|tentar|repetir/.test(pol)) {
            this.usar("Tentar");
            this.l("await TentarAsync(3, async () =>");
            this.l("{"); this.ind++; cmds.forEach((c) => this.l(c)); this.ind--; this.l("});");
        } else if (/continue|continuar|ignorar/.test(pol)) {
            this.l("try");
            this.l("{"); this.ind++; cmds.forEach((c) => this.l(c)); this.ind--; this.l("}");
            this.l("catch (Exception ex) when (ex is not OperationCanceledException)");
            this.l("{"); this.ind++;
            this.l(`Log(${lit("  ❌ " + this.rot(no, titulo) + ": ")} + ex.Message);`);
            this.l('Log("  ⊘ Erro ignorado (Em caso de erro = Continuar).");');
            this.ind--; this.l("}");
        } else {
            cmds.forEach((c) => this.l(c));
        }
    }

    /** Comandos C# de uma ação comum (lista de linhas). */
    comandos(no, def, exec) {
        switch (exec) {
            case "mouse.clique":
                this.usar("Mouse");
                return [`Mouse.Clique(${this.inteiro(no, "X")}, ${this.inteiro(no, "Y")}, ${lit(valor(no, "botao", "Esquerdo"))}, ${this.inteiro(no, "cliques", "1")}, ${this.inteiro(no, "velocidade")});`];
            case "mouse.mover":
                this.usar("Mouse");
                return [`Mouse.Mover(${this.inteiro(no, "X")}, ${this.inteiro(no, "Y")}, ${this.inteiro(no, "velocidade")});`];
            case "mouse.arrastar":
                this.usar("Mouse");
                return [`Mouse.Arrastar(${this.inteiro(no, "DeX")}, ${this.inteiro(no, "DeY")}, ${this.inteiro(no, "ParaX")}, ${this.inteiro(no, "ParaY")}, ${this.inteiro(no, "velocidade")});`];
            case "teclado.digitar":
                this.usar("Teclado");
                return [`Teclado.Digitar(${this.expr(no, "texto")}, ${this.inteiro(no, "atraso", "20")});`];
            case "teclado.tecla": {
                this.usar("Teclado");
                const ctrl = this.bool(no, "ctrl"), shift = this.bool(no, "shift"), alt = this.bool(no, "alt");
                const tecla = this.bruto(no, "tecla");
                const envio = (ctrl ? "^" : "") + (shift ? "+" : "") + (alt ? "%" : "") + teclaSendKeys(tecla);
                const nomeCombo = [ctrl && "Ctrl", shift && "Shift", alt && "Alt", tecla.trim()].filter(Boolean).join("+");
                return [`Teclado.Enviar(${lit(envio)});   // ${com(nomeCombo)}`];
            }
            case "variavel.definir": {
                this.usar("Vars");
                return [`Vars[${lit(this.nomeVar(no, "variavel"))}] = ${this.expr(no, "valor")};`];
            }
            case "variavel.aleatorio": {
                this.usar("Vars", "Aleatorio");
                return [`Vars[${lit(this.nomeVar(no, "variavel"))}] = Aleatorio(${this.inteiro(no, "min", "0")}, ${this.inteiro(no, "max", "100")}).ToString();   // de min a max, inclusive`];
            }
            case "imagem.clicar": case "imagem.existe": return this.comandosImagem(no, exec);
            case "navegador.janela": {
                this.usar("Navegador");
                const nav = this.expr(no, "navegador"), jan = this.inteiro(no, "indiceJanela", "1"), aba = this.inteiro(no, "indiceAba", "0");
                const l = [`if (!Navegador.Selecionar(${nav}, ${jan}, ${aba}))`];
                if (this.bool(no, "erroSeNaoEncontrar")) l.push(`    throw new Exception(${lit(`Janela do navegador não encontrada (${com(valor(no, "navegador"))}, janela ${com(valor(no, "indiceJanela", "1"))}).`)});`);
                else l.push('    Log("  ⊘ Janela não encontrada: o fluxo segue (Erro se não encontrar = desligado).");');
                return l;
            }
            case "fluxo.aguardar":
                return [`await Task.Delay(${this.inteiro(no, "tempoMs", "1000")});`];
            case "fluxo.pausaManual":
                this.usar("Pausar");
                return [`Pausar(${lit("Aguardando ação manual: " + valor(no, "mensagem", "Execute a ação manualmente e clique em Retomar."))});`];
            default: return this.generica(no, def, exec);
        }
    }

    /** Clicar em Imagem / Imagem Existe?: procura na tela (ou na imagem de origem) e age sobre o resultado. */
    comandosImagem(no, exec) {
        this.usar("Imagem", "Vars");
        const k = ++this.im, achou = `achou${k}`, px = `x${k}`, py = `y${k}`;
        const origemVar = this.nomeVar(no, "origemVar");
        if (origemVar) this.usar("R");
        const origem = origemVar ? `R(${lit("{{" + origemVar + "}}")})` : '""';
        const busca = `Imagem.Procurar(${this.expr(no, "imagem")}, ${this.inteiro(no, "confianca", "80")}, ${this.inteiro(no, "timeoutMs", "0")}, ${origem}, out int ${px}, out int ${py})`;
        const l = [`bool ${achou} = ${busca};`];
        const guarda = (prop, valorTrue, valorFalse) => { const n = this.nomeVar(no, prop); if (n) l.push(`Vars[${lit(n)}] = ${achou} ? ${valorTrue} : ${valorFalse};`); };

        if (exec === "imagem.existe") {
            guarda("variavel", '"True"', '"False"');
            guarda("posicaoVar", `$"{${px}},{${py}}"`, '""');   // posição = "x,y" do centro da imagem
            return l;
        }
        const soma = (v) => (v === "0" ? "" : ` + ${v}`);
        const dx = soma(this.inteiro(no, "deslocX", "0")), dy = soma(this.inteiro(no, "deslocY", "0"));
        const acao = valor(no, "acao", "Clicar").toLowerCase();
        const vel = this.inteiro(no, "velocidade", "0");
        this.usar("Mouse");
        if (/mover/.test(acao)) l.push(`if (${achou}) Mouse.Mover(${px}${dx}, ${py}${dy}, ${vel});`);
        else {
            const cliques = /duplo/.test(acao) ? "2" : this.inteiro(no, "cliques", "1");
            l.push(`if (${achou}) Mouse.Clique(${px}${dx}, ${py}${dy}, ${lit(valor(no, "botao", "Esquerdo"))}, ${cliques}, ${vel});`);
        }
        guarda("encontradoVar", '"True"', '"False"');
        if (this.bool(no, "erroSeNaoEncontrar")) l.push(`if (!${achou}) throw new Exception(${lit("Imagem não encontrada na tela: " + valor(no, "imagem"))});`);
        return l;
    }

    /** Ação ainda sem tradução: chamada genérica com todas as propriedades configuradas. */
    generica(no, def, exec) {
        this.usar("Acao");
        const ignorar = new Set(["titulo", "descricao", "emerro"]);
        const props = Object.keys(no.valores).filter((k) => !k.startsWith("_") && !ignorar.has(k.toLowerCase()));
        const linhas = [`// ⚠ '${com(def.rotulo)}' (${exec}) ainda não tem tradução automática: saiu como chamada genérica.`];
        if (!props.length) return [...linhas, `await Acao(${lit(exec)}, new Dictionary<string, string>());`];
        linhas.push(`await Acao(${lit(exec)}, new Dictionary<string, string>`, "{");
        for (const k of props) linhas.push(`    [${lit(k)}] = ${this.expr(no, k)},`);
        linhas.push("});");
        return linhas;
    }

    // ── Imagem Existe?: 1ª saída = existe, 2ª = não existe (igual ao motor: EscolherSaidaPorResultado) ──
    ramosImagem(no, titulo, vistos) {
        this.usar("Vars");
        const nome = this.nomeVar(no, "variavel") || "imagemExiste";
        const [sim, nao] = [buscar(this.f, no.proximos[0]), buscar(this.f, no.proximos[1])];
        this.l(`if (Vars.TryGetValue(${lit(nome)}, out var existe${this.im}) && existe${this.im} == "True")`);
        this.l("{"); this.ind++;
        this.l(`Log(${lit(`  ➜ ${this.rot(no, titulo)} → EXISTE (1ª saída)`)});`);
        if (sim) this.cadeia(sim, new Set(vistos)); else this.l("// ✓ Existe sem ligação: o fluxo termina aqui");
        this.ind--; this.l("}");
        this.l("else");
        this.l("{"); this.ind++;
        this.l(`Log(${lit(`  ➜ ${this.rot(no, titulo)} → NÃO EXISTE (2ª saída)`)});`);
        if (nao) this.cadeia(nao, new Set(vistos)); else this.l("// ✗ Não existe sem ligação: o fluxo termina aqui");
        this.ind--; this.l("}");
    }

    // ── If / Else If ──
    condicaoIf(no, def, titulo, vistos, ehElse) {
        const [sim, nao] = [buscar(this.f, no.ramos?.sim), buscar(this.f, no.ramos?.nao)];
        if (!ehElse) this.entrar(no, titulo);
        if (!sim && !ehElse) this.l(`// ⚠ '${this.rot(no, titulo)}': a condição não tem a porta ✓ (Sim) ligada: o motor recusa o fluxo.`);
        this.l(`${ehElse ? "else if" : "if"} (${this.condicao(no)})`);
        this.ramo(sim, vistos, "✓ Sim sem ligação: o fluxo termina aqui");

        if (!nao) return;
        const encadeia = ehElseIf(this.cat, nao) && !ehIgnorado(nao) && !temPausa(nao) && !vistos.has(nao.id);
        if (encadeia) {   // Else If ligado na saída ✗ Não vira "else if"
            const v = new Set(vistos); v.add(nao.id); this.alcancados.add(nao.id);
            this.condicaoIf(nao, this.cat.buscar(nao.acao), tituloNo(this.cat.buscar(nao.acao), nao), v, true);
        } else {
            this.l("else");
            this.ramo(nao, vistos, "");
        }
    }

    ramo(no, vistos, vazio) {
        this.l("{"); this.ind++;
        if (no) this.cadeia(no, new Set(vistos)); else this.l(`// ${vazio}`);
        this.ind--; this.l("}");
    }

    // ── Laços ──
    /** Gera o laço. Devolve true quando a porta ✗ esta ligada: ai o if/else do "depois" ja foi gerado aqui e a cadeia termina. */
    laco(no, def, titulo, vistos) {
        const exec = def.executor, k = ++this.n;
        const corpo = buscar(this.f, no.ramos?.corpo);
        const aposErro = buscar(this.f, no.ramos?.erro);
        const max = this.inteiro(no, "maxIteracoes", "0"), intervalo = this.inteiro(no, "intervaloMs", "0");
        const limite = (n) => { if (max !== "0") this.l(`if (${n} >= ${max}) throw new Exception(${lit(`O laço '${titulo}' atingiu o limite de repetições (propriedade "Máximo de repetições"; 0 = sem limite).`)});`); };
        const fim = (n) => this.l(`Log(${lit(`  ✔ Laço '${titulo}' terminou após `)} + ${n} + " repetição(ões).");`);

        this.entrar(no, titulo);
        if (!corpo) { this.l(`throw new Exception(${lit(`O laço '${titulo}' não tem corpo: ligue a porta ↻ ao que deve se repetir.`)});`); return false; }

        this.lacos++;
        this.pilha.push({ k, erro: !!aposErro });
        if (aposErro) this.l(`bool interrompido${k} = false;   // vira true quando um "Sair do loop" interrompe o laço (porta ✗)`);
        this.l("{"); this.ind++;
        if (exec === "laco.for") {
            const nome = valor(no, "variavel", "i").trim() || "i";
            this.usar("Vars");
            this.l(`int de${k} = ${this.inteiro(no, "de", "1")}, ate${k} = ${this.inteiro(no, "ate", "10")}, passo${k} = ${this.inteiro(no, "passo", "1")};`);
            this.l(`if (passo${k} == 0) throw new Exception("O passo do laço não pode ser 0.");`);
            this.l(`int n${k} = 0;`);
            this.l(`for (int i${k} = de${k}; passo${k} > 0 ? i${k} <= ate${k} : i${k} >= ate${k}; i${k} += passo${k})`);
            this.l("{"); this.ind++;
            limite(`n${k}`);
            this.l(`n${k}++;`);
            this.l(`Vars[${lit(nome)}] = i${k}.ToString();`);
            this.l(`Log(${lit("  🔁 " + nome + " = ")} + i${k});`);
            this.cadeia(corpo, new Set());
            if (intervalo !== "0") this.l(`await Task.Delay(${intervalo});`);
            this.ind--; this.l("}");
            fim(`n${k}`);
        } else if (exec === "laco.while") {
            this.usar("Vars");
            const ateQue = /até|ate/i.test(valor(no, "modo", "Enquanto"));
            const cont = valor(no, "contadorVar").trim();
            this.l(`int n${k} = 0;`);
            this.l(`while (${ateQue ? "!" : ""}${this.condicao(no)})`);
            this.l("{"); this.ind++;
            limite(`n${k}`);
            this.l(`n${k}++;`);
            if (cont) this.l(`Vars[${lit(cont)}] = n${k}.ToString();`);
            this.l(`Log("  🔁 volta " + n${k});`);
            this.cadeia(corpo, new Set());
            if (intervalo !== "0") this.l(`await Task.Delay(${intervalo});`);
            this.ind--; this.l("}");
            fim(`n${k}`);
        } else if (exec === "laco.foreach") {
            this.usar("Vars", "Dividir", "R");
            const itemVar = valor(no, "itemVar", "item").trim() || "item", indiceVar = valor(no, "indiceVar").trim();
            const listaVar = valor(no, "listaVar").trim();
            const origem = listaVar ? `R(${lit("{{" + listaVar + "}}")})` : this.expr(no, "lista");
            const sepNome = valor(no, "separador", "Vírgula");
            const sep = /personalizado/i.test(sepNome) ? valor(no, "separadorTexto") || "," : SEPARADORES[sepNome.trim().toLowerCase()] ?? ",";
            this.l(`var lista${k} = Dividir(${origem}, ${lit(sep)}, ${this.bool(no, "aparar")}, ${this.bool(no, "ignorarVazios")});`);
            this.l(`int n${k} = 0;`);
            this.l(`for (int p${k} = 0; p${k} < lista${k}.Count; p${k}++)`);
            this.l("{"); this.ind++;
            limite(`n${k}`);
            this.l(`n${k}++;`);
            this.l(`Vars[${lit(itemVar)}] = lista${k}[p${k}];`);
            if (indiceVar) this.l(`Vars[${lit(indiceVar)}] = (p${k} + 1).ToString();   // posição começa em 1`);
            this.l(`Log(${lit("  🔁 " + itemVar + " = ")} + lista${k}[p${k}]);`);
            this.cadeia(corpo, new Set());
            if (intervalo !== "0") this.l(`await Task.Delay(${intervalo});`);
            this.ind--; this.l("}");
            fim(`n${k}`);
        }
        this.ind--; this.l("}");
        this.lacos--;
        this.pilha.pop();
        if (!aposErro) return false;
        // porta ✗ ligada: interrompido pelo "Sair do loop" → caminho ✗; terminou normalmente → caminho ✓
        const depois = this.seguinte(no);
        this.l(`if (interrompido${k})`);
        this.ramo(aposErro, vistos, "");
        if (depois) { this.l("else"); this.ramo(depois, vistos, ""); }
        return true;
    }

    // ── Arquivo completo ──
    gerar(agora) {
        const f = this.f;
        const inicio = inicioDe(f, this.cat);
        if (!inicio) this.l("// (fluxo vazio: nenhum card para gerar)");
        else this.cadeia(inicio, new Set());

        const soltos = f.nos.filter((n) => !this.alcancados.has(n.id));
        if (soltos.length) {
            this.l();
            this.l(`// Cards soltos (fora do fluxo, não executam): ${soltos.map((n) => this.rot(n, tituloNo(this.cat.buscar(n.acao), n))).join(", ")}`);
        }
        const corpo = this.out;
        // Dentro do corpo só aparece o que o fluxo usou; ajudas que dependem de outras já foram marcadas em usar().
        const usadas = ORDEM_AJUDAS.filter((n) => this.usa.has(n));
        const usings = new Set(["System", "System.Collections.Generic", "System.Threading.Tasks"]);
        for (const n of usadas) for (const u of AJUDAS[n].usings ?? []) usings.add(u);
        const ordenados = [...usings].sort((a, b) => a.localeCompare(b));

        const L = [];
        const barra = "// " + "=".repeat(60);
        L.push(barra, `// Gerado por Orion — ${dataHora(agora)}`, `// Fluxo: ${com(f.nome) || "(sem nome)"}  ·  ${tipoDe(f).rotulo}`, barra, "#pragma warning disable CS1998, CS0162", "");
        for (const u of ordenados) L.push(`using ${u};`);
        L.push("", "namespace OrionFlow;", "", "internal static class Programa", "{");
        L.push("    static async Task Main()", "    {", '        Log("▶ Executando fluxo...");', "        try", "        {", "            await Executar();", '            Log("✓ Execução concluída com sucesso.");', "        }",
            '        catch (Exception ex) { Log($"❌ Erro no card {(_no.Length > 0 ? _no : "(antes do primeiro card)")}: {ex.Message}"); }', "    }", "");
        L.push("    static async Task Executar()", "    {");
        const corpoSemVazioInicial = corpo[0] === "" ? corpo.slice(1) : corpo;
        L.push(...corpoSemVazioInicial);
        L.push("    }", "", "    // ── Utilitários ──────────────────────────────────────────", "", '    static void Log(string mensagem) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {mensagem}");');
        L.push("", "    // Card em execução: o número (#n) é o mesmo do selo no canvas, então um erro aponta exatamente qual card falhou.", '    static string _no = "";', "    static void No(string rotulo)", "    {", "        _no = rotulo;", '        Log("▶ " + rotulo);', "    }");
        for (const n of usadas.filter((x) => AJUDAS[x].dentro)) { L.push(""); for (const ln of AJUDAS[n].linhas.split("\n")) L.push(ln ? "    " + ln : ""); }
        L.push("}");
        for (const n of usadas.filter((x) => !AJUDAS[x].dentro)) { L.push(""); L.push(...AJUDAS[n].linhas.split("\n")); }
        return L.join("\n");
    }
}

/** Fluxo → texto C#. Nunca lança: se algo inesperado acontecer, devolve um comentário explicando. */
export function gerarCodigo(fluxo, cat, agora = new Date()) {
    if (!fluxo) return "";
    try { return new Gerador(fluxo, cat).gerar(agora); }
    catch (e) { return `// ❌ Não foi possível gerar o código deste fluxo: ${com(e?.message)}`; }
}

// ── Realce de sintaxe (tokens → [classe, texto]; o editor monta o DOM, sem innerHTML) ────────────────────────
const PALAVRAS = new Set("using namespace class static async await void return if else for while foreach in break continue throw new try catch when var int bool string double uint true false null internal public private readonly const out struct switch case default is not ref".split(" "));
const TIPOS = new Set("Task Exception Dictionary List Console Math Thread Mouse Teclado StringComparer StringComparison Regex DateTime Func NotImplementedException NotSupportedException OperationCanceledException CultureInfo NumberStyles SendKeys UIntPtr DllImport POINT Programa".split(" "));
const RE_TOKEN = /(\/\/.*$)|(\$?@?"(?:[^"\\]|\\.)*")|(\b\d+(?:\.\d+)?\b)|([A-Za-z_À-ÿ][\wÀ-ÿ]*)|([\s\S])/g;

export function tokenizarLinha(linha) {
    if (linha.startsWith("#")) return [["cs-kw", linha]];
    const saida = [];
    const add = (cls, txt) => {
        const ult = saida[saida.length - 1];
        if (ult && ult[0] === cls) ult[1] += txt; else saida.push([cls, txt]);
    };
    for (const m of linha.matchAll(RE_TOKEN)) {
        if (m[1]) add("cs-com", m[1]);
        else if (m[2]) add("cs-str", m[2]);
        else if (m[3]) add("cs-num", m[3]);
        else if (m[4]) add(PALAVRAS.has(m[4]) ? "cs-kw" : TIPOS.has(m[4]) ? "cs-tipo" : "", m[4]);
        else add("", m[5]);
    }
    return saida;
}
