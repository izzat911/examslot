using System.Drawing.Drawing2D;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

/// <summary>
/// Double-buffered rounded container with smooth hover glow and staggered
/// fade + slide-in reveal animations.
/// </summary>
public class RoundedPanel : Panel
{
    private double _hoverProgress;
    private double _revealProgress = 1.0;
    private int _revealSlideOffsetY;
    private CancellationTokenSource? _hoverAnim;
    private CancellationTokenSource? _revealAnim;
    private System.Windows.Forms.Timer? _delayTimer;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 10;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = ExamSlotTheme.CardSurface;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color? HoverFillColor { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color? BorderColor { get; set; } = ExamSlotTheme.SubtleBorder;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color? HoverBorderColor { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float BorderThickness { get; set; } = 1f;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool EnableHover { get; set; }

    public RoundedPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
    }

    /// <summary>
    /// Attaches hover tracking across this panel and all its child controls
    /// so hovering over inner labels never flickers the hover state.
    /// </summary>
    public void AttachHoverTracking()
    {
        EnableHover = true;
        HookControlTree(this);
    }

    private void HookControlTree(Control root)
    {
        root.MouseEnter -= OnAnyMouseEnter;
        root.MouseLeave -= OnAnyMouseLeave;
        root.MouseEnter += OnAnyMouseEnter;
        root.MouseLeave += OnAnyMouseLeave;
        foreach (Control child in root.Controls)
        {
            HookControlTree(child);
        }
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (EnableHover && e.Control != null)
        {
            HookControlTree(e.Control);
        }
    }

    private void OnAnyMouseEnter(object? sender, EventArgs e)
    {
        if (!EnableHover) return;
        AnimateHover(1.0);
    }

    private void OnAnyMouseLeave(object? sender, EventArgs e)
    {
        if (!EnableHover) return;
        if (IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position)))
        {
            return;
        }
        AnimateHover(0.0);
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
        _hoverAnim = WinFormsAnimator.Tween(this, 150, t =>
        {
            _hoverProgress = start + (target - start) * t;
            Invalidate();
        }, easing: WinFormsAnimator.EaseOutCubic);
    }

    /// <summary>
    /// Smoothly reveals this card with a subtle upward slide and color fade-in.
    /// </summary>
    public void PlayReveal(int delayMs = 0, int durationMs = 260, int slidePixels = 10)
    {
        _delayTimer?.Stop();
        _delayTimer?.Dispose();
        _delayTimer = null;
        _revealAnim?.Cancel();

        if (!IsHandleCreated)
        {
            _revealProgress = 1.0;
            _revealSlideOffsetY = 0;
            Invalidate();
            return;
        }

        _revealProgress = 0.0;
        _revealSlideOffsetY = slidePixels;
        Invalidate();

        void StartTween()
        {
            if (IsDisposed) return;
            _revealAnim = WinFormsAnimator.Tween(this, durationMs, t =>
            {
                _revealProgress = t;
                _revealSlideOffsetY = WinFormsAnimator.LerpInt(slidePixels, 0, t);
                Invalidate();
            }, () =>
            {
                _revealProgress = 1.0;
                _revealSlideOffsetY = 0;
                Invalidate();
            });
        }

        if (delayMs <= 0)
        {
            StartTween();
        }
        else
        {
            _delayTimer = new System.Windows.Forms.Timer { Interval = delayMs };
            _delayTimer.Tick += (_, _) =>
            {
                _delayTimer?.Stop();
                _delayTimer?.Dispose();
                _delayTimer = null;
                StartTween();
            };
            _delayTimer.Start();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Parent != null)
        {
            using var bg = new SolidBrush(Parent.BackColor);
            e.Graphics.FillRectangle(bg, ClientRectangle);
        }
        else
        {
            base.OnPaintBackground(e);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var parentBg = Parent?.BackColor ?? ExamSlotTheme.SplitBurgundy;
        var baseFill = HoverFillColor.HasValue
            ? WinFormsAnimator.LerpColor(FillColor, HoverFillColor.Value, _hoverProgress)
            : FillColor;
        var currentFill = WinFormsAnimator.LerpColor(parentBg, baseFill, _revealProgress);

        Color? currentBorder = null;
        if (BorderColor.HasValue)
        {
            var baseBorder = HoverBorderColor.HasValue
                ? WinFormsAnimator.LerpColor(BorderColor.Value, HoverBorderColor.Value, _hoverProgress)
                : BorderColor.Value;
            currentBorder = WinFormsAnimator.LerpColor(parentBg, baseBorder, _revealProgress);
        }

        int maxOffset = Math.Min(_revealSlideOffsetY, Math.Max(0, Height - 8));
        var cardBounds = new Rectangle(
            0,
            maxOffset,
            Width,
            Math.Max(8, Height - maxOffset));

        ExamSlotTheme.FillRoundedCard(
            e.Graphics,
            cardBounds,
            CornerRadius,
            currentFill,
            currentBorder,
            BorderThickness);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hoverAnim?.Cancel();
            _revealAnim?.Cancel();
            _delayTimer?.Stop();
            _delayTimer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
