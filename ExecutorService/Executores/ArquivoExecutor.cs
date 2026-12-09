using ExecutorService.Acoes;
using System.IO;
using System.Text;

namespace ExecutorService.Executores
{
    /// <summary>Arquivos e pastas: copiar, mover, excluir, existe?, listar, aguardar e gravar TXT.</summary>
    public sealed class ArquivoExecutor : IExecutorAcao
    {
        private static readonly string[] Temporarios = { ".crdownload", ".part", ".partial", ".tmp", ".download" };

        public IEnumerable<string> Chaves { get; } = new[]
        {
            "arquivo.copiar", "arquivo.mover", "arquivo.excluir", "arquivo.existe",
            "arquivo.listar", "arquivo.aguardar", "arquivo.gravartxt"
        };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct) =>
            chave.ToLowerInvariant() switch
            {
                "arquivo.copiar" => Task.Run(() => CopiarOuMover(no, ctx, mover: false, ct), ct),
                "arquivo.mover" => Task.Run(() => CopiarOuMover(no, ctx, mover: true, ct), ct),
                "arquivo.excluir" => Task.Run(() => Excluir(no, ctx), ct),
                "arquivo.existe" => ExisteAsync(no, ctx, ct),
                "arquivo.listar" => Task.Run(() => Listar(no, ctx), ct),
                "arquivo.aguardar" => AguardarAsync(no, ctx, ct),
                "arquivo.gravartxt" => GravarTxtAsync(no, ctx, ct),
                _ => throw new NotSupportedException($"Ação de arquivo desconhecida: {chave}")
            };

        private static void CopiarOuMover(NoFluxo no, ContextoExecucao ctx, bool mover, CancellationToken ct)
        {
            string origem = Caminho(no, ctx, "origem", "Informe a origem.");
            string destino = Caminho(no, ctx, "destino", "Informe o destino.");
            bool sobrescrever = no.Bool("sobrescrever");
            bool criarPasta = no.Bool("criarPasta");

            var itens = Expandir(origem);
            if (itens.Count == 0) throw new FileNotFoundException($"Nada encontrado em: {origem}", origem);

            bool destinoEhPasta = itens.Count > 1 || Directory.Exists(destino) || TerminaComBarra(destino) || Directory.Exists(itens[0]);
            if (destinoEhPasta)
            {
                if (!Directory.Exists(destino))
                {
                    if (!criarPasta) throw new DirectoryNotFoundException($"Pasta de destino não existe: {destino}");
                    Directory.CreateDirectory(destino);
                }
            }
            else
            {
                string? pai = Path.GetDirectoryName(destino);
                if (!string.IsNullOrEmpty(pai) && !Directory.Exists(pai))
                {
                    if (!criarPasta) throw new DirectoryNotFoundException($"Pasta de destino não existe: {pai}");
                    Directory.CreateDirectory(pai);
                }
            }

            var gerados = new List<string>();
            foreach (var item in itens)
            {
                ct.ThrowIfCancellationRequested();
                string alvo = destinoEhPasta ? Path.Combine(destino, Path.GetFileName(item.TrimEnd('\\', '/'))) : destino;

                if (Directory.Exists(item))
                {
                    if (Directory.Exists(alvo) && !sobrescrever) throw new IOException($"A pasta já existe no destino: {alvo}");
                    if (mover && !Directory.Exists(alvo) && MesmoVolume(item, alvo)) Directory.Move(item, alvo);
                    else
                    {
                        CopiarPasta(item, alvo, sobrescrever, ct);
                        if (mover) Directory.Delete(item, true);
                    }
                }
                else
                {
                    if (File.Exists(alvo) && !sobrescrever) throw new IOException($"O arquivo já existe no destino: {alvo}");
                    if (mover) File.Move(item, alvo, sobrescrever);
                    else File.Copy(item, alvo, sobrescrever);
                }
                gerados.Add(alvo);
            }

            GravarLista(no, ctx, "variavel", gerados);
            ctx.Log($"  {(mover ? "📦 Movido(s)" : "📋 Copiado(s)")}: {gerados.Count} item(ns) → {destino}");
        }

        private static void Excluir(NoFluxo no, ContextoExecucao ctx)
        {
            string caminho = Caminho(no, ctx, "caminho", "Informe o arquivo ou a pasta.");
            var itens = Expandir(caminho);

            if (itens.Count == 0)
            {
                if (no.Bool("erroSeNaoExistir")) throw new FileNotFoundException($"Nada encontrado em: {caminho}", caminho);
                ctx.Log($"  ℹ Nada para excluir em: {caminho}");
                GravarValor(no, ctx, "variavel", "0");
                return;
            }

            int total = 0;
            foreach (var item in itens)
            {
                if (Directory.Exists(item))
                {
                    if (!no.Bool("incluirPastas")) continue;
                    Directory.Delete(item, true);
                }
                else
                {
                    var info = new FileInfo(item);
                    if (info.IsReadOnly) info.IsReadOnly = false;
                    info.Delete();
                }
                total++;
            }

            GravarValor(no, ctx, "variavel", total.ToString());
            ctx.Log($"  🗑 {total} item(ns) excluído(s) em: {caminho}");
        }

        private static async Task ExisteAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string caminho = Caminho(no, ctx, "caminho", "Informe o arquivo ou a pasta.");
            string tipo = no.Texto("tipo", "Qualquer");
            int timeout = Inteiro(no, ctx, "timeoutMs", 0);
            string variavel = VisaoExecutor.NomeVar(no.Texto("variavel"));
            if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável do resultado.");

            var limite = DateTime.Now.AddMilliseconds(timeout);
            string? achado;
            while (true)
            {
                achado = Expandir(caminho).FirstOrDefault(p => tipo switch
                {
                    "Arquivo" => File.Exists(p),
                    "Pasta" => Directory.Exists(p),
                    _ => true
                });
                if (achado != null || DateTime.Now >= limite) break;
                await Task.Delay(300, ct);
            }

            ctx.Variaveis[variavel] = achado != null ? "True" : "False";
            GravarValor(no, ctx, "caminhoVar", achado ?? "");
            ctx.Log($"  {(achado != null ? "✓ Existe" : "✗ Não existe")}: {caminho}");
        }

        private static void Listar(NoFluxo no, ContextoExecucao ctx)
        {
            string pasta = Caminho(no, ctx, "pasta", "Informe a pasta.");
            if (!Directory.Exists(pasta)) throw new DirectoryNotFoundException($"Pasta não encontrada: {pasta}");

            var filtros = ctx.Resolver(no.Texto("filtro", "*.*"))
                .Split(new[] { ';', '|', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (filtros.Length == 0) filtros = new[] { "*.*" };

            var opcao = no.Bool("subpastas") ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            bool listarPastas = no.Texto("itens", "Arquivos").Equals("Pastas", StringComparison.OrdinalIgnoreCase);

            IEnumerable<FileSystemInfo> encontrados = filtros
                .SelectMany(f => listarPastas
                    ? new DirectoryInfo(pasta).EnumerateDirectories(f, opcao).Cast<FileSystemInfo>()
                    : new DirectoryInfo(pasta).EnumerateFiles(f, opcao))
                .GroupBy(i => i.FullName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First());

            encontrados = no.Texto("ordenar", "Nome") switch
            {
                "Mais recente primeiro" => encontrados.OrderByDescending(i => i.LastWriteTime),
                "Mais antigo primeiro" => encontrados.OrderBy(i => i.LastWriteTime),
                "Maior primeiro" => encontrados.OrderByDescending(i => i is FileInfo f ? f.Length : 0),
                _ => encontrados.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            };

            int max = Inteiro(no, ctx, "maxItens", 0);
            var lista = encontrados.ToList();
            if (max > 0) lista = lista.Take(max).ToList();

            bool soNome = no.Texto("retorno", "Caminho completo").Equals("Somente o nome", StringComparison.OrdinalIgnoreCase);
            var valores = lista.Select(i => soNome ? i.Name : i.FullName).ToList();

            string variavel = VisaoExecutor.NomeVar(no.Texto("variavel"));
            if (variavel.Length == 0) throw new InvalidOperationException("Informe a variável de destino.");
            ctx.Variaveis[variavel] = string.Join("\n", valores);
            ctx.Variaveis[variavel + ".total"] = valores.Count.ToString();
            ctx.Log($"  📂 {valores.Count} item(ns) em {pasta} → {{{{{variavel}}}}}");
        }

        private static async Task AguardarAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string caminho = Caminho(no, ctx, "caminho", "Informe o arquivo.");
            bool sumir = no.Texto("condicao", "Aparecer").Equals("Sumir", StringComparison.OrdinalIgnoreCase);
            bool estavel = no.Bool("estavel");
            int timeout = Inteiro(no, ctx, "timeoutMs", 30000);
            var limite = DateTime.Now.AddMilliseconds(timeout);

            string? achado = null;
            bool ok = false;
            while (true)
            {
                var itens = Expandir(caminho).Where(p => !EhTemporario(p)).ToList();
                if (sumir) ok = itens.Count == 0;
                else if (itens.Count > 0)
                {
                    achado = itens.OrderByDescending(File.GetLastWriteTime).First();
                    ok = !estavel || await EstaEstavelAsync(achado, ct);
                }
                if (ok || DateTime.Now >= limite) break;
                await Task.Delay(500, ct);
            }

            GravarValor(no, ctx, "encontradoVar", ok ? "True" : "False");
            if (!sumir) GravarValor(no, ctx, "variavel", ok ? achado ?? "" : "");

            if (!ok)
            {
                string msg = sumir ? $"O arquivo não sumiu a tempo: {caminho}" : $"O arquivo não apareceu a tempo: {caminho}";
                if (no.Bool("erroSeExpirar")) throw new TimeoutException(msg);
                ctx.Log("  ⚠ " + msg);
                return;
            }
            ctx.Log(sumir ? $"  ✓ Sumiu: {caminho}" : $"  ✓ Apareceu: {achado}");
        }

        private static async Task GravarTxtAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string arquivo = Caminho(no, ctx, "arquivo", "Informe o arquivo.");
            string texto = ctx.Resolver(no.Texto("texto"));
            bool acrescentar = no.Texto("modo", "Sobrescrever").Equals("Acrescentar", StringComparison.OrdinalIgnoreCase);
            if (no.Bool("quebraFinal") && !texto.EndsWith('\n')) texto += Environment.NewLine;

            string? pasta = Path.GetDirectoryName(arquivo);
            if (!string.IsNullOrEmpty(pasta) && !Directory.Exists(pasta))
            {
                if (!no.Bool("criarPasta")) throw new DirectoryNotFoundException($"Pasta não existe: {pasta}");
                Directory.CreateDirectory(pasta);
            }

            bool existia = File.Exists(arquivo) && new FileInfo(arquivo).Length > 0;
            var enc = Codificacao(no.Texto("codificacao", "UTF-8"));
            byte[] corpo = enc.GetBytes(texto);
            byte[] bom = acrescentar && existia ? Array.Empty<byte>() : enc.GetPreamble();

            using var fs = new FileStream(arquivo, acrescentar ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
            if (bom.Length > 0) await fs.WriteAsync(bom, ct);
            await fs.WriteAsync(corpo, ct);

            ctx.Log($"  ✎ {(acrescentar ? "Acrescentado" : "Gravado")}: {Path.GetFileName(arquivo)} ({texto.Length} caractere(s))");
        }

        private static string Caminho(NoFluxo no, ContextoExecucao ctx, string prop, string erro)
        {
            string c = Environment.ExpandEnvironmentVariables(ctx.Resolver(no.Texto(prop)).Trim().Trim('"'));
            if (c.Length == 0) throw new InvalidOperationException(erro);
            return c;
        }

        private static List<string> Expandir(string caminho)
        {
            string nome = Path.GetFileName(caminho);
            if (nome.IndexOfAny(new[] { '*', '?' }) >= 0)
            {
                string pasta = Path.GetDirectoryName(caminho) is { Length: > 0 } p ? p : Directory.GetCurrentDirectory();
                if (!Directory.Exists(pasta)) return new List<string>();
                return Directory.EnumerateFileSystemEntries(pasta, nome).ToList();
            }
            return File.Exists(caminho) || Directory.Exists(caminho) ? new List<string> { caminho } : new List<string>();
        }

        private static void CopiarPasta(string origem, string destino, bool sobrescrever, CancellationToken ct)
        {
            Directory.CreateDirectory(destino);
            foreach (var arq in Directory.EnumerateFiles(origem))
            {
                ct.ThrowIfCancellationRequested();
                File.Copy(arq, Path.Combine(destino, Path.GetFileName(arq)), sobrescrever);
            }
            foreach (var sub in Directory.EnumerateDirectories(origem))
                CopiarPasta(sub, Path.Combine(destino, Path.GetFileName(sub)), sobrescrever, ct);
        }

        private static async Task<bool> EstaEstavelAsync(string arquivo, CancellationToken ct)
        {
            try
            {
                long antes = new FileInfo(arquivo).Length;
                await Task.Delay(1000, ct);
                long depois = new FileInfo(arquivo).Length;
                if (antes != depois) return false;
                using var _ = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.None);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static bool EhTemporario(string caminho) =>
            Temporarios.Any(e => caminho.EndsWith(e, StringComparison.OrdinalIgnoreCase));

        private static bool TerminaComBarra(string c) => c.EndsWith('\\') || c.EndsWith('/');

        private static bool MesmoVolume(string a, string b) =>
            string.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

        private static int Inteiro(NoFluxo no, ContextoExecucao ctx, string prop, int padrao) =>
            int.TryParse(ctx.Resolver(no.Texto(prop)).Trim(), out int v) ? v : padrao;

        private static void GravarValor(NoFluxo no, ContextoExecucao ctx, string prop, string valor)
        {
            string nome = VisaoExecutor.NomeVar(no.Texto(prop));
            if (nome.Length > 0) ctx.Variaveis[nome] = valor;
        }

        private static void GravarLista(NoFluxo no, ContextoExecucao ctx, string prop, List<string> valores)
        {
            string nome = VisaoExecutor.NomeVar(no.Texto(prop));
            if (nome.Length == 0) return;
            ctx.Variaveis[nome] = string.Join("\n", valores);
            ctx.Variaveis[nome + ".total"] = valores.Count.ToString();
        }

        private static Encoding Codificacao(string nome)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return (nome ?? "").Trim() switch
            {
                "UTF-8 com BOM" => new UTF8Encoding(true),
                "Windows-1252" => Encoding.GetEncoding(1252),
                "UTF-16" => new UnicodeEncoding(false, true),
                _ => new UTF8Encoding(false)
            };
        }
    }
}