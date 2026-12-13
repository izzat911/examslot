using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Standalone Administrator Sign-In screen matching the ExamSlot burgundy, champagne,
/// and cream aesthetic. Clearly labeled as Offline Demo Mode using SampleAdminStore
/// until backend authentication is connected.
/// </summary>
public sealed class AdminLoginForm : Form
{
    private readonly SampleAdminStore _store;

    private TextBox _emailBox = null!;
    private TextBox _passwordBox = null!;
    private Label _errorLabel = null!;
    private AnimatedButton _signInBtn = null!;
    private AnimatedButton _togglePwdBtn = null!;
    private bool _passwordVisible;

    public AdminLoginForm(SampleAdminStore store)
    {
        _store = store;

        Text = "EXAMSLOT — Administrator Sign In";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = ExamSlotTheme.ShellBackground;
        ForeColor = ExamSlotTheme.LightText;
        ClientSize = new Size(540, 578);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Regular);

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.DrawerAccentBorder, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi();
        WinFormsAnimator.EnableSmoothDialogTransitions(this, openDurationMs: 210, closeDurationMs: 140);
    }

    private void BuildUi()
    {
        var topStrip = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = ExamSlotTheme.TopbarBackground,
            Padding = new Padding(26, 0, 20, 0)
        };
        topStrip.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.TopbarBorder, 1);
            e.Graphics.DrawLine(pen, 0, topStrip.Height - 1, topStrip.Width, topStrip.Height - 1);
        };

        var brand = new Label
        {
            Text = "EXAMSLOT",
            Font = ExamSlotTheme.CreateDisplayFont(15.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(26, 13)
        };

        var closeBtn = ExamSlotTheme.CreateSecondaryButton("Exit", 8.6f);
        closeBtn.Size = new Size(68, 30);
        closeBtn.Location = new Point(ClientSize.Width - 92, 13);
        closeBtn.NormalBackColor = ExamSlotTheme.TopbarBackground;
        closeBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        topStrip.Controls.AddRange(new Control[] { brand, closeBtn });

        var card = new RoundedPanel
        {
            Location = new Point(28, 76),
            Size = new Size(ClientSize.Width - 56, ClientSize.Height - 98),
            CornerRadius = 14,
            FillColor = ExamSlotTheme.PanelBurgundy,
            HoverFillColor = ExamSlotTheme.PanelBurgundy,
            BorderColor = ExamSlotTheme.SubtleBorder,
            HoverBorderColor = ExamSlotTheme.SubtleBorder,
            Padding = new Padding(28, 24, 28, 24)
        };

        var demoBadge = new Label
        {
            Text = "OFFLINE DEMO MODE · SAMPLE DATA ONLY",
            Font = ExamSlotTheme.CreateUiFont(7.8f, FontStyle.Bold),
            BackColor = ExamSlotTheme.PendingBg,
            ForeColor = ExamSlotTheme.PendingText,
            AutoSize = true,
            Padding = new Padding(9, 4, 9, 4),
            Location = new Point(28, 24),
            UseMnemonic = false
        };

        var heading = new Label
        {
            Text = "Administrator Sign In",
            Font = ExamSlotTheme.CreateDisplayFont(20f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(26, 56)
        };

        var subtitle = new Label
        {
            Text = "Temporary offline demo login for UI preview. Backend authentication will replace this before production.",
            Font = ExamSlotTheme.CreateUiFont(8.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            MaximumSize = new Size(card.Width - 56, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, 100)
        };

        var demoNoticeBox = new RoundedPanel
        {
            Location = new Point(28, 146),
            Size = new Size(card.Width - 56, 68),
            CornerRadius = 9,
            FillColor = ExamSlotTheme.CardSurface,
            HoverFillColor = ExamSlotTheme.CardSurface,
            BorderColor = ExamSlotTheme.ControlBorder,
            HoverBorderColor = ExamSlotTheme.DrawerAccentBorder
        };

        var demoNoticeTitle = new Label
        {
            Text = "DEMO ADMIN ACCOUNT (STUDENT ACCOUNTS REJECTED)",
            Font = ExamSlotTheme.CreateUiFont(7.6f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.RoseAccent,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(14, 10)
        };

        var demoCredLabel = new Label
        {
            Text = $"{SampleAdminStore.DemoAdminEmail}  /  {SampleAdminStore.DemoAdminPassword}",
            Font = ExamSlotTheme.CreateUiFont(8.7f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.ChampagnePrimary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(14, 34)
        };

        var fillDemoBtn = ExamSlotTheme.CreateSecondaryButton("Use Demo", 8.2f);
        fillDemoBtn.Size = new Size(92, 28);
        fillDemoBtn.Location = new Point(demoNoticeBox.Width - 104, 22);
        fillDemoBtn.Click += (_, _) =>
        {
            _emailBox.Text = SampleAdminStore.DemoAdminEmail;
            _passwordBox.Text = SampleAdminStore.DemoAdminPassword;
            _errorLabel.Text = string.Empty;
            _passwordBox.Focus();
        };

        demoNoticeBox.Controls.AddRange(new Control[] { demoNoticeTitle, demoCredLabel, fillDemoBtn });

        var emailLbl = CreateFieldLabel("ADMINISTRATOR EMAIL", 28, 232);
        var emailShell = CreateInputShell(28, 252, card.Width - 56, out _emailBox);
        _emailBox.PlaceholderText = "admin.test@gmail.com";

        var pwdLbl = CreateFieldLabel("PASSWORD", 28, 306);
        var pwdShell = CreateInputShell(28, 326, card.Width - 56, out _passwordBox, rightInset: 68);
        _passwordBox.UseSystemPasswordChar = true;
        _passwordBox.PlaceholderText = "Enter password";

        _togglePwdBtn = ExamSlotTheme.CreateSecondaryButton("Show", 8f);
        _togglePwdBtn.Size = new Size(56, 26);
        _togglePwdBtn.Location = new Point(pwdShell.Width - 63, 6);
        _togglePwdBtn.Click += (_, _) =>
        {
            _passwordVisible = !_passwordVisible;
            _passwordBox.UseSystemPasswordChar = !_passwordVisible;
            _togglePwdBtn.Text = _passwordVisible ? "Hide" : "Show";
        };
        pwdShell.Controls.Add(_togglePwdBtn);

        _errorLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.6f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.ClashText,
            MaximumSize = new Size(card.Width - 56, 42),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, 372)
        };

        _signInBtn = ExamSlotTheme.CreatePrimaryButton("Sign In to Admin Portal", 9.8f);
        _signInBtn.Size = new Size(card.Width - 56, 42);
        _signInBtn.Location = new Point(28, 418);
        _signInBtn.Click += (_, _) => AttemptSignIn();

        AcceptButton = _signInBtn;
        CancelButton = closeBtn;

        card.Controls.AddRange(new Control[]
        {
            demoBadge,
            heading,
            subtitle,
            demoNoticeBox,
            emailLbl,
            emailShell,
            pwdLbl,
            pwdShell,
            _errorLabel,
            _signInBtn
        });

        Controls.Add(topStrip);
        Controls.Add(card);
    }

    private void AttemptSignIn()
    {
        var (ok, message, _) = _store.AuthenticateDemoAdmin(_emailBox.Text, _passwordBox.Text);
        if (!ok)
        {
            _errorLabel.Text = message;
            return;
        }

        _errorLabel.Text = string.Empty;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static Label CreateFieldLabel(string text, int x, int y) => new()
    {
        Text = text,
        Font = ExamSlotTheme.CreateUiFont(7.8f, FontStyle.Bold),
        ForeColor = ExamSlotTheme.MutedLabel,
        AutoSize = true,
        UseMnemonic = false,
        Location = new Point(x, y)
    };

    private static RoundedPanel CreateInputShell(int x, int y, int width, out TextBox box, int rightInset = 14)
    {
        var shell = new RoundedPanel
        {
            Location = new Point(x, y),
            Size = new Size(width, 38),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            HoverFillColor = ExamSlotTheme.InputHoverSurface,
            BorderColor = ExamSlotTheme.ControlBorder,
            HoverBorderColor = ExamSlotTheme.DrawerAccentBorder
        };

        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(9.6f, FontStyle.Regular),
            Location = new Point(12, 10),
            Width = width - 12 - rightInset
        };

        var capturedBox = box;
        capturedBox.Enter += (_, _) =>
        {
            shell.FillColor = ExamSlotTheme.InputHoverSurface;
            shell.BorderColor = ExamSlotTheme.ChampagnePrimary;
            capturedBox.BackColor = ExamSlotTheme.InputHoverSurface;
            shell.Invalidate();
        };
        capturedBox.Leave += (_, _) =>
        {
            shell.FillColor = ExamSlotTheme.InputSurface;
            shell.BorderColor = ExamSlotTheme.ControlBorder;
            capturedBox.BackColor = ExamSlotTheme.InputSurface;
            shell.Invalidate();
        };

        shell.Controls.Add(box);
        return shell;
    }
}
