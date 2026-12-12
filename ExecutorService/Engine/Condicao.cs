using ExecutorService.Acoes;
using ExecutorService.Executores;

namespace ExecutorService.Engine
{
    public static class Condicao
    {
        public const int MaxCondicoes = 4;

        public static bool EhCondicao(string? executor) =>
            executor != null &&
            (executor.Equals("fluxo.if", StringComparison.OrdinalIgnoreCase) ||
             executor.Equals("fluxo.elseif", StringComparison.OrdinalIgnoreCase));

        public static bool Avaliar(NoFluxo no, ContextoExecucao ctx)
        {
            bool resultado = Testar(no, ctx, "", 1);

            for (int i = 2; i <= MaxCondicoes; i++)
            {
                if (!Ligado(no, "usarCond" + i)) break;

                string modo = Modo(no.Texto("combinar" + i, "E (AND)"));

                if (modo == "orelse" && resultado)
                {
                    ctx.Log($"  ↷ Condição {i} não testada (OU SENÃO: o resultado até aqui já é verdadeiro).");
                    continue;
                }

                bool atual = Testar(no, ctx, i.ToString(), i);
                resultado = modo == "and" ? resultado && atual : resultado || atual;
                ctx.Log($"  ⛓ {NomeModo(modo)} condição {i} → {(resultado ? "VERDADEIRO" : "FALSO")}");
            }

            return resultado;
        }

        private static bool Testar(NoFluxo no, ContextoExecucao ctx, string sufixo, int numero)
        {
            string brutoB = no.Texto("valorB" + sufixo);
            string a = ctx.Resolver(no.Texto("valorA" + sufixo));
            string b = ctx.Resolver(brutoB);
            string op = no.Texto("operador" + sufixo, "igual a");

            bool r = op switch
            {
                "está na lista" => NaLista(ctx, a, brutoB),
                "não está na lista" => !NaLista(ctx, a, brutoB),
                _ => AvaliadorCondicao.Avaliar(a, op, b)
            };

            ctx.Log($"  ❓ [{numero}] '{a}' {op} '{b}' → {(r ? "VERDADEIRO" : "FALSO")}");
            return r;
        }

        private static bool NaLista(ContextoExecucao ctx, string item, string brutoLista) =>
            ListaExecutor.LerOrigem(ctx, brutoLista).Contains(item.Trim(), StringComparer.OrdinalIgnoreCase);

        private static bool Ligado(NoFluxo no, string nome) =>
            no.Texto(nome, "False").Equals("True", StringComparison.OrdinalIgnoreCase);

        private static string Modo(string texto)
        {
            string t = texto.Trim().ToUpperInvariant();
            if (t.StartsWith("OU SEN")) return "orelse";
            if (t.StartsWith("OU")) return "or";
            return "and";
        }

        private static string NomeModo(string modo) => modo switch { "orelse" => "OU SENÃO", "or" => "OU", _ => "E" };
    }
}