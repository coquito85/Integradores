// Tema: o C# manda as cores do UiConfig (Primaria, PrimariaSuave...) e aqui viram variaveis CSS.
//   Primaria        → --primaria
//   PrimariaSuave   → --primaria-suave
//   RaioCard (px)   → --m-raio-card
const kebab = (s) => s.replace(/([a-z0-9])([A-Z])/g, "$1-$2").toLowerCase();

let aplicadas = [];

export function aplicarTema(t) {
  const raiz = document.documentElement;
  for (const n of aplicadas) raiz.style.removeProperty(n);   // nada do tema anterior sobra
  aplicadas = [];
  const set = (n, v) => { raiz.style.setProperty(n, v); aplicadas.push(n); };

  for (const [nome, valor] of Object.entries(t.cores ?? {})) set(`--${kebab(nome)}`, valor);
  for (const [nome, valor] of Object.entries(t.metricas ?? {})) set(`--m-${kebab(nome)}`, `${valor}px`);

  const m = t.metricas ?? {};
  if (m.RaioBotao != null) set("--raio", `${m.RaioBotao}px`);
  if (m.RaioCard != null) set("--raio-card", `${m.RaioCard}px`);

  if (t.fonteUi) {
    set("--fonte-ui", `"${t.fonteUi}", "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif`);
  }

  raiz.toggleAttribute("data-claro", !t.escuro);
  raiz.style.colorScheme = t.escuro ? "dark" : "light";
}
