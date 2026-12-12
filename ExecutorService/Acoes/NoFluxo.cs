using System.Globalization;
using System.Reflection;

namespace ExecutorService.Acoes
{
    public enum EstadoNo { Normal, Executando, Sucesso, Erro }

    public sealed class NoFluxo
    {
        public string Id { get; init; } = Guid.NewGuid().ToString("N");
        public string AcaoId { get; init; } = "";

        public Point Posicao { get; set; }

        public Dictionary<string, string> Valores { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? ProximoId { get; set; }

        public EstadoNo Estado { get; set; }

        public const string ChaveIgnorado = "_ignorado", ChavePausa = "_pausa", ChaveNumero = "_numero";

        /// <summary>
        /// Número único do card (o selo do canvas). O editor envia em "_numero" ao executar; 0 = não informado
        /// (fluxo aberto direto de arquivo/agendamento: o motor calcula com NumeracaoFluxo).
        /// </summary>
        public int NumeroCard => Int(ChaveNumero);

        public bool Ignorado
        {
            get => Bool(ChaveIgnorado);
            set { if (value) Valores[ChaveIgnorado] = "True"; else Valores.Remove(ChaveIgnorado); }
        }

        public bool PontoPausa
        {
            get => Bool(ChavePausa);
            set { if (value) Valores[ChavePausa] = "True"; else Valores.Remove(ChavePausa); }
        }

        public string Descricao => Texto("descricao").Trim();

        public NoFluxo Clonar(Point novaPosicao)
        {
            var copia = new NoFluxo { AcaoId = AcaoId, Posicao = novaPosicao };
            foreach (var v in Valores)
            {
                if (v.Key.Equals(NoFluxoSaidasExt.ChaveSaidasExtras, StringComparison.OrdinalIgnoreCase)) continue;
                copia.Valores[v.Key] = v.Value;
            }
            return copia;
        }

        public static NoFluxo Criar(DefinicaoAcao def, Point posicao)
        {
            var no = new NoFluxo { AcaoId = def.Id, Posicao = posicao };
            foreach (var p in def.Propriedades) no.Valores[p.Nome] = p.Padrao;
            return no;
        }

        public string Texto(string chave, string padrao = "") =>
            Valores.TryGetValue(chave, out var v) && v != null ? v : padrao;

        public int Int(string chave, int padrao = 0) =>
            int.TryParse(Texto(chave).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : padrao;

        public double Numero(string chave, double padrao = 0) =>
            double.TryParse(Texto(chave).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : padrao;

        public bool Bool(string chave, bool padrao = false) =>
            Valores.TryGetValue(chave, out var v) ? v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" : padrao;

        public string Titulo(DefinicaoAcao? def)
        {
            string t = Texto("titulo");
            return t.Length > 0 ? t : def?.Rotulo ?? AcaoId;
        }
    }

    public static class NoFluxoSaidasExt
    {
        public const string ChaveSaidasExtras = "_saidas";

        public static void DefinirSaidas(this NoFluxo no, IEnumerable<string?>? saidas)
        {
            var lista = (saidas ?? Enumerable.Empty<string?>()).Select(s => s ?? "").ToList();
            while (lista.Count > 0 && lista[^1].Length == 0) lista.RemoveAt(lista.Count - 1);

            no.ProximoId = lista.Count > 0 && lista[0].Length > 0 ? lista[0] : null;

            if (lista.Count > 1)
                no.Valores[ChaveSaidasExtras] = string.Join("\n", lista.Skip(1));
            else
                no.Valores.Remove(ChaveSaidasExtras);
        }
    }

    public static class NoFluxoSaidas
    {
        public static IReadOnlyList<string> Saidas(this NoFluxo no)
        {
            var lista = new List<string> { no.ProximoId ?? "" };

            string extras = no.Texto(NoFluxoSaidasExt.ChaveSaidasExtras);
            if (extras.Length > 0)
                lista.AddRange(extras.Split('\n'));

            while (lista.Count > 0 && lista[^1].Length == 0) lista.RemoveAt(lista.Count - 1);
            return lista;
        }
    }
}