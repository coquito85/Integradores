using ExecutorService.Model;
using OrionAutomator.Ponte;
using System.Globalization;
using System.IO;

namespace OrionAutomator.Servicos
{
    public sealed class ServicoFluxos
    {
        private const string FiltroFluxos = "Fluxos (*.uax;*.json)|*.uax;*.json|Todos (*.*)|*.*";
        private const string FiltroSalvar = "Fluxo Orion (*.uax)|*.uax";

        private static readonly string[] IntencoesAbrir = { "AbrirRecente", "AbrirNoEditor", "AbrirArquivo", "Pip" };
        private readonly ServicoConta _conta;
        private readonly IWin32Window _dono;

        public ServicoFluxos(ServicoConta conta, IWin32Window dono) { _conta = conta; _dono = dono; }

        public List<RecenteUsoDto> Recentes()
        {
            var agendas = AgendamentoStore.Instance.Snapshot();

            return RecentesStore.Ler()
                .Select(p => (Caminho: p, Uso: UsoRecenteStore.ObterDetalhe(p)))
                .OrderByDescending(x => x.Uso.Quando)
                .ThenBy(x => x.Caminho, StringComparer.OrdinalIgnoreCase)
                .Select(x => new RecenteUsoDto(
                    x.Caminho,
                    Path.GetFileNameWithoutExtension(x.Caminho),
                    Path.GetDirectoryName(x.Caminho) ?? "",
                    File.Exists(x.Caminho),
                    Conversor.Agenda(agendas.TryGetValue(x.Caminho, out var s) ? s : null),
                    x.Uso.Quando == DateTime.MinValue ? null : Conversor.Iso(x.Uso.Quando),
                    x.Uso.Registrado))
                .ToList();
        }

        public void Remover(string caminho)
        {
            _conta.Exigir("Remover");
            var lista = RecentesStore.Ler();
            lista.RemoveAll(p => string.Equals(p, caminho, StringComparison.OrdinalIgnoreCase));
            RecentesStore.Gravar(lista);
            UsoRecenteStore.Esquecer(caminho);
        }

        public string? EscolherFluxo()
        {
            _conta.Exigir("AbrirArquivo");
            using var dlg = new OpenFileDialog { Title = "Abrir fluxo", Filter = FiltroFluxos };
            return dlg.ShowDialog(_dono) == DialogResult.OK ? dlg.FileName : null;
        }

        public string? EscolherArquivo(string? titulo, string? filtro)
        {
            using var dlg = new OpenFileDialog
            {
                Title = string.IsNullOrWhiteSpace(titulo) ? "Escolher arquivo" : titulo,
                Filter = FiltroValido(filtro) ? filtro! : "Todos os arquivos (*.*)|*.*"
            };
            return dlg.ShowDialog(_dono) == DialogResult.OK ? dlg.FileName : null;
        }

        private static bool FiltroValido(string? f) =>
            !string.IsNullOrWhiteSpace(f) && f.Split('|').Length % 2 == 0;

        public FluxoDto Abrir(string caminho, string intencao)
        {
            if (!IntencoesAbrir.Contains(intencao)) throw new PonteException("Ação de abertura inválida.");
            _conta.Exigir(intencao);

            if (!File.Exists(caminho)) throw new PonteException("Arquivo não encontrado:\n" + caminho);

            var modelo = ModeloFluxo.Abrir(caminho);
            ImagensEmbutidas.Restaurar(modelo);
            RecentesStore.Adicionar(caminho);
            UsoRecenteStore.Marcar(caminho);
            return Conversor.Fluxo(modelo, caminho);
        }

        public (string Caminho, string Nome)? Salvar(SalvarReq req)
        {
            var modelo = Conversor.Modelo(req.Fluxo);
            string? caminho = req.SalvarComo ? null : req.Caminho;

            if (string.IsNullOrWhiteSpace(caminho))
            {
                using var dlg = new SaveFileDialog
                {
                    Title = "Salvar fluxo",
                    Filter = FiltroSalvar,
                    DefaultExt = "uax",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = SanearNome(modelo.Nome)
                };
                if (!string.IsNullOrWhiteSpace(req.Caminho) && Path.GetDirectoryName(req.Caminho) is { Length: > 0 } pasta && Directory.Exists(pasta))
                    dlg.InitialDirectory = pasta;

                if (dlg.ShowDialog(_dono) != DialogResult.OK) return null;
                caminho = dlg.FileName;
            }

            modelo.Salvar(caminho);
            ImagensEmbutidas.EmbutirNoArquivo(caminho);
            RecentesStore.Adicionar(caminho);
            UsoRecenteStore.Marcar(caminho);
            return (caminho, modelo.Nome);
        }

        private static string SanearNome(string nome)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
            return string.IsNullOrWhiteSpace(nome) ? "Novo fluxo" : nome;
        }

        private static DateTime PadraoInicio()
        {
            var d = DateTime.Now.AddMinutes(5);
            return new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0);
        }

        public object AgendaObter(string caminho)
        {
            var s = AgendamentoStore.Instance.Obter(caminho);
            var padrao = PadraoInicio();

            var ini = s?.DataExecucao ?? padrao;
            var fim = ini.Date + (s?.DataFim ?? ini.AddMinutes(10)).TimeOfDay;

            return new
            {
                ordem = s?.Ordem ?? AgendamentoStore.Instance.ProximaOrdem(),
                data = ini.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                horaIni = ini.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                horaFim = fim.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                agendado = s?.Agendado ?? false,
                historico = Conversor.Agenda(s)
            };
        }

        public void AgendaSalvar(AgendaReq req)
        {
            _conta.Exigir("Agendar");
            if (string.IsNullOrWhiteSpace(req.Caminho)) throw new PonteException("Selecione um fluxo para agendar.");

            var inv = CultureInfo.InvariantCulture;
            string[] formatosHora = { "HH:mm:ss", "HH:mm" };

            if (!DateTime.TryParseExact(req.Data, "yyyy-MM-dd", inv, DateTimeStyles.None, out var data))
                throw new PonteException("Data inválida.");
            if (!DateTime.TryParseExact(req.HoraIni, formatosHora, inv, DateTimeStyles.None, out var hi))
                throw new PonteException("Hora inicial inválida. Use hh:mm:ss.");
            if (!DateTime.TryParseExact(req.HoraFim, formatosHora, inv, DateTimeStyles.None, out var hf))
                throw new PonteException("Hora final inválida. Use hh:mm:ss.");

            var ini = data.Date + hi.TimeOfDay;
            var fim = data.Date + hf.TimeOfDay;

            if (fim <= ini) throw new PonteException("A hora final deve ser maior que a hora inicial.");
            if (req.Agendado && ini < DateTime.Now)
                throw new PonteException("O horário inicial já passou. Escolha um horário futuro.");

            var existente = AgendamentoStore.Instance.Obter(req.Caminho);
            var sched = existente?.Clone() ?? new ModeloSchedule { FilePath = req.Caminho };
            sched.Ordem = existente?.Ordem ?? AgendamentoStore.Instance.ProximaOrdem();
            sched.DataExecucao = ini;
            sched.DataFim = fim;
            sched.Agendado = req.Agendado;

            var (ok, msgErro) = AgendamentoStore.Instance.Salvar(sched);
            if (!ok) throw new PonteException(string.IsNullOrWhiteSpace(msgErro) ? "Não foi possível salvar o agendamento." : msgErro);
        }
    }

    public sealed record RecenteUsoDto(string Caminho, string Nome, string Pasta, bool Existe, AgendaDto? Agenda, string? UltimoUso, bool UsoRegistrado);
}