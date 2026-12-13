using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Clean, themed confirmation dialog for soft-deleting a branch.
/// </summary>
public sealed class ConfirmActionDialog : Form
{
    public ConfirmActionDialog(string titleText, string messageText, string confirmButtonText)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.PanelBurgundy;
        ForeColor = ExamSlotTheme.LightText;
        ClientSize = new Size(450, 248);
        DoubleBuffered = true;

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.ClashBorder, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        var eyebrow = new Label
        {
            Text = "CONFIRMATION REQUIRED",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.ClashText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 26)
        };

        var title = new Label
        {
            Text = titleText,
            Font = ExamSlotTheme.CreateDisplayFont(19f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, 46)
        };

        var message = new Label
        {
            Text = messageText,
            Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            MaximumSize = new Size(390, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 90)
        };

        var btnCancel = ExamSlotTheme.CreateSecondaryButton("Cancel", 9.2f);
        btnCancel.Size = new Size(106, 38);
        btnCancel.Location = new Point(156, 184);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnConfirm = new AnimatedButton
        {
            Text = confirmButtonText,
            Size = new Size(152, 38),
            Location = new Point(268, 184),
            CornerRadius = 8,
            HasBorder = true,
            NormalBackColor = ExamSlotTheme.ClashBg,
            HoverBackColor = ColorTranslator.FromHtml("#7d2036"),
            NormalForeColor = ExamSlotTheme.ClashText,
            HoverForeColor = Color.White,
            NormalBorderColor = ExamSlotTheme.ClashBorder,
            HoverBorderColor = ExamSlotTheme.ClashText,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Bold)
        };
        btnConfirm.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };

        CancelButton = btnCancel;
        AcceptButton = btnConfirm;

        Controls.AddRange(new Control[] { eyebrow, title, message, btnCancel, btnConfirm });
    }
}
