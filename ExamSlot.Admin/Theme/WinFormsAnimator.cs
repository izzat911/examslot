using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ExamSlot.Admin.Theme;

/// <summary>
/// Lightweight, native Windows Forms animation toolkit (~60fps) using
/// EaseOutQuart curves matching the Student Portal motion feel.
/// </summary>
public static class WinFormsAnimator
{
    public const int DefaultFrameMs = 15;

    public static double EaseOutQuart(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return 1.0 - Math.Pow(1.0 - t, 4.0);
    }

    public static double EaseOutCubic(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return 1.0 - Math.Pow(1.0 - t, 3.0);
    }

    /// <summary>
    /// Smooth deceleration curve tailored for full-width page slides (~320ms).
    /// </summary>
    public static double EaseOutQuint(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return 1.0 - Math.Pow(1.0 - t, 5.0);
    }

    public static int LerpInt(int from, int to, double progress)
        => (int)Math.Round(from + (to - from) * progress);

    public static float LerpFloat(float from, float to, double progress)
        => (float)(from + (to - from) * progress);

    public static Color LerpColor(Color from, Color to, double progress)
    {
        progress = Math.Clamp(progress, 0.0, 1.0);
        int a = LerpInt(from.A, to.A, progress);
        int r = LerpInt(from.R, to.R, progress);
        int g = LerpInt(from.G, to.G, progress);
        int b = LerpInt(from.B, to.B, progress);
        return Color.FromArgb(a, r, g, b);
    }

    /// <summary>
    /// Runs a frame-rate-independent tween tied to an owner control's lifetime.
    /// </summary>
    public static CancellationTokenSource Tween(
        Control owner,
        int durationMs,
        Action<double> onUpdate,
        Action? onComplete = null,
        Func<double, double>? easing = null)
    {
        var cts = new CancellationTokenSource();
        if (owner.IsDisposed || durationMs <= 0)
        {
            if (!owner.IsDisposed)
            {
                onUpdate(1.0);
                onComplete?.Invoke();
            }
            return cts;
        }

        easing ??= EaseOutQuart;
        var sw = new Stopwatch();
        var timer = new System.Windows.Forms.Timer { Interval = DefaultFrameMs };

        void StopAndDispose()
        {
            timer.Stop();
            timer.Dispose();
        }

        cts.Token.Register(() =>
        {
            StopAndDispose();
        });

        owner.Disposed += (_, _) =>
        {
            if (!cts.IsCancellationRequested) cts.Cancel();
        };

        timer.Tick += (_, _) =>
        {
            if (cts.IsCancellationRequested || owner.IsDisposed)
            {
                StopAndDispose();
                return;
            }

            double raw = Math.Min(1.0, sw.Elapsed.TotalMilliseconds / durationMs);
            double eased = easing(raw);
            onUpdate(eased);

            if (raw >= 1.0)
            {
                StopAndDispose();
                if (!cts.IsCancellationRequested && !owner.IsDisposed)
                {
                    onComplete?.Invoke();
                }
            }
        };

        onUpdate(0.0);
        sw.Start();
        timer.Start();
        return cts;
    }

    /// <summary>
    /// Smoothly animates a numeric KPI counter label from startValue to targetValue.
    /// </summary>
    public static CancellationTokenSource AnimateCounter(
        Label label,
        int startValue,
        int targetValue,
        int durationMs = 460,
        string suffix = "")
    {
        if (startValue == targetValue)
        {
            label.Text = $"{targetValue}{suffix}";
            return new CancellationTokenSource();
        }

        return Tween(label, durationMs, t =>
        {
            int current = LerpInt(startValue, targetValue, t);
            label.Text = $"{current}{suffix}";
        }, () => label.Text = $"{targetValue}{suffix}");
    }

    /// <summary>
    /// Slides an incoming page smoothly in from the right edge of host while the
    /// previous visible view glides left and fades out cleanly. Handles rapid
    /// mid-transition clicks by snapshotting the live canvas without jumps or overlap.
    /// </summary>
    public static CancellationTokenSource SlidePageFromRight(
        Panel host,
        Control? outgoing,
        Control incoming,
        int durationMs = 340,
        Action? onComplete = null)
    {
        int width = Math.Max(320, host.ClientSize.Width);
        int height = Math.Max(200, host.ClientSize.Height);

        if (incoming.Font == null || incoming.Font != host.Font)
        {
            incoming.Font = host.Font;
        }

        // If a previous slide canvas is currently mid-transition, capture the live host
        // surface via PrintWindow so rapid tab switching continues smoothly without jumping back.
        var activeCanvas = host.Controls.OfType<SlideTransitionCanvas>().FirstOrDefault();
        Bitmap? outBmp = activeCanvas != null && !activeCanvas.IsDisposed
            ? CaptureVisibleHostSnapshot(host, width, height)
            : CaptureVisibleHostSnapshot(host, width, height) ?? CaptureControlSnapshot(outgoing, width, height, host.BackColor);

        Bitmap? inBmp = CaptureControlSnapshot(incoming, width, height, host.BackColor);

        if (inBmp == null)
        {
            host.SuspendLayout();
            RemoveTransitionCanvases(host);
            if (outgoing != null && !outgoing.IsDisposed && outgoing != incoming)
            {
                host.Controls.Remove(outgoing);
            }
            incoming.Dock = DockStyle.Fill;
            if (!host.Controls.Contains(incoming)) host.Controls.Add(incoming);
            incoming.BringToFront();
            host.ResumeLayout(true);
            outBmp?.Dispose();
            onComplete?.Invoke();
            return new CancellationTokenSource();
        }

        var canvas = new SlideTransitionCanvas(host.BackColor, outBmp, inBmp)
        {
            Dock = DockStyle.Fill
        };

        host.SuspendLayout();
        RemoveTransitionCanvases(host);
        if (outgoing != null && !outgoing.IsDisposed && outgoing != incoming)
        {
            host.Controls.Remove(outgoing);
        }
        host.Controls.Add(canvas);
        canvas.BringToFront();
        host.ResumeLayout(true);

        var cts = Tween(host, durationMs, t =>
        {
            if (!canvas.IsDisposed)
            {
                canvas.Progress = t;
                canvas.Invalidate();
                canvas.Update();
            }
        }, () =>
        {
            host.SuspendLayout();
            if (!incoming.IsDisposed)
            {
                incoming.Location = Point.Empty;
                incoming.Dock = DockStyle.Fill;
                if (!host.Controls.Contains(incoming))
                {
                    host.Controls.Add(incoming);
                }
                incoming.BringToFront();
            }
            if (!canvas.IsDisposed)
            {
                host.Controls.Remove(canvas);
                canvas.Dispose();
            }
            host.ResumeLayout(true);
            onComplete?.Invoke();
        }, EaseOutQuart);

        cts.Token.Register(() =>
        {
            if (!canvas.IsDisposed && !host.IsDisposed)
            {
                host.Controls.Remove(canvas);
                canvas.Dispose();
            }
        });

        return cts;
    }

    private static void RemoveTransitionCanvases(Panel host)
    {
        foreach (var existingCanvas in host.Controls.OfType<SlideTransitionCanvas>().ToList())
        {
            host.Controls.Remove(existingCanvas);
            existingCanvas.Dispose();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    private static Bitmap? CaptureVisibleHostSnapshot(Panel host, int width, int height)
    {
        if (host.IsDisposed || !host.IsHandleCreated || !host.Visible || width <= 0 || height <= 0)
        {
            return null;
        }

        try
        {
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(host.BackColor);
                IntPtr hdc = g.GetHdc();
                bool ok = PrintWindow(host.Handle, hdc, 3);
                g.ReleaseHdc(hdc);
                if (ok)
                {
                    return bmp;
                }
            }
            bmp.Dispose();
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? CaptureControlSnapshot(Control? control, int width, int height, Color backdrop)
    {
        if (control == null || control.IsDisposed || width <= 0 || height <= 0)
        {
            return null;
        }

        try
        {
            if (control is not SlideTransitionCanvas && (control.Width != width || control.Height != height || !control.IsHandleCreated))
            {
                control.Dock = DockStyle.None;
                control.Size = new Size(width, height);
                if (!control.IsHandleCreated)
                {
                    control.CreateControl();
                }
                control.PerformLayout();
            }

            var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(backdrop);
            }
            control.DrawToBitmap(bmp, new Rectangle(0, 0, width, height));
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private sealed class SlideTransitionCanvas : Control
    {
        private readonly Color _backdrop;
        private readonly Bitmap? _outgoing;
        private readonly Bitmap _incoming;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double Progress { get; set; }

        public SlideTransitionCanvas(Color backdrop, Bitmap? outgoing, Bitmap incoming)
        {
            _backdrop = backdrop;
            _outgoing = outgoing;
            _incoming = incoming;
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SetClip(ClientRectangle);
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.None;
            g.Clear(_backdrop);

            int w = Math.Max(1, Width);
            int h = Math.Max(1, Height);
            double t = Math.Clamp(Progress, 0.0, 1.0);

            int inX = LerpInt(w, 0, t);
            int outX = LerpInt(0, -(int)(w * 0.22), t);

            if (_outgoing != null && inX > 0)
            {
                g.DrawImage(
                    _outgoing,
                    new Rectangle(outX, 0, w, h),
                    0,
                    0,
                    _outgoing.Width,
                    _outgoing.Height,
                    GraphicsUnit.Pixel);

                // Subtle dim scrim over the receding left page
                int dimAlpha = Math.Clamp((int)Math.Round(110 * t), 0, 135);
                if (dimAlpha > 0)
                {
                    using var scrimBrush = new SolidBrush(Color.FromArgb(dimAlpha, _backdrop));
                    g.FillRectangle(scrimBrush, new Rectangle(0, 0, inX, h));
                }
            }

            if (inX > 0 && inX < w)
            {
                int shadowWidth = Math.Min(20, inX);
                var shadowRect = new Rectangle(inX - shadowWidth, 0, shadowWidth, h);
                using var shadowBrush = new LinearGradientBrush(
                    shadowRect,
                    Color.FromArgb(0, 12, 4, 8),
                    Color.FromArgb(110, 12, 4, 8),
                    LinearGradientMode.Horizontal);
                g.FillRectangle(shadowBrush, shadowRect);
            }

            if (inX < w)
            {
                g.DrawImage(
                    _incoming,
                    new Rectangle(inX, 0, w, h),
                    0,
                    0,
                    _incoming.Width,
                    _incoming.Height,
                    GraphicsUnit.Pixel);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _outgoing?.Dispose();
                _incoming.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Smoothly expands or collapses a drawer/panel vertically.
    /// </summary>
    public static CancellationTokenSource AnimateHeight(
        Control panel,
        int targetHeight,
        int durationMs = 200,
        Action? onComplete = null)
    {
        int startHeight = panel.Height;
        return Tween(panel, durationMs, t =>
        {
            panel.Height = LerpInt(startHeight, targetHeight, t);
        }, onComplete);
    }

    /// <summary>
    /// Attaches smooth fade-in on open and fade-out on close for modal dialogs,
    /// preserving DialogResult cleanly.
    /// </summary>
    public static void EnableSmoothDialogTransitions(Form dialog, int openDurationMs = 175, int closeDurationMs = 135)
    {
        bool closingAnimated = false;
        bool isAnimatingClose = false;

        dialog.Opacity = 0.0;
        dialog.Shown += (_, _) =>
        {
            Tween(dialog, openDurationMs, t =>
            {
                if (!dialog.IsDisposed)
                {
                    dialog.Opacity = Math.Clamp(t, 0.0, 1.0);
                }
            }, () =>
            {
                if (!dialog.IsDisposed) dialog.Opacity = 1.0;
            }, EaseOutQuart);
        };

        dialog.FormClosing += (_, e) =>
        {
            if (closingAnimated || e.CloseReason == CloseReason.ApplicationExitCall || e.CloseReason == CloseReason.WindowsShutDown)
            {
                return;
            }

            e.Cancel = true;
            if (isAnimatingClose) return;
            isAnimatingClose = true;

            var preservedResult = dialog.DialogResult;
            double startOpacity = dialog.Opacity;

            Tween(dialog, closeDurationMs, t =>
            {
                if (!dialog.IsDisposed)
                {
                    dialog.Opacity = Math.Clamp(startOpacity * (1.0 - t), 0.0, 1.0);
                }
            }, () =>
            {
                if (dialog.IsDisposed) return;
                closingAnimated = true;
                dialog.DialogResult = preservedResult;
                dialog.Close();
            }, EaseOutQuart);
        };
    }

    public static DialogResult ShowDialogSmooth(Form dialog, IWin32Window? owner = null, int durationMs = 175)
    {
        EnableSmoothDialogTransitions(dialog, durationMs);
        return owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
    }
}
