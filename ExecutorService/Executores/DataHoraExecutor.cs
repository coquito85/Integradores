using ExecutorService.Acoes;
using System.Globalization;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Data e hora (variavel.datahora).
    ///   Normal:   variavel = AGORA + (quantidade, unidade).
    ///   Acumular: 1a execucao = Valor inicial (ou a hora atual, se vazio); as seguintes = valor ANTERIOR + (quantidade, unidade).
    ///             O valor acumulado e guardado por card em ctx.Estado (vale durante a execucao do fluxo, em laco ou agenda).
    /// </summary>
    public sealed class DataHoraExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[] { "variavel.datahora" };

        private static readonly string[] FormatosEntrada =
        {
            "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy", "HH:mm:ss", "HH:mm", "H:mm",
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd"
        };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string formato = no.Texto("formato").Trim();
            if (formato.Length == 0) formato = "dd/MM/yyyy HH:mm:ss";

            string variavel = ctx.Resolver(no.Texto("variavel")).Trim();
            if (variavel.Length == 0) variavel = "dataHora";

            int quantidade = no.Int("quantidade", 0);
            string unidade = no.Texto("unidade", "Dias").Trim();
            bool acumular = no.Bool("acumular");

            DateTime valor;
            if (acumular)
            {
                string chaveEstado = "datahora:" + no.Id;
                if (ctx.Estado.TryGetValue(chaveEstado, out var anterior) && anterior is DateTime d)
                    valor = Somar(d, quantidade, unidade);                       // 2a execucao em diante: soma ao valor anterior
                else
                    valor = LerInicial(ctx.Resolver(no.Texto("valorInicial")), formato);   // 1a execucao: valor inicial, sem somar
                ctx.Estado[chaveEstado] = valor;
            }
            else
            {
                valor = Somar(DateTime.Now, quantidade, unidade);
            }

            string texto;
            try { texto = valor.ToString(formato, CultureInfo.CurrentCulture); }
            catch (FormatException) { throw new Exception($"Data e hora: formato '{formato}' inválido."); }

            ctx.Variaveis[variavel] = texto;
            ctx.Log($"  🕒 {{{{{variavel}}}}} = {texto}" + (acumular ? "  (acumulado)" : ""));
            return Task.CompletedTask;
        }

        private static DateTime Somar(DateTime d, int q, string unidade)
        {
            if (q == 0) return d;
            return unidade.ToLowerInvariant() switch
            {
                "segundos" => d.AddSeconds(q),
                "minutos" => d.AddMinutes(q),
                "horas" => d.AddHours(q),
                "dias" => d.AddDays(q),
                "meses" => d.AddMonths(q),
                "anos" => d.AddYears(q),
                _ => throw new Exception($"Data e hora: unidade '{unidade}' não reconhecida.")
            };
        }

        /// <summary>Texto vazio = agora. Aceita o proprio Formato do card e os formatos comuns (ex.: 00:00 vira hoje as 00:00).</summary>
        private static DateTime LerInicial(string texto, string formato)
        {
            texto = texto.Trim();
            if (texto.Length == 0) return DateTime.Now;

            var pt = new CultureInfo("pt-BR");
            if (DateTime.TryParseExact(texto, formato, pt, DateTimeStyles.None, out var d)) return d;
            if (DateTime.TryParseExact(texto, FormatosEntrada, pt, DateTimeStyles.None, out d)) return d;
            if (DateTime.TryParse(texto, pt, DateTimeStyles.None, out d)) return d;

            throw new Exception($"Data e hora: 'Valor inicial' ({texto}) não é uma data/hora válida. Ex.: 00:00 ou 07/12/2026 08:30.");
        }
    }
}