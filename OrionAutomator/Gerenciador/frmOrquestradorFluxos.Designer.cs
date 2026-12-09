namespace OrionAutomator.Gerenciador
{
    partial class frmOrquestradorFluxos
    {
        /// <summary>Variável de designer necessária.</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>Limpar os recursos que estão sendo usados.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Código gerado pelo Designer de Windows Forms

        /// <summary>Método necessário para suporte ao Designer - não modifique o conteúdo deste método com o editor de código.</summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            _web = new Microsoft.Web.WebView2.WinForms.WebView2();
            _tmrRegras = new System.Windows.Forms.Timer(components);
            ((System.ComponentModel.ISupportInitialize)_web).BeginInit();
            SuspendLayout();
            // 
            // _web
            // 
            _web.AllowExternalDrop = true;
            _web.CreationProperties = null;
            _web.DefaultBackgroundColor = System.Drawing.Color.White;
            _web.Dock = System.Windows.Forms.DockStyle.Fill;
            _web.Location = new System.Drawing.Point(0, 0);
            _web.Name = "_web";
            _web.Size = new System.Drawing.Size(1360, 820);
            _web.TabIndex = 0;
            _web.ZoomFactor = 1D;
            // 
            // ShellForm
            // 
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1360, 820);
            Controls.Add(_web);
            MinimumSize = new System.Drawing.Size(1040, 640);
            Name = "ShellForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "Orion Automator";
            ((System.ComponentModel.ISupportInitialize)_web).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Microsoft.Web.WebView2.WinForms.WebView2 _web;
        private System.Windows.Forms.Timer _tmrRegras;
    }
}
