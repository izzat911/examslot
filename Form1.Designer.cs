namespace ExamSlot.Admin;

partial class Form1
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    private ExamSlot.Admin.Controls.DoubleBufferedPanel topbarPanel = null!;
    private ExamSlot.Admin.Controls.DoubleBufferedPanel contentHostPanel = null!;
    private ExamSlot.Admin.Controls.DoubleBufferedPanel footerPanel = null!;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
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
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        this.components = new System.ComponentModel.Container();
        this.topbarPanel = new ExamSlot.Admin.Controls.DoubleBufferedPanel();
        this.contentHostPanel = new ExamSlot.Admin.Controls.DoubleBufferedPanel();
        this.footerPanel = new ExamSlot.Admin.Controls.DoubleBufferedPanel();
        this.SuspendLayout();

        // topbarPanel
        this.topbarPanel.Dock = System.Windows.Forms.DockStyle.Top;
        this.topbarPanel.Location = new System.Drawing.Point(0, 0);
        this.topbarPanel.Name = "topbarPanel";
        this.topbarPanel.Size = new System.Drawing.Size(1300, 62);
        this.topbarPanel.TabIndex = 0;

        // footerPanel
        this.footerPanel.Dock = System.Windows.Forms.DockStyle.Bottom;
        this.footerPanel.Location = new System.Drawing.Point(0, 746);
        this.footerPanel.Name = "footerPanel";
        this.footerPanel.Size = new System.Drawing.Size(1300, 50);
        this.footerPanel.TabIndex = 1;

        // contentHostPanel
        this.contentHostPanel.Dock = System.Windows.Forms.DockStyle.Fill;
        this.contentHostPanel.Location = new System.Drawing.Point(0, 62);
        this.contentHostPanel.Name = "contentHostPanel";
        this.contentHostPanel.Size = new System.Drawing.Size(1300, 684);
        this.contentHostPanel.TabIndex = 2;

        // Form1
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.ClientSize = new System.Drawing.Size(1220, 740);
        this.MinimumSize = new System.Drawing.Size(1040, 640);
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        this.Controls.Add(this.contentHostPanel);
        this.Controls.Add(this.footerPanel);
        this.Controls.Add(this.topbarPanel);
        this.Name = "Form1";
        this.Text = "EXAMSLOT — Admin Portal";
        this.ResumeLayout(false);
    }

    #endregion
}
