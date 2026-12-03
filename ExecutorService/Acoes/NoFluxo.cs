 
using System.Globalization;
using System.Reflection;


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
        /// <summary>Chave em Valores com as saídas a partir da 2ª (uma por linha).</summary>
        public const string ChaveSaidasExtras = "_saidas";

        /// <summary>
        /// Grava a lista de saídas na ordem: a 1ª vai em ProximoId (compatível com .uax antigos),
        /// as demais em Valores["_saidas"]. Ids vazios são mantidos no meio (ex.: só o ✗ Não ligado);
        /// vazios no fim são descartados.
        /// IMPORTANTE: precisa casar com a forma como o seu Saidas() lê. Ajuste aqui se for diferente.
        /// </summary>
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

    // ══ Saídas do nó ══════════════════════════════════════════════════════════
    public static class NoFluxoSaidas
    {
        /// <summary>
        /// Saídas do nó em ordem de execução. Num laço: [0] = corpo (↻ repete), [1] = depois (➜ segue ao terminar).
        /// Numa condição: [0] = ✓ Sim, [1] = ✗ Não.
        /// A 1ª fica em ProximoId (compatível com .uax antigos); as demais em Valores["_saidas"], uma por linha.
        /// A 1ª pode ser "" quando só a 2ª está ligada (ex.: If com só o ✗ Não); vazios no fim são descartados.
        /// </summary>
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

 