using System.Drawing.Drawing2D;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

/// <summary>
/// Custom double-buffered button with smooth hover color interpolation,
/// rounded corners matching the Student Portal, and optional active nav underline.
/// </summary>
public sealed class AnimatedButton : Button
{
    private double _hoverProgress;
    private bool _isPressed;
    private CancellationTokenSource? _hoverAnim;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color NormalBackColor { get; set; } = ExamSlotTheme.ButtonSecondarySurface;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverBackColor { get; set; } = ExamSlotTheme.ButtonActiveSurface;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color NormalForeColor { get; set; } = ExamSlotTheme.SoftText;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverForeColor { get; set; } = ExamSlotTheme.IvoryHeading;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color NormalBorderColor { get; set; } = ExamSlotTheme.ControlBorder;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverBorderColor { get; set; } = ExamSlotTheme.DrawerAccentBorder;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool HasBorder { get; set; } = true;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsNavTab { get; set; }
    public bool IsActiveNav { get; private set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color ActiveIndicatorColor { get; set; } = ExamSlotTheme.RoseAccent;
    private double _activeProgress;
    private CancellationTokenSource? _activeAnim;

    public AnimatedButton()
    {
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.Transparent;
    }

    public void SetNavActive(bool active, bool animate = true)
    {
        IsActiveNav = active;
        _activeAnim?.Cancel();

        if (!animate || !IsHandleCreated)
        {
            _activeProgress = active ? 1.0 : 0.0;
            Invalidate();
            return;
        }

        double start = _activeProgress;
        double target = active ? 1.0 : 0.0;
        _activeAnim = WinFormsAnimator.Tween(this, 180, t =>
        {
            _activeProgress = start + (target - start) * t;
            Invalidate();
        });
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        AnimateHover(1.0);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _isPressed = false;
        AnimateHover(0.0);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _isPressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _isPressed = false;
        Invalidate();
    }

    private void AnimateHover(double target)
    {
        _hoverAnim?.Cancel();
        if (!IsHandleCreated)
        {
            _hoverProgress = target;
            Invalidate();
            return;
        }

        double start = _hoverProgress;
        _hoverAnim = WinFormsAnimator.Tween(this, 140, t =>
        {
            _hoverProgress = start + (target - start) * t;
            Invalidate();
        }, easing: WinFormsAnimator.EaseOutCubic);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        double activeMix = IsNavTab ? _activeProgress : 0.0;
        double visualHover = Math.Max(_hoverProgress, activeMix * 0.9);

        var bg = WinFormsAnimator.LerpColor(NormalBackColor, HoverBackColor, visualHover);
        if (_isPressed)
        {
            bg = WinFormsAnimator.LerpColor(bg, Color.Black, 0.14);
        }

        var fg = WinFormsAnimator.LerpColor(NormalForeColor, HoverForeColor, Math.Max(_hoverProgress, activeMix));
        var border = WinFormsAnimator.LerpColor(NormalBorderColor, HoverBorderColor, Math.Max(_hoverProgress, activeMix));

        var bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var path = ExamSlotTheme.CreateRoundedRectPath(bounds, CornerRadius);
        using var fillBrush = new SolidBrush(bg);
        g.FillPath(fillBrush, path);

        if (HasBorder && border.A > 0)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }

        if (IsNavTab && _activeProgress > 0.02)
        {
            int barWidth = (int)Math.Round((Width - 18) * _activeProgress);
            if (barWidth > 2)
            {
                int barX = (Width - barWidth) / 2;
                int barAlpha = Math.Clamp((int)Math.Round(255 * _activeProgress), 0, 255);
                using var barBrush = new SolidBrush(Color.FromArgb(barAlpha, ActiveIndicatorColor));
                g.FillRectangle(barBrush, barX, Height - 3, barWidth, 2);
            }
        }

        var textRect = _isPressed
            ? new Rectangle(0, 1, Width, Height)
            : ClientRectangle;
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
