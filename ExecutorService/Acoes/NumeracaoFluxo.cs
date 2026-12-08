using ExecutorService.Model;

namespace ExecutorService.Acoes
{
    /// <summary>
    /// Número ÚNICO de cada card (o selo do canvas, o "#14" do registro de execução e o do código C# gerado).
    /// Ordem = busca em profundidade a partir do Início (a 1ª saída inteira antes da 2ª); cards soltos vêm depois.
    /// Espelho de numerarNos() em wwwroot/js/editor/modelo.js: se mudar um, mude o outro.
    /// O editor já manda o número em "_numero" ao executar; este cálculo cobre fluxos que chegam sem ele
    /// (abertos de arquivo, agendamentos).
    /// </summary>
    public static class NumeracaoFluxo
    {
        public static Dictionary<string, int> Calcular(ModeloFluxo modelo, CatalogoAcoes catalogo)
        {
            var nos = modelo.Nos.ToList();

            // Número vindo do editor (igual ao selo que o usuário vê) tem prioridade quando TODOS os cards o trouxeram e não repetem.
            if (nos.Count > 0 && nos.All(n => n.NumeroCard > 0) && nos.Select(n => n.NumeroCard).Distinct().Count() == nos.Count)
                return nos.ToDictionary(n => n.Id, n => n.NumeroCard);

            var mapa = new Dictionary<string, int>();
            int seq = 0;

            void Percorrer(NoFluxo raiz)
            {
                var pilha = new Stack<NoFluxo>();
                pilha.Push(raiz);
                while (pilha.Count > 0)
                {
                    var n = pilha.Pop();
                    if (mapa.ContainsKey(n.Id)) continue;
                    mapa[n.Id] = ++seq;

                    var destinos = Destinos(modelo, n);
                    for (int i = destinos.Count - 1; i >= 0; i--)   // empilha ao contrário: a 1ª saída sai primeiro
                        if (!mapa.ContainsKey(destinos[i].Id)) pilha.Push(destinos[i]);
                }
            }

            var inicio = nos.FirstOrDefault(n => catalogo.Buscar(n.AcaoId)?.Executor == "fluxo.inicio") ?? nos.FirstOrDefault();
            if (inicio != null) Percorrer(inicio);

            // soltos: primeiro as "cabeças" de cada grupo (ninguém liga nelas), de cima para baixo; depois o que sobrar (ciclos)
            var soltos = nos.Where(n => !mapa.ContainsKey(n.Id)).ToList();
            var alvos = soltos.SelectMany(n => n.Saidas()).Where(id => id.Length > 0).ToHashSet();
            int PorPosicao(NoFluxo a, NoFluxo b)
            {
                int c = a.Posicao.Y.CompareTo(b.Posicao.Y);
                if (c != 0) return c;
                c = a.Posicao.X.CompareTo(b.Posicao.X);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            }

            var cabecas = soltos.Where(n => !alvos.Contains(n.Id)).ToList();
            cabecas.Sort(PorPosicao);
            foreach (var n in cabecas) Percorrer(n);

            var resto = soltos.Where(n => !mapa.ContainsKey(n.Id)).ToList();
            resto.Sort(PorPosicao);
            foreach (var n in resto) Percorrer(n);

            return mapa;
        }

        private static List<NoFluxo> Destinos(ModeloFluxo modelo, NoFluxo no) =>
            no.Saidas()
              .Where(id => id.Length > 0)
              .Distinct()
              .Select(id => modelo.Buscar(id))
              .Where(d => d != null)
              .Select(d => d!)
              .ToList();
    }
}