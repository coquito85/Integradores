using ExecutorService.Acoes;
using System.Globalization;


namespace ExecutorService.Acoes
{
    public enum EstadoNo { Normal, Executando, Sucesso, Erro }

    /// <summary>
    /// Instancia de uma acao no fluxo. Generico: nao existe uma classe por tipo de no; o que o no "e" vem da
    /// DefinicaoAcao (Acoes.xml) e os valores ficam num dicionario (nome da propriedade → texto).
    /// </summary>
    public sealed class NoFluxo
    {
        public string Id { get; init; } = Guid.NewGuid().ToString("N");
        public string AcaoId { get; init; } = "";

        /// <summary>Posicao em pixels logicos (96 dpi).</summary>
        public Point Posicao { get; set; }

        public Dictionary<string, string> Valores { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Id do no seguinte (conexao de saida). Null = fim da cadeia.</summary>
        public string? ProximoId { get; set; }

        public EstadoNo Estado { get; set; }

        // As duas marcas do menu de contexto ficam em Valores ("_ignorado" / "_pausa"): assim o XML (.uax) e o DTO da
        // ponte JS ja as levam sem mudar mais nada, e o editor (js/editor/modelo.js) usa as mesmas chaves.
        public const string ChaveIgnorado = "_ignorado", ChavePausa = "_pausa";

        /// <summary>"Ignorar": o motor pula o no e segue para o proximo.</summary>
        public bool Ignorado
        {
            get => Bool(ChaveIgnorado);
            set { if (value) Valores[ChaveIgnorado] = "True"; else Valores.Remove(ChaveIgnorado); }
        }

        /// <summary>"Adicionar ponto de pausa (F9)": o motor pausa ANTES de executar este no.</summary>
        public bool PontoPausa
        {
            get => Bool(ChavePausa);
            set { if (value) Valores[ChavePausa] = "True"; else Valores.Remove(ChavePausa); }
        }

        /// <summary>O que o cartao faz, em palavras do usuario (ex.: "clicar no botao Enter"). Fica em Valores["descricao"].</summary>
        public string Descricao => Texto("descricao").Trim();

        /// <summary>Copia o no (novo Id, sem conexao de saida). Usado por Duplicar e Colar.</summary>
        public NoFluxo Clonar(Point novaPosicao)
        {
            var copia = new NoFluxo { AcaoId = AcaoId, Posicao = novaPosicao };
            foreach (var v in Valores) copia.Valores[v.Key] = v.Value;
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

    /// <summary>Fluxo em memoria: nos + id do no inicial. Salvo como XML (extensao .uax, a mesma do gerenciador).</summary>

}