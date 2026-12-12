using System.Diagnostics;
using System.Globalization;
using ReferenciaStandard.Entidades;
using ReferenciaStandard.Helpers;
using ReferenciaFactory.Classes;
using ReferenciaFactory.Layouts;

namespace ReferenciaFactory.Gerador
{
    public sealed class GeneratorEngine
    {
        private readonly LayoutCatalog _layouts;
        private readonly ProfileStore _profiles;

        public GeneratorEngine(LayoutCatalog layouts, ProfileStore profiles)
        {
            _layouts = layouts;
            _profiles = profiles;
        }

        private sealed record Prepared(LayoutDefinition Layout, BuiltQuery Query, List<string> Warnings);

        private static async Task<Prepared> PrepareAsync(DatabaseConnection s, LayoutDefinition layout, GenerateRequest req,
            int? previewLimit, CancellationToken ct)
        {
            if (layout.ErrorCount > 0)
                throw new GeneratorException($"O layout '{layout.Id}' tem {layout.ErrorCount} erro(s) de validacao. Corrija o XML na tela Layouts antes de gerar.");

            var warnings = new List<string>();
            var table = string.IsNullOrWhiteSpace(req.Table) ? layout.TableName : req.Table!.Trim();

            SchemaMap? map = null;
            try
            {
                map = await s.ResolveAsync(table, layout.Columns.Select(c => c.Name), ct).ConfigureAwait(false);

                if (map is null) warnings.Add("Catalogo vazio: usando os nomes do layout sem conferir a tabela.");
                else if (map.Columns is null) warnings.Add("Colunas da tabela nao puderam ser lidas: usando os nomes do layout.");
            }
            catch (GeneratorException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                warnings.Add($"Nao foi possivel ler o catalogo do banco ({ex.Message}). Usando os nomes do layout.");
            }

            var query = QueryBuilder.Build(layout, s.Dialect, req, map, previewLimit);
            return new Prepared(layout, query, warnings);
        }

        private static Dictionary<string, object?> ToRow(BuiltQuery q, object?[] values)
        {
            var row = new Dictionary<string, object?>(q.Columns.Count, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < q.Columns.Count && i < values.Length; i++)
                row[q.Columns[i].Name] = values[i] is DBNull ? null : values[i];
            return row;
        }

        // ------------------------------------------------------------------ "marcar como gerados e nao repetir"
        /// <summary>Coluna-chave quando o pos-geracao e "mark"; null quando o recurso nao esta ligado.</summary>
        private static string? ColunaChaveMarcacao(GenerateRequest req)
        {
            var a = req.After;
            if (a is null || !string.Equals(a.Source, "mark", StringComparison.OrdinalIgnoreCase)) return null;
            if (string.IsNullOrWhiteSpace(a.Key))
                throw new GeneratorException("Escolha a coluna que identifica o registro (secao 'Depois de gerar').");
            return a.Key.Trim();
        }

        /// <summary>Valor da chave da linha como texto estavel. Null/vazio = linha sem chave (nunca e ignorada nem marcada).</summary>
        private static string? ChaveDaLinha(Dictionary<string, object?> row, string coluna)
        {
            if (!row.TryGetValue(coluna, out var v))
                throw new GeneratorException($"A coluna '{coluna}' nao faz parte do layout; escolha outra em 'Depois de gerar'.");
            if (v is null) return null;
            var s = Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        private static string FileBase(GenerateRequest req, LayoutDefinition layout)
        {
            var now = DateTime.Now;
            var name = string.IsNullOrWhiteSpace(req.FileName) ? "{layout}_{date}_{time}" : req.FileName.Trim();
            name = name.Replace("{layout}", layout.Id, StringComparison.OrdinalIgnoreCase)
                       .Replace("{date}", now.ToString("yyyyMMdd"), StringComparison.OrdinalIgnoreCase)
                       .Replace("{time}", now.ToString("HHmmss"), StringComparison.OrdinalIgnoreCase);
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) name = name[..^5];
            var invalid = Path.GetInvalidFileNameChars();
            return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
        }

        /// <param name="ignorar">Chaves ja geradas (modo "marcar"); essas linhas ficam fora da previa.</param>
        public async Task<PreviewResult> PreviewAsync(GenerateRequest req, int? rows, CancellationToken ct,
            ISet<string>? ignorar = null)
        {
            var layout = _layouts.Get(req.LayoutId);
            var profile = _profiles.GetDecrypted(req.ProfileId);
            var chave = ColunaChaveMarcacao(req);
            ignorar ??= new HashSet<string>(StringComparer.Ordinal);
            using var s = await DatabaseConnection.OpenAsync(profile, ct).ConfigureAwait(false);

            var prep = await PrepareAsync(s, layout, req, rows, ct).ConfigureAwait(false);
            var result = new PreviewResult
            {
                Sql = prep.Query.Sql,
                Parameters = prep.Query.Params.Select(p => $"{p.Name} = {p.Value}").ToList(),
                Columns = layout.Columns.Select(c => c.Name).ToList(),
                Warnings = prep.Warnings
            };

            try { result.TotalRows = await s.ScalarLongAsync(prep.Query.CountSql, prep.Query.Params, ct).ConfigureAwait(false); }
            catch (Exception ex) when (ex is not OperationCanceledException) { result.Warnings.Add("Nao foi possivel contar os registros: " + ex.Message); }

            var sink = new JsonSink(layout.RootField!.Name, toFiles: false, null, "preview", 0);
            var stats = new MapStats();
            var options = new MapOptions { EmptyArrayAsNull = req.EmptyArrayAsNull };
            long n = 0, ocultos = 0;
            try
            {
                await foreach (var values in s.QueryAsync(prep.Query.Sql, prep.Query.Params, ct).ConfigureAwait(false))
                {
                    var row = ToRow(prep.Query, values);
                    if (chave is not null)
                    {
                        var k = ChaveDaLinha(row, chave);
                        if (k is not null && ignorar.Contains(k)) { ocultos++; continue; }
                    }
                    n++;
                    result.Rows.Add(layout.Columns.Select(c => ValueConverter.Display(c.Type, row[c.Name], c.Format)).ToList());
                    sink.Write(JsonHelper.MapRow(layout, row, options, stats, n, ValueConverter.ToJson));
                }
                sink.Complete();
                result.Json = sink.VirtualJson ?? "";
            }
            catch { sink.Abort(); throw; }
            finally { sink.Dispose(); }

            if (chave is not null)
            {
                result.TotalRows = n; // o contador do banco inclui os ja gerados
                if (ocultos > 0) result.Warnings.Add($"{ocultos:N0} registro(s) ja gerado(s) foram ocultados (modo \"marcar como gerados\").");
            }

            result.Warnings.AddRange(stats.Issues);
            return result;
        }

        /// <param name="ignorar">Chaves ja geradas: essas linhas sao puladas.</param>
        /// <param name="novasChaves">Recebe as chaves das linhas gravadas nesta execucao (o chamador so as persiste se der certo).</param>
        public async Task<GenerateResult> RunAsync(GenerateRequest req, IProgress<LogEntry> log, CancellationToken ct,
            ISet<string>? ignorar = null, List<string>? novasChaves = null)
        {
            var sw = Stopwatch.StartNew();
            var result = new GenerateResult();
            JsonSink? sink = null;

            try
            {
                var toFiles = !string.Equals(req.Mode, "virtual", StringComparison.OrdinalIgnoreCase);
                if (toFiles && string.IsNullOrWhiteSpace(req.OutputFolder))
                    throw new GeneratorException("Escolha a pasta de destino dos arquivos (ou use o modo Virtual).");

                var chave = ColunaChaveMarcacao(req);
                ignorar ??= new HashSet<string>(StringComparer.Ordinal);

                var layout = _layouts.Get(req.LayoutId);
                var profile = _profiles.GetDecrypted(req.ProfileId);

                log.Report(LogEntry.Info($"Layout: {layout.Name} ({layout.Id})"));
                log.Report(LogEntry.Info($"Conectando em {profile.Name} ({ProviderCatalog.Get(profile.ProviderKey).DisplayName})..."));
                using var s = await DatabaseConnection.OpenAsync(profile, ct).ConfigureAwait(false);
                log.Report(LogEntry.Ok("Conectado."));

                log.Report(LogEntry.Info("Conferindo tabela e colunas do layout no banco..."));
                var prep = await PrepareAsync(s, layout, req, null, ct).ConfigureAwait(false);
                foreach (var w in prep.Warnings) log.Report(LogEntry.Warn(w));
                log.Report(LogEntry.Info("SQL: " + prep.Query.Sql));

                long total = 0;
                try { total = await s.ScalarLongAsync(prep.Query.CountSql, prep.Query.Params, ct).ConfigureAwait(false); }
                catch (Exception ex) when (ex is not OperationCanceledException) { log.Report(LogEntry.Warn("Contagem indisponivel: " + ex.Message)); }
                log.Report(LogEntry.Info(total > 0 ? $"{total:N0} registro(s) a processar." : "Processando..."));
                if (chave is not null)
                    log.Report(LogEntry.Info($"Modo \"marcar como gerados\": {ignorar.Count:N0} registro(s) ja gerado(s) serao ignorados (chave: {chave})."));

                sink = new JsonSink(layout.RootField!.Name, toFiles, req.OutputFolder, FileBase(req, layout), req.MaxPerFile);
                var stats = new MapStats();
                var options = new MapOptions { EmptyArrayAsNull = req.EmptyArrayAsNull };

                long n = 0, lidos = 0, pulados = 0;
                var lastReport = Stopwatch.StartNew();
                await foreach (var values in s.QueryAsync(prep.Query.Sql, prep.Query.Params, ct).ConfigureAwait(false))
                {
                    lidos++;
                    var row = ToRow(prep.Query, values);

                    if (chave is not null)
                    {
                        var k = ChaveDaLinha(row, chave);
                        if (k is not null)
                        {
                            if (ignorar.Contains(k)) { pulados++; goto progresso; }
                            novasChaves?.Add(k);
                        }
                    }

                    n++;
                    sink.Write(JsonHelper.MapRow(layout, row, options, stats, n, ValueConverter.ToJson));

                progresso:
                    if (lastReport.ElapsedMilliseconds >= 400)
                    {
                        lastReport.Restart();
                        int? pct = total > 0 ? (int)Math.Min(99, lidos * 100 / total) : null;
                        log.Report(LogEntry.Info($"{n:N0} registro(s) gravado(s)...", pct));
                    }
                }

                if (pulados > 0) log.Report(LogEntry.Info($"{pulados:N0} registro(s) ja gerado(s) foram ignorados."));

                sink.Complete();
                result.Rows = sink.TotalRows;
                result.Files = sink.Files.ToList();
                result.Json = sink.VirtualJson;
                result.EmptyByColumn = stats.EmptyByColumn;
                result.Issues = stats.Issues;
                result.IssueCount = stats.IssueCount;
                result.Success = true;

                foreach (var f in result.Files)
                    log.Report(LogEntry.Ok($"Arquivo gerado: {f.Path} ({f.Rows:N0} registro(s), {f.Bytes / 1024.0:N1} KB)"));
                if (!toFiles) log.Report(LogEntry.Ok($"JSON virtual gerado ({result.Rows:N0} registro(s))."));
                if (stats.IssueCount > 0) log.Report(LogEntry.Warn($"{stats.IssueCount:N0} valor(es) nao puderam ser convertidos e foram gravados como null. Veja o resumo."));
                log.Report(LogEntry.Ok($"Concluido em {sw.Elapsed.TotalSeconds:N1}s.", 100));
            }
            catch (OperationCanceledException)
            {
                sink?.Abort();
                novasChaves?.Clear();
                result.Cancelled = true;
                result.Error = "Cancelado pelo usuario. Arquivos parciais foram removidos.";
                log.Report(LogEntry.Warn(result.Error));
            }
            catch (GeneratorException ex)
            {
                sink?.Abort();
                novasChaves?.Clear();
                result.Error = ex.Message;
                log.Report(LogEntry.Error(ex.Message));
            }
            catch (Exception ex)
            {
                sink?.Abort();
                novasChaves?.Clear();
                result.Error = "Erro inesperado: " + ex.Message;
                log.Report(LogEntry.Error(result.Error));
            }
            finally
            {
                sink?.Dispose();
                result.ElapsedMs = sw.ElapsedMilliseconds;
            }
            return result;
        }
    }
}