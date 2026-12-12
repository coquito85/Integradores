using System.IO;
using System.Text;

namespace ExecutorService.Dados
{
    public enum ModoGravacao { LinhaPorNumero, LinhaPorChave, UltimaLinha, NovaLinha }

    public sealed record ResultadoGravacao(int LinhasAlteradas, int LinhasDeDados, IReadOnlyList<string> ColunasCriadas, bool CodificacaoAlterada);

    public static class EscritorCsv
    {
        public static ResultadoGravacao Gravar(
            string caminho, string separador, bool cabecalho, ModoGravacao modo,
            int numeroLinha, string colunaChave, string valorChave, bool todasCorrespondentes,
            IReadOnlyList<(string Coluna, string Valor)> celulas, bool criarColunas)
        {
            if (celulas.Count == 0) throw new Exception("Informe ao menos um valor no formato Coluna|valor.");

            string texto = "";
            Encoding codificacao = new UTF8Encoding(true);
            bool existe = File.Exists(caminho);

            if (existe) texto = LeitorDados.LerTextoComCodificacao(caminho, out codificacao);
            else if (modo != ModoGravacao.NovaLinha) throw new FileNotFoundException($"Arquivo não encontrado: {caminho}", caminho);

            char delim = existe && texto.Trim().Length > 0 ? LeitorDados.Delimitador(separador, texto) : DelimitadorPadrao(separador);
            string quebra = texto.Contains("\r\n") || !texto.Contains('\n') ? "\r\n" : "\n";
            bool terminaComQuebra = texto.Length == 0 || texto.EndsWith('\n');

            var linhas = LeitorDados.ParseCsv(texto, delim).Select(l => l.ToList()).ToList();
            static bool Vazia(List<string> l) => l.All(string.IsNullOrWhiteSpace);

            int idxCabecalho = cabecalho ? linhas.FindIndex(l => !Vazia(l)) : -1;
            if (cabecalho && idxCabecalho < 0)
            {
                if (modo != ModoGravacao.NovaLinha) throw new Exception("O arquivo está vazio.");
                linhas.Clear();
                linhas.Add(new List<string>());
                idxCabecalho = 0;
            }

            var criadas = new List<string>();

            int Coluna(string nome, bool criar)
            {
                string n = (nome ?? "").Trim();
                if (n.Length == 0) throw new Exception("Nome de coluna vazio.");

                if (cabecalho)
                {
                    var cab = linhas[idxCabecalho];
                    int i = cab.FindIndex(c => string.Equals(c.Trim(), n, StringComparison.OrdinalIgnoreCase));
                    if (i >= 0) return i;
                    if (!criar) throw new Exception($"Coluna '{n}' não encontrada. Disponíveis: {string.Join(", ", cab.Where(c => c.Length > 0))}.");
                    cab.Add(n);
                    criadas.Add(n);
                    return cab.Count - 1;
                }

                string numero = n.StartsWith("coluna", StringComparison.OrdinalIgnoreCase) ? n[6..].Trim() : n;
                if (int.TryParse(numero, out int pos) && pos >= 1) return pos - 1;
                throw new Exception($"Sem cabeçalho, use Coluna1, Coluna2... ou o número da coluna (recebido: '{n}').");
            }

            List<int> IndicesDeDados() =>
                Enumerable.Range(0, linhas.Count).Where(i => i > idxCabecalho && !Vazia(linhas[i])).ToList();

            var dados = IndicesDeDados();
            var alvos = new List<List<string>>();

            switch (modo)
            {
                case ModoGravacao.LinhaPorNumero:
                    if (numeroLinha < 1 || numeroLinha > dados.Count)
                        throw new Exception($"Linha {numeroLinha} não existe: o arquivo tem {dados.Count} linha(s) de dados (a 1ª é a número 1).");
                    alvos.Add(linhas[dados[numeroLinha - 1]]);
                    break;

                case ModoGravacao.UltimaLinha:
                    if (dados.Count == 0) throw new Exception("O arquivo não tem linhas de dados.");
                    alvos.Add(linhas[dados[^1]]);
                    break;

                case ModoGravacao.LinhaPorChave:
                    {
                        int ck = Coluna(colunaChave, false);
                        string procurado = (valorChave ?? "").Trim();
                        foreach (int i in dados)
                        {
                            var l = linhas[i];
                            string v = ck < l.Count ? l[ck].Trim() : "";
                            if (!string.Equals(v, procurado, StringComparison.OrdinalIgnoreCase)) continue;
                            alvos.Add(l);
                            if (!todasCorrespondentes) break;
                        }
                        if (alvos.Count == 0) throw new Exception($"Nenhuma linha com {colunaChave.Trim()} = '{procurado}'.");
                        break;
                    }

                case ModoGravacao.NovaLinha:
                    {
                        var nova = new List<string>();
                        int ultima = linhas.FindLastIndex(l => !Vazia(l));
                        linhas.Insert(Math.Max(ultima, idxCabecalho) + 1, nova);
                        alvos.Add(nova);
                        break;
                    }
            }

            foreach (var alvo in alvos)
                foreach (var (coluna, valor) in celulas)
                {
                    int ci = Coluna(coluna, criarColunas);
                    while (alvo.Count <= ci) alvo.Add("");
                    alvo[ci] = valor ?? "";
                }

            if (criadas.Count > 0 && cabecalho)
            {
                int largura = linhas[idxCabecalho].Count;
                foreach (var l in linhas)
                    if (!Vazia(l)) while (l.Count < largura) l.Add("");
            }

            var sb = new StringBuilder();
            for (int i = 0; i < linhas.Count; i++)
            {
                sb.Append(string.Join(delim, linhas[i].Select(c => Escapar(c, delim))));
                if (i < linhas.Count - 1 || terminaComQuebra) sb.Append(quebra);
            }
            string saida = sb.ToString();

            bool alterada = false;
            if (codificacao.GetString(codificacao.GetBytes(saida)) != saida)
            {
                codificacao = new UTF8Encoding(true);
                alterada = true;
            }

            byte[] bytes = codificacao.GetPreamble().Concat(codificacao.GetBytes(saida)).ToArray();
            string temp = caminho + ".orion.tmp";
            try
            {
                string? pasta = Path.GetDirectoryName(Path.GetFullPath(caminho));
                if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, caminho, true);
            }
            catch (IOException ex)
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                throw new Exception($"Não foi possível gravar '{caminho}'. Se o arquivo estiver aberto no Excel, feche-o. ({ex.Message})", ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                throw new Exception($"Sem permissão para gravar em '{caminho}'.", ex);
            }

            return new ResultadoGravacao(alvos.Count, IndicesDeDados().Count, criadas, alterada);
        }

        private static char DelimitadorPadrao(string separador) => (separador ?? "").Trim().ToLowerInvariant() switch
        {
            "," => ',',
            "|" => '|',
            "tab" or "\\t" => '\t',
            _ => ';'
        };

        private static string Escapar(string celula, char delim)
        {
            celula ??= "";
            bool precisa = celula.Length > 0 &&
                (celula.IndexOf(delim) >= 0 || celula.IndexOfAny(new[] { '"', '\r', '\n' }) >= 0 || char.IsWhiteSpace(celula[0]) || char.IsWhiteSpace(celula[^1]));
            return precisa ? "\"" + celula.Replace("\"", "\"\"") + "\"" : celula;
        }
    }
}
