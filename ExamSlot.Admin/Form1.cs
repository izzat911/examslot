using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin;

public partial class Form1 : Form
{
    private readonly AdminStore _store;
    private readonly Dictionary<AdminSection, AnimatedButton> _navButtons = new();

    private AdminSection _activeSection = AdminSection.Overview;
    private Control? _currentView;
    private DashboardOverviewControl? _overviewControl;
    private BranchManagementControl? _branchesControl;
    private CourseManagementControl? _coursesControl;
    private ChangeRequestsControl? _requestsControl;

    private CancellationTokenSource? _pageTransitionAnim;
    private CancellationTokenSource? _toastAnim;

    private RoundedPanel _toastContainer = null!;
    private Label _toastPillLabel = null!;
    private Label _footerRightInfoLabel = null!;
    private Panel _userAreaPanel = null!;
    private AnimatedButton _signOutButton = null!;
    private System.Windows.Forms.Timer _toastTimer = null!;

    public bool SignedOutRequested { get; private set; }

    public Form1() : this(new AdminStore())
    {
    }

    public Form1(AdminStore store)
    {
        _store = store;
        InitializeComponent();

        DoubleBuffered = true;
        BackColor = ExamSlotTheme.ShellBackground;
        ForeColor = ExamSlotTheme.LightText;
        Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Regular);
        contentHostPanel.BackColor = ExamSlotTheme.SplitBurgundy;

        _toastTimer = new System.Windows.Forms.Timer(components!)
        {
            Interval = 3200
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            HideToastSmooth();
        };

        KeyPreview = true;
        KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.F5) return;
            e.Handled = true;
            var result = await _store.RefreshAsync();
            if (IsDisposed) return;
            if (result.Ok)
            {
                _overviewControl?.RefreshData(animateCounters: false);
                _branchesControl?.RefreshData();
                _coursesControl?.RefreshData();
                _requestsControl?.RefreshData();
            }
            ShowToast(result.Message, result.Ok ? ToastKind.Success : ToastKind.Error);
        };

        BuildTopbar();
        BuildFooter();
        LoadInitialOverview();

        Shown += (_, _) =>
        {
            if (_currentView is IAnimatedAdminPage animated)
            {
                animated.PlayEntranceAnimations();
            }
            ShowToast("Connected · F5 refreshes data", ToastKind.Info);

            // Pre-initialize remaining section views after initial render so first-time
            // tab navigation slides in immediately without construction lag.
            BeginInvoke(PrewarmSectionViews);
        };

        FormClosed += (_, _) =>
        {
            _pageTransitionAnim?.Cancel();
            _toastAnim?.Cancel();
            _overviewControl?.Dispose();
            _branchesControl?.Dispose();
            _coursesControl?.Dispose();
            _requestsControl?.Dispose();
        };
    }

    private void BuildTopbar()
    {
        topbarPanel.BackColor = ExamSlotTheme.TopbarBackground;
        topbarPanel.Padding = new Padding(24, 0, 24, 0);
        topbarPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.TopbarBorder, 1);
            e.Graphics.DrawLine(pen, 0, topbarPanel.Height - 1, topbarPanel.Width, topbarPanel.Height - 1);
        };

        var leftFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            BackColor = ExamSlotTheme.TopbarBackground,
            Padding = new Padding(0, 14, 0, 0)
        };

        var brandLabel = new Label
        {
            Text = "EXAMSLOT",
            Font = ExamSlotTheme.CreateDisplayFont(17f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            Margin = new Padding(0, 2, 16, 0),
            Cursor = Cursors.Hand
        };
        brandLabel.Click += (_, _) => NavigateTo(AdminSection.Overview);

        var divider = new Panel
        {
            Size = new Size(1, 24),
            BackColor = ExamSlotTheme.BrandDivider,
            Margin = new Padding(0, 4, 18, 0)
        };

        leftFlow.Controls.Add(brandLabel);
        leftFlow.Controls.Add(divider);

        var navItems = new (AdminSection Section, string Label, int Width)[]
        {
            (AdminSection.Overview, "Overview", 84),
            (AdminSection.Branches, "Branches", 82),
            (AdminSection.Courses, "Courses", 78),
            (AdminSection.ChangeRequests, "Change Requests", 148)
        };

        foreach (var item in navItems)
        {
            var btn = new AnimatedButton
            {
                Text = item.Label,
                Size = new Size(item.Width, 33),
                Margin = new Padding(0, 0, 6, 0),
                CornerRadius = 7,
                IsNavTab = true,
                HasBorder = true,
                NormalBackColor = ExamSlotTheme.TopbarBackground,
                HoverBackColor = ExamSlotTheme.NavActiveSurface,
                NormalForeColor = ExamSlotTheme.MutedNavText,
                HoverForeColor = ExamSlotTheme.IvoryHeading,
                NormalBorderColor = ExamSlotTheme.TopbarBackground,
                HoverBorderColor = ExamSlotTheme.NavActiveBorder,
                ActiveIndicatorColor = ExamSlotTheme.RoseAccent,
                Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular)
            };
            btn.Click += (_, _) => NavigateTo(item.Section);
            _navButtons[item.Section] = btn;
            leftFlow.Controls.Add(btn);
        }

        _userAreaPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Right,
            Width = 240,
            BackColor = ExamSlotTheme.TopbarBackground
        };

        var avatarBox = new PictureBox
        {
            Size = new Size(26, 26),
            Location = new Point(10, 18),
            BackColor = ExamSlotTheme.TopbarBackground
        };
        avatarBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var circleBrush = new SolidBrush(ExamSlotTheme.RoseAvatar);
            e.Graphics.FillEllipse(circleBrush, 0, 0, 25, 25);

            string initial = string.IsNullOrWhiteSpace(_store.CurrentAdmin.Name)
                ? "A"
                : _store.CurrentAdmin.Name.Trim()[0].ToString().ToUpperInvariant();
            using var textBrush = new SolidBrush(ExamSlotTheme.TopbarBackground);
            using var fnt = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            e.Graphics.DrawString(initial, fnt, textBrush, new RectangleF(0, 0, 26, 26), sf);
        };

        var adminNameLabel = new Label
        {
            Text = _store.CurrentAdmin.Name,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.SoftText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(44, 22)
        };

        _signOutButton = ExamSlotTheme.CreateSecondaryButton("Sign out", 9f);
        _signOutButton.Size = new Size(82, 32);
        _signOutButton.Location = new Point(148, 15);
        _signOutButton.NormalBackColor = ExamSlotTheme.TopbarBackground;
        _signOutButton.Click += (_, _) =>
        {
            SignedOutRequested = true;
            Close();
        };

        _userAreaPanel.Controls.AddRange(new Control[] { avatarBox, adminNameLabel, _signOutButton });

        topbarPanel.Controls.Add(_userAreaPanel);
        topbarPanel.Controls.Add(leftFlow);
    }

    private void BuildFooter()
    {
        footerPanel.BackColor = ExamSlotTheme.TopbarBackground;
        footerPanel.Padding = new Padding(24, 0, 24, 0);
        footerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.TopbarBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, footerPanel.Width, 0);
        };

        _toastContainer = new RoundedPanel
        {
            CornerRadius = 12,
            FillColor = ExamSlotTheme.ChampagnePrimary,
            BorderColor = ExamSlotTheme.ChampagnePrimary,
            Location = new Point(24, 11),
            Size = new Size(280, 28),
            Visible = false
        };

        _toastPillLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.4f, FontStyle.Bold),
            BackColor = Color.Transparent,
            ForeColor = ExamSlotTheme.TopbarBackground,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(12, 5)
        };
        _toastContainer.Controls.Add(_toastPillLabel);

        _footerRightInfoLabel = new Label
        {
            Text = $"Signed in as {_store.CurrentAdmin.Email}  ·  F5 to refresh",
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 580,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };

        footerPanel.Controls.Add(_toastContainer);
        footerPanel.Controls.Add(_footerRightInfoLabel);
    }

    private void LoadInitialOverview()
    {
        _activeSection = AdminSection.Overview;
        UpdateNavButtonStyles(animate: false);

        var view = GetSectionView(AdminSection.Overview);
        _currentView = view;
        contentHostPanel.Controls.Add(view);
    }

    public void NavigateTo(AdminSection section)
    {
        if (section == _activeSection && _currentView != null)
        {
            if (_currentView is IAnimatedAdminPage currentAnimated)
            {
                currentAnimated.PlayEntranceAnimations();
            }
            return;
        }

        _activeSection = section;
        UpdateNavButtonStyles(animate: true);

        var previous = _currentView;
        var incoming = GetSectionView(section);
        _currentView = incoming;

        // Refresh data before snapshotting so updated branch/course counts slide in cleanly
        if (incoming is DashboardOverviewControl overview)
        {
            overview.RefreshData(animateCounters: false);
        }
        else if (incoming is BranchManagementControl branches)
        {
            branches.RefreshData();
        }
        else if (incoming is CourseManagementControl courses)
        {
            courses.RefreshData();
        }
        else if (incoming is ChangeRequestsControl requests)
        {
            requests.RefreshData();
        }

        // Remove any stale non-transition controls except previous/incoming
        foreach (Control existing in contentHostPanel.Controls.Cast<Control>().ToList())
        {
            if (existing != previous &&
                existing != incoming &&
                !string.Equals(existing.GetType().Name, "SlideTransitionCanvas", StringComparison.Ordinal))
            {
                contentHostPanel.Controls.Remove(existing);
            }
        }

        if (!IsHandleCreated || contentHostPanel.Width <= 0)
        {
            contentHostPanel.Controls.Clear();
            incoming.Dock = DockStyle.Fill;
            contentHostPanel.Controls.Add(incoming);
            return;
        }

        // Snapshot current live view (including mid-transition canvas if switching rapidly)
        // BEFORE cancelling the previous transition timer.
        var previousAnim = _pageTransitionAnim;
        _pageTransitionAnim = WinFormsAnimator.SlidePageFromRight(
            contentHostPanel,
            previous,
            incoming,
            durationMs: 340);
        previousAnim?.Cancel();

        ShowToast($"Viewing: {GetSectionDisplayName(section)}", ToastKind.Info);
    }

    private Control GetSectionView(AdminSection section) => section switch
    {
        AdminSection.Overview => GetOrCreateOverview(),
        AdminSection.Branches => GetOrCreateBranches(),
        AdminSection.Courses => GetOrCreateCourses(),
        AdminSection.ChangeRequests => GetOrCreateChangeRequests(),
        _ => GetOrCreateOverview()
    };

    private DashboardOverviewControl GetOrCreateOverview()
    {
        _overviewControl ??= new DashboardOverviewControl(_store, NavigateTo, msg => ShowToast(msg, ToastKind.Success));
        return _overviewControl;
    }

    private BranchManagementControl GetOrCreateBranches()
    {
        _branchesControl ??= new BranchManagementControl(_store, ShowToast);
        return _branchesControl;
    }

    private CourseManagementControl GetOrCreateCourses()
    {
        _coursesControl ??= new CourseManagementControl(_store, ShowToast);
        return _coursesControl;
    }

    private ChangeRequestsControl GetOrCreateChangeRequests()
    {
        _requestsControl ??= new ChangeRequestsControl(_store, ShowToast);
        return _requestsControl;
    }

    private void PrewarmSectionViews()
    {
        if (IsDisposed || contentHostPanel.IsDisposed) return;

        int w = Math.Max(320, contentHostPanel.ClientSize.Width);
        int h = Math.Max(200, contentHostPanel.ClientSize.Height);
        Control[] views = { GetOrCreateBranches(), GetOrCreateCourses(), GetOrCreateChangeRequests() };
        foreach (var v in views)
        {
            if (v.IsDisposed) continue;
            v.Font = contentHostPanel.Font;
            v.Dock = DockStyle.None;
            v.Size = new Size(w, h);
            if (!v.IsHandleCreated) v.CreateControl();
            v.PerformLayout();
        }
    }

    private void UpdateNavButtonStyles(bool animate)
    {
        foreach (var (section, btn) in _navButtons)
        {
            bool isActive = section == _activeSection;
            btn.SetNavActive(isActive, animate);
            btn.Font = ExamSlotTheme.CreateUiFont(9.2f, isActive ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    private void ShowToast(string message, ToastKind kind = ToastKind.Info)
    {
        _toastAnim?.Cancel();
        _toastPillLabel.Text = message;

        Color targetBg = kind switch
        {
            ToastKind.Success => ExamSlotTheme.ApprovedBg,
            ToastKind.Error => ExamSlotTheme.ClashBg,
            _ => ExamSlotTheme.ChampagnePrimary
        };
        Color targetBorder = kind switch
        {
            ToastKind.Success => ExamSlotTheme.ApprovedBorder,
            ToastKind.Error => ExamSlotTheme.ClashBorder,
            _ => ExamSlotTheme.ChampagnePrimary
        };
        Color targetFg = kind switch
        {
            ToastKind.Success => ExamSlotTheme.ApprovedText,
            ToastKind.Error => ExamSlotTheme.ClashText,
            _ => ExamSlotTheme.TopbarBackground
        };

        int pillWidth = Math.Max(140, _toastPillLabel.PreferredWidth + 24);
        _toastContainer.Size = new Size(pillWidth, 28);
        _toastContainer.Visible = true;

        if (!IsHandleCreated)
        {
            _toastContainer.Top = 11;
            _toastContainer.FillColor = targetBg;
            _toastContainer.BorderColor = targetBorder;
            _toastPillLabel.ForeColor = targetFg;
            return;
        }

        _toastAnim = WinFormsAnimator.Tween(_toastContainer, 210, t =>
        {
            _toastContainer.Top = WinFormsAnimator.LerpInt(26, 11, t);
            _toastContainer.FillColor = WinFormsAnimator.LerpColor(
                ExamSlotTheme.TopbarBackground,
                targetBg,
                t);
            _toastContainer.BorderColor = WinFormsAnimator.LerpColor(
                ExamSlotTheme.TopbarBackground,
                targetBorder,
                t);
            _toastPillLabel.ForeColor = WinFormsAnimator.LerpColor(
                ExamSlotTheme.TopbarBackground,
                targetFg,
                t);
            _toastContainer.Invalidate();
        });

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToastSmooth()
    {
        if (!_toastContainer.Visible || !IsHandleCreated) return;
        _toastAnim?.Cancel();

        int startTop = _toastContainer.Top;
        Color startBg = _toastContainer.FillColor;
        Color startBorder = _toastContainer.BorderColor ?? startBg;
        Color startFg = _toastPillLabel.ForeColor;
        _toastAnim = WinFormsAnimator.Tween(_toastContainer, 180, t =>
        {
            _toastContainer.Top = WinFormsAnimator.LerpInt(startTop, 26, t);
            _toastContainer.FillColor = WinFormsAnimator.LerpColor(
                startBg,
                ExamSlotTheme.TopbarBackground,
                t);
            _toastContainer.BorderColor = WinFormsAnimator.LerpColor(
                startBorder,
                ExamSlotTheme.TopbarBackground,
                t);
            _toastPillLabel.ForeColor = WinFormsAnimator.LerpColor(
                startFg,
                ExamSlotTheme.TopbarBackground,
                t);
            _toastContainer.Invalidate();
        }, () =>
        {
            if (!_toastContainer.IsDisposed)
            {
                _toastContainer.Visible = false;
            }
        });
    }

    private static string GetSectionDisplayName(AdminSection section) => section switch
    {
        AdminSection.Overview => "Overview",
        AdminSection.Branches => "Branches",
        AdminSection.Courses => "Courses",
        AdminSection.ChangeRequests => "Change Requests",
        _ => "Overview"
    };
}
