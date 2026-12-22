using ExamSlot.Admin.Data;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

public enum AdminSection
{
    Overview,
    Branches,
    Courses,
    ChangeRequests
}

/// <summary>
/// Clean, spacious Admin Dashboard Overview styled consistently with
/// Branch Management and Course Management: editorial header, 4 minimal KPI cards,
/// and an organized chronological Scheduled Examination Sessions table.
/// </summary>
public sealed class DashboardOverviewControl : UserControl, IAnimatedAdminPage
{
    private readonly AdminStore _store;
    private readonly Action<AdminSection> _navigate;
    private readonly Action<string> _notify;

    private readonly List<RoundedPanel> _kpiCards = new();
    private readonly List<RoundedPanel> _sessionRows = new();
    private readonly List<CancellationTokenSource> _counterAnimations = new();

    private RoundedPanel _sessionsTableCard = null!;
    private FlowLayoutPanel _sessionsListPanel = null!;
    private Label _sessionsStatusLabel = null!;

    private Label _branchesValueLabel = null!;
    private Label _branchesSubLabel = null!;
    private Label _coursesValueLabel = null!;
    private Label _coursesSubLabel = null!;
    private Label _studentsValueLabel = null!;
    private Label _studentsSubLabel = null!;
    private Label _slotsValueLabel = null!;
    private Label _slotsSubLabel = null!;

    public DashboardOverviewControl(
        AdminStore store,
        Action<AdminSection> navigate,
        Action<string> notify)
    {
        _store = store;
        _navigate = navigate;
        _notify = notify;

        DoubleBuffered = true;
        BackColor = ExamSlotTheme.SplitBurgundy;
        Dock = DockStyle.Fill;
        Padding = new Padding(40, 26, 40, 22);

        BuildLayout();
        RefreshData(animateCounters: false);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = ExamSlotTheme.SplitBurgundy
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 146f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        root.Controls.Add(BuildPageHeader(), 0, 0);
        root.Controls.Add(BuildStatisticsRow(), 0, 1);
        root.Controls.Add(BuildScheduledSessionsTable(), 0, 2);

        Controls.Add(root);
    }

    private Control BuildPageHeader()
    {
        var header = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.SplitBurgundy
        };

        var subtitle = new Label
        {
            Text = "Monitor branches, courses, students, and scheduled examination sessions.",
            Font = ExamSlotTheme.CreateUiFont(10f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 12)
        };

        var actionsFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Padding = Padding.Empty
        };

        var btnRefresh = ExamSlotTheme.CreateSecondaryButton("Refresh data", 9f);
        btnRefresh.Size = new Size(144, 38);
        btnRefresh.Margin = new Padding(0, 0, 10, 0);
        btnRefresh.Click += async (_, _) =>
        {
            var result = await _store.RefreshAsync();
            if (IsDisposed) return;
            if (!result.Ok) { _notify(result.Message); return; }
            RefreshData(animateCounters: true);
            PlayEntranceAnimations();
            _notify("Updated from database.");
        };

        var btnCourses = ExamSlotTheme.CreatePrimaryButton("Manage Courses", 9.2f);
        btnCourses.Size = new Size(144, 38);
        btnCourses.Margin = Padding.Empty;
        btnCourses.Click += (_, _) => _navigate(AdminSection.Courses);

        actionsFlow.Controls.Add(btnRefresh);
        actionsFlow.Controls.Add(btnCourses);

        header.Resize += (_, _) =>
        {
            actionsFlow.Location = new Point(Math.Max(420, header.Width - actionsFlow.Width), 2);
        };

        header.Controls.Add(subtitle);
        header.Controls.Add(actionsFlow);
        return header;
    }

    private Control BuildStatisticsRow()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Margin = new Padding(0, 8, 0, 18)
        };

        for (int i = 0; i < 4; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        grid.Controls.Add(
            CreateStatCard(
                "TOTAL BRANCHES",
                out _branchesValueLabel,
                out _branchesSubLabel,
                AdminSection.Branches,
                rightMargin: 12),
            0, 0);

        grid.Controls.Add(
            CreateStatCard(
                "TOTAL COURSES",
                out _coursesValueLabel,
                out _coursesSubLabel,
                AdminSection.Courses,
                rightMargin: 12),
            1, 0);

        grid.Controls.Add(
            CreateStatCard(
                "TOTAL STUDENTS",
                out _studentsValueLabel,
                out _studentsSubLabel,
                null,
                rightMargin: 12),
            2, 0);

        grid.Controls.Add(
            CreateStatCard(
                "TOTAL EXAM SLOTS",
                out _slotsValueLabel,
                out _slotsSubLabel,
                null,
                rightMargin: 0),
            3, 0);

        return grid;
    }

    private Control CreateStatCard(
        string titleText,
        out Label valueLabel,
        out Label subLabel,
        AdminSection? targetSection,
        int rightMargin)
    {
        bool clickable = targetSection.HasValue;
        var cursor = clickable ? Cursors.Hand : Cursors.Default;

        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, rightMargin, 0),
            Padding = new Padding(22, 16, 20, 14),
            CornerRadius = 11,
            FillColor = ExamSlotTheme.CardSurface,
            HoverFillColor = clickable ? ExamSlotTheme.NavActiveSurface : ExamSlotTheme.InputHoverSurface,
            BorderColor = ExamSlotTheme.SubtleBorder,
            HoverBorderColor = clickable ? ExamSlotTheme.RoseAccent : ExamSlotTheme.DrawerAccentBorder,
            Cursor = cursor
        };

        var title = new Label
        {
            Text = titleText,
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.MutedLabel,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(22, 16),
            Cursor = cursor
        };

        valueLabel = new Label
        {
            Text = "0",
            Font = ExamSlotTheme.CreateDisplayFont(26f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(20, 38),
            Cursor = cursor
        };

        subLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(22, 90),
            Cursor = cursor
        };

        if (targetSection.HasValue)
        {
            var section = targetSection.Value;
            void OnCardClick(object? sender, EventArgs e) => _navigate(section);
            card.Click += OnCardClick;
            title.Click += OnCardClick;
            valueLabel.Click += OnCardClick;
            subLabel.Click += OnCardClick;
        }

        card.Controls.AddRange(new Control[] { title, valueLabel, subLabel });
        card.AttachHoverTracking();
        _kpiCards.Add(card);
        return card;
    }

    private Control BuildScheduledSessionsTable()
    {
        _sessionsTableCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            FillColor = ExamSlotTheme.CardSurface,
            BorderColor = ExamSlotTheme.SubtleBorder,
            Padding = new Padding(1)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = ExamSlotTheme.CardSurface
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Top section header inside card
        var sectionHeader = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.CardSurface,
            Padding = new Padding(22, 0, 22, 0)
        };

        var sectionTitle = new Label
        {
            Text = "Scheduled Examination Sessions",
            Font = ExamSlotTheme.CreateDisplayFont(14.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(22, 13)
        };

        _sessionsStatusLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.ApprovedText,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        sectionHeader.Resize += (_, _) =>
        {
            _sessionsStatusLabel.Location = new Point(
                Math.Max(320, sectionHeader.Width - _sessionsStatusLabel.Width - 22),
                18);
        };

        sectionHeader.Controls.Add(sectionTitle);
        sectionHeader.Controls.Add(_sessionsStatusLabel);

        // Table column header strip
        var columnHeaderBar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.PanelBurgundy,
            Padding = new Padding(32, 0, 34, 0)
        };
        columnHeaderBar.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.SubtleBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, columnHeaderBar.Width, 0);
            e.Graphics.DrawLine(pen, 0, columnHeaderBar.Height - 1, columnHeaderBar.Width, columnHeaderBar.Height - 1);
        };

        var headerCols = CreateSessionColumnGrid(ExamSlotTheme.PanelBurgundy);
        headerCols.Controls.Add(CreateHeaderLabel("COURSE CODE"), 0, 0);
        headerCols.Controls.Add(CreateHeaderLabel("COURSE TITLE"), 1, 0);
        headerCols.Controls.Add(CreateHeaderLabel("DATE"), 2, 0);
        headerCols.Controls.Add(CreateHeaderLabel("TIME WINDOW"), 3, 0);
        headerCols.Controls.Add(CreateHeaderLabel("HALL"), 4, 0);
        columnHeaderBar.Controls.Add(headerCols);

        // Spacious rows list
        _sessionsListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = ExamSlotTheme.CardSurface,
            Padding = new Padding(16, 10, 16, 6)
        };
        _sessionsListPanel.Resize += (_, _) =>
        {
            int rowWidth = CalculateSessionRowWidth();
            foreach (Control c in _sessionsListPanel.Controls)
            {
                c.Width = rowWidth;
            }
        };

        layout.Controls.Add(sectionHeader, 0, 0);
        layout.Controls.Add(columnHeaderBar, 0, 1);
        layout.Controls.Add(_sessionsListPanel, 0, 2);

        _sessionsTableCard.Controls.Add(layout);
        return _sessionsTableCard;
    }

    private static TableLayoutPanel CreateSessionColumnGrid(Color backColor)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = backColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        return grid;
    }

    private static Label CreateHeaderLabel(string text) => new()
    {
        Text = text,
        Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
        ForeColor = ExamSlotTheme.MutedLabel,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false
    };

    private int CalculateSessionRowWidth()
        => Math.Max(660, _sessionsListPanel.ClientSize.Width - 36);

    public void RefreshData(bool animateCounters = true)
    {
        CancelCounterAnimations();

        int activeBranches = _store.Branches.Count(b => !b.IsDeleted && b.IsActive);
        int totalBranches = _store.Branches.Count;
        _branchesSubLabel.Text = $"{activeBranches} active of {totalBranches} registered";

        int activeCourses = _store.Courses.Count(c => c.IsActive);
        int totalCourses = _store.Courses.Count;
        _coursesSubLabel.Text = $"{activeCourses} active of {totalCourses} courses";

        int totalStudents = _store.Students.Count;
        int lockedSheets = _store.Students.Count(s => s.DateSheetLocked);
        _studentsSubLabel.Text = $"{lockedSheets} locked datesheets";

        int totalSlots = _store.ExamSlots.Count;
        var clashes = _store.DetectAllSlotClashes();
        _slotsSubLabel.Text = clashes.Count == 0
            ? "All sessions conflict-free"
            : $"{clashes.Count} schedule clash{(clashes.Count == 1 ? "" : "es")} detected";
        _slotsSubLabel.ForeColor = clashes.Count == 0 ? ExamSlotTheme.MutedNavText : ExamSlotTheme.ClashText;

        _sessionsStatusLabel.Text = clashes.Count == 0
            ? $"{totalSlots} scheduled sessions  ·  0 clashes"
            : $"{totalSlots} scheduled sessions  ·  {clashes.Count} clash{(clashes.Count == 1 ? "" : "es")}";
        _sessionsStatusLabel.ForeColor = clashes.Count == 0 ? ExamSlotTheme.ApprovedText : ExamSlotTheme.ClashText;

        if (_sessionsStatusLabel.Parent != null)
        {
            _sessionsStatusLabel.Location = new Point(
                Math.Max(320, _sessionsStatusLabel.Parent.Width - _sessionsStatusLabel.Width - 22),
                18);
        }

        if (animateCounters && IsHandleCreated)
        {
            _counterAnimations.Add(WinFormsAnimator.AnimateCounter(_branchesValueLabel, 0, totalBranches, 380));
            _counterAnimations.Add(WinFormsAnimator.AnimateCounter(_coursesValueLabel, 0, totalCourses, 420));
            _counterAnimations.Add(WinFormsAnimator.AnimateCounter(_studentsValueLabel, 0, totalStudents, 460));
            _counterAnimations.Add(WinFormsAnimator.AnimateCounter(_slotsValueLabel, 0, totalSlots, 500));
        }
        else
        {
            _branchesValueLabel.Text = totalBranches.ToString();
            _coursesValueLabel.Text = totalCourses.ToString();
            _studentsValueLabel.Text = totalStudents.ToString();
            _slotsValueLabel.Text = totalSlots.ToString();
        }

        PopulateSessionsTable();
    }

    private void PopulateSessionsTable()
    {
        _sessionsListPanel.SuspendLayout();
        _sessionsListPanel.Controls.Clear();
        _sessionRows.Clear();

        int rowWidth = CalculateSessionRowWidth();
        var orderedSlots = _store.ExamSlots
            .OrderBy(s => s.ExamDate)
            .ThenBy(s => s.StartTime)
            .ToList();

        if (orderedSlots.Count == 0)
        {
            var emptyRow = new RoundedPanel
            {
                Size = new Size(rowWidth, 84),
                CornerRadius = 9,
                FillColor = ExamSlotTheme.InputSurface,
                BorderColor = ExamSlotTheme.SubtleBorder
            };
            emptyRow.Controls.Add(new Label
            {
                Text = "No exam sessions scheduled yet.",
                Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Regular),
                ForeColor = ExamSlotTheme.MutedNavText,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            });
            _sessionRows.Add(emptyRow);
            _sessionsListPanel.Controls.Add(emptyRow);
        }
        else
        {
            foreach (var slot in orderedSlots)
            {
                var row = new RoundedPanel
                {
                    Size = new Size(rowWidth, 43),
                    Margin = new Padding(0, 0, 0, 6),
                    Padding = new Padding(16, 2, 16, 2),
                    CornerRadius = 8,
                    FillColor = ExamSlotTheme.InputSurface,
                    HoverFillColor = ExamSlotTheme.ButtonActiveSurface,
                    BorderColor = ExamSlotTheme.SubtleBorder,
                    HoverBorderColor = ExamSlotTheme.RoseAccent,
                    Cursor = Cursors.Default
                };

                var cols = CreateSessionColumnGrid(Color.Transparent);

                cols.Controls.Add(new Label
                {
                    Text = slot.CourseCode,
                    Font = ExamSlotTheme.CreateUiFont(9.3f, FontStyle.Bold),
                    ForeColor = ExamSlotTheme.RoseCode,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                }, 0, 0);

                cols.Controls.Add(new Label
                {
                    Text = slot.CourseTitle,
                    Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Bold),
                    ForeColor = ExamSlotTheme.LightText,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    UseMnemonic = false
                }, 1, 0);

                cols.Controls.Add(new Label
                {
                    Text = slot.DateDisplay,
                    Font = ExamSlotTheme.CreateUiFont(9f, FontStyle.Regular),
                    ForeColor = ExamSlotTheme.SoftText,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                }, 2, 0);

                cols.Controls.Add(new Label
                {
                    Text = slot.TimeRangeDisplay,
                    Font = ExamSlotTheme.CreateUiFont(9f, FontStyle.Regular),
                    ForeColor = ExamSlotTheme.MutedNavText,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                }, 3, 0);

                cols.Controls.Add(new Label
                {
                    Text = slot.Hall,
                    Font = ExamSlotTheme.CreateUiFont(9f, FontStyle.Bold),
                    ForeColor = ExamSlotTheme.ChampagnePrimary,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                }, 4, 0);

                row.Controls.Add(cols);
                row.AttachHoverTracking();
                _sessionRows.Add(row);
                _sessionsListPanel.Controls.Add(row);
            }
        }

        _sessionsListPanel.ResumeLayout(true);
    }

    public void PlayEntranceAnimations()
    {
        RefreshData(animateCounters: true);

        for (int i = 0; i < _kpiCards.Count; i++)
        {
            _kpiCards[i].PlayReveal(delayMs: i * 45, durationMs: 240, slidePixels: 10);
        }

        _sessionsTableCard.PlayReveal(delayMs: 90, durationMs: 250, slidePixels: 8);

        int maxRows = Math.Min(_sessionRows.Count, 8);
        for (int i = 0; i < maxRows; i++)
        {
            _sessionRows[i].PlayReveal(delayMs: 130 + i * 35, durationMs: 210, slidePixels: 6);
        }
    }

    private void CancelCounterAnimations()
    {
        foreach (var cts in _counterAnimations)
        {
            cts.Cancel();
        }
        _counterAnimations.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CancelCounterAnimations();
        }
        base.Dispose(disposing);
    }
}
