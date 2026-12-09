// Roda ANTES da primeira pintura (script comum no <head>, sem modulo): aplica as ultimas cores usadas para a tela
// de carregamento nao piscar na cor errada. O tema de verdade chega do C# e o app.js/tema.js assume em seguida.
(function () {
    try {
        var u = JSON.parse(localStorage.getItem("orion.tema.ultimo") || "null");
        if (!u) return;
        var r = document.documentElement, s = r.style;
        if (u.fundo) s.setProperty("--fundo", u.fundo);
        if (u.texto) s.setProperty("--texto-secundario", u.texto);
        if (u.principal) s.setProperty("--texto", u.principal);
        if (u.primaria) s.setProperty("--primaria", u.primaria);
        if (u.suave) s.setProperty("--primaria-suave", u.suave);
        if (u.claro) r.setAttribute("data-claro", "");
        s.colorScheme = u.claro ? "light" : "dark";
    } catch (e) { /* sem storage: usa o padrao do base.css */ }
})();