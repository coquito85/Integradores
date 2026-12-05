using ExecutorService.Acoes;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ExecutorService.Executores
{
    /// <summary>
    /// Executores da Automacao de TI (chaves ti.*): PowerShell, BAT, Servico do Windows e Robocopy.
    /// Mesmo contrato dos demais executores: le as propriedades do NoFluxo (as do AcoesTI.xml), resolve {{variaveis}},
    /// escreve no log do fluxo e devolve resultados em variaveis. Qualquer excecao vira falha do card
    /// (a politica "Em caso de erro" Stop/Continue/Retry e aplicada pelo FluxoController).
    /// </summary>
    public sealed class TIExecutor : IExecutorAcao
    {
        public IEnumerable<string> Chaves { get; } = new[]
        {
            "ti.powershell", "ti.bat", "ti.servico", "ti.robocopy"
        };

        public Task ExecutarAsync(string chave, NoFluxo no, ContextoExecucao ctx, CancellationToken ct) =>
            chave.ToLowerInvariant() switch
            {
                "ti.powershell" => PowerShellAsync(no, ctx, ct),
                "ti.bat" => BatAsync(no, ctx, ct),
                "ti.servico" => ServicoAsync(no, ctx, ct),
                "ti.robocopy" => RobocopyAsync(no, ctx, ct),
                _ => throw new NotSupportedException($"Executor '{chave}' não reconhecido.")
            };

        // ── utilidades ──────────────────────────────────────────────────────
        private static string T(NoFluxo no, ContextoExecucao ctx, string chave) => ctx.Resolver(no.Texto(chave)).Trim();
        private static int Timeout(NoFluxo no, int padrao) => Math.Clamp(no.Int("timeoutS", padrao), 1, 86400);

        private static void GuardarVar(NoFluxo no, ContextoExecucao ctx, string chave, string valor)
        {
            string nome = no.Texto(chave).Trim();
            if (nome.Length > 0) ctx.Variaveis[nome] = valor;
        }

        private static void Concluir(NoFluxo no, ContextoExecucao ctx, ProcessoTI.Resultado r, string rotulo)
        {
            GuardarVar(no, ctx, "saidaVar", r.Saida);
            GuardarVar(no, ctx, "codigoVar", r.Codigo.ToString(CultureInfo.InvariantCulture));
            ctx.Log($"  ↩ Código de saída: {r.Codigo}");
            if (r.Codigo != 0 && no.Bool("falharCodigo", true) && !CodigoAceito(no, r.Codigo))
                throw new Exception($"{rotulo} terminou com código {r.Codigo}.");
        }

        /// <summary>"Códigos de saída aceitos" (ex.: "0, 3010"): lista separada por virgula, ponto e virgula ou espaco. O 0 sempre vale.</summary>
        private static bool CodigoAceito(NoFluxo no, int codigo) =>
            no.Texto("codigosOk").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              .Any(c => int.TryParse(c, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v == codigo);

        private static string? AcharNoPath(string exe)
        {
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try { string c = Path.Combine(dir.Trim(), exe); if (File.Exists(c)) return c; } catch { }
            }
            return null;
        }

        private static string PastaDeTrabalho(string pasta, string arquivo)
        {
            if (pasta.Length == 0 && arquivo.Length > 0) pasta = Path.GetDirectoryName(Path.GetFullPath(arquivo)) ?? "";
            if (pasta.Length > 0 && !Directory.Exists(pasta)) throw new DirectoryNotFoundException($"Pasta de trabalho não encontrada: {pasta}");
            return pasta;
        }

        private static string ArquivoExistente(string arquivo)
        {
            if (arquivo.Length > 0 && !File.Exists(arquivo)) throw new FileNotFoundException($"Arquivo não encontrado: {arquivo}");
            return arquivo;
        }

        // ── PowerShell ──────────────────────────────────────────────────────
        private static async Task PowerShellAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string arquivo = ArquivoExistente(T(no, ctx, "arquivo"));
            string comando = ctx.Resolver(no.Texto("comando"));
            if (arquivo.Length == 0 && string.IsNullOrWhiteSpace(comando))
                throw new Exception("Informe o arquivo .ps1 ou o comando inline.");

            string corpo = arquivo.Length > 0
                ? $"& '{Path.GetFullPath(arquivo).Replace("'", "''")}' {T(no, ctx, "argumentos")}"
                : comando;

            // Script temporario (UTF-8 com BOM): evita o limite de tamanho da linha de comando e problemas de aspas.
            // Erros viram terminantes e o codigo de saida do script (exit N) vira o do processo.
            string script =
                "$ErrorActionPreference = 'Stop'\r\n[Console]::OutputEncoding = [System.Text.Encoding]::UTF8\r\n" +
                corpo + "\r\nif ($LASTEXITCODE -is [int] -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }\r\n";

            string temp = Path.Combine(Path.GetTempPath(), $"orion-{Guid.NewGuid():N}.ps1");
            await File.WriteAllTextAsync(temp, script, new UTF8Encoding(true), ct);
            try
            {
                string exe = AcharNoPath("pwsh.exe") ?? "powershell.exe";
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = PastaDeTrabalho(T(no, ctx, "pasta"), arquivo) };
                foreach (var a in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", temp })
                    psi.ArgumentList.Add(a);

                ctx.Log($"  ⚙ {Path.GetFileName(exe)} {(arquivo.Length > 0 ? Path.GetFileName(arquivo) : "(comando inline)")}");
                Concluir(no, ctx, await ProcessoTI.RodarAsync(psi, null, Timeout(no, 300), ctx, ct), "PowerShell");
            }
            finally { try { File.Delete(temp); } catch { } }
        }

        // ── BAT / CMD ───────────────────────────────────────────────────────
        private static async Task BatAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string arquivo = ArquivoExistente(T(no, ctx, "arquivo"));
            string comando = ctx.Resolver(no.Texto("comando"));
            if (arquivo.Length == 0 && string.IsNullOrWhiteSpace(comando))
                throw new Exception("Informe o arquivo .bat/.cmd ou os comandos inline.");

            string? temp = null;
            try
            {
                string alvo = arquivo;
                if (arquivo.Length == 0)
                {
                    temp = Path.Combine(Path.GetTempPath(), $"orion-{Guid.NewGuid():N}.cmd");
                    await File.WriteAllTextAsync(temp, "@echo off\r\n" + comando.Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n", new UTF8Encoding(false), ct);
                    alvo = temp;
                }

                // chcp 65001: a saida volta em UTF-8 (acentos corretos no log)
                var psi = new ProcessStartInfo("cmd.exe")
                {
                    Arguments = $"/d /s /c \"chcp 65001>nul & call \"{Path.GetFullPath(alvo)}\" {T(no, ctx, "argumentos")}\"",
                    WorkingDirectory = PastaDeTrabalho(T(no, ctx, "pasta"), arquivo)
                };
                ctx.Log($"  ⚙ cmd.exe {(arquivo.Length > 0 ? Path.GetFileName(arquivo) : "(comandos inline)")}");
                Concluir(no, ctx, await ProcessoTI.RodarAsync(psi, null, Timeout(no, 300), ctx, ct), "BAT");
            }
            finally { if (temp != null) try { File.Delete(temp); } catch { } }
        }

        // ── Robocopy (copiar / espelhar / mover arquivos e pastas) ─────────────────────
        private static async Task RobocopyAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string origemInformada = T(no, ctx, "origem");
            string destino = CaminhoRobocopy(T(no, ctx, "destino"));
            if (origemInformada.Length == 0 || destino.Length == 0) throw new Exception("Informe a origem e a pasta de destino.");

            // a origem pode ser um ARQUIVO: o robocopy so trabalha com pastas, entao separa "pasta" + "nome do arquivo"
            string? arquivoUnico = null;
            string origem;
            if (File.Exists(origemInformada))
            {
                arquivoUnico = Path.GetFileName(origemInformada);
                origem = CaminhoRobocopy(Path.GetDirectoryName(Path.GetFullPath(origemInformada)) ?? "");
            }
            else origem = CaminhoRobocopy(origemInformada);
            if (!Directory.Exists(origem)) throw new FileNotFoundException($"Origem não encontrada (pasta ou arquivo): {origemInformada}");

            string modo = T(no, ctx, "modo");
            if (modo.Length == 0) modo = "Copiar";
            if (arquivoUnico != null && modo.Equals("Espelhar", StringComparison.OrdinalIgnoreCase))
                throw new Exception("O modo Espelhar só vale para pastas (com um arquivo de origem apagaria o resto do destino). Use Copiar ou Mover.");
            bool subpastas = no.Bool("subpastas", true) && arquivoUnico == null;

            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "robocopy.exe"));
            psi.ArgumentList.Add(origem);
            psi.ArgumentList.Add(destino);

            var arquivos = arquivoUnico != null ? new List<string> { arquivoUnico } : SepararTexto(T(no, ctx, "arquivos"));
            if (arquivos.Count == 0) arquivos.Add("*.*");
            foreach (var a in arquivos) psi.ArgumentList.Add(SemOpcao(a, "Arquivos"));

            switch (modo.ToLowerInvariant())
            {
                case "copiar": if (subpastas) psi.ArgumentList.Add("/E"); break;
                case "mover": if (subpastas) psi.ArgumentList.Add("/E"); psi.ArgumentList.Add("/MOVE"); break;
                case "espelhar":
                    // /MIR APAGA do destino o que nao existe na origem: nunca num destino que seja a raiz de um disco
                    if (Path.GetPathRoot(Path.GetFullPath(destino))?.TrimEnd('\\', '/').Equals(Path.GetFullPath(destino).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) == true)
                        throw new Exception("Por segurança, o modo Espelhar não pode ter como destino a raiz de um disco.");
                    psi.ArgumentList.Add("/MIR");
                    break;
                default: throw new Exception($"Modo '{modo}' inválido (Copiar, Espelhar ou Mover).");
            }

            var xd = SepararTexto(T(no, ctx, "excluirPastas"));
            if (xd.Count > 0) { psi.ArgumentList.Add("/XD"); foreach (var p in xd) psi.ArgumentList.Add(SemOpcao(p, "Excluir pastas")); }
            var xf = SepararTexto(T(no, ctx, "excluirArquivos"));
            if (xf.Count > 0) { psi.ArgumentList.Add("/XF"); foreach (var p in xf) psi.ArgumentList.Add(SemOpcao(p, "Excluir arquivos")); }

            psi.ArgumentList.Add($"/R:{Math.Clamp(no.Int("tentativas", 2), 0, 100)}");
            psi.ArgumentList.Add($"/W:{Math.Clamp(no.Int("esperaS", 5), 0, 3600)}");
            psi.ArgumentList.Add($"/MT:{Math.Clamp(no.Int("threads", 8), 1, 128)}");
            foreach (var f in new[] { "/XJ", "/NP", "/NDL", "/NJH" }) psi.ArgumentList.Add(f);   // sem juncoes, sem % de progresso, sem lista de pastas, sem cabecalho
            bool simular = no.Bool("simular", false);
            if (simular) psi.ArgumentList.Add("/L");

            ctx.Log($"  ⚙ robocopy [{modo}{(simular ? ", simulação" : "")}] {origem} → {destino}");

            // o robocopy escreve na pagina de codigo OEM do console (nao UTF-8): decodifica assim para os acentos dos nomes
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
            var r = await ProcessoTI.RodarAsync(psi, null, Timeout(no, 3600), ctx, ct, codificacao: oem);

            GuardarVar(no, ctx, "saidaVar", r.Saida);
            GuardarVar(no, ctx, "codigoVar", r.Codigo.ToString(CultureInfo.InvariantCulture));
            ctx.Log($"  ↩ Código {r.Codigo}: {DescreverRobocopy(r.Codigo)}");
            // robocopy: 0-7 = sucesso (bits de informacao); 8 ou mais = falha
            if (r.Codigo >= 16) throw new Exception("Robocopy: erro grave, nada foi copiado. Confira origem, destino e permissões.");
            if (r.Codigo >= 8) throw new Exception($"Robocopy: alguns arquivos não foram copiados (código {r.Codigo}). Veja o registro de execução.");
        }

        /// <summary>O robocopy mistura o argumento de caminho com aspas e barra final (\" vira aspas): tira a barra final (raiz "C:\" vira "C:\.").</summary>
        private static string CaminhoRobocopy(string c)
        {
            c = c.Trim();
            if (c.StartsWith('-') || c.StartsWith('/') && !c.StartsWith("//")) throw new Exception($"Caminho inválido: {c}");
            string t = c.TrimEnd('\\', '/');
            return t.Length == 2 && t[1] == ':' ? t + "\\." : t;
        }

        /// <summary>Um valor vindo de variavel nao pode virar opcao do robocopy (ex.: /PURGE).</summary>
        private static string SemOpcao(string v, string campo) =>
            v.StartsWith('/') || v.StartsWith('-') ? throw new Exception($"'{campo}': '{v}' não pode começar com / ou -.") : v;

        /// <summary>Separa por espacos ou ponto e virgula, respeitando "aspas duplas".</summary>
        private static List<string> SepararTexto(string s)
        {
            var r = new List<string>();
            foreach (Match m in Regex.Matches(s, "\"([^\"]*)\"|([^\\s;]+)"))
                r.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
            return r;
        }

        private static string DescreverRobocopy(int c)
        {
            if (c == 0) return "nada a copiar (origem e destino já iguais)";
            var p = new List<string>();
            if ((c & 1) != 0) p.Add("arquivos copiados");
            if ((c & 2) != 0) p.Add("há arquivos extras no destino");
            if ((c & 4) != 0) p.Add("diferenças detectadas");
            if ((c & 8) != 0) p.Add("falha em alguns arquivos");
            if ((c & 16) != 0) p.Add("erro grave");
            return string.Join("; ", p);
        }

        // ── Servico do Windows (sc.exe) ─────────────────────────────────────
        // Usa o sc.exe do Windows (sem pacote extra): funciona local e em outro computador (sc \\host). Precisa de administrador.
        private static readonly Regex EstadoSc = new(
            @"^\s*\S+\s*:\s*\d+\s+(STOPPED|START_PENDING|STOP_PENDING|RUNNING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\b",
            RegexOptions.Multiline | RegexOptions.Compiled);

        private static async Task ServicoAsync(NoFluxo no, ContextoExecucao ctx, CancellationToken ct)
        {
            string servico = T(no, ctx, "servico"), maquina = T(no, ctx, "maquina"), op = T(no, ctx, "operacao");
            if (op.Length == 0) op = "Reiniciar";
            if (servico.Length == 0) throw new Exception("Informe o nome do serviço.");
            if (servico.StartsWith('-') || servico.StartsWith('/') || servico.StartsWith('\\'))
                throw new Exception("Nome de serviço inválido (use o nome curto do serviço, como Spooler).");
            if (maquina.Length > 0 && !Regex.IsMatch(maquina, @"^[A-Za-z0-9._-]+$"))
                throw new Exception("Nome do computador inválido.");

            var prazo = DateTime.UtcNow.AddSeconds(Timeout(no, 60));
            string onde = maquina.Length > 0 ? $" em {maquina}" : "";

            string estado = await EstadoServicoAsync(servico, maquina, ctx, ct);
            ctx.Log($"  ⚙ Serviço '{servico}'{onde}: {estado}");

            switch (op.ToLowerInvariant())
            {
                case "status":
                    break;
                case "parar":
                    if (estado != "STOPPED") await MudarServicoAsync("stop", "STOPPED", servico, maquina, prazo, ctx, ct);
                    break;
                case "iniciar":
                    if (estado != "RUNNING") await MudarServicoAsync("start", "RUNNING", servico, maquina, prazo, ctx, ct);
                    break;
                case "reiniciar":
                    if (estado != "STOPPED") await MudarServicoAsync("stop", "STOPPED", servico, maquina, prazo, ctx, ct);
                    await MudarServicoAsync("start", "RUNNING", servico, maquina, prazo, ctx, ct);
                    break;
                default:
                    throw new Exception($"Operação '{op}' inválida (Reiniciar, Iniciar, Parar ou Status).");
            }

            estado = await EstadoServicoAsync(servico, maquina, ctx, ct);
            GuardarVar(no, ctx, "estadoVar", estado);
            ctx.Log($"  ↩ Serviço '{servico}'{onde}: {estado}");
        }

        /// <summary>Envia stop/start e espera o servico chegar ao estado final (ou o tempo limite do card).</summary>
        private static async Task MudarServicoAsync(string verbo, string estadoFinal, string servico, string maquina, DateTime prazo, ContextoExecucao ctx, CancellationToken ct)
        {
            ctx.Log(verbo == "stop" ? "  ■ Parando o serviço…" : "  ▶ Iniciando o serviço…");
            var r = await RodarScAsync(maquina, new[] { verbo, servico }, ctx, ct);
            // 1062 = ja estava parado · 1056 = ja estava em execucao: o objetivo ja foi atingido
            if (r.Codigo != 0 && r.Codigo != 1062 && r.Codigo != 1056) throw new Exception(MensagemSc(r, servico));

            while (true)
            {
                string e = await EstadoServicoAsync(servico, maquina, ctx, ct);
                if (e == estadoFinal) return;
                if (DateTime.UtcNow >= prazo)
                    throw new TimeoutException($"Tempo limite excedido: o serviço '{servico}' continua em {e} (esperado: {estadoFinal}).");
                await Task.Delay(1000, ct);
            }
        }

        private static async Task<string> EstadoServicoAsync(string servico, string maquina, ContextoExecucao ctx, CancellationToken ct)
        {
            var r = await RodarScAsync(maquina, new[] { "query", servico }, ctx, ct);
            if (r.Codigo != 0) throw new Exception(MensagemSc(r, servico));
            var m = EstadoSc.Match(r.Saida);   // o numero e o nome do estado nao mudam com o idioma do Windows
            if (!m.Success) throw new Exception($"Não foi possível ler o estado do serviço '{servico}'.");
            return m.Groups[1].Value.ToUpperInvariant();
        }

        private static Task<ProcessoTI.Resultado> RodarScAsync(string maquina, string[] args, ContextoExecucao ctx, CancellationToken ct)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"));
            if (maquina.Length > 0) psi.ArgumentList.Add(@"\\" + maquina);
            foreach (var a in args) psi.ArgumentList.Add(a);
            return ProcessoTI.RodarAsync(psi, null, 30, ctx, ct, silencioso: true);
        }

        private static string MensagemSc(ProcessoTI.Resultado r, string servico) => r.Codigo switch
        {
            5 => "Acesso negado. Execute o Orion como administrador (ou use uma conta com permissão sobre o serviço).",
            1060 => $"O serviço '{servico}' não existe. Use o nome curto do serviço (services.msc → Propriedades).",
            1052 => $"O serviço '{servico}' não aceita essa operação (ex.: não pode ser parado).",
            1053 => $"O serviço '{servico}' não respondeu a tempo ao pedido.",
            1722 or 53 => "Computador remoto inacessível (RPC/rede/firewall).",
            _ => $"sc.exe terminou com código {r.Codigo}: {r.Saida}".Trim()
        };

    }

    /// <summary>Roda um processo sem janela: transmite a saida para o log do fluxo, respeita tempo limite e cancelamento (mata a arvore de processos).</summary>
    internal static class ProcessoTI
    {
        public sealed record Resultado(int Codigo, string Saida);

        public static async Task<Resultado> RodarAsync(ProcessStartInfo psi, string? entrada, int timeoutS, ContextoExecucao ctx, CancellationToken ct, bool silencioso = false, Encoding? codificacao = null)
        {
            var utf8 = new UTF8Encoding(false);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = psi.StandardErrorEncoding = codificacao ?? utf8;
            psi.RedirectStandardInput = entrada != null;
            if (entrada != null) psi.StandardInputEncoding = utf8;

            var saida = new StringBuilder();
            var trava = new object();
            using var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, e) => { if (e.Data == null) return; lock (trava) saida.AppendLine(e.Data); if (!silencioso) ctx.Log("  │ " + e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null && !silencioso) ctx.Log("  ⚠ " + e.Data); };

            try { p.Start(); }
            catch (Win32Exception ex) { throw new Exception($"Não foi possível iniciar '{psi.FileName}': {ex.Message}"); }

            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            if (entrada != null)
            {
                try { await p.StandardInput.WriteAsync(entrada.AsMemory(), ct); p.StandardInput.Close(); }
                catch (IOException) { /* o processo terminou antes de ler tudo: o codigo de saida explica */ }
            }

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(timeoutS));
            try { await p.WaitForExitAsync(limite.Token); }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                if (ct.IsCancellationRequested) throw;
                throw new TimeoutException($"Tempo limite de {timeoutS}s excedido; o processo foi encerrado.");
            }

            p.WaitForExit();   // garante que a leitura assincrona da saida terminou
            string texto;
            lock (trava) texto = saida.ToString().TrimEnd();
            return new Resultado(p.ExitCode, texto);
        }
    }
}