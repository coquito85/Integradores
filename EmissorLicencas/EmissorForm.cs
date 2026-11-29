using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ReferenciaFactory.Layouts;

namespace EmissorLicencas
{
    public sealed partial class EmissorForm : Form
    {
        private sealed record LayoutItem(string Id, string Nome)
        {
            public override string ToString() => string.IsNullOrWhiteSpace(Nome) ? Id : $"{Nome}  ({Id})";
        }

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        private readonly string _dadosFile;
        private readonly string _configFile;
        private readonly List<ClienteLicense> _cartorios = new();

        private bool _ocupado;

        /// <summary>Ligado enquanto o formulário é preenchido por código, para a competência não ser recalculada.</summary>
        private bool _preenchendo;

        /// <summary>Id interno do cartório em edição (gerado do nome na primeira vez; não aparece na tela).</summary>
        private string? _idAtual;

        /// <summary>Identificação do computador vinda da solicitação (só preenchida ao ler um código).</summary>
        private string _maquina = "";

        /// <summary>Data (yyyy-MM-dd) em que o cliente gerou o código de solicitação lido (só preenchida ao ler um código).</summary>
        private string _solicitadoEm = "";

        /// <summary>ID do código de solicitação lido (liga a licença à solicitação que o cartório gerou).</summary>
        private string _solicitacaoId = "";

        // Dados fixos da prestadora de serviço gravados em toda licença (não aparecem na tela).
        private const string PrestadoraNome = "BETA ANALYTICS";
        private const string PrestadoraCnpj = "61.646.453/0001-84";
        private const string PrestadoraResponsavel = "Melqui Serrano Arimuya";

        public EmissorForm()
        {
            InitializeComponent();

            var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GeneratorJS-Emissor");
            Directory.CreateDirectory(pasta);
            _dadosFile = Path.Combine(pasta, "cartorios.json");
            _configFile = Path.Combine(pasta, "config.json");

            CarregarModelos();
            CarregarDados();
            AtualizarLista(null);
            if (lstCartorios.Items.Count > 0) { lstCartorios.SelectedIndex = 0; ActiveControl = lstCartorios; } else NovoCadastro();
        }

        // ------------------------------------------------------------------ dados
        private void CarregarModelos()
        {
            try
            {
                // todos os layouts que existem nesta máquina (sem filtro de licença)
                foreach (var l in new LayoutCatalog().All.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase))
                    clbModelos.Items.Add(new LayoutItem(l.Id, l.Name), false);

                if (clbModelos.Items.Count == 0)
                    Status("Nenhum layout (XML) encontrado nesta máquina. Copie os XMLs dos modelos para a pasta de layouts ao lado do Emissor e reabra.");
            }
            catch (Exception ex)
            {
                Status("Não foi possível listar os modelos desta máquina: " + ex.Message + "");
            }
        }

        private void CarregarDados()
        {
            try
            {
                if (File.Exists(_dadosFile))
                    _cartorios.AddRange(JsonSerializer.Deserialize<List<ClienteLicense>>(File.ReadAllText(_dadosFile, Encoding.UTF8), Json) ?? new());
                if (File.Exists(_configFile))
                {
                    var cfg = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_configFile, Encoding.UTF8), Json);
                    if (cfg is not null && cfg.TryGetValue("privateKey", out var p) && File.Exists(p)) txtChavePrivada.Text = p;
                }
            }
            catch (Exception ex) { Status("Falha ao ler os cadastros: " + ex.Message); }
        }

        private void GravarDados()
        {
            File.WriteAllText(_dadosFile, JsonSerializer.Serialize(_cartorios, Json), new UTF8Encoding(false));
        }

        private void GravarConfig()
        {
            File.WriteAllText(_configFile, JsonSerializer.Serialize(new Dictionary<string, string> { ["privateKey"] = txtChavePrivada.Text }, Json), new UTF8Encoding(false));
        }

        private void AtualizarLista(string? selecionarId)
        {
            _ocupado = true;
            _cartorios.Sort((a, b) => string.Compare(a.Nome, b.Nome, StringComparison.OrdinalIgnoreCase));
            lstCartorios.Items.Clear();
            foreach (var c in _cartorios) lstCartorios.Items.Add(c.Nome);
            _ocupado = false;
            AtualizarTiposServico();
            if (selecionarId is not null)
            {
                var i = _cartorios.FindIndex(c => c.ClienteId.Equals(selecionarId, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) lstCartorios.SelectedIndex = i;
            }
        }

        /// <summary>Sugere no campo "Tipo de serviço" os tipos já usados nos outros clientes (o campo continua livre para digitar).</summary>
        private void AtualizarTiposServico()
        {
            var atual = cboTipoServico.Text;
            cboTipoServico.Items.Clear();
            cboTipoServico.Items.AddRange(_cartorios.Select(c => (c.TipoServico ?? "").Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .Cast<object>().ToArray());
            cboTipoServico.Text = atual;
        }

        // ------------------------------------------------------------------ formulário
        private void AoSelecionar()
        {
            if (_ocupado || lstCartorios.SelectedIndex < 0 || lstCartorios.SelectedIndex >= _cartorios.Count) return;
            Preencher(_cartorios[lstCartorios.SelectedIndex]);
        }

        private void NovoCadastro()
        {
            _ocupado = true;
            lstCartorios.ClearSelected();
            _ocupado = false;
            _idAtual = null;
            Preencher(new ClienteLicense());
            txtNome.Focus();
        }

        private void Preencher(ClienteLicense c)
        {
            _preenchendo = true;
            _idAtual = string.IsNullOrWhiteSpace(c.ClienteId) ? null : c.ClienteId;
            _maquina = c.Maquina ?? "";
            _solicitadoEm = c.SolicitadoEm ?? "";
            _solicitacaoId = c.SolicitacaoId ?? "";
            AtualizarVinculo();
            txtNome.Text = c.Nome;
            txtCns.Text = c.NumeroCns_Cnpj;
            txtIbge.Text = c.CodigoIbge;
            txtRespNome.Text = c.ResponsavelNome;
            txtRespCargo.Text = c.ResponsavelCargo;
            txtRespEmail.Text = c.ResponsavelEmail;
            cboTipoServico.Text = c.TipoServico ?? "";
            nudValorMensal.Value = Math.Clamp(c.ValorMensal, nudValorMensal.Minimum, nudValorMensal.Maximum);
            nudValorFuturo.Value = Math.Clamp(c.ValorMensalFuturo, nudValorFuturo.Minimum, nudValorFuturo.Maximum);

            // intervalo de validade: novo cadastro sugere de hoje até daqui a 1 ano
            var novo = _idAtual is null;
            PreencherData(dtpInicio, c.ValidoDe, DateTime.Today, novo);
            PreencherData(dtpFim, c.Validade, DateTime.Today.AddYears(1), novo);
            DefinirCompetencia(c.ValidoDeData() ?? c.ValidadeData() ?? DateTime.Today);
            _preenchendo = false;

            // ids da licença que não existem nesta máquina entram na lista para não se perderem
            foreach (var id in c.Layouts)
                if (!clbModelos.Items.Cast<LayoutItem>().Any(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                    clbModelos.Items.Add(new LayoutItem(id, "(sem XML nesta máquina)"), false);
            for (int i = 0; i < clbModelos.Items.Count; i++)
                clbModelos.SetItemChecked(i, c.TemLayout(((LayoutItem)clbModelos.Items[i]).Id));
        }

        // ------------------------------------------------------------------ competência
        private void dtpPeriodo_ValueChanged(object? sender, EventArgs e) => AtualizarCompetencia();

        /// <summary>Competência calculada pelo período de validade: mês da data inicial (ou da final, se não houver inicial).</summary>
        private void AtualizarCompetencia()
        {
            if (_preenchendo) return;
            var texto = DataTexto(dtpInicio);
            if (texto.Length == 0) texto = DataTexto(dtpFim);
            DefinirCompetencia(DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d : DateTime.Today);
        }

        private void DefinirCompetencia(DateTime d) => txtCompetencia.Text = d.ToString("MM/yyyy", CultureInfo.InvariantCulture);

        /// <summary>Competência no formato gravado na licença (yyyy-MM).</summary>
        private string CompetenciaTexto() =>
            DateTime.TryParseExact(txtCompetencia.Text, "MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d.ToString("yyyy-MM", CultureInfo.InvariantCulture) : "";

        private void AtualizarVinculo()
        {
            var tem = _maquina.Length > 0;
            chkVincular.Enabled = tem;
            chkVincular.Checked = tem;
            chkVincular.Text = tem
                ? $"Vincular ao computador da solicitação ({_maquina[..Math.Min(9, _maquina.Length)]}…)"
                : "Vincular a um computador (use “Colar solicitação…”)";
        }

        private static void PreencherData(DateTimePicker dtp, string valor, DateTime sugerida, bool marcarSeVazio)
        {
            if (DateTime.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            { dtp.Value = d; dtp.Checked = true; }
            else
            { dtp.Value = sugerida; dtp.Checked = marcarSeVazio; }
        }

        private static string DataTexto(DateTimePicker dtp) =>
            dtp.Checked ? dtp.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

        /// <summary>Gera o id interno a partir do nome: sem acentos, maiúsculo, só letras/números/_.</summary>
        private static string GerarId(string nome)
        {
            var sb = new StringBuilder();
            foreach (var ch in nome.Normalize(NormalizationForm.FormD))
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
                else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
            }
            var id = sb.ToString().Trim('_');
            if (id.Length > 40) id = id[..40].Trim('_');
            return id.Length == 0 ? "CLIENTE" : id;
        }

        private ClienteLicense LerFormulario() => new()
        {
            ClienteId = _idAtual ?? GerarId(txtNome.Text),
            Nome = txtNome.Text.Trim(),
            NumeroCns_Cnpj = txtCns.Text.Trim(),
            CodigoIbge = txtIbge.Text.Trim(),
            ResponsavelNome = txtRespNome.Text.Trim(),
            ResponsavelCargo = txtRespCargo.Text.Trim(),
            ResponsavelEmail = txtRespEmail.Text.Trim(),
            TipoServico = cboTipoServico.Text.Trim(),
            ValorMensal = nudValorMensal.Value,
            ValorMensalFuturo = nudValorFuturo.Value,
            Maquina = chkVincular.Checked ? _maquina : "",
            Competencia = CompetenciaTexto(),
            SolicitadoEm = _solicitadoEm,
            SolicitacaoId = _solicitacaoId,
            PrestadoraNome = PrestadoraNome,
            PrestadoraCnpj = PrestadoraCnpj,
            PrestadoraResponsavel = PrestadoraResponsavel,
            ValidoDe = DataTexto(dtpInicio),
            Validade = DataTexto(dtpFim),
            Layouts = clbModelos.CheckedItems.Cast<LayoutItem>().Select(i => i.Id).ToList(),
        };

        private string? Validar(ClienteLicense c)
        {
            if (c.Nome.Length == 0) return "Informe o nome do cliente.";
            if (c.ResponsavelNome.Length == 0) return "Informe o nome do responsável.";
            if (c.ValidoDe.Length > 0 && c.Validade.Length > 0 && string.CompareOrdinal(c.ValidoDe, c.Validade) > 0)
                return "A data final da validade não pode ser anterior à data inicial.";
            return null;
        }

        // ------------------------------------------------------------------ ações
        private ClienteLicense? SalvarCadastro(bool mostrarMensagem)
        {
            var c = LerFormulario();
            var erro = Validar(c);
            if (erro is not null) { MessageBox.Show(this, erro, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }

            if (_idAtual is null)
            {
                // cadastro novo: se já existe outro com o mesmo nome, ganha um número no id interno
                var baseId = c.ClienteId;
                for (int n = 2; _cartorios.Any(x => x.ClienteId.Equals(c.ClienteId, StringComparison.OrdinalIgnoreCase)); n++)
                    c.ClienteId = $"{baseId}_{n}";
            }
            _idAtual = c.ClienteId;

            var i = _cartorios.FindIndex(x => x.ClienteId.Equals(c.ClienteId, StringComparison.OrdinalIgnoreCase));
            if (i >= 0)
            {
                c.EmitidoEm = _cartorios[i].EmitidoEm;   // mantém a data da última emissão
                _cartorios[i] = c;
            }
            else _cartorios.Add(c);

            GravarDados();
            AtualizarLista(c.ClienteId);
            Status($"Cadastro de “{c.Nome}” salvo.");
            if (mostrarMensagem) MessageBox.Show(this, "Cadastro salvo.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return c;
        }

        private void Excluir()
        {
            if (lstCartorios.SelectedIndex < 0) return;
            var c = _cartorios[lstCartorios.SelectedIndex];
            if (MessageBox.Show(this, $"Excluir o cadastro de “{c.Nome}”?\nLicenças já emitidas continuam valendo.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _cartorios.Remove(c);
            GravarDados();
            AtualizarLista(null);
            if (lstCartorios.Items.Count > 0) lstCartorios.SelectedIndex = 0; else NovoCadastro();
        }

        private void Emitir()
        {
            if (!File.Exists(txtChavePrivada.Text))
            {
                MessageBox.Show(this, "Escolha a chave privada (Procurar…) ou gere um novo par de chaves.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var c = SalvarCadastro(mostrarMensagem: false);
            if (c is null) return;
            if (c.Layouts.Count == 0)
            {
                MessageBox.Show(this, "Marque ao menos um modelo contratado.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new SaveFileDialog
            {
                Title = "Salvar licença",
                Filter = "Licença do cliente (*.lic)|*.lic",
                FileName = NomeArquivoLicenca(c),
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                c.EmitidoEm = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var chave = File.ReadAllText(txtChavePrivada.Text);
                using (var rsa = RSA.Create())
                {
                    rsa.FromXmlString(chave);
                    c.ChavePublica = rsa.ToXmlString(false);
                }
                c.ChaveId = ClienteLicense.KeyId(c.ChavePublica);
                c.DiasContratados = c.CalcularDiasContratados();
                c.Sign(chave);
                c.Write(dlg.FileName);

                var i = _cartorios.FindIndex(x => x.ClienteId.Equals(c.ClienteId, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) _cartorios[i].EmitidoEm = c.EmitidoEm;
                GravarDados();

                Status($"Licença emitida: {dlg.FileName}");
                MessageBox.Show(this,
                    $"Licença emitida para {c.Nome}.\n\nModelos: {string.Join(", ", c.Layouts)}\nValidade: {Periodo(c)}{(c.DiasContratados > 0 ? $" ({c.DiasContratados} dias contratados)" : "")}{(c.Maquina.Length > 0 ? "\nVinculada ao computador da solicitação." : "")}\n\nEnvie o arquivo ao cliente: no GeneratorJS, em Layouts > Importar licença.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível emitir a licença:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Nome sugerido do arquivo: CLIENTE_MMAAAA.lic, com a competência informada no campo "Competência".
        /// </summary>
        private static string NomeArquivoLicenca(ClienteLicense c)
        {
            var data = DateTime.TryParseExact(c.Competencia, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var comp)
                ? comp
                : c.ValidoDeData() ?? c.ValidadeData() ?? DateTime.Today;
            var competencia = data.ToString("MMyyyy", CultureInfo.InvariantCulture);

            var sb = new StringBuilder();
            foreach (var ch in c.Nome.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue; // tira acentos
                sb.Append(char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '_');
            }
            var nome = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
            if (nome.Length == 0) nome = c.ClienteId;
            return $"{nome}_{competencia}.lic";
        }

        // ------------------------------------------------------------------ chaves
        private void EscolherChave()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Chave privada",
                Filter = "Chave privada (*.xml)|*.xml|Todos os arquivos (*.*)|*.*",
                CheckFileExists = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            if (!ChavePrivadaValida(dlg.FileName, out var erro))
            {
                MessageBox.Show(this, erro, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            txtChavePrivada.Text = dlg.FileName;
            GravarConfig();
            Status("Chave privada carregada: " + dlg.FileName);
        }

        /// <summary>Confere se o arquivo é uma chave RSA em XML que contém a parte PRIVADA (a pública não assina).</summary>
        private static bool ChavePrivadaValida(string caminho, out string erro)
        {
            erro = "";
            try
            {
                using var rsa = RSA.Create();
                rsa.FromXmlString(File.ReadAllText(caminho));
                rsa.ExportParameters(true); // falha se só houver a parte pública
                return true;
            }
            catch (Exception ex)
            {
                erro = "Este arquivo não é uma chave privada válida (use o private.xml, não o public.xml).\n\n" + ex.Message;
                return false;
            }
        }

        private void GerarChaves()
        {
            using var dlg = new FolderBrowserDialog { Description = "Pasta onde guardar private.xml e public.xml (fora do repositório Git)" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var priv = Path.Combine(dlg.SelectedPath, "private.xml");
            var pub = Path.Combine(dlg.SelectedPath, "public.xml");
            if (File.Exists(priv) && MessageBox.Show(this,
                    "Já existe um private.xml nesta pasta. Gerar novas chaves invalida TODAS as licenças emitidas com a chave antiga.\n\nContinuar?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            using var rsa = RSA.Create(3072);
            File.WriteAllText(priv, rsa.ToXmlString(true));
            File.WriteAllText(pub, rsa.ToXmlString(false));
            txtChavePrivada.Text = priv;
            GravarConfig();
            Clipboard.SetText(rsa.ToXmlString(false));

            MessageBox.Show(this,
                "Chaves geradas.\n\n• private.xml: SECRETO. Faça backup e nunca coloque no Git nem envie ao cliente.\n• A chave pública já foi copiada: cole em ClienteStore.PublicKeyXml no aplicativo e recompile.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void CopiarChavePublica()
        {
            if (!File.Exists(txtChavePrivada.Text))
            {
                MessageBox.Show(this, "Escolha a chave privada primeiro.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                using var rsa = RSA.Create();
                rsa.FromXmlString(File.ReadAllText(txtChavePrivada.Text));
                Clipboard.SetText(rsa.ToXmlString(false));
                Status("Chave pública copiada. Cole em ClienteStore.PublicKeyXml.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Arquivo de chave inválido:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------ eventos da tela (ligados no Designer)
        private void btnProcurarChave_Click(object? sender, EventArgs e) => EscolherChave();
        private void btnGerarChaves_Click(object? sender, EventArgs e) => GerarChaves();
        private void btnCopiarPublica_Click(object? sender, EventArgs e) => CopiarChavePublica();
        private void btnNovo_Click(object? sender, EventArgs e) => NovoCadastro();
        private void btnSolicitacao_Click(object? sender, EventArgs e) => LerSolicitacao();
        private void btnAbrirReq_Click(object? sender, EventArgs e) => AbrirArquivoSolicitacao();
        private void btnExcluir_Click(object? sender, EventArgs e) => Excluir();
        private void btnSalvar_Click(object? sender, EventArgs e) => SalvarCadastro(mostrarMensagem: true);
        private void btnEmitir_Click(object? sender, EventArgs e) => Emitir();
        private void lstCartorios_SelectedIndexChanged(object? sender, EventArgs e) => AoSelecionar();


        // ------------------------------------------------------------------ solicitação do cartório
        private void LerSolicitacao()
        {
            var texto = PedirCodigo();
            if (texto is null) return;
            AplicarSolicitacao(texto);
        }

        /// <summary>Abre o arquivo .req salvo pelo cartório (alternativa a colar o código).</summary>
        private void AbrirArquivoSolicitacao()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Abrir solicitação de licença",
                Filter = "Solicitação de licença (*.req;*.txt)|*.req;*.txt|Todos os arquivos (*.*)|*.*",
                CheckFileExists = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            string texto;
            try { texto = File.ReadAllText(dlg.FileName); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível ler o arquivo:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            AplicarSolicitacao(texto);
        }

        private void AplicarSolicitacao(string texto)
        {
            var r = TentarLerSolicitacao(texto, out var codigo);
            if (r is null)
            {
                MessageBox.Show(this, "Código inválido ou incompleto. Cole o código inteiro enviado pelo cliente (começa com GJS1-) ou abra o arquivo .req.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            NovoCadastro();
            txtNome.Text = r.Nome;
            txtCns.Text = r.Cns;
            txtRespNome.Text = r.Responsavel;
            txtRespEmail.Text = r.Email;
            _maquina = r.Maquina;
            _solicitacaoId = RequestLog.IdOf(codigo);
            _solicitadoEm = DateTime.TryParseExact(r.GeradoEm, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gerado)
                ? gerado.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            AtualizarVinculo();
            Status($"Solicitação de “{r.Nome}” lida. Confira os dados, marque os modelos e emita a licença.");
        }

        /// <summary>
        /// Aceita o código puro ou a mensagem inteira do WhatsApp: procura "GJS1-", ignora espaços e quebras de linha
        /// no meio do código e descarta texto que venha depois dele.
        /// </summary>
        private static LicenseRequest? TentarLerSolicitacao(string texto, out string codigo)
        {
            codigo = "";
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var i = texto.IndexOf("GJS1-", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;

            var partes = new List<string>();
            foreach (var token in Regex.Split(texto[i..], @"\s+"))
            {
                if (token.Length == 0) continue;
                var m = Regex.Match(token, @"^[A-Za-z0-9+/=_\-]+");
                if (!m.Success) break;
                partes.Add(m.Value);
                if (m.Length < token.Length) break; // pontuação colada ao fim do código
            }

            // Palavras comuns depois do código também parecem base64: tira do fim até decodificar.
            for (var n = partes.Count; n >= 1; n--)
            {
                var candidato = string.Concat(partes.Take(n));
                if (LicenseRequest.TryDecode(candidato, out var r)) { codigo = candidato; return r; }
            }
            return null;
        }

        private string? PedirCodigo()
        {
            using var f = new Form
            {
                Text = "Código de solicitação",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = new Size(640, 300),
                Font = Font,
            };
            var caixa = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Margin = new Padding(12) };
            // se o código já está copiado, entra sozinho (é só confirmar); senão cole com Ctrl+V
            try
            {
                var area = Clipboard.ContainsText() ? Clipboard.GetText() : "";
                if (area.Contains("GJS1-", StringComparison.OrdinalIgnoreCase)) caixa.Text = area.Trim();
            }
            catch (Exception) { /* área de transferência indisponível: cola à mão */ }
            f.Shown += (_, _) => { caixa.Focus(); caixa.SelectAll(); };
            var ler = new Button { Text = "Aplicar", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(140, 34), Margin = new Padding(12, 3, 3, 3) };
            var cancelar = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(100, 34) };
            var rodape = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 56, Padding = new Padding(12, 8, 12, 8) };
            rodape.Controls.Add(ler);
            rodape.Controls.Add(cancelar);
            var aviso = new System.Windows.Forms.Label
            {
                Text = "Cole o código (ou a mensagem inteira do WhatsApp) enviado pelo cliente:",
                Dock = DockStyle.Top,
                Height = 40,
                Padding = new Padding(12, 12, 12, 0),
            };
            var miolo = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            miolo.Controls.Add(caixa);
            f.Controls.Add(miolo);
            f.Controls.Add(rodape);
            f.Controls.Add(aviso);
            f.AcceptButton = null;
            f.CancelButton = cancelar;
            return f.ShowDialog(this) == DialogResult.OK ? caixa.Text : null;
        }

        private static string Periodo(ClienteLicense c)
        {
            static string F(string d) => DateTime.ParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dd/MM/yyyy");
            if (c.ValidoDe.Length > 0 && c.Validade.Length > 0) return $"de {F(c.ValidoDe)} até {F(c.Validade)}";
            if (c.Validade.Length > 0) return $"até {F(c.Validade)}";
            if (c.ValidoDe.Length > 0) return $"a partir de {F(c.ValidoDe)}";
            return "sem prazo";
        }

        private void Status(string texto) => lblStatus.Text = texto;
    }
}