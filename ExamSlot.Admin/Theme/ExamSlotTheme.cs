using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ExamSlot.Admin.Controls;

namespace ExamSlot.Admin.Theme;

/// <summary>
/// Recreates the exact color palette, typography, and surface styling
/// from the ExamSlot React Student Portal (App.css and Dashboard.css).
/// </summary>
public static class ExamSlotTheme
{
    // Core Burgundy & Wine Surfaces (Dashboard.css & App.css)
    public static readonly Color ShellBackground = ColorTranslator.FromHtml("#2c0f15");
    public static readonly Color TopbarBackground = ColorTranslator.FromHtml("#360c14");
    public static readonly Color PanelBurgundy = ColorTranslator.FromHtml("#360c14");
    public static readonly Color SplitBurgundy = ColorTranslator.FromHtml("#420c16");
    public static readonly Color CardSurface = ColorTranslator.FromHtml("#481a24");
    public static readonly Color InputSurface = ColorTranslator.FromHtml("#471c25");
    public static readonly Color InputHoverSurface = ColorTranslator.FromHtml("#4f1e28");
    public static readonly Color NavActiveSurface = ColorTranslator.FromHtml("#4e1e29");
    public static readonly Color ButtonSecondarySurface = ColorTranslator.FromHtml("#3e141d");
    public static readonly Color ButtonActiveSurface = ColorTranslator.FromHtml("#521d29");

    // Borders & Dividers
    public static readonly Color TopbarBorder = ColorTranslator.FromHtml("#4d1d27");
    public static readonly Color BrandDivider = ColorTranslator.FromHtml("#52232d");
    public static readonly Color SubtleBorder = ColorTranslator.FromHtml("#5f2d38");
    public static readonly Color ControlBorder = ColorTranslator.FromHtml("#632f3a");
    public static readonly Color NavActiveBorder = ColorTranslator.FromHtml("#622d39");
    public static readonly Color DrawerAccentBorder = ColorTranslator.FromHtml("#753946");

    // Editorial Warm Cream & Champagne Accents
    public static readonly Color CreamPane = ColorTranslator.FromHtml("#faf6ef");
    public static readonly Color CreamBodyText = ColorTranslator.FromHtml("#6a484e");
    public static readonly Color ChampagnePrimary = ColorTranslator.FromHtml("#f5e6cf");
    public static readonly Color IvoryHeading = ColorTranslator.FromHtml("#f4ebe1");
    public static readonly Color LightText = ColorTranslator.FromHtml("#f7ecee");
    public static readonly Color SoftText = ColorTranslator.FromHtml("#efe1e3");

    // Rose & Muted Text
    public static readonly Color RoseAccent = ColorTranslator.FromHtml("#d6788d");
    public static readonly Color RoseCode = ColorTranslator.FromHtml("#e3869b");
    public static readonly Color RoseAvatar = ColorTranslator.FromHtml("#e4a3b1");
    public static readonly Color MutedNavText = ColorTranslator.FromHtml("#c5a6ac");
    public static readonly Color MutedLabel = ColorTranslator.FromHtml("#c8a2a9");
    public static readonly Color MutedMeta = ColorTranslator.FromHtml("#b78d96");

    // Sage Green Accent (Print button & Sticky Note)
    public static readonly Color SageSurface = ColorTranslator.FromHtml("#9eb998");
    public static readonly Color SageInk = ColorTranslator.FromHtml("#1f311d");

    // Semantic Status Pills
    public static readonly Color ApprovedBg = ColorTranslator.FromHtml("#233827");
    public static readonly Color ApprovedBorder = ColorTranslator.FromHtml("#3c6044");
    public static readonly Color ApprovedText = ColorTranslator.FromHtml("#a5e0ae");

    public static readonly Color PendingBg = ColorTranslator.FromHtml("#4b2e1b");
    public static readonly Color PendingBorder = ColorTranslator.FromHtml("#7a5233");
    public static readonly Color PendingText = ColorTranslator.FromHtml("#f5d6a7");

    public static readonly Color ClashBg = ColorTranslator.FromHtml("#61192a");
    public static readonly Color ClashBorder = ColorTranslator.FromHtml("#d94a64");
    public static readonly Color ClashText = ColorTranslator.FromHtml("#ffd4de");

    private static readonly string[] SerifCandidates =
        { "Cormorant Garamond", "Playfair Display", "Georgia", "Times New Roman" };

    private static readonly string[] SansCandidates =
        { "DM Sans", "Segoe UI", "Calibri", "Arial" };

    public static Font CreateDisplayFont(float sizePt, FontStyle style = FontStyle.Bold)
        => CreateFontFromCandidates(SerifCandidates, sizePt, style);

    public static Font CreateUiFont(float sizePt, FontStyle style = FontStyle.Regular)
        => CreateFontFromCandidates(SansCandidates, sizePt, style);

    private static Font CreateFontFromCandidates(string[] candidates, float sizePt, FontStyle style)
    {
        using var installed = new InstalledFontCollection();
        foreach (var name in candidates)
        {
            if (Array.Exists(installed.Families, f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return new Font(name, sizePt, style, GraphicsUnit.Point);
            }
        }
        return new Font(SystemFonts.DefaultFont.FontFamily, sizePt, style, GraphicsUnit.Point);
    }

    public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRoundedCard(Graphics g, Rectangle bounds, int radius, Color fillColor, Color? borderColor = null, float borderWidth = 1f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(bounds.X, bounds.Y, Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
        using var path = CreateRoundedRectPath(rect, radius);
        using var brush = new SolidBrush(fillColor);
        g.FillPath(brush, path);

        if (borderColor.HasValue)
        {
            using var pen = new Pen(borderColor.Value, borderWidth);
            g.DrawPath(pen, path);
        }
    }

    public static AnimatedButton CreatePrimaryButton(string text, float fontSizePt = 9.5f) => new()
    {
        Text = text,
        CornerRadius = 8,
        HasBorder = false,
        NormalBackColor = ChampagnePrimary,
        HoverBackColor = ColorTranslator.FromHtml("#fff1dc"),
        NormalForeColor = TopbarBackground,
        HoverForeColor = TopbarBackground,
        NormalBorderColor = ChampagnePrimary,
        HoverBorderColor = ChampagnePrimary,
        Font = CreateUiFont(fontSizePt, FontStyle.Bold)
    };

    public static AnimatedButton CreateSageButton(string text, float fontSizePt = 9.5f) => new()
    {
        Text = text,
        CornerRadius = 8,
        HasBorder = false,
        NormalBackColor = SageSurface,
        HoverBackColor = ColorTranslator.FromHtml("#b4cfb0"),
        NormalForeColor = SageInk,
        HoverForeColor = SageInk,
        NormalBorderColor = SageSurface,
        HoverBorderColor = SageSurface,
        Font = CreateUiFont(fontSizePt, FontStyle.Bold)
    };

    public static AnimatedButton CreateSecondaryButton(string text, float fontSizePt = 9.5f) => new()
    {
        Text = text,
        CornerRadius = 8,
        HasBorder = true,
        NormalBackColor = ButtonSecondarySurface,
        HoverBackColor = ButtonActiveSurface,
        NormalForeColor = SoftText,
        HoverForeColor = IvoryHeading,
        NormalBorderColor = ControlBorder,
        HoverBorderColor = RoseAccent,
        Font = CreateUiFont(fontSizePt, FontStyle.Regular)
    };

    public static AnimatedButton CreateCreamActionButton(string text, float fontSizePt = 9.5f) => new()
    {
        Text = text,
        CornerRadius = 8,
        HasBorder = false,
        NormalBackColor = SplitBurgundy,
        HoverBackColor = ColorTranslator.FromHtml("#5c1120"),
        NormalForeColor = IvoryHeading,
        HoverForeColor = ChampagnePrimary,
        NormalBorderColor = SplitBurgundy,
        HoverBorderColor = SplitBurgundy,
        Font = CreateUiFont(fontSizePt, FontStyle.Bold)
    };
}
