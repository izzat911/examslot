using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Smoothly animated modal dialog for adding a new branch with duplicate validation.
/// </summary>
public sealed class AddBranchDialog : Form
{
    private readonly AdminStore _store;

    private TextBox _idBox = null!;
    private TextBox _nameBox = null!;
    private TextBox _locationBox = null!;
    private Label _errorLabel = null!;
    private RoundedPanel _errorBanner = null!;

    public BranchItem? CreatedBranch { get; private set; }

    public AddBranchDialog(AdminStore store)
    {
        _store = store;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.PanelBurgundy;
        ForeColor = ExamSlotTheme.LightText;
        ClientSize = new Size(470, 440);
        DoubleBuffered = true;
        Padding = new Padding(1);

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.ControlBorder, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi();
        AcceptButton = null;
    }

    private void BuildUi()
    {
        var container = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.PanelBurgundy,
            Padding = new Padding(32, 28, 32, 26)
        };

        var eyebrow = new Label
        {
            Text = "ACADEMIC STRUCTURE",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.RoseAccent,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 26)
        };

        var title = new Label
        {
            Text = "Add New Branch",
            Font = ExamSlotTheme.CreateDisplayFont(21f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 44)
        };

        var subtitle = new Label
        {
            Text = "Register a new branch with a unique ID and campus location.",
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 82)
        };

        var idGroup = CreateInputField("BRANCH ID", "e.g. BR-107 or AI", 122, out _idBox);
        _idBox.CharacterCasing = CharacterCasing.Upper;
        _idBox.MaxLength = 16;

        var nameGroup = CreateInputField("BRANCH NAME", "e.g. Artificial Intelligence", 192, out _nameBox);
        _nameBox.MaxLength = 80;

        var locGroup = CreateInputField("LOCATION", "e.g. Block C · Computing Wing", 262, out _locationBox);
        _locationBox.MaxLength = 80;

        _errorBanner = new RoundedPanel
        {
            Location = new Point(32, 334),
            Size = new Size(406, 36),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.ClashBg,
            BorderColor = ExamSlotTheme.ClashBorder,
            Visible = false
        };
        _errorLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.6f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.ClashText,
            AutoSize = false,
            Size = new Size(382, 28),
            Location = new Point(12, 4),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
        _errorBanner.Controls.Add(_errorLabel);

        var btnCancel = ExamSlotTheme.CreateSecondaryButton("Cancel", 9.5f);
        btnCancel.Size = new Size(106, 38);
        btnCancel.Location = new Point(204, 380);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnSave = ExamSlotTheme.CreatePrimaryButton("Save Branch", 9.5f);
        btnSave.Size = new Size(122, 38);
        btnSave.Location = new Point(316, 380);
        btnSave.Click += (_, _) => SubmitBranch();

        CancelButton = btnCancel;
        AcceptButton = btnSave;

        container.Controls.AddRange(new Control[]
        {
            eyebrow, title, subtitle,
            idGroup, nameGroup, locGroup,
            _errorBanner,
            btnCancel, btnSave
        });

        Controls.Add(container);
    }

    private Control CreateInputField(string labelText, string placeholder, int top, out TextBox box)
    {
        var panel = new DoubleBufferedPanel
        {
            Location = new Point(32, top),
            Size = new Size(406, 62),
            BackColor = ExamSlotTheme.PanelBurgundy
        };

        var label = new Label
        {
            Text = labelText,
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.MutedLabel,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 0)
        };

        var inputShell = new RoundedPanel
        {
            Location = new Point(0, 20),
            Size = new Size(406, 38),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            BorderColor = ExamSlotTheme.ControlBorder
        };

        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(10f, FontStyle.Regular),
            Location = new Point(12, 9),
            Width = 380,
            PlaceholderText = placeholder
        };

        var capturedShell = inputShell;
        box.Enter += (_, _) =>
        {
            capturedShell.BorderColor = ExamSlotTheme.ChampagnePrimary;
            capturedShell.Invalidate();
        };
        box.Leave += (_, _) =>
        {
            capturedShell.BorderColor = ExamSlotTheme.ControlBorder;
            capturedShell.Invalidate();
        };

        inputShell.Controls.Add(box);
        panel.Controls.Add(label);
        panel.Controls.Add(inputShell);
        return panel;
    }

    private async void SubmitBranch()
    {
        Enabled = false;
        var (ok, message, branch) = await _store.AddBranchAsync(_idBox.Text, _nameBox.Text, _locationBox.Text);
        if (IsDisposed) return;
        Enabled = true;
        if (!ok)
        {
            _errorLabel.Text = message;
            _errorBanner.Visible = true;
            _errorBanner.PlayReveal(delayMs: 0, durationMs: 180, slidePixels: 6);
            return;
        }

        CreatedBranch = branch;
        DialogResult = DialogResult.OK;
        Close();
    }
}
