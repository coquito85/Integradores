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
            pnlRodape = new Panel();
            tlpRaiz = new TableLayoutPanel();
            grpChave = new GroupBox();
            tlpChave = new TableLayoutPanel();
            txtChavePrivada = new TextBox();
            flpChave = new FlowLayoutPanel();
            btnProcurarChave = new Button();
            btnGerarChaves = new Button();
            btnCopiarPublica = new Button();
            tlpCorpo = new TableLayoutPanel();
            grpCartorios = new GroupBox();
            tlpLista = new TableLayoutPanel();
            lstCartorios = new ListBox();
            flpListaBotoes = new FlowLayoutPanel();
            btnNovo = new Button();
            btnExcluir = new Button();
            btnSolicitacao = new Button();
            btnAbrirReq = new Button();
            tlpDireita = new TableLayoutPanel();
            grpDados = new GroupBox();
            tlpDados = new TableLayoutPanel();
            flpDados = new FlowLayoutPanel();
            lblNome = new Label();
            txtNome = new TextBox();
            lblCns = new Label();
            txtCns = new TextBox();
            lblIbge = new Label();
            txtIbge = new TextBox();
            grpResp = new GroupBox();
            tlpResp = new TableLayoutPanel();
            flpResp = new FlowLayoutPanel();
            lblRespNome = new Label();
            txtRespNome = new TextBox();
            lblRespCargo = new Label();
            txtRespCargo = new TextBox();
            lblRespEmail = new Label();
            txtRespEmail = new TextBox();
            grpContrato = new GroupBox();
            tlpContrato = new TableLayoutPanel();
            lblTipoServico = new Label();
            cboTipoServico = new ComboBox();
            lblValorMensal = new Label();
            flpValores = new FlowLayoutPanel();
            nudValorMensal = new NumericUpDown();
            lblValorFuturo = new Label();
            nudValorFuturo = new NumericUpDown();
            grpLicenca = new GroupBox();
            tlpLicenca = new TableLayoutPanel();
            lblPeriodo = new Label();
            flpPeriodo = new FlowLayoutPanel();
            dtpInicio = new DateTimePicker();
            lblAte = new Label();
            dtpFim = new DateTimePicker();
            lblCompetencia = new Label();
            txtCompetencia = new TextBox();
            chkVincular = new CheckBox();
            lblModelos = new Label();
            clbModelos = new CheckedListBox();
            flpAcoes = new FlowLayoutPanel();
            btnEmitir = new Button();
            btnSalvar = new Button();
            lblStatus = new Label();
            pnlRolagem.SuspendLayout();
            pnlRodape.SuspendLayout();
            tlpRaiz.SuspendLayout();
            grpChave.SuspendLayout();
            tlpChave.SuspendLayout();
            flpChave.SuspendLayout();
            tlpCorpo.SuspendLayout();
            grpCartorios.SuspendLayout();
            tlpLista.SuspendLayout();
            flpListaBotoes.SuspendLayout();
            tlpDireita.SuspendLayout();
            grpDados.SuspendLayout();
            tlpDados.SuspendLayout();
            flpDados.SuspendLayout();
            grpResp.SuspendLayout();
            tlpResp.SuspendLayout();
            flpResp.SuspendLayout();
            grpContrato.SuspendLayout();
            tlpContrato.SuspendLayout();
            flpValores.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)nudValorMensal).BeginInit();
            ((System.ComponentModel.ISupportInitialize)nudValorFuturo).BeginInit();
            grpLicenca.SuspendLayout();
            tlpLicenca.SuspendLayout();
            flpPeriodo.SuspendLayout();
            flpAcoes.SuspendLayout();
            SuspendLayout();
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
            tlpRaiz.Size = new Size(1103, 780);
            tlpRaiz.TabIndex = 0;
            // 
            // grpChave
            // 
            grpChave.Controls.Add(tlpChave);
            grpChave.Dock = DockStyle.Top;
            grpChave.Location = new Point(16, 16);
            grpChave.Margin = new Padding(0, 0, 0, 14);
            grpChave.Name = "grpChave";
            grpChave.Padding = new Padding(14, 8, 14, 14);
            grpChave.Size = new Size(1071, 78);
            grpChave.TabIndex = 0;
            grpChave.TabStop = false;
            grpChave.Text = "Chave privada do fornecedor (private.xml)";
            // 
            // tlpChave
            // 
            tlpChave.ColumnCount = 2;
            tlpChave.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpChave.ColumnStyles.Add(new ColumnStyle());
            tlpChave.Controls.Add(txtChavePrivada, 0, 0);
            tlpChave.Controls.Add(flpChave, 1, 0);
            tlpChave.Dock = DockStyle.Fill;
            tlpChave.Location = new Point(14, 26);
            tlpChave.Name = "tlpChave";
            tlpChave.RowCount = 1;
            tlpChave.RowStyles.Add(new RowStyle());
            tlpChave.Size = new Size(1043, 38);
            tlpChave.TabIndex = 0;
            // 
            // txtChavePrivada
            // 
            txtChavePrivada.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtChavePrivada.Location = new Point(3, 7);
            txtChavePrivada.Margin = new Padding(3, 3, 12, 3);
            txtChavePrivada.Name = "txtChavePrivada";
            txtChavePrivada.ReadOnly = true;
            txtChavePrivada.TabStop = false;
            txtChavePrivada.Size = new Size(555, 25);
            txtChavePrivada.TabIndex = 0;
            // 
            // flpChave
            // 
            flpChave.Anchor = AnchorStyles.Left;
            flpChave.AutoSize = true;
            flpChave.Controls.Add(btnProcurarChave);
            flpChave.Controls.Add(btnGerarChaves);
            flpChave.Controls.Add(btnCopiarPublica);
            flpChave.Location = new Point(570, 0);
            flpChave.Margin = new Padding(0);
            flpChave.Name = "flpChave";
            flpChave.Size = new Size(473, 40);
            flpChave.TabIndex = 1;
            flpChave.WrapContents = false;
            // 
            // btnProcurarChave
            // 
            btnProcurarChave.AutoSize = true;
            btnProcurarChave.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnProcurarChave.Location = new Point(3, 3);
            btnProcurarChave.Margin = new Padding(3, 3, 9, 3);
            btnProcurarChave.MinimumSize = new Size(110, 34);
            btnProcurarChave.Name = "btnProcurarChave";
            btnProcurarChave.Padding = new Padding(10, 0, 10, 0);
            btnProcurarChave.Size = new Size(110, 34);
            btnProcurarChave.TabIndex = 0;
            btnProcurarChave.Text = "Procurar…";
            btnProcurarChave.UseVisualStyleBackColor = true;
            btnProcurarChave.Click += btnProcurarChave_Click;
            // 
            // btnGerarChaves
            // 
            btnGerarChaves.AutoSize = true;
            btnGerarChaves.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnGerarChaves.Location = new Point(125, 3);
            btnGerarChaves.Margin = new Padding(3, 3, 9, 3);
            btnGerarChaves.MinimumSize = new Size(110, 34);
            btnGerarChaves.Name = "btnGerarChaves";
            btnGerarChaves.Padding = new Padding(10, 0, 10, 0);
            btnGerarChaves.Size = new Size(168, 34);
            btnGerarChaves.TabIndex = 1;
            btnGerarChaves.Text = "Gerar novas chaves…";
            btnGerarChaves.UseVisualStyleBackColor = true;
            btnGerarChaves.Click += btnGerarChaves_Click;
            // 
            // btnCopiarPublica
            // 
            btnCopiarPublica.AutoSize = true;
            btnCopiarPublica.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnCopiarPublica.Location = new Point(305, 3);
            btnCopiarPublica.MinimumSize = new Size(110, 34);
            btnCopiarPublica.Name = "btnCopiarPublica";
            btnCopiarPublica.Padding = new Padding(10, 0, 10, 0);
            btnCopiarPublica.Size = new Size(165, 34);
            btnCopiarPublica.TabIndex = 2;
            btnCopiarPublica.Text = "Copiar chave pública";
            btnCopiarPublica.UseVisualStyleBackColor = true;
            btnCopiarPublica.Click += btnCopiarPublica_Click;
            // 
            // tlpCorpo
            // 
            tlpCorpo.ColumnCount = 2;
            tlpCorpo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300F));
            tlpCorpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpCorpo.Controls.Add(grpCartorios, 0, 0);
            tlpCorpo.Controls.Add(tlpDireita, 1, 0);
            tlpCorpo.Dock = DockStyle.Fill;
            tlpCorpo.Location = new Point(19, 111);
            tlpCorpo.Name = "tlpCorpo";
            tlpCorpo.RowCount = 1;
            tlpCorpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpCorpo.Size = new Size(1065, 556);
            tlpCorpo.TabIndex = 1;
            // 
            // grpCartorios
            // 
            grpCartorios.Controls.Add(tlpLista);
            grpCartorios.Dock = DockStyle.Fill;
            grpCartorios.Location = new Point(0, 0);
            grpCartorios.Margin = new Padding(0, 0, 14, 0);
            grpCartorios.Name = "grpCartorios";
            grpCartorios.Padding = new Padding(14, 8, 14, 14);
            grpCartorios.Size = new Size(286, 556);
            grpCartorios.TabIndex = 0;
            grpCartorios.TabStop = false;
            grpCartorios.Text = "Clientes cadastrados";
            // 
            // tlpLista
            // 
            tlpLista.ColumnCount = 1;
            tlpLista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLista.Controls.Add(lstCartorios, 0, 0);
            tlpLista.Controls.Add(flpListaBotoes, 0, 1);
            tlpLista.Dock = DockStyle.Fill;
            tlpLista.Location = new Point(14, 26);
            tlpLista.Name = "tlpLista";
            tlpLista.RowCount = 2;
            tlpLista.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpLista.RowStyles.Add(new RowStyle());
            tlpLista.Size = new Size(258, 516);
            tlpLista.TabIndex = 0;
            // 
            // lstCartorios
            // 
            lstCartorios.Dock = DockStyle.Fill;
            lstCartorios.FormattingEnabled = true;
            lstCartorios.IntegralHeight = false;
            lstCartorios.Location = new Point(3, 4);
            lstCartorios.Margin = new Padding(3, 4, 3, 10);
            lstCartorios.Name = "lstCartorios";
            lstCartorios.Size = new Size(252, 382);
            lstCartorios.TabIndex = 0;
            lstCartorios.SelectedIndexChanged += lstCartorios_SelectedIndexChanged;
            // 
            // flpListaBotoes
            // 
            flpListaBotoes.AutoSize = true;
            flpListaBotoes.Controls.Add(btnNovo);
            flpListaBotoes.Controls.Add(btnExcluir);
            flpListaBotoes.Controls.Add(btnSolicitacao);
            flpListaBotoes.Controls.Add(btnAbrirReq);
            flpListaBotoes.Dock = DockStyle.Fill;
            flpListaBotoes.Location = new Point(0, 396);
            flpListaBotoes.Margin = new Padding(0);
            flpListaBotoes.Name = "flpListaBotoes";
            flpListaBotoes.Size = new Size(258, 120);
            flpListaBotoes.TabIndex = 1;
            // 
            // btnNovo
            // 
            btnNovo.AutoSize = true;
            btnNovo.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnNovo.Location = new Point(3, 3);
            btnNovo.Margin = new Padding(3, 3, 9, 3);
            btnNovo.MinimumSize = new Size(110, 34);
            btnNovo.Name = "btnNovo";
            btnNovo.Padding = new Padding(10, 0, 10, 0);
            btnNovo.Size = new Size(110, 34);
            btnNovo.TabIndex = 0;
            btnNovo.Text = "Novo";
            btnNovo.UseVisualStyleBackColor = true;
            btnNovo.Click += btnNovo_Click;
            // 
            // btnExcluir
            // 
            btnExcluir.AutoSize = true;
            btnExcluir.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnExcluir.Location = new Point(125, 3);
            btnExcluir.Margin = new Padding(3, 3, 9, 3);
            btnExcluir.MinimumSize = new Size(110, 34);
            btnExcluir.Name = "btnExcluir";
            btnExcluir.Padding = new Padding(10, 0, 10, 0);
            btnExcluir.Size = new Size(110, 34);
            btnExcluir.TabIndex = 1;
            btnExcluir.Text = "Excluir";
            btnExcluir.UseVisualStyleBackColor = true;
            btnExcluir.Click += btnExcluir_Click;
            // 
            // btnSolicitacao
            // 
            btnSolicitacao.AutoSize = true;
            btnSolicitacao.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnSolicitacao.Location = new Point(3, 43);
            btnSolicitacao.MinimumSize = new Size(110, 34);
            btnSolicitacao.Name = "btnSolicitacao";
            btnSolicitacao.Padding = new Padding(10, 0, 10, 0);
            btnSolicitacao.Size = new Size(147, 34);
            btnSolicitacao.TabIndex = 2;
            btnSolicitacao.Text = "Colar solicitação…";
            btnSolicitacao.UseVisualStyleBackColor = true;
            btnSolicitacao.Click += btnSolicitacao_Click;
            // 
            // btnAbrirReq
            // 
            btnAbrirReq.AutoSize = true;
            btnAbrirReq.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnAbrirReq.Location = new Point(3, 83);
            btnAbrirReq.MinimumSize = new Size(110, 34);
            btnAbrirReq.Name = "btnAbrirReq";
            btnAbrirReq.Padding = new Padding(10, 0, 10, 0);
            btnAbrirReq.Size = new Size(156, 34);
            btnAbrirReq.TabIndex = 3;
            btnAbrirReq.Text = "Abrir arquivo .req…";
            btnAbrirReq.UseVisualStyleBackColor = true;
            btnAbrirReq.Click += btnAbrirReq_Click;
            // 
            // tlpDireita
            // 
            tlpDireita.ColumnCount = 1;
            tlpDireita.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpDireita.Controls.Add(grpDados, 0, 0);
            tlpDireita.Controls.Add(grpResp, 0, 1);
            tlpDireita.Controls.Add(grpContrato, 0, 2);
            tlpDireita.Controls.Add(grpLicenca, 0, 3);
            tlpDireita.Dock = DockStyle.Fill;
            tlpDireita.Location = new Point(303, 3);
            tlpDireita.Name = "tlpDireita";
            tlpDireita.RowCount = 4;
            tlpDireita.RowStyles.Add(new RowStyle());
            tlpDireita.RowStyles.Add(new RowStyle());
            tlpDireita.RowStyles.Add(new RowStyle());
            tlpDireita.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpDireita.Size = new Size(759, 550);
            tlpDireita.TabIndex = 1;
            // 
            // grpDados
            // 
            grpDados.AutoSize = true;
            grpDados.Controls.Add(tlpDados);
            grpDados.Dock = DockStyle.Top;
            grpDados.Location = new Point(0, 0);
            grpDados.Margin = new Padding(0, 0, 0, 14);
            grpDados.Name = "grpDados";
            grpDados.Padding = new Padding(14, 8, 14, 14);
            grpDados.Size = new Size(759, 151);
            grpDados.TabIndex = 0;
            grpDados.TabStop = false;
            grpDados.Text = "Dados do cliente";
            // 
            // tlpDados
            // 
            tlpDados.AutoSize = true;
            tlpDados.ColumnCount = 2;
            tlpDados.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
            tlpDados.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpDados.Controls.Add(lblNome, 0, 0);
            tlpDados.Controls.Add(txtNome, 1, 0);
            tlpDados.Controls.Add(lblCns, 0, 1);
            tlpDados.Controls.Add(flpDados, 1, 1);
            tlpDados.Dock = DockStyle.Fill;
            tlpDados.Location = new Point(14, 26);
            tlpDados.Name = "tlpDados";
            tlpDados.RowCount = 2;
            tlpDados.RowStyles.Add(new RowStyle());
            tlpDados.RowStyles.Add(new RowStyle());
            tlpDados.Size = new Size(731, 74);
            tlpDados.TabIndex = 0;
            // 
            // lblNome
            // 
            lblNome.Anchor = AnchorStyles.Left;
            lblNome.AutoSize = true;
            lblNome.Location = new Point(3, 9);
            lblNome.Margin = new Padding(3, 0, 12, 0);
            lblNome.Name = "lblNome";
            lblNome.Size = new Size(117, 19);
            lblNome.TabIndex = 0;
            lblNome.Text = "Nome do cliente";
            // 
            // txtNome
            // 
            txtNome.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtNome.Location = new Point(153, 6);
            txtNome.Margin = new Padding(3, 6, 3, 6);
            txtNome.Name = "txtNome";
            txtNome.Size = new Size(575, 25);
            txtNome.TabIndex = 0;
            // 
            // lblCns
            // 
            lblCns.Anchor = AnchorStyles.Left;
            lblCns.AutoSize = true;
            lblCns.Location = new Point(3, 46);
            lblCns.Margin = new Padding(3, 0, 12, 0);
            lblCns.Name = "lblCns";
            lblCns.Size = new Size(83, 19);
            lblCns.TabIndex = 1;
            lblCns.Text = "Código CNS";
            // 
            // flpDados
            // 
            flpDados.Anchor = AnchorStyles.Left;
            flpDados.AutoSize = true;
            flpDados.Controls.Add(txtCns);
            flpDados.Controls.Add(lblIbge);
            flpDados.Controls.Add(txtIbge);
            flpDados.Location = new Point(150, 37);
            flpDados.Margin = new Padding(0);
            flpDados.Name = "flpDados";
            flpDados.Size = new Size(470, 37);
            flpDados.TabIndex = 1;
            // 
            // txtCns
            // 
            txtCns.Location = new Point(3, 6);
            txtCns.Margin = new Padding(3, 6, 3, 6);
            txtCns.Name = "txtCns";
            txtCns.Size = new Size(180, 25);
            txtCns.TabIndex = 0;
            // 
            // lblIbge
            // 
            lblIbge.Anchor = AnchorStyles.Left;
            lblIbge.AutoSize = true;
            lblIbge.Location = new Point(210, 14);
            lblIbge.Margin = new Padding(24, 10, 6, 0);
            lblIbge.Name = "lblIbge";
            lblIbge.Size = new Size(86, 19);
            lblIbge.TabIndex = 1;
            lblIbge.Text = "Código IBGE";
            // 
            // txtIbge
            // 
            txtIbge.Location = new Point(305, 6);
            txtIbge.Margin = new Padding(3, 6, 3, 6);
            txtIbge.Name = "txtIbge";
            txtIbge.Size = new Size(160, 25);
            txtIbge.TabIndex = 2;
            // 
            // grpResp
            // 
            grpResp.AutoSize = true;
            grpResp.Controls.Add(tlpResp);
            grpResp.Dock = DockStyle.Top;
            grpResp.Location = new Point(0, 165);
            grpResp.Margin = new Padding(0, 0, 0, 14);
            grpResp.Name = "grpResp";
            grpResp.Padding = new Padding(14, 8, 14, 14);
            grpResp.Size = new Size(759, 151);
            grpResp.TabIndex = 1;
            grpResp.TabStop = false;
            grpResp.Text = "Responsável";
            // 
            // tlpResp
            // 
            tlpResp.AutoSize = true;
            tlpResp.ColumnCount = 2;
            tlpResp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
            tlpResp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpResp.Controls.Add(lblRespNome, 0, 0);
            tlpResp.Controls.Add(txtRespNome, 1, 0);
            tlpResp.Controls.Add(lblRespCargo, 0, 1);
            tlpResp.Controls.Add(flpResp, 1, 1);
            tlpResp.Dock = DockStyle.Fill;
            tlpResp.Location = new Point(14, 26);
            tlpResp.Name = "tlpResp";
            tlpResp.RowCount = 2;
            tlpResp.RowStyles.Add(new RowStyle());
            tlpResp.RowStyles.Add(new RowStyle());
            tlpResp.Size = new Size(731, 74);
            tlpResp.TabIndex = 0;
            // 
            // lblRespNome
            // 
            lblRespNome.Anchor = AnchorStyles.Left;
            lblRespNome.AutoSize = true;
            lblRespNome.Location = new Point(3, 9);
            lblRespNome.Margin = new Padding(3, 0, 12, 0);
            lblRespNome.Name = "lblRespNome";
            lblRespNome.Size = new Size(46, 19);
            lblRespNome.TabIndex = 0;
            lblRespNome.Text = "Nome";
            // 
            // txtRespNome
            // 
            txtRespNome.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txtRespNome.Location = new Point(153, 6);
            txtRespNome.Margin = new Padding(3, 6, 3, 6);
            txtRespNome.Name = "txtRespNome";
            txtRespNome.Size = new Size(575, 25);
            txtRespNome.TabIndex = 0;
            // 
            // lblRespCargo
            // 
            lblRespCargo.Anchor = AnchorStyles.Left;
            lblRespCargo.AutoSize = true;
            lblRespCargo.Location = new Point(3, 46);
            lblRespCargo.Margin = new Padding(3, 0, 12, 0);
            lblRespCargo.Name = "lblRespCargo";
            lblRespCargo.Size = new Size(46, 19);
            lblRespCargo.TabIndex = 1;
            lblRespCargo.Text = "Cargo";
            // 
            // flpResp
            // 
            flpResp.Anchor = AnchorStyles.Left;
            flpResp.AutoSize = true;
            flpResp.Controls.Add(txtRespCargo);
            flpResp.Controls.Add(lblRespEmail);
            flpResp.Controls.Add(txtRespEmail);
            flpResp.Location = new Point(150, 37);
            flpResp.Margin = new Padding(0);
            flpResp.Name = "flpResp";
            flpResp.Size = new Size(570, 37);
            flpResp.TabIndex = 1;
            // 
            // txtRespCargo
            // 
            txtRespCargo.Location = new Point(3, 6);
            txtRespCargo.Margin = new Padding(3, 6, 3, 6);
            txtRespCargo.Name = "txtRespCargo";
            txtRespCargo.Size = new Size(200, 25);
            txtRespCargo.TabIndex = 0;
            // 
            // lblRespEmail
            // 
            lblRespEmail.Anchor = AnchorStyles.Left;
            lblRespEmail.AutoSize = true;
            lblRespEmail.Location = new Point(230, 14);
            lblRespEmail.Margin = new Padding(24, 10, 6, 0);
            lblRespEmail.Name = "lblRespEmail";
            lblRespEmail.Size = new Size(47, 19);
            lblRespEmail.TabIndex = 1;
            lblRespEmail.Text = "E-mail";
            // 
            // txtRespEmail
            // 
            txtRespEmail.Location = new Point(286, 6);
            txtRespEmail.Margin = new Padding(3, 6, 3, 6);
            txtRespEmail.Name = "txtRespEmail";
            txtRespEmail.Size = new Size(280, 25);
            txtRespEmail.TabIndex = 2;
            // 
            // grpContrato
            // 
            grpContrato.AutoSize = true;
            grpContrato.Controls.Add(tlpContrato);
            grpContrato.Dock = DockStyle.Top;
            grpContrato.Location = new Point(0, 330);
            grpContrato.Margin = new Padding(0, 0, 0, 14);
            grpContrato.Name = "grpContrato";
            grpContrato.Padding = new Padding(14, 8, 14, 14);
            grpContrato.Size = new Size(759, 114);
            grpContrato.TabIndex = 2;
            grpContrato.TabStop = false;
            grpContrato.Text = "Contrato";
            // 
            // tlpContrato
            // 
            tlpContrato.AutoSize = true;
            tlpContrato.ColumnCount = 2;
            tlpContrato.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
            tlpContrato.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpContrato.Controls.Add(lblTipoServico, 0, 0);
            tlpContrato.Controls.Add(cboTipoServico, 1, 0);
            tlpContrato.Controls.Add(lblValorMensal, 0, 1);
            tlpContrato.Controls.Add(flpValores, 1, 1);
            tlpContrato.Dock = DockStyle.Fill;
            tlpContrato.Location = new Point(14, 26);
            tlpContrato.Name = "tlpContrato";
            tlpContrato.RowCount = 2;
            tlpContrato.RowStyles.Add(new RowStyle());
            tlpContrato.RowStyles.Add(new RowStyle());
            tlpContrato.Size = new Size(731, 74);
            tlpContrato.TabIndex = 0;
            // 
            // lblTipoServico
            // 
            lblTipoServico.Anchor = AnchorStyles.Left;
            lblTipoServico.AutoSize = true;
            lblTipoServico.Location = new Point(3, 9);
            lblTipoServico.Margin = new Padding(3, 0, 12, 0);
            lblTipoServico.Name = "lblTipoServico";
            lblTipoServico.Size = new Size(100, 19);
            lblTipoServico.TabIndex = 0;
            lblTipoServico.Text = "Tipo de serviço";
            // 
            // cboTipoServico
            // 
            cboTipoServico.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            cboTipoServico.FormattingEnabled = true;
            cboTipoServico.Location = new Point(153, 6);
            cboTipoServico.Margin = new Padding(3, 6, 3, 6);
            cboTipoServico.MaxLength = 80;
            cboTipoServico.Name = "cboTipoServico";
            cboTipoServico.Size = new Size(575, 25);
            cboTipoServico.TabIndex = 0;
            // 
            // lblValorMensal
            // 
            lblValorMensal.Anchor = AnchorStyles.Left;
            lblValorMensal.AutoSize = true;
            lblValorMensal.Location = new Point(3, 46);
            lblValorMensal.Margin = new Padding(3, 0, 12, 0);
            lblValorMensal.Name = "lblValorMensal";
            lblValorMensal.Size = new Size(105, 19);
            lblValorMensal.TabIndex = 1;
            lblValorMensal.Text = "Valor mensal (R$)";
            // 
            // flpValores
            // 
            flpValores.Anchor = AnchorStyles.Left;
            flpValores.AutoSize = true;
            flpValores.Controls.Add(nudValorMensal);
            flpValores.Controls.Add(lblValorFuturo);
            flpValores.Controls.Add(nudValorFuturo);
            flpValores.Location = new Point(150, 37);
            flpValores.Margin = new Padding(0);
            flpValores.Name = "flpValores";
            flpValores.Size = new Size(470, 37);
            flpValores.TabIndex = 1;
            // 
            // nudValorMensal
            // 
            nudValorMensal.DecimalPlaces = 2;
            nudValorMensal.Increment = new decimal(new int[] { 10, 0, 0, 0 });
            nudValorMensal.Location = new Point(3, 6);
            nudValorMensal.Margin = new Padding(3, 6, 3, 6);
            nudValorMensal.Maximum = new decimal(new int[] { 100000000, 0, 0, 0 });
            nudValorMensal.Name = "nudValorMensal";
            nudValorMensal.Size = new Size(130, 25);
            nudValorMensal.TabIndex = 0;
            nudValorMensal.TextAlign = HorizontalAlignment.Right;
            nudValorMensal.ThousandsSeparator = true;
            // 
            // lblValorFuturo
            // 
            lblValorFuturo.Anchor = AnchorStyles.Left;
            lblValorFuturo.AutoSize = true;
            lblValorFuturo.Location = new Point(160, 14);
            lblValorFuturo.Margin = new Padding(24, 10, 6, 0);
            lblValorFuturo.Name = "lblValorFuturo";
            lblValorFuturo.Size = new Size(150, 19);
            lblValorFuturo.TabIndex = 1;
            lblValorFuturo.Text = "Valor mensal futuro (R$)";
            // 
            // nudValorFuturo
            // 
            nudValorFuturo.DecimalPlaces = 2;
            nudValorFuturo.Increment = new decimal(new int[] { 10, 0, 0, 0 });
            nudValorFuturo.Location = new Point(340, 6);
            nudValorFuturo.Margin = new Padding(3, 6, 3, 6);
            nudValorFuturo.Maximum = new decimal(new int[] { 100000000, 0, 0, 0 });
            nudValorFuturo.Name = "nudValorFuturo";
            nudValorFuturo.Size = new Size(130, 25);
            nudValorFuturo.TabIndex = 2;
            nudValorFuturo.TextAlign = HorizontalAlignment.Right;
            nudValorFuturo.ThousandsSeparator = true;
            // 
            // grpLicenca
            // 
            grpLicenca.Controls.Add(tlpLicenca);
            grpLicenca.Dock = DockStyle.Fill;
            grpLicenca.Location = new Point(0, 458);
            grpLicenca.Margin = new Padding(0);
            grpLicenca.Name = "grpLicenca";
            grpLicenca.Padding = new Padding(14, 8, 14, 14);
            grpLicenca.Size = new Size(759, 220);
            grpLicenca.TabIndex = 3;
            grpLicenca.TabStop = false;
            grpLicenca.Text = "Licença";
            // 
            // tlpLicenca
            // 
            tlpLicenca.ColumnCount = 2;
            tlpLicenca.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
            tlpLicenca.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLicenca.Controls.Add(lblPeriodo, 0, 0);
            tlpLicenca.Controls.Add(flpPeriodo, 1, 0);
            tlpLicenca.Controls.Add(chkVincular, 1, 1);
            tlpLicenca.Controls.Add(lblModelos, 0, 2);
            tlpLicenca.Controls.Add(clbModelos, 1, 2);
            tlpLicenca.Dock = DockStyle.Fill;
            tlpLicenca.Location = new Point(14, 26);
            tlpLicenca.Name = "tlpLicenca";
            tlpLicenca.RowCount = 3;
            tlpLicenca.RowStyles.Add(new RowStyle());
            tlpLicenca.RowStyles.Add(new RowStyle());
            tlpLicenca.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpLicenca.Size = new Size(731, 180);
            tlpLicenca.TabIndex = 0;
            // 
            // lblPeriodo
            // 
            lblPeriodo.Anchor = AnchorStyles.Left;
            lblPeriodo.AutoSize = true;
            lblPeriodo.Location = new Point(3, 9);
            lblPeriodo.Margin = new Padding(3, 0, 12, 0);
            lblPeriodo.Name = "lblPeriodo";
            lblPeriodo.Size = new Size(128, 19);
            lblPeriodo.TabIndex = 0;
            lblPeriodo.Text = "Período de validade";
            // 
            // flpPeriodo
            // 
            flpPeriodo.Anchor = AnchorStyles.Left;
            flpPeriodo.AutoSize = true;
            flpPeriodo.Controls.Add(dtpInicio);
            flpPeriodo.Controls.Add(lblAte);
            flpPeriodo.Controls.Add(dtpFim);
            flpPeriodo.Controls.Add(lblCompetencia);
            flpPeriodo.Controls.Add(txtCompetencia);
            flpPeriodo.Location = new Point(150, 0);
            flpPeriodo.Margin = new Padding(0);
            flpPeriodo.Name = "flpPeriodo";
            flpPeriodo.Size = new Size(573, 37);
            flpPeriodo.TabIndex = 0;
            // 
            // dtpInicio
            // 
            dtpInicio.Format = DateTimePickerFormat.Short;
            dtpInicio.Location = new Point(3, 6);
            dtpInicio.Margin = new Padding(3, 6, 3, 6);
            dtpInicio.Name = "dtpInicio";
            dtpInicio.ShowCheckBox = true;
            dtpInicio.Size = new Size(150, 25);
            dtpInicio.TabIndex = 0;
            dtpInicio.ValueChanged += dtpPeriodo_ValueChanged;
            // 
            // lblAte
            // 
            lblAte.Anchor = AnchorStyles.Left;
            lblAte.AutoSize = true;
            lblAte.Location = new Point(165, 14);
            lblAte.Margin = new Padding(9, 10, 9, 0);
            lblAte.Name = "lblAte";
            lblAte.Size = new Size(28, 19);
            lblAte.TabIndex = 1;
            lblAte.Text = "até";
            // 
            // dtpFim
            // 
            dtpFim.Format = DateTimePickerFormat.Short;
            dtpFim.Location = new Point(205, 6);
            dtpFim.Margin = new Padding(3, 6, 3, 6);
            dtpFim.Name = "dtpFim";
            dtpFim.ShowCheckBox = true;
            dtpFim.Size = new Size(150, 25);
            dtpFim.TabIndex = 2;
            dtpFim.ValueChanged += dtpPeriodo_ValueChanged;
            // 
            // lblCompetencia
            // 
            lblCompetencia.Anchor = AnchorStyles.Left;
            lblCompetencia.AutoSize = true;
            lblCompetencia.Location = new Point(382, 14);
            lblCompetencia.Margin = new Padding(24, 10, 6, 0);
            lblCompetencia.Name = "lblCompetencia";
            lblCompetencia.Size = new Size(89, 19);
            lblCompetencia.TabIndex = 3;
            lblCompetencia.Text = "Competência";
            // 
            // txtCompetencia
            // 
            txtCompetencia.Location = new Point(480, 6);
            txtCompetencia.Margin = new Padding(3, 6, 3, 6);
            txtCompetencia.Name = "txtCompetencia";
            txtCompetencia.ReadOnly = true;
            txtCompetencia.Size = new Size(90, 25);
            txtCompetencia.TabIndex = 3;
            txtCompetencia.TabStop = false;
            txtCompetencia.TextAlign = HorizontalAlignment.Center;
            // 
            // chkVincular
            // 
            chkVincular.Anchor = AnchorStyles.Left;
            chkVincular.AutoSize = true;
            chkVincular.Enabled = false;
            chkVincular.Location = new Point(153, 41);
            chkVincular.Margin = new Padding(3, 4, 3, 4);
            chkVincular.Name = "chkVincular";
            chkVincular.Size = new Size(346, 23);
            chkVincular.TabIndex = 1;
            chkVincular.Text = "Vincular a um computador (use “Colar solicitação…”)";
            chkVincular.UseVisualStyleBackColor = true;
            // 
            // lblModelos
            // 
            lblModelos.AutoSize = true;
            lblModelos.Location = new Point(3, 80);
            lblModelos.Margin = new Padding(3, 12, 12, 0);
            lblModelos.Name = "lblModelos";
            lblModelos.Size = new Size(82, 38);
            lblModelos.TabIndex = 2;
            lblModelos.Text = "Modelos contratados";
            // 
            // clbModelos
            // 
            clbModelos.CheckOnClick = true;
            clbModelos.Dock = DockStyle.Fill;
            clbModelos.FormattingEnabled = true;
            clbModelos.IntegralHeight = false;
            clbModelos.Location = new Point(153, 74);
            clbModelos.Margin = new Padding(3, 6, 3, 3);
            clbModelos.MinimumSize = new Size(0, 110);
            clbModelos.Name = "clbModelos";
            clbModelos.Size = new Size(575, 110);
            clbModelos.TabIndex = 2;
            // 
            // flpAcoes
            // 
            flpAcoes.AutoSize = true;
            flpAcoes.Controls.Add(btnEmitir);
            flpAcoes.Controls.Add(btnSalvar);
            flpAcoes.Dock = DockStyle.Top;
            flpAcoes.FlowDirection = FlowDirection.RightToLeft;
            flpAcoes.Location = new Point(16, 684);
            flpAcoes.Margin = new Padding(0);
            flpAcoes.Name = "flpAcoes";
            flpAcoes.Size = new Size(1071, 46);
            flpAcoes.TabIndex = 2;
            // 
            // btnEmitir
            // 
            btnEmitir.AutoSize = true;
            btnEmitir.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnEmitir.BackColor = Color.FromArgb(21, 101, 192);
            btnEmitir.FlatAppearance.BorderSize = 0;
            btnEmitir.FlatStyle = FlatStyle.Flat;
            btnEmitir.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnEmitir.ForeColor = Color.White;
            btnEmitir.Location = new Point(868, 3);
            btnEmitir.Margin = new Padding(12, 3, 3, 3);
            btnEmitir.MinimumSize = new Size(200, 40);
            btnEmitir.Name = "btnEmitir";
            btnEmitir.Padding = new Padding(10, 0, 10, 0);
            btnEmitir.Size = new Size(200, 40);
            btnEmitir.TabIndex = 0;
            btnEmitir.Text = "Emitir licença (.lic)…";
            btnEmitir.UseVisualStyleBackColor = false;
            btnEmitir.Click += btnEmitir_Click;
            // 
            // btnSalvar
            // 
            btnSalvar.AutoSize = true;
            btnSalvar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnSalvar.Location = new Point(722, 3);
            btnSalvar.MinimumSize = new Size(110, 34);
            btnSalvar.Name = "btnSalvar";
            btnSalvar.Padding = new Padding(10, 0, 10, 0);
            btnSalvar.Size = new Size(131, 34);
            btnSalvar.TabIndex = 1;
            btnSalvar.Text = "Salvar cadastro";
            btnSalvar.UseVisualStyleBackColor = true;
            btnSalvar.Click += btnSalvar_Click;
            // 
            // lblStatus
            // 
            lblStatus.AutoEllipsis = true;
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.ForeColor = SystemColors.GrayText;
            lblStatus.Location = new Point(19, 730);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(1065, 34);
            lblStatus.TabIndex = 3;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlRolagem
            // 
            pnlRolagem.AutoScroll = true;
            pnlRolagem.AutoScrollMinSize = new Size(960, 760);
            pnlRolagem.Controls.Add(tlpRaiz);
            pnlRolagem.Dock = DockStyle.Fill;
            pnlRolagem.Location = new Point(0, 0);
            pnlRolagem.Name = "pnlRolagem";
            pnlRolagem.Size = new Size(1160, 700);
            pnlRolagem.TabIndex = 0;
            // 
            // pnlRodape
            // 
            pnlRodape.Controls.Add(lblStatus);
            pnlRodape.Controls.Add(flpAcoes);
            pnlRodape.Dock = DockStyle.Bottom;
            pnlRodape.Location = new Point(0, 700);
            pnlRodape.Name = "pnlRodape";
            pnlRodape.Padding = new Padding(16, 12, 16, 0);
            pnlRodape.Size = new Size(1160, 100);
            pnlRodape.TabIndex = 1;
            // 
            // EmissorForm
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1160, 800);
            Controls.Add(pnlRolagem);
            Controls.Add(pnlRodape);
            Font = new Font("Segoe UI", 10F);
            MinimumSize = new Size(980, 640);
            Name = "EmissorForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Emissor de Licenças — GeneratorJS";
            tlpRaiz.ResumeLayout(false);
            tlpRaiz.PerformLayout();
            grpChave.ResumeLayout(false);
            tlpChave.ResumeLayout(false);
            tlpChave.PerformLayout();
            flpChave.ResumeLayout(false);
            flpChave.PerformLayout();
            tlpCorpo.ResumeLayout(false);
            grpCartorios.ResumeLayout(false);
            tlpLista.ResumeLayout(false);
            tlpLista.PerformLayout();
            flpListaBotoes.ResumeLayout(false);
            flpListaBotoes.PerformLayout();
            tlpDireita.ResumeLayout(false);
            tlpDireita.PerformLayout();
            grpDados.ResumeLayout(false);
            grpDados.PerformLayout();
            tlpDados.ResumeLayout(false);
            tlpDados.PerformLayout();
            flpDados.ResumeLayout(false);
            flpDados.PerformLayout();
            grpResp.ResumeLayout(false);
            grpResp.PerformLayout();
            tlpResp.ResumeLayout(false);
            tlpResp.PerformLayout();
            flpResp.ResumeLayout(false);
            flpResp.PerformLayout();
            grpContrato.ResumeLayout(false);
            grpContrato.PerformLayout();
            tlpContrato.ResumeLayout(false);
            tlpContrato.PerformLayout();
            flpValores.ResumeLayout(false);
            flpValores.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)nudValorMensal).EndInit();
            ((System.ComponentModel.ISupportInitialize)nudValorFuturo).EndInit();
            grpLicenca.ResumeLayout(false);
            tlpLicenca.ResumeLayout(false);
            tlpLicenca.PerformLayout();
            flpPeriodo.ResumeLayout(false);
            flpPeriodo.PerformLayout();
            flpAcoes.ResumeLayout(false);
            flpAcoes.PerformLayout();
            pnlRolagem.ResumeLayout(false);
            pnlRodape.ResumeLayout(false);
            pnlRodape.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlRolagem;
        private Panel pnlRodape;
        private TableLayoutPanel tlpRaiz;
        private GroupBox grpChave;
        private TableLayoutPanel tlpChave;
        private TextBox txtChavePrivada;
        private FlowLayoutPanel flpChave;
        private Button btnProcurarChave;
        private Button btnGerarChaves;
        private Button btnCopiarPublica;
        private TableLayoutPanel tlpCorpo;
        private GroupBox grpCartorios;
        private TableLayoutPanel tlpLista;
        private ListBox lstCartorios;
        private FlowLayoutPanel flpListaBotoes;
        private Button btnNovo;
        private Button btnExcluir;
        private Button btnSolicitacao;
        private Button btnAbrirReq;
        private TableLayoutPanel tlpDireita;
        private GroupBox grpDados;
        private TableLayoutPanel tlpDados;
        private FlowLayoutPanel flpDados;
        private System.Windows.Forms.Label lblNome;
        private TextBox txtNome;
        private System.Windows.Forms.Label lblCns;
        private TextBox txtCns;
        private System.Windows.Forms.Label lblIbge;
        private TextBox txtIbge;
        private GroupBox grpResp;
        private TableLayoutPanel tlpResp;
        private FlowLayoutPanel flpResp;
        private System.Windows.Forms.Label lblRespNome;
        private TextBox txtRespNome;
        private System.Windows.Forms.Label lblRespCargo;
        private TextBox txtRespCargo;
        private System.Windows.Forms.Label lblRespEmail;
        private TextBox txtRespEmail;
        private GroupBox grpContrato;
        private TableLayoutPanel tlpContrato;
        private System.Windows.Forms.Label lblTipoServico;
        private ComboBox cboTipoServico;
        private System.Windows.Forms.Label lblValorMensal;
        private FlowLayoutPanel flpValores;
        private NumericUpDown nudValorMensal;
        private System.Windows.Forms.Label lblValorFuturo;
        private NumericUpDown nudValorFuturo;
        private GroupBox grpLicenca;
        private TableLayoutPanel tlpLicenca;
        private System.Windows.Forms.Label lblPeriodo;
        private FlowLayoutPanel flpPeriodo;
        private DateTimePicker dtpInicio;
        private System.Windows.Forms.Label lblAte;
        private System.Windows.Forms.Label lblCompetencia;
        private TextBox txtCompetencia;
        private DateTimePicker dtpFim;
        private CheckBox chkVincular;
        private System.Windows.Forms.Label lblModelos;
        private CheckedListBox clbModelos;
        private FlowLayoutPanel flpAcoes;
        private Button btnEmitir;
        private Button btnSalvar;
        private System.Windows.Forms.Label lblStatus;
    }
}