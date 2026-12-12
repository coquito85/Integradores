using ExecutorService.Executores;
using System.Globalization;

namespace ExecutorService.Acoes
{
    /// <summary>
    /// Agenda do card "Data e hora" (portada do DateTimeNode do projeto antigo): período de datas opcional + janela diária
    /// de horário + intervalo de repetição. Suporta janela que vira a meia-noite (ex.: 22:00 → 06:00); nesse caso a data
    /// do período vale para o dia em que a janela COMEÇA. Só vale quando "Repetir no intervalo" ou
    /// "Limitar por período de datas" está marcado (Ativa); com os dois desmarcados o card é só "grava data/hora".
    /// </summary>
    public sealed class AgendaDataHora
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly string[] FormatosData = { "dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy" };
        private static readonly string[] FormatosHora = { @"h\:mm", @"hh\:mm", @"hh\:mm\:ss" };

        public bool Repetir { get; private init; }
        public bool LimitarPeriodo { get; private init; }
        public DateTime DataInicial { get; private set; } = DateTime.MinValue.Date;
        public DateTime DataFinal { get; private set; } = DateTime.MaxValue.Date;
        public TimeSpan HoraInicial { get; private set; }
        public TimeSpan HoraFinal { get; private set; } = new TimeSpan(23, 59, 59);
        public TimeSpan Intervalo { get; private set; } = TimeSpan.FromSeconds(300);

        public bool Ativa => Repetir || LimitarPeriodo;

        public string DescricaoPeriodo => $"{DataInicial:dd/MM/yyyy} a {DataFinal:dd/MM/yyyy}";

        public static AgendaDataHora Ler(NoFluxo no, ContextoExecucao ctx)
        {
            var ag = new AgendaDataHora
            {
                Repetir = Voltas.Ligado(no, "repetir", false),
                LimitarPeriodo = Voltas.Ligado(no, "limitarPeriodo", false)
            };
            if (!ag.Ativa) return ag;

            // Horário vazio = dia todo (00:00 até 23:59:59)
            string hi = ctx.Resolver(no.Texto("horaInicial")).Trim(), hf = ctx.Resolver(no.Texto("horaFinal")).Trim();
            if (hi.Length > 0) ag.HoraInicial = LerHora(hi, "Horário inicial");
            if (hf.Length > 0) ag.HoraFinal = LerHora(hf, "Horário final");

            if (ag.LimitarPeriodo)
            {
                string di = ctx.Resolver(no.Texto("dataInicial")).Trim(), df = ctx.Resolver(no.Texto("dataFinal")).Trim();
                if (di.Length > 0) ag.DataInicial = LerData(di, "Data inicial");
                if (df.Length > 0) ag.DataFinal = LerData(df, "Data final");
                if (ag.DataInicial > ag.DataFinal)
                    throw new Exception($"Período inválido (use dd/MM/aaaa, inicial <= final): '{di}' a '{df}'.");
            }

            ag.Intervalo = TimeSpan.FromSeconds(Math.Max(1, no.Int("intervalo", 300)));
            return ag;
        }

        /// <summary>Dentro da janela de horário E (se limitado) dentro do período de datas.</summary>
        public bool EstaAtiva(DateTime agora)
        {
            var t = agora.TimeOfDay;
            bool noHorario = HoraInicial <= HoraFinal
                ? (t >= HoraInicial && t <= HoraFinal)
                : (t >= HoraInicial || t <= HoraFinal);
            if (!noHorario) return false;

            // Janela que vira a meia-noite: a parte pós-meia-noite pertence ao dia anterior.
            var diaDeInicio = (HoraInicial <= HoraFinal || t >= HoraInicial) ? agora.Date : agora.Date.AddDays(-1);
            return diaDeInicio >= DataInicial && diaDeInicio <= DataFinal;
        }

        /// <summary>Próximo início de janela depois de "agora". Null = o período de datas já acabou.</summary>
        public DateTime? ProximaAbertura(DateTime agora)
        {
            var c = agora.Date + HoraInicial;
            if (c <= agora) c = c.AddDays(1);

            if (c.Date < DataInicial) c = DataInicial + HoraInicial;
            if (c.Date > DataFinal) return null;
            return c;
        }

        /// <summary>Fim da janela em que "agora" está (chamar apenas quando EstaAtiva é true).</summary>
        public DateTime FimDaJanela(DateTime agora)
        {
            if (HoraInicial <= HoraFinal) return agora.Date + HoraFinal;
            return agora.TimeOfDay >= HoraInicial ? agora.Date.AddDays(1) + HoraFinal : agora.Date + HoraFinal;
        }

        private static TimeSpan LerHora(string s, string campo) =>
            TimeSpan.TryParseExact(s, FormatosHora, Inv, out var t)
                ? t
                : throw new Exception($"{campo} inválido: '{s}' (use HH:mm).");

        private static DateTime LerData(string s, string campo) =>
            DateTime.TryParseExact(s, FormatosData, Inv, DateTimeStyles.None, out var d)
                ? d.Date
                : throw new Exception($"{campo} inválida: '{s}' (use dd/MM/aaaa).");
    }
}