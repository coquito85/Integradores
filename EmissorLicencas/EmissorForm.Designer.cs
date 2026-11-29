namespace EmissorLicencas
{
    partial class EmissorForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Código gerado pelo Designer

        private void InitializeComponent()
        {
            pnlRolagem = new Panel();
            tlpRaiz = new TableLayoutPanel();
            grpChave = new GroupBox();
            btnProcurarChave = new Button();
            btnGerarChaves = new Button();
            btnCopiarPublica = new Button();
            txtChavePrivada = new TextBox();
            tlpCorpo = new TableLayoutPanel();
            grpClientes = new GroupBox();
            btnNovo = new Button();
            btnSolicitacao = new Button();
            btnAbrirReq = new Button();
            lstClientes = new ListBox();
            btnExcluir = new Button();
            tabPrincipal = new TabControl();
            tabCliente = new TabPage();
            grpResp = new GroupBox();
            txtRespEmail = new TextBox();
            txtRespNome = new TextBox();
            lblRespEmail = new Label();
            lblRespCargo = new Label();
            txtRespCargo = new TextBox();
            lblRespNome = new Label();
            grpDados = new GroupBox();
            btnCopiarId = new Button();
            txtClienteId = new TextBox();
            lblClienteId = new Label();
            txtIbge = new TextBox();
            txtNome = new TextBox();
            lblIbge = new Label();
            lblNome = new Label();
            txtCns = new TextBox();
            lblCns = new Label();
            tabContrato = new TabPage();
            lblTipoServico = new Label();
            cmbTipoServico = new ComboBox();
            lblValorMensal = new Label();
            dtpPagoEm = new DateTimePicker();
            txtValorMensal = new TextBox();
            lblPagoEm = new Label();
            lblValorFuturo = new Label();
            dtpVencimentoPgto = new DateTimePicker();
            txtValorFuturo = new TextBox();
            lblVencimentoPgto = new Label();
            lblPagamento = new Label();
            cmbPagamento = new ComboBox();
            tabLicenca = new TabPage();
            grpLicenca = new GroupBox();
            txtCompetencia = new TextBox();
            lblModelos = new Label();
            chkVincular = new CheckBox();
            clbModelos = new CheckedListBox();
            lblCompetencia = new Label();
            dtpFim = new DateTimePicker();
            lblAte = new Label();
            dtpInicio = new DateTimePicker();
            lblPeriodo = new Label();
            pnlRodape = new Panel();
            btnEmitir = new Button();
            btnSalvar = new Button();
            lblStatus = new Label();
            pnlRolagem.SuspendLayout();
            tlpRaiz.SuspendLayout();
            grpChave.SuspendLayout();
            tlpCorpo.SuspendLayout();
            grpClientes.SuspendLayout();
            tabPrincipal.SuspendLayout();
            tabCliente.SuspendLayout();
            grpResp.SuspendLayout();
            grpDados.SuspendLayout();
            tabContrato.SuspendLayout();
            tabLicenca.SuspendLayout();
            grpLicenca.SuspendLayout();
            pnlRodape.SuspendLayout();
            SuspendLayout();
            // 
            // pnlRolagem
            // 
            pnlRolagem.AutoScroll = true;
            pnlRolagem.AutoScrollMinSize = new Size(960, 540);
            pnlRolagem.Controls.Add(tlpRaiz);
            pnlRolagem.Dock = DockStyle.Fill;
            pnlRolagem.Location = new Point(0, 0);
            pnlRolagem.Name = "pnlRolagem";
            pnlRolagem.Size = new Size(1120, 605);
            pnlRolagem.TabIndex = 0;
            // 
            // tlpRaiz
            // 
            tlpRaiz.ColumnCount = 1;
            tlpRaiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpRaiz.Controls.Add(grpChave, 0, 0);
            tlpRaiz.Controls.Add(tlpCorpo, 0, 1);
            tlpRaiz.Dock = DockStyle.Fill;
            tlpRaiz.Location = new Point(0, 0);
            tlpRaiz.Name = "tlpRaiz";
            tlpRaiz.Padding = new Padding(16);
            tlpRaiz.RowCount = 2;
            tlpRaiz.RowStyles.Add(new RowStyle());
            tlpRaiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpRaiz.Size = new Size(1120, 605);
            tlpRaiz.TabIndex = 0;
            // 
            // grpChave
            // 
            grpChave.Controls.Add(btnProcurarChave);
            grpChave.Controls.Add(btnGerarChaves);
            grpChave.Controls.Add(btnCopiarPublica);
            grpChave.Controls.Add(txtChavePrivada);
            grpChave.Dock = DockStyle.Top;
            grpChave.Location = new Point(16, 16);
            grpChave.Margin = new Padding(0, 0, 0, 14);
            grpChave.Name = "grpChave";
            grpChave.Padding = new Padding(14, 8, 14, 14);
            grpChave.Size = new Size(1088, 78);
            grpChave.TabIndex = 0;
            grpChave.TabStop = false;
            grpChave.Text = "Chave privada do fornecedor (private.xml)";
            // 
            // btnProcurarChave
            // 
            btnProcurarChave.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnProcurarChave.Font = new Font("Segoe UI", 8.5F);
            btnProcurarChave.Location = new Point(534, 29);
            btnProcurarChave.Margin = new Padding(3, 3, 9, 3);
            btnProcurarChave.Name = "btnProcurarChave";
            btnProcurarChave.Padding = new Padding(10, 0, 10, 0);
            btnProcurarChave.Size = new Size(91, 25);
            btnProcurarChave.TabIndex = 0;
            btnProcurarChave.Text = "Procurar…";
            btnProcurarChave.UseVisualStyleBackColor = true;
            btnProcurarChave.Click += btnProcurarChave_Click;
            // 
            // btnGerarChaves
            // 
            btnGerarChaves.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnGerarChaves.Font = new Font("Segoe UI", 8.5F);
            btnGerarChaves.Location = new Point(637, 29);
            btnGerarChaves.Margin = new Padding(3, 3, 9, 3);
            btnGerarChaves.Name = "btnGerarChaves";
            btnGerarChaves.Padding = new Padding(10, 0, 10, 0);
            btnGerarChaves.Size = new Size(168, 25);
            btnGerarChaves.TabIndex = 1;
            btnGerarChaves.Text = "Gerar novas chaves…";
            btnGerarChaves.UseVisualStyleBackColor = true;
            btnGerarChaves.Click += btnGerarChaves_Click;
            // 
            // btnCopiarPublica
            // 
            btnCopiarPublica.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnCopiarPublica.Font = new Font("Segoe UI", 8.5F);
            btnCopiarPublica.Location = new Point(817, 29);
            btnCopiarPublica.Name = "btnCopiarPublica";
            btnCopiarPublica.Padding = new Padding(10, 0, 10, 0);
            btnCopiarPublica.Size = new Size(160, 25);
            btnCopiarPublica.TabIndex = 2;
            btnCopiarPublica.Text = "Copiar chave pública";
            btnCopiarPublica.UseVisualStyleBackColor = true;
            btnCopiarPublica.Click += btnCopiarPublica_Click;
            // 
            // txtChavePrivada
            // 
            txtChavePrivada.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtChavePrivada.Location = new Point(17, 29);
            txtChavePrivada.Margin = new Padding(3, 3, 12, 3);
            txtChavePrivada.Name = "txtChavePrivada";
            txtChavePrivada.ReadOnly = true;
            txtChavePrivada.Size = new Size(512, 25);
            txtChavePrivada.TabIndex = 0;
            txtChavePrivada.TabStop = false;
            // 
            // tlpCorpo
            // 
            tlpCorpo.ColumnCount = 2;
            tlpCorpo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300F));
            tlpCorpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpCorpo.Controls.Add(grpClientes, 0, 0);
            tlpCorpo.Controls.Add(tabPrincipal, 1, 0);
            tlpCorpo.Dock = DockStyle.Fill;
            tlpCorpo.Location = new Point(19, 111);
            tlpCorpo.Name = "tlpCorpo";
            tlpCorpo.RowCount = 1;
            tlpCorpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpCorpo.Size = new Size(1082, 475);
            tlpCorpo.TabIndex = 1;
            // 
            // grpClientes
            // 
            grpClientes.Controls.Add(btnNovo);
            grpClientes.Controls.Add(btnSolicitacao);
            grpClientes.Controls.Add(btnAbrirReq);
            grpClientes.Controls.Add(lstClientes);
            grpClientes.Controls.Add(btnExcluir);
            grpClientes.Dock = DockStyle.Fill;
            grpClientes.Location = new Point(0, 0);
            grpClientes.Margin = new Padding(0, 0, 14, 0);
            grpClientes.Name = "grpClientes";
            grpClientes.Padding = new Padding(14, 8, 14, 14);
            grpClientes.Size = new Size(286, 475);
            grpClientes.TabIndex = 0;
            grpClientes.TabStop = false;
            grpClientes.Text = "Clientes cadastrados";
            // 
            // btnNovo
            // 
            btnNovo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnNovo.Font = new Font("Segoe UI", 8.5F);
            btnNovo.Location = new Point(11, 387);
            btnNovo.Margin = new Padding(3, 3, 9, 3);
            btnNovo.Name = "btnNovo";
            btnNovo.Padding = new Padding(10, 0, 10, 0);
            btnNovo.Size = new Size(134, 34);
            btnNovo.TabIndex = 0;
            btnNovo.Text = "Novo";
            btnNovo.UseVisualStyleBackColor = true;
            btnNovo.Click += btnNovo_Click;
            // 
            // btnSolicitacao
            // 
            btnSolicitacao.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnSolicitacao.Font = new Font("Segoe UI", 8.5F);
            btnSolicitacao.Location = new Point(10, 427);
            btnSolicitacao.Name = "btnSolicitacao";
            btnSolicitacao.Padding = new Padding(10, 0, 10, 0);
            btnSolicitacao.Size = new Size(135, 44);
            btnSolicitacao.TabIndex = 2;
            btnSolicitacao.Text = "Colar solicitação…";
            btnSolicitacao.UseVisualStyleBackColor = true;
            btnSolicitacao.Click += btnSolicitacao_Click;
            // 
            // btnAbrirReq
            // 
            btnAbrirReq.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnAbrirReq.Font = new Font("Segoe UI", 8.5F);
            btnAbrirReq.Location = new Point(151, 427);
            btnAbrirReq.Name = "btnAbrirReq";
            btnAbrirReq.Padding = new Padding(10, 0, 10, 0);
            btnAbrirReq.Size = new Size(128, 44);
            btnAbrirReq.TabIndex = 3;
            btnAbrirReq.Text = "Abrir arquivo .req…";
            btnAbrirReq.UseVisualStyleBackColor = true;
            btnAbrirReq.Click += btnAbrirReq_Click;
            // 
            // lstClientes
            // 
            lstClientes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lstClientes.FormattingEnabled = true;
            lstClientes.IntegralHeight = false;
            lstClientes.Location = new Point(3, 22);
            lstClientes.Margin = new Padding(3, 4, 3, 10);
            lstClientes.Name = "lstClientes";
            lstClientes.Size = new Size(276, 358);
            lstClientes.TabIndex = 0;
            lstClientes.SelectedIndexChanged += lstClientes_SelectedIndexChanged;
            // 
            // btnExcluir
            // 
            btnExcluir.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnExcluir.Font = new Font("Segoe UI", 8.5F);
            btnExcluir.Location = new Point(151, 387);
            btnExcluir.Margin = new Padding(3, 3, 9, 3);
            btnExcluir.Name = "btnExcluir";
            btnExcluir.Padding = new Padding(10, 0, 10, 0);
            btnExcluir.Size = new Size(128, 34);
            btnExcluir.TabIndex = 1;
            btnExcluir.Text = "Excluir";
            btnExcluir.UseVisualStyleBackColor = true;
            btnExcluir.Click += btnExcluir_Click;
            // 
            // tabPrincipal
            // 
            tabPrincipal.Controls.Add(tabCliente);
            tabPrincipal.Controls.Add(tabContrato);
            tabPrincipal.Controls.Add(tabLicenca);
            tabPrincipal.Dock = DockStyle.Fill;
            tabPrincipal.Location = new Point(300, 0);
            tabPrincipal.Margin = new Padding(0);
            tabPrincipal.Name = "tabPrincipal";
            tabPrincipal.Padding = new Point(14, 6);
            tabPrincipal.SelectedIndex = 0;
            tabPrincipal.Size = new Size(782, 475);
            tabPrincipal.TabIndex = 1;
            // 
            // tabCliente
            // 
            tabCliente.Controls.Add(grpResp);
            tabCliente.Controls.Add(grpDados);
            tabCliente.Location = new Point(4, 32);
            tabCliente.Name = "tabCliente";
            tabCliente.Padding = new Padding(12);
            tabCliente.Size = new Size(774, 439);
            tabCliente.TabIndex = 0;
            tabCliente.Text = "Cliente";
            tabCliente.UseVisualStyleBackColor = true;
            // 
            // grpResp
            // 
            grpResp.Controls.Add(txtRespEmail);
            grpResp.Controls.Add(txtRespNome);
            grpResp.Controls.Add(lblRespEmail);
            grpResp.Controls.Add(lblRespCargo);
            grpResp.Controls.Add(txtRespCargo);
            grpResp.Controls.Add(lblRespNome);
            grpResp.Location = new Point(12, 169);
            grpResp.Margin = new Padding(0, 0, 0, 14);
            grpResp.Name = "grpResp";
            grpResp.Padding = new Padding(14, 8, 14, 14);
            grpResp.Size = new Size(750, 114);
            grpResp.TabIndex = 1;
            grpResp.TabStop = false;
            grpResp.Text = "Responsável";
            // 
            // txtRespEmail
            // 
            txtRespEmail.Location = new Point(107, 80);
            txtRespEmail.Margin = new Padding(3, 6, 3, 6);
            txtRespEmail.Name = "txtRespEmail";
            txtRespEmail.Size = new Size(565, 25);
            txtRespEmail.TabIndex = 2;
            // 
            // txtRespNome
            // 
            txtRespNome.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtRespNome.Location = new Point(107, 23);
            txtRespNome.Margin = new Padding(3, 6, 3, 6);
            txtRespNome.Name = "txtRespNome";
            txtRespNome.Size = new Size(566, 25);
            txtRespNome.TabIndex = 0;
            // 
            // lblRespEmail
            // 
            lblRespEmail.Anchor = AnchorStyles.Left;
            lblRespEmail.AutoSize = true;
            lblRespEmail.Location = new Point(54, 82);
            lblRespEmail.Margin = new Padding(24, 10, 6, 0);
            lblRespEmail.Name = "lblRespEmail";
            lblRespEmail.Size = new Size(47, 19);
            lblRespEmail.TabIndex = 1;
            lblRespEmail.Text = "E-mail";
            // 
            // lblRespCargo
            // 
            lblRespCargo.Anchor = AnchorStyles.Left;
            lblRespCargo.AutoSize = true;
            lblRespCargo.Location = new Point(55, 56);
            lblRespCargo.Margin = new Padding(3, 0, 12, 0);
            lblRespCargo.Name = "lblRespCargo";
            lblRespCargo.Size = new Size(46, 19);
            lblRespCargo.TabIndex = 1;
            lblRespCargo.Text = "Cargo";
            // 
            // txtRespCargo
            // 
            txtRespCargo.Location = new Point(107, 52);
            txtRespCargo.Margin = new Padding(3, 6, 3, 6);
            txtRespCargo.Name = "txtRespCargo";
            txtRespCargo.Size = new Size(200, 25);
            txtRespCargo.TabIndex = 0;
            // 
            // lblRespNome
            // 
            lblRespNome.Anchor = AnchorStyles.Left;
            lblRespNome.AutoSize = true;
            lblRespNome.Location = new Point(55, 25);
            lblRespNome.Margin = new Padding(3, 0, 12, 0);
            lblRespNome.Name = "lblRespNome";
            lblRespNome.Size = new Size(46, 19);
            lblRespNome.TabIndex = 0;
            lblRespNome.Text = "Nome";
            // 
            // grpDados
            // 
            grpDados.Controls.Add(btnCopiarId);
            grpDados.Controls.Add(txtClienteId);
            grpDados.Controls.Add(lblClienteId);
            grpDados.Controls.Add(txtIbge);
            grpDados.Controls.Add(txtNome);
            grpDados.Controls.Add(lblIbge);
            grpDados.Controls.Add(lblNome);
            grpDados.Controls.Add(txtCns);
            grpDados.Controls.Add(lblCns);
            grpDados.Location = new Point(12, 12);
            grpDados.Margin = new Padding(0, 0, 0, 14);
            grpDados.Name = "grpDados";
            grpDados.Padding = new Padding(14, 8, 14, 14);
            grpDados.Size = new Size(750, 143);
            grpDados.TabIndex = 0;
            grpDados.TabStop = false;
            grpDados.Text = "Dados do cliente";
            // 
            // btnCopiarId
            // 
            btnCopiarId.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCopiarId.Font = new Font("Segoe UI", 8.5F);
            btnCopiarId.Location = new Point(364, 32);
            btnCopiarId.Name = "btnCopiarId";
            btnCopiarId.Size = new Size(100, 24);
            btnCopiarId.TabIndex = 12;
            btnCopiarId.Text = "Copiar";
            btnCopiarId.UseVisualStyleBackColor = true;
            btnCopiarId.Click += btnCopiarId_Click;
            // 
            // txtClienteId
            // 
            txtClienteId.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtClienteId.Font = new Font("Consolas", 10.5F, FontStyle.Bold);
            txtClienteId.Location = new Point(107, 32);
            txtClienteId.Margin = new Padding(3, 6, 3, 6);
            txtClienteId.Name = "txtClienteId";
            txtClienteId.ReadOnly = true;
            txtClienteId.Size = new Size(251, 24);
            txtClienteId.TabIndex = 11;
            txtClienteId.TabStop = false;
            // 
            // lblClienteId
            // 
            lblClienteId.Anchor = AnchorStyles.Left;
            lblClienteId.AutoSize = true;
            lblClienteId.Location = new Point(18, 35);
            lblClienteId.Margin = new Padding(3, 0, 12, 0);
            lblClienteId.Name = "lblClienteId";
            lblClienteId.Size = new Size(85, 19);
            lblClienteId.TabIndex = 10;
            lblClienteId.Text = "Identificador";
            // 
            // txtIbge
            // 
            txtIbge.Location = new Point(512, 91);
            txtIbge.Margin = new Padding(3, 6, 3, 6);
            txtIbge.Name = "txtIbge";
            txtIbge.Size = new Size(160, 25);
            txtIbge.TabIndex = 2;
            // 
            // txtNome
            // 
            txtNome.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtNome.Location = new Point(107, 61);
            txtNome.Margin = new Padding(3, 6, 3, 6);
            txtNome.Name = "txtNome";
            txtNome.Size = new Size(566, 25);
            txtNome.TabIndex = 0;
            // 
            // lblIbge
            // 
            lblIbge.Anchor = AnchorStyles.Left;
            lblIbge.AutoSize = true;
            lblIbge.Location = new Point(417, 94);
            lblIbge.Margin = new Padding(24, 10, 6, 0);
            lblIbge.Name = "lblIbge";
            lblIbge.Size = new Size(86, 19);
            lblIbge.TabIndex = 1;
            lblIbge.Text = "Código IBGE";
            // 
            // lblNome
            // 
            lblNome.Anchor = AnchorStyles.Left;
            lblNome.AutoSize = true;
            lblNome.Location = new Point(57, 64);
            lblNome.Margin = new Padding(3, 0, 12, 0);
            lblNome.Name = "lblNome";
            lblNome.Size = new Size(46, 19);
            lblNome.TabIndex = 0;
            lblNome.Text = "Nome";
            // 
            // txtCns
            // 
            txtCns.Location = new Point(107, 90);
            txtCns.Margin = new Padding(3, 6, 3, 6);
            txtCns.Name = "txtCns";
            txtCns.Size = new Size(180, 25);
            txtCns.TabIndex = 0;
            // 
            // lblCns
            // 
            lblCns.Anchor = AnchorStyles.Left;
            lblCns.AutoSize = true;
            lblCns.Location = new Point(24, 94);
            lblCns.Margin = new Padding(3, 0, 12, 0);
            lblCns.Name = "lblCns";
            lblCns.Size = new Size(79, 19);
            lblCns.TabIndex = 1;
            lblCns.Text = "CNS / CNPJ";
            // 
            // tabContrato
            // 
            tabContrato.Controls.Add(lblTipoServico);
            tabContrato.Controls.Add(cmbTipoServico);
            tabContrato.Controls.Add(lblValorMensal);
            tabContrato.Controls.Add(dtpPagoEm);
            tabContrato.Controls.Add(txtValorMensal);
            tabContrato.Controls.Add(lblPagoEm);
            tabContrato.Controls.Add(lblValorFuturo);
            tabContrato.Controls.Add(dtpVencimentoPgto);
            tabContrato.Controls.Add(txtValorFuturo);
            tabContrato.Controls.Add(lblVencimentoPgto);
            tabContrato.Controls.Add(lblPagamento);
            tabContrato.Controls.Add(cmbPagamento);
            tabContrato.Location = new Point(4, 30);
            tabContrato.Name = "tabContrato";
            tabContrato.Padding = new Padding(12);
            tabContrato.Size = new Size(774, 441);
            tabContrato.TabIndex = 1;
            tabContrato.Text = "Contrato";
            tabContrato.UseVisualStyleBackColor = true;
            // 
            // lblTipoServico
            // 
            lblTipoServico.Location = new Point(30, 30);
            lblTipoServico.Name = "lblTipoServico";
            lblTipoServico.Size = new Size(170, 25);
            lblTipoServico.TabIndex = 100;
            lblTipoServico.Text = "Tipo de serviço";
            lblTipoServico.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbTipoServico
            // 
            cmbTipoServico.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            cmbTipoServico.AutoCompleteSource = AutoCompleteSource.ListItems;
            cmbTipoServico.FormattingEnabled = true;
            cmbTipoServico.Location = new Point(206, 30);
            cmbTipoServico.MaxLength = 80;
            cmbTipoServico.Name = "cmbTipoServico";
            cmbTipoServico.Size = new Size(266, 25);
            cmbTipoServico.TabIndex = 0;
            cmbTipoServico.TextChanged += cmbTipoServico_TextChanged;
            // 
            // lblValorMensal
            // 
            lblValorMensal.Location = new Point(30, 61);
            lblValorMensal.Name = "lblValorMensal";
            lblValorMensal.Size = new Size(170, 25);
            lblValorMensal.TabIndex = 101;
            lblValorMensal.Text = "Valor mensal (R$)";
            lblValorMensal.TextAlign = ContentAlignment.MiddleRight;
            // 
            // dtpPagoEm
            // 
            dtpPagoEm.Checked = false;
            dtpPagoEm.Format = DateTimePickerFormat.Short;
            dtpPagoEm.Location = new Point(206, 185);
            dtpPagoEm.Name = "dtpPagoEm";
            dtpPagoEm.ShowCheckBox = true;
            dtpPagoEm.Size = new Size(160, 25);
            dtpPagoEm.TabIndex = 5;
            // 
            // txtValorMensal
            // 
            txtValorMensal.Location = new Point(206, 61);
            txtValorMensal.MaxLength = 15;
            txtValorMensal.Name = "txtValorMensal";
            txtValorMensal.Size = new Size(266, 25);
            txtValorMensal.TabIndex = 1;
            txtValorMensal.Text = "0,00";
            txtValorMensal.TextAlign = HorizontalAlignment.Right;
            txtValorMensal.TextChanged += txtValorMensal_TextChanged;
            txtValorMensal.Enter += txtValor_Enter;
            txtValorMensal.KeyPress += txtValor_KeyPress;
            txtValorMensal.Leave += txtValor_Leave;
            // 
            // lblPagoEm
            // 
            lblPagoEm.Location = new Point(30, 185);
            lblPagoEm.Name = "lblPagoEm";
            lblPagoEm.Size = new Size(170, 25);
            lblPagoEm.TabIndex = 105;
            lblPagoEm.Text = "Pago em";
            lblPagoEm.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblValorFuturo
            // 
            lblValorFuturo.Location = new Point(30, 92);
            lblValorFuturo.Name = "lblValorFuturo";
            lblValorFuturo.Size = new Size(170, 25);
            lblValorFuturo.TabIndex = 102;
            lblValorFuturo.Text = "Valor mensal futuro (R$)";
            lblValorFuturo.TextAlign = ContentAlignment.MiddleRight;
            // 
            // dtpVencimentoPgto
            // 
            dtpVencimentoPgto.Checked = false;
            dtpVencimentoPgto.Format = DateTimePickerFormat.Short;
            dtpVencimentoPgto.Location = new Point(206, 154);
            dtpVencimentoPgto.Name = "dtpVencimentoPgto";
            dtpVencimentoPgto.ShowCheckBox = true;
            dtpVencimentoPgto.Size = new Size(160, 25);
            dtpVencimentoPgto.TabIndex = 4;
            // 
            // txtValorFuturo
            // 
            txtValorFuturo.Location = new Point(206, 92);
            txtValorFuturo.MaxLength = 15;
            txtValorFuturo.Name = "txtValorFuturo";
            txtValorFuturo.Size = new Size(266, 25);
            txtValorFuturo.TabIndex = 2;
            txtValorFuturo.Text = "0,00";
            txtValorFuturo.TextAlign = HorizontalAlignment.Right;
            txtValorFuturo.Enter += txtValor_Enter;
            txtValorFuturo.KeyPress += txtValor_KeyPress;
            txtValorFuturo.Leave += txtValor_Leave;
            // 
            // lblVencimentoPgto
            // 
            lblVencimentoPgto.Location = new Point(30, 154);
            lblVencimentoPgto.Name = "lblVencimentoPgto";
            lblVencimentoPgto.Size = new Size(170, 25);
            lblVencimentoPgto.TabIndex = 104;
            lblVencimentoPgto.Text = "Vencimento";
            lblVencimentoPgto.TextAlign = ContentAlignment.MiddleRight;
            // 
            // lblPagamento
            // 
            lblPagamento.Location = new Point(30, 123);
            lblPagamento.Name = "lblPagamento";
            lblPagamento.Size = new Size(170, 25);
            lblPagamento.TabIndex = 103;
            lblPagamento.Text = "Situação do pagamento";
            lblPagamento.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbPagamento
            // 
            cmbPagamento.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPagamento.FormattingEnabled = true;
            cmbPagamento.Items.AddRange(new object[] { "Pendente", "Pago" });
            cmbPagamento.Location = new Point(206, 123);
            cmbPagamento.Name = "cmbPagamento";
            cmbPagamento.Size = new Size(160, 25);
            cmbPagamento.TabIndex = 3;
            cmbPagamento.SelectedIndexChanged += cmbPagamento_SelectedIndexChanged;
            // 
            // tabLicenca
            // 
            tabLicenca.Controls.Add(grpLicenca);
            tabLicenca.Location = new Point(4, 30);
            tabLicenca.Name = "tabLicenca";
            tabLicenca.Padding = new Padding(12);
            tabLicenca.Size = new Size(774, 441);
            tabLicenca.TabIndex = 2;
            tabLicenca.Text = "Licença";
            tabLicenca.UseVisualStyleBackColor = true;
            // 
            // grpLicenca
            // 
            grpLicenca.Controls.Add(txtCompetencia);
            grpLicenca.Controls.Add(lblModelos);
            grpLicenca.Controls.Add(chkVincular);
            grpLicenca.Controls.Add(clbModelos);
            grpLicenca.Controls.Add(lblCompetencia);
            grpLicenca.Controls.Add(dtpFim);
            grpLicenca.Controls.Add(lblAte);
            grpLicenca.Controls.Add(dtpInicio);
            grpLicenca.Controls.Add(lblPeriodo);
            grpLicenca.Dock = DockStyle.Fill;
            grpLicenca.Location = new Point(12, 12);
            grpLicenca.Margin = new Padding(0);
            grpLicenca.Name = "grpLicenca";
            grpLicenca.Padding = new Padding(14, 8, 14, 14);
            grpLicenca.Size = new Size(750, 417);
            grpLicenca.TabIndex = 0;
            grpLicenca.TabStop = false;
            // 
            // txtCompetencia
            // 
            txtCompetencia.Location = new Point(169, 55);
            txtCompetencia.Margin = new Padding(3, 6, 3, 6);
            txtCompetencia.Name = "txtCompetencia";
            txtCompetencia.ReadOnly = true;
            txtCompetencia.Size = new Size(150, 25);
            txtCompetencia.TabIndex = 3;
            txtCompetencia.TabStop = false;
            txtCompetencia.TextAlign = HorizontalAlignment.Center;
            // 
            // lblModelos
            // 
            lblModelos.AutoSize = true;
            lblModelos.Location = new Point(26, 96);
            lblModelos.Margin = new Padding(3, 12, 12, 0);
            lblModelos.Name = "lblModelos";
            lblModelos.Size = new Size(139, 19);
            lblModelos.TabIndex = 2;
            lblModelos.Text = "Modelos contratados";
            // 
            // chkVincular
            // 
            chkVincular.Anchor = AnchorStyles.Left;
            chkVincular.AutoSize = true;
            chkVincular.Enabled = false;
            chkVincular.Location = new Point(176, 323);
            chkVincular.Margin = new Padding(3, 4, 3, 4);
            chkVincular.Name = "chkVincular";
            chkVincular.Size = new Size(346, 23);
            chkVincular.TabIndex = 1;
            chkVincular.Text = "Vincular a um computador (use “Colar solicitação…”)";
            chkVincular.UseVisualStyleBackColor = true;
            // 
            // clbModelos
            // 
            clbModelos.CheckOnClick = true;
            clbModelos.FormattingEnabled = true;
            clbModelos.IntegralHeight = false;
            clbModelos.Location = new Point(169, 90);
            clbModelos.Margin = new Padding(3, 6, 3, 3);
            clbModelos.MinimumSize = new Size(0, 110);
            clbModelos.Name = "clbModelos";
            clbModelos.Size = new Size(496, 213);
            clbModelos.TabIndex = 2;
            // 
            // lblCompetencia
            // 
            lblCompetencia.Anchor = AnchorStyles.Left;
            lblCompetencia.AutoSize = true;
            lblCompetencia.Location = new Point(65, 59);
            lblCompetencia.Margin = new Padding(24, 10, 6, 0);
            lblCompetencia.Name = "lblCompetencia";
            lblCompetencia.Size = new Size(89, 19);
            lblCompetencia.TabIndex = 3;
            lblCompetencia.Text = "Competência";
            // 
            // dtpFim
            // 
            dtpFim.Format = DateTimePickerFormat.Short;
            dtpFim.Location = new Point(372, 26);
            dtpFim.Margin = new Padding(3, 6, 3, 6);
            dtpFim.Name = "dtpFim";
            dtpFim.ShowCheckBox = true;
            dtpFim.Size = new Size(150, 25);
            dtpFim.TabIndex = 2;
            dtpFim.ValueChanged += dtpPeriodo_ValueChanged;
            // 
            // lblAte
            // 
            lblAte.Anchor = AnchorStyles.Left;
            lblAte.AutoSize = true;
            lblAte.Location = new Point(331, 30);
            lblAte.Margin = new Padding(9, 10, 9, 0);
            lblAte.Name = "lblAte";
            lblAte.Size = new Size(28, 19);
            lblAte.TabIndex = 1;
            lblAte.Text = "até";
            // 
            // dtpInicio
            // 
            dtpInicio.Format = DateTimePickerFormat.Short;
            dtpInicio.Location = new Point(169, 26);
            dtpInicio.Margin = new Padding(3, 6, 3, 6);
            dtpInicio.Name = "dtpInicio";
            dtpInicio.ShowCheckBox = true;
            dtpInicio.Size = new Size(150, 25);
            dtpInicio.TabIndex = 0;
            dtpInicio.ValueChanged += dtpPeriodo_ValueChanged;
            // 
            // lblPeriodo
            // 
            lblPeriodo.Anchor = AnchorStyles.Left;
            lblPeriodo.AutoSize = true;
            lblPeriodo.Location = new Point(26, 30);
            lblPeriodo.Margin = new Padding(3, 0, 12, 0);
            lblPeriodo.Name = "lblPeriodo";
            lblPeriodo.Size = new Size(128, 19);
            lblPeriodo.TabIndex = 0;
            lblPeriodo.Text = "Período de validade";
            // 
            // pnlRodape
            // 
            pnlRodape.Controls.Add(btnEmitir);
            pnlRodape.Controls.Add(btnSalvar);
            pnlRodape.Controls.Add(lblStatus);
            pnlRodape.Dock = DockStyle.Bottom;
            pnlRodape.Location = new Point(0, 605);
            pnlRodape.Name = "pnlRodape";
            pnlRodape.Padding = new Padding(16, 12, 16, 0);
            pnlRodape.Size = new Size(1120, 71);
            pnlRodape.TabIndex = 1;
            // 
            // btnEmitir
            // 
            btnEmitir.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnEmitir.BackColor = Color.FromArgb(21, 101, 192);
            btnEmitir.FlatAppearance.BorderSize = 0;
            btnEmitir.FlatStyle = FlatStyle.Flat;
            btnEmitir.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnEmitir.ForeColor = Color.White;
            btnEmitir.Location = new Point(897, 13);
            btnEmitir.Margin = new Padding(12, 3, 3, 3);
            btnEmitir.Name = "btnEmitir";
            btnEmitir.Padding = new Padding(10, 0, 10, 0);
            btnEmitir.Size = new Size(200, 41);
            btnEmitir.TabIndex = 0;
            btnEmitir.Text = "Emitir licença (.lic)…";
            btnEmitir.UseVisualStyleBackColor = false;
            btnEmitir.Click += btnEmitir_Click;
            // 
            // btnSalvar
            // 
            btnSalvar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnSalvar.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            btnSalvar.Location = new Point(805, 12);
            btnSalvar.Name = "btnSalvar";
            btnSalvar.Padding = new Padding(10, 0, 10, 0);
            btnSalvar.Size = new Size(89, 42);
            btnSalvar.TabIndex = 1;
            btnSalvar.Text = "Gravar";
            btnSalvar.UseVisualStyleBackColor = true;
            btnSalvar.Click += btnSalvar_Click;
            // 
            // lblStatus
            // 
            lblStatus.BorderStyle = BorderStyle.Fixed3D;
            lblStatus.ForeColor = SystemColors.GrayText;
            lblStatus.Location = new Point(12, 12);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(787, 42);
            lblStatus.TabIndex = 3;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // EmissorForm
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1120, 676);
            Controls.Add(pnlRolagem);
            Controls.Add(pnlRodape);
            Font = new Font("Segoe UI", 10F);
            MinimumSize = new Size(980, 620);
            Name = "EmissorForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Emissor de Licenças — GeneratorJS";
            pnlRolagem.ResumeLayout(false);
            tlpRaiz.ResumeLayout(false);
            grpChave.ResumeLayout(false);
            grpChave.PerformLayout();
            tlpCorpo.ResumeLayout(false);
            grpClientes.ResumeLayout(false);
            tabPrincipal.ResumeLayout(false);
            tabCliente.ResumeLayout(false);
            grpResp.ResumeLayout(false);
            grpResp.PerformLayout();
            grpDados.ResumeLayout(false);
            grpDados.PerformLayout();
            tabContrato.ResumeLayout(false);
            tabContrato.PerformLayout();
            tabLicenca.ResumeLayout(false);
            grpLicenca.ResumeLayout(false);
            grpLicenca.PerformLayout();
            pnlRodape.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlRolagem;
        private Panel pnlRodape;
        private TabControl tabPrincipal;
        private TabPage tabCliente;
        private TabPage tabContrato;
        private TabPage tabLicenca;
        private TableLayoutPanel tlpRaiz;
        private GroupBox grpChave;
        private TextBox txtChavePrivada;
        private Button btnProcurarChave;
        private Button btnGerarChaves;
        private Button btnCopiarPublica;
        private TableLayoutPanel tlpCorpo;
        private GroupBox grpClientes;
        private ListBox lstClientes;
        private Button btnNovo;
        private Button btnExcluir;
        private Button btnSolicitacao;
        private Button btnAbrirReq;
        private GroupBox grpDados;
        private System.Windows.Forms.Label lblNome;
        private TextBox txtNome;
        private System.Windows.Forms.Label lblCns;
        private TextBox txtCns;
        private System.Windows.Forms.Label lblClienteId;
        private TextBox txtClienteId;
        private Button btnCopiarId;
        private System.Windows.Forms.Label lblIbge;
        private TextBox txtIbge;
        private GroupBox grpResp;
        private System.Windows.Forms.Label lblRespNome;
        private TextBox txtRespNome;
        private System.Windows.Forms.Label lblRespCargo;
        private TextBox txtRespCargo;
        private System.Windows.Forms.Label lblRespEmail;
        private TextBox txtRespEmail;
        private System.Windows.Forms.Label lblTipoServico;
        private ComboBox cmbTipoServico;
        private System.Windows.Forms.Label lblValorMensal;
        private TextBox txtValorMensal;
        private System.Windows.Forms.Label lblValorFuturo;
        private TextBox txtValorFuturo;
        private System.Windows.Forms.Label lblPagamento;
        private ComboBox cmbPagamento;
        private System.Windows.Forms.Label lblVencimentoPgto;
        private DateTimePicker dtpVencimentoPgto;
        private System.Windows.Forms.Label lblPagoEm;
        private DateTimePicker dtpPagoEm;
        private GroupBox grpLicenca;
        private System.Windows.Forms.Label lblPeriodo;
        private DateTimePicker dtpInicio;
        private System.Windows.Forms.Label lblAte;
        private System.Windows.Forms.Label lblCompetencia;
        private TextBox txtCompetencia;
        private DateTimePicker dtpFim;
        private CheckBox chkVincular;
        private System.Windows.Forms.Label lblModelos;
        private CheckedListBox clbModelos;
        private Button btnEmitir;
        private Button btnSalvar;
        private System.Windows.Forms.Label lblStatus;
    }
}