namespace DataAnalyzer;

partial class MainForm
{
    /// <summary>Required designer variable.</summary>
    private System.ComponentModel.IContainer? components = null;

    /// <summary>Clean up any resources being used.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    /// Required method for Designer support - do not modify
    /// the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        _web = new Microsoft.Web.WebView2.WinForms.WebView2();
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
        _web.Size = new System.Drawing.Size(1344, 781);
        _web.TabIndex = 0;
        _web.ZoomFactor = 1D;
        // 
        // MainForm
        // 
        AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        ClientSize = new System.Drawing.Size(1344, 781);
        Controls.Add(_web);
        MinimumSize = new System.Drawing.Size(1080, 680);
        Name = "MainForm";
        StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        Text = "DataAnalyzer";
        ((System.ComponentModel.ISupportInitialize)_web).EndInit();
        ResumeLayout(false);
    }

    #endregion

    private Microsoft.Web.WebView2.WinForms.WebView2 _web;
}
