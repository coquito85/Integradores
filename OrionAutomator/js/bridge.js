// Ponte com o C#. Contrato (ver Ponte\PonteJs.cs e Ponte\Canais.cs):
//   chamar("canal", dados)  → Promise com a resposta (rejeita com Error(mensagem) se o C# recusar)
//   ouvir("evento", fn)     → recebe eventos espontaneos do C# (execucao.log, tema.alterado...)
// Fora do WebView2 (abrindo index.html no navegador para desenvolver a tela) cai no mock em js/dev/.

const wv = window.chrome?.webview;
let enviar = (msg) => wv?.postMessage(msg);

let seq = 0;
const pendentes = new Map();
const ouvintes = new Map();

export const emWebView = !!wv;

function receber(msg) {
  if (!msg || typeof msg !== "object") return;

  if (msg.id != null && pendentes.has(msg.id)) {
    const { ok, falha } = pendentes.get(msg.id);
    pendentes.delete(msg.id);
    msg.ok ? ok(msg.dados) : falha(new Error(msg.erro || "Falha desconhecida."));
    return;
  }
  if (msg.evento) for (const fn of ouvintes.get(msg.evento) ?? []) {
    try { fn(msg.dados); } catch (e) { console.error(`[ouvir ${msg.evento}]`, e); }
  }
}

export async function iniciar() {
  if (wv) {
    wv.addEventListener("message", (e) => receber(e.data));
  } else {
    const mock = await import("./dev/mock-bridge.js");
    enviar = mock.instalar(receber);
    document.documentElement.dataset.mock = "1";
  }
}

export function chamar(canal, dados) {
  return new Promise((ok, falha) => {
    const id = ++seq;
    pendentes.set(id, { ok, falha });
    try { enviar({ id, canal, dados: dados ?? null }); }
    catch (e) { pendentes.delete(id); falha(e); }
  });
}

export function ouvir(evento, fn) {
  if (!ouvintes.has(evento)) ouvintes.set(evento, new Set());
  ouvintes.get(evento).add(fn);
  return () => ouvintes.get(evento)?.delete(fn);
}
