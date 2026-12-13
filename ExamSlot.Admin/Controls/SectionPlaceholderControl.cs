using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

/// <summary>
/// Clean placeholder view for management screens not yet built in the current step,
/// keeping topbar navigation and slide/reveal animations consistent across sections.
/// </summary>
public sealed class SectionPlaceholderControl : UserControl, IAnimatedAdminPage
{
    private readonly RoundedPanel _card;

    public SectionPlaceholderControl(
        string eyebrowText,
        string headingText,
        string descriptionText,
        string[] plannedCapabilities,
        Action onBackToOverview)
    {
        DoubleBuffered = true;
        BackColor = ExamSlotTheme.SplitBurgundy;
        Dock = DockStyle.Fill;
        Padding = new Padding(44, 38, 44, 38);

        _card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            FillColor = ExamSlotTheme.CardSurface,
            HoverFillColor = ExamSlotTheme.CardSurface,
            BorderColor = ExamSlotTheme.SubtleBorder,
            HoverBorderColor = ExamSlotTheme.DrawerAccentBorder,
            Padding = new Padding(36, 32, 36, 32)
        };

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = ExamSlotTheme.CardSurface
        };

        var eyebrow = new Label
        {
            Text = eyebrowText.ToUpperInvariant(),
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.RoseAccent,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        };

        var title = new Label
        {
            Text = headingText,
            Font = ExamSlotTheme.CreateDisplayFont(26f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 10)
        };

        var desc = new Label
        {
            Text = descriptionText,
            Font = ExamSlotTheme.CreateUiFont(10f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            MaximumSize = new Size(680, 0),
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 20)
        };

        var listTitle = new Label
        {
            Text = "PLANNED FOR THIS SCREEN",
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.MutedLabel,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        };

        stack.Controls.AddRange(new Control[] { eyebrow, title, desc, listTitle });

        foreach (var item in plannedCapabilities)
        {
            var bullet = new Label
            {
                Text = $"•  {item}",
                Font = ExamSlotTheme.CreateUiFont(9.8f, FontStyle.Regular),
                ForeColor = ExamSlotTheme.SoftText,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(6, 0, 0, 6)
            };
            stack.Controls.Add(bullet);
        }

        var backBtn = ExamSlotTheme.CreatePrimaryButton("← Back to Overview");
        backBtn.Size = new Size(180, 38);
        backBtn.Margin = new Padding(0, 20, 0, 0);
        backBtn.Click += (_, _) => onBackToOverview();
        stack.Controls.Add(backBtn);

        _card.Controls.Add(stack);
        _card.AttachHoverTracking();
        Controls.Add(_card);
    }

    public void PlayEntranceAnimations()
    {
        _card.PlayReveal(delayMs: 50, durationMs: 240, slidePixels: 10);
    }
}
