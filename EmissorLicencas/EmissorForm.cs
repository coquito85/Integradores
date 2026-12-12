using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ReferenciaFactory.Layouts;

namespace EmissorLicencas;

public sealed partial class EmissorForm : Form
{
    private sealed record LayoutItem(string Id, string Nome)
    {
        public override string ToString() => string.IsNullOrWhiteSpace(Nome) ? Id : $"{Nome}  ({Id})";
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private readonly string _dadosFile;
    private readonly string _configFile;
    private readonly List<ClienteLicense> _clientes = new();

    private bool _ocupado;

    private bool _preenchendo;

    private string? _idAtual;

    private string _maquina = "";

    private string _solicitadoEm = "";

    private string _solicitacaoId = "";

    // Identificador que veio na solicitacao do cliente (cadastro novo ainda nao salvo).
    private string _idPendente = "";

    private const string PrestadoraNome = "BETA ANALYTICS";
    private const string PrestadoraCnpj = "61.646.453/0001-84";
    private const string PrestadoraResponsavel = "Melqui Serrano Arimuya";

    public EmissorForm()
    {
        InitializeComponent();

        _preenchendo = true;
        cmbPagamento.SelectedIndex = 0;
        _preenchendo = false;
        AtualizarPagamento();

        var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GeneratorJS-Emissor");
        Directory.CreateDirectory(pasta);
        _dadosFile = Path.Combine(pasta, "cartorios.json");
        _configFile = Path.Combine(pasta, "config.json");

        CarregarModelos();
        CarregarDados();
        AtualizarLista(null);
        if (lstClientes.Items.Count > 0) { lstClientes.SelectedIndex = 0; ActiveControl = lstClientes; } else NovoCadastro();
    }

    // ----- Pagamento do contrato (Pendente / Pago / Isento) -----
    private bool EhIsento()
    {
        var tipo = cmbTipoServico.Text.Trim();
        return tipo.Equals("Gratuito", StringComparison.OrdinalIgnoreCase)
            || (tipo.Length > 0 && LerMoeda(txtValorMensal.Text) == 0m);
    }

    private bool EhGratuito() => cmbTipoServico.Text.Trim().Equals("Gratuito", StringComparison.OrdinalIgnoreCase);

    private void AtualizarPagamento()
    {
        // Gratuito: valores zerados e bloqueados. Qualquer outro tipo: valores liberados.
        var gratuito = EhGratuito();
        if (gratuito)
        {
            txtValorMensal.Text = FormatarMoeda(0m);
            txtValorFuturo.Text = FormatarMoeda(0m);
        }
        lblValorMensal.Enabled = txtValorMensal.Enabled = !gratuito;
        lblValorFuturo.Enabled = txtValorFuturo.Enabled = !gratuito;

        var ativo = !EhIsento();
        lblPagamento.Enabled = ativo;
        cmbPagamento.Enabled = ativo;
        lblVencimentoPgto.Enabled = ativo;
        dtpVencimentoPgto.Enabled = ativo;
        lblPagoEm.Enabled = ativo;
        dtpPagoEm.Enabled = ativo;
    }

    private void cmbTipoServico_TextChanged(object? sender, EventArgs e) => AtualizarPagamento();

    private void txtValorMensal_TextChanged(object? sender, EventArgs e) => AtualizarPagamento();

    private void cmbPagamento_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_preenchendo) return;
        if (cmbPagamento.SelectedIndex == 1 && !dtpPagoEm.Checked) { dtpPagoEm.Value = DateTime.Today; dtpPagoEm.Checked = true; }
        if (cmbPagamento.SelectedIndex == 0) dtpPagoEm.Checked = false;
    }

    private static void DefinirDataOpcional(DateTimePicker dtp, string? texto)
    {
        if (DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            dtp.Value = d;
            dtp.Checked = true;
        }
        else dtp.Checked = false;
    }

    private static string DataOpcional(DateTimePicker dtp) =>
        dtp.Checked ? dtp.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

    private void CarregarModelos()
    {
        try
        {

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
                _clientes.AddRange(JsonSerializer.Deserialize<List<ClienteLicense>>(File.ReadAllText(_dadosFile, Encoding.UTF8), Json) ?? new());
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
        File.WriteAllText(_dadosFile, JsonSerializer.Serialize(_clientes, Json), new UTF8Encoding(false));
    }

    private void GravarConfig()
    {
        File.WriteAllText(_configFile, JsonSerializer.Serialize(new Dictionary<string, string> { ["privateKey"] = txtChavePrivada.Text }, Json), new UTF8Encoding(false));
    }

    private void AtualizarLista(string? selecionarId)
    {
        _ocupado = true;
        _clientes.Sort((a, b) => string.Compare(a.Nome, b.Nome, StringComparison.OrdinalIgnoreCase));
        lstClientes.Items.Clear();
        foreach (var c in _clientes) lstClientes.Items.Add(c.Nome);
        _ocupado = false;
        AtualizarTiposServico();
        if (selecionarId is not null)
        {
            var i = _clientes.FindIndex(c => c.ClienteId.Equals(selecionarId, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) lstClientes.SelectedIndex = i;
        }
    }

    private static readonly string[] TiposPadrao = { "Gratuito", "Básico", "Mensal", "Profissional" };

    private void AtualizarTiposServico()
    {
        var atual = cmbTipoServico.Text;
        var tipos = TiposPadrao
            .Concat(_clientes.Select(c => (c.TipoServico ?? "").Trim()))
            .Where(t => t.Length > 0 && !t.Equals("Teste", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .Cast<object>()
            .ToArray();
        cmbTipoServico.Items.Clear();
        cmbTipoServico.Items.AddRange(tipos);
        cmbTipoServico.Text = atual;
    }

    // ----- Campos de valor (TextBox, formato pt-BR) -----
    private static readonly CultureInfo PtBr = new("pt-BR");
    private const decimal ValorMaximo = 100000000m;

    private static decimal LerMoeda(string? texto)
    {
        var t = (texto ?? "").Replace("R$", "").Trim();
        if (!decimal.TryParse(t, NumberStyles.Number, PtBr, out var v)) return 0m;
        return Math.Clamp(v, 0m, ValorMaximo);
    }

    private static string FormatarMoeda(decimal v) => Math.Clamp(v, 0m, ValorMaximo).ToString("N2", PtBr);

    private void txtValor_Enter(object? sender, EventArgs e)
    {
        if (sender is TextBox tb) tb.SelectAll();
    }

    private void txtValor_KeyPress(object? sender, KeyPressEventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar)) return;
        if (e.KeyChar == ',' && !tb.Text.Contains(',')) return;
        e.Handled = true;
    }

    private void txtValor_Leave(object? sender, EventArgs e)
    {
        if (sender is TextBox tb) tb.Text = FormatarMoeda(LerMoeda(tb.Text));
    }

    private void AoSelecionar()
    {
        if (_ocupado || lstClientes.SelectedIndex < 0 || lstClientes.SelectedIndex >= _clientes.Count) return;
        Preencher(_clientes[lstClientes.SelectedIndex]);
    }

    private void NovoCadastro()
    {
        _ocupado = true;
        lstClientes.ClearSelected();
        _ocupado = false;
        _idAtual = null;
        _idPendente = "";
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
        txtClienteId.Text = c.ClienteId ?? "";
        txtNome.Text = c.Nome;
        txtCns.Text = c.Cns_Cnpj;
        txtIbge.Text = c.CodigoIbge;
        txtRespNome.Text = c.ResponsavelNome;
        txtRespCargo.Text = c.ResponsavelCargo;
        txtRespEmail.Text = c.ResponsavelEmail;
        cmbTipoServico.Text = c.TipoServico ?? "";
        txtValorMensal.Text = FormatarMoeda(c.ValorMensal);
        txtValorFuturo.Text = FormatarMoeda(c.ValorMensalFuturo);
        cmbPagamento.SelectedIndex = string.Equals(c.SituacaoPagamento, "pago", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        DefinirDataOpcional(dtpVencimentoPgto, c.VencimentoPagamento);
        DefinirDataOpcional(dtpPagoEm, c.PagoEm);
        AtualizarPagamento();

        var novo = _idAtual is null;
        PreencherData(dtpInicio, c.ValidoDe, DateTime.Today, novo);
        PreencherData(dtpFim, c.Validade, DateTime.Today.AddYears(1), novo);
        DefinirCompetencia(c.ValidoDeData() ?? c.ValidadeData() ?? DateTime.Today);
        _preenchendo = false;

        foreach (var id in c.Layouts)
            if (!clbModelos.Items.Cast<LayoutItem>().Any(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                clbModelos.Items.Add(new LayoutItem(id, "(sem XML nesta máquina)"), false);
        for (int i = 0; i < clbModelos.Items.Count; i++)
            clbModelos.SetItemChecked(i, c.TemLayout(((LayoutItem)clbModelos.Items[i]).Id));
    }

    private void dtpPeriodo_ValueChanged(object? sender, EventArgs e) => AtualizarCompetencia();

    private void AtualizarCompetencia()
    {
        if (_preenchendo) return;
        var texto = DataTexto(dtpInicio);
        if (texto.Length == 0) texto = DataTexto(dtpFim);
        DefinirCompetencia(DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : DateTime.Today);
    }

    private void DefinirCompetencia(DateTime d) => txtCompetencia.Text = d.ToString("MM/yyyy", CultureInfo.InvariantCulture);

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

    // Identificador unico do cadastro (64 bits aleatorios), mesmo formato gerado pelo aplicativo do cliente.
    private static string NovoClienteId()
    {
        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        return "CLI-" + string.Join("-", Enumerable.Range(0, 4).Select(i => hex.Substring(i * 4, 4)));
    }

    private ClienteLicense LerFormulario() => new()
    {
        ClienteId = _idAtual ?? _idPendente,
        Nome = txtNome.Text.Trim(),
        Cns_Cnpj = txtCns.Text.Trim(),
        CodigoIbge = txtIbge.Text.Trim(),
        ResponsavelNome = txtRespNome.Text.Trim(),
        ResponsavelCargo = txtRespCargo.Text.Trim(),
        ResponsavelEmail = txtRespEmail.Text.Trim(),
        TipoServico = cmbTipoServico.Text.Trim(),
        ValorMensal = LerMoeda(txtValorMensal.Text),
        ValorMensalFuturo = LerMoeda(txtValorFuturo.Text),
        SituacaoPagamento = EhIsento() ? "" : cmbPagamento.SelectedIndex == 1 ? "pago" : "pendente",
        VencimentoPagamento = EhIsento() ? "" : DataOpcional(dtpVencimentoPgto),
        PagoEm = EhIsento() || cmbPagamento.SelectedIndex != 1 ? ""
            : dtpPagoEm.Checked ? DataOpcional(dtpPagoEm) : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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

    private ClienteLicense? SalvarCadastro(bool mostrarMensagem)
    {
        var c = LerFormulario();
        var erro = Validar(c);
        if (erro is not null) { MessageBox.Show(this, erro, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }

        if (_idAtual is null)
        {
            bool Existe(string id) => _clientes.Any(x => x.ClienteId.Equals(id, StringComparison.OrdinalIgnoreCase));

            if (c.ClienteId.Length > 0)
            {
                // ID vindo da solicitacao: e a chave do cadastro e nao pode ser trocado nem repetido.
                if (Existe(c.ClienteId))
                {
                    MessageBox.Show(this, $"Já existe um cadastro com o identificador {c.ClienteId}. Selecione-o na lista em vez de criar outro.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }
            }
            else
            {
                do c.ClienteId = NovoClienteId(); while (Existe(c.ClienteId));
            }
        }
        _idAtual = c.ClienteId;
        _idPendente = "";
        txtClienteId.Text = c.ClienteId;

        var i = _clientes.FindIndex(x => x.ClienteId.Equals(c.ClienteId, StringComparison.OrdinalIgnoreCase));
        if (i >= 0)
        {
            c.EmitidoEm = _clientes[i].EmitidoEm;
            _clientes[i] = c;
        }
        else _clientes.Add(c);

        GravarDados();
        AtualizarLista(c.ClienteId);
        Status($"Cadastro de “{c.Nome}” salvo.");
        if (mostrarMensagem) MessageBox.Show(this, "Cadastro salvo.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return c;
    }

    private void Excluir()
    {
        if (lstClientes.SelectedIndex < 0) return;
        var c = _clientes[lstClientes.SelectedIndex];
        if (MessageBox.Show(this, $"Excluir o cadastro de “{c.Nome}”?\nLicenças já emitidas continuam valendo.", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        _clientes.Remove(c);
        GravarDados();
        AtualizarLista(null);
        if (lstClientes.Items.Count > 0) lstClientes.SelectedIndex = 0; else NovoCadastro();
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

            var i = _clientes.FindIndex(x => x.ClienteId.Equals(c.ClienteId, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) _clientes[i].EmitidoEm = c.EmitidoEm;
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

    private static string NomeArquivoLicenca(ClienteLicense c)
    {
        var data = DateTime.TryParseExact(c.Competencia, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var comp)
            ? comp
            : c.ValidoDeData() ?? c.ValidadeData() ?? DateTime.Today;
        var competencia = data.ToString("MMyyyy", CultureInfo.InvariantCulture);

        var sb = new StringBuilder();
        foreach (var ch in c.Nome.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '_');
        }
        var nome = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        if (nome.Length == 0) nome = c.ClienteId;
        return $"{nome}_{competencia}.lic";
    }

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

    private static bool ChavePrivadaValida(string caminho, out string erro)
    {
        erro = "";
        try
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(File.ReadAllText(caminho));
            rsa.ExportParameters(true);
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

    private void btnProcurarChave_Click(object? sender, EventArgs e) => EscolherChave();
    private void btnGerarChaves_Click(object? sender, EventArgs e) => GerarChaves();
    private void btnCopiarPublica_Click(object? sender, EventArgs e) => CopiarChavePublica();
    private void btnCopiarId_Click(object? sender, EventArgs e)
    {
        if (txtClienteId.Text.Length == 0) return;
        try { Clipboard.SetText(txtClienteId.Text); Status("Identificador copiado."); }
        catch (Exception) { }
    }

    private void btnNovo_Click(object? sender, EventArgs e) => NovoCadastro();
    private void btnSolicitacao_Click(object? sender, EventArgs e) => LerSolicitacao();
    private void btnAbrirReq_Click(object? sender, EventArgs e) => AbrirArquivoSolicitacao();
    private void btnExcluir_Click(object? sender, EventArgs e) => Excluir();
    private void btnSalvar_Click(object? sender, EventArgs e) => SalvarCadastro(mostrarMensagem: true);
    private void btnEmitir_Click(object? sender, EventArgs e) => Emitir();
    private void lstClientes_SelectedIndexChanged(object? sender, EventArgs e) => AoSelecionar();

    private void LerSolicitacao()
    {
        var texto = PedirCodigo();
        if (texto is null) return;
        AplicarSolicitacao(texto);
    }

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

        var idSolicitado = (r.ClienteId ?? "").Trim();
        var solicitadoEm = DateTime.TryParseExact(r.GeradoEm, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gerado)
            ? gerado.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

        // Mesmo identificador = mesmo cliente (renovacao): reaproveita o cadastro e so atualiza a solicitacao.
        var existente = idSolicitado.Length == 0 ? null
            : _clientes.FirstOrDefault(x => x.ClienteId.Equals(idSolicitado, StringComparison.OrdinalIgnoreCase));
        if (existente is not null)
        {
            AtualizarLista(existente.ClienteId);
            Preencher(existente);
            _maquina = r.Maquina;
            _solicitacaoId = RequestLog.IdOf(codigo);
            _solicitadoEm = solicitadoEm;
            AtualizarVinculo();
            Status($"Solicitação de “{existente.Nome}” ({existente.ClienteId}): cadastro existente carregado. Confira o contrato e emita a nova licença.");
            return;
        }

        NovoCadastro();
        _idPendente = idSolicitado;
        txtClienteId.Text = idSolicitado;
        txtNome.Text = r.Nome;
        txtCns.Text = r.Cns_cnpj;
        txtRespNome.Text = r.Responsavel;
        txtRespEmail.Text = r.Email;
        _maquina = r.Maquina;
        _solicitacaoId = RequestLog.IdOf(codigo);
        _solicitadoEm = solicitadoEm;
        AtualizarVinculo();
        Status($"Solicitação de “{r.Nome}” lida. Confira os dados, marque os modelos e emita a licença.");
    }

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
            if (m.Length < token.Length) break;
        }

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

        try
        {
            var area = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            if (area.Contains("GJS1-", StringComparison.OrdinalIgnoreCase)) caixa.Text = area.Trim();
        }
        catch (Exception) { }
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