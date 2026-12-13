using ExamSlot.Admin.Data;
using ExamSlot.Admin.Dialogs;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

/// <summary>
/// Clean, spacious FIFO Change Requests screen styled consistently with
/// Branch Management and Course Management: search by student name or roll number,
/// Pending/Approved/Rejected filters, oldest-first FIFO queue order, and animated details/approval dialog.
/// </summary>
public sealed class ChangeRequestsControl : UserControl, IAnimatedAdminPage
{
    private enum RequestFilter
    {
        All,
        Pending,
        Approved,
        Rejected
    }

    private readonly SampleAdminStore _store;
    private readonly Action<string, ToastKind> _notify;
    private readonly List<RoundedPanel> _rowCards = new();

    private RoundedPanel _tableCard = null!;
    private FlowLayoutPanel _rowsPanel = null!;
    private TextBox _searchBox = null!;
    private Label _tableSummaryLabel = null!;
    private Label _pendingBadgeLabel = null!;
    private AnimatedButton _processNextBtn = null!;

    private AnimatedButton _filterAllBtn = null!;
    private AnimatedButton _filterPendingBtn = null!;
    private AnimatedButton _filterApprovedBtn = null!;
    private AnimatedButton _filterRejectedBtn = null!;

    private RequestFilter _activeFilter = RequestFilter.All;
    private string _searchQuery = string.Empty;

    public ChangeRequestsControl(SampleAdminStore store, Action<string, ToastKind> notify)
    {
        _store = store;
        _notify = notify;

        DoubleBuffered = true;
        BackColor = ExamSlotTheme.SplitBurgundy;
        Dock = DockStyle.Fill;
        Padding = new Padding(40, 26, 40, 22);

        BuildLayout();
        RenderRows(animateRows: false);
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        root.Controls.Add(BuildPageHeader(), 0, 0);
        root.Controls.Add(BuildToolbar(), 0, 1);
        root.Controls.Add(BuildTableCard(), 0, 2);

        Controls.Add(root);
    }

    private Control BuildPageHeader()
    {
        var header = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.SplitBurgundy
        };

        var heading = new Label
        {
            Text = "Change Requests",
            Font = ExamSlotTheme.CreateDisplayFont(23f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 4)
        };

        var subtitle = new Label
        {
            Text = "Review student change requests in strict FIFO arrival order (oldest pending first).",
            Font = ExamSlotTheme.CreateUiFont(9.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(2, 48)
        };

        var rightPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Padding = Padding.Empty
        };

        _pendingBadgeLabel = new Label
        {
            Text = "0 Pending",
            Font = ExamSlotTheme.CreateUiFont(8.4f, FontStyle.Bold),
            BackColor = ExamSlotTheme.PendingBg,
            ForeColor = ExamSlotTheme.PendingText,
            AutoSize = true,
            Padding = new Padding(12, 9, 12, 9),
            Margin = new Padding(0, 2, 10, 0),
            UseMnemonic = false
        };

        _processNextBtn = ExamSlotTheme.CreatePrimaryButton("Process Next (FIFO)", 9.2f);
        _processNextBtn.Size = new Size(168, 38);
        _processNextBtn.Margin = Padding.Empty;
        _processNextBtn.Click += (_, _) => OpenNextPendingDialog();

        rightPanel.Controls.Add(_pendingBadgeLabel);
        rightPanel.Controls.Add(_processNextBtn);

        header.Resize += (_, _) =>
        {
            rightPanel.Location = new Point(Math.Max(420, header.Width - rightPanel.Width), 16);
        };

        header.Controls.AddRange(new Control[] { heading, subtitle, rightPanel });
        return header;
    }

    private Control BuildToolbar()
    {
        var bar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Padding = new Padding(0, 4, 0, 10)
        };

        var searchShell = new RoundedPanel
        {
            Size = new Size(340, 36),
            Location = new Point(0, 3),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            HoverFillColor = ExamSlotTheme.InputHoverSurface,
            BorderColor = ExamSlotTheme.ControlBorder,
            HoverBorderColor = ExamSlotTheme.DrawerAccentBorder
        };

        _searchBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
            Location = new Point(12, 9),
            Width = 314,
            PlaceholderText = "Search by student name, roll number, or course..."
        };
        _searchBox.Enter += (_, _) =>
        {
            searchShell.BorderColor = ExamSlotTheme.ChampagnePrimary;
            searchShell.Invalidate();
        };
        _searchBox.Leave += (_, _) =>
        {
            searchShell.BorderColor = ExamSlotTheme.ControlBorder;
            searchShell.Invalidate();
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _searchQuery = _searchBox.Text.Trim();
            RenderRows(animateRows: false);
        };
        searchShell.Controls.Add(_searchBox);

        var filterFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(520, 5)
        };

        _filterAllBtn = CreateFilterButton("All", RequestFilter.All, 56);
        _filterPendingBtn = CreateFilterButton("Pending", RequestFilter.Pending, 78);
        _filterApprovedBtn = CreateFilterButton("Approved", RequestFilter.Approved, 86);
        _filterRejectedBtn = CreateFilterButton("Rejected", RequestFilter.Rejected, 82);

        filterFlow.Controls.AddRange(new Control[]
        {
            _filterAllBtn,
            _filterPendingBtn,
            _filterApprovedBtn,
            _filterRejectedBtn
        });

        bar.Resize += (_, _) =>
        {
            filterFlow.Location = new Point(Math.Max(360, bar.Width - filterFlow.Width), 5);
        };

        UpdateFilterButtonStates();

        bar.Controls.Add(searchShell);
        bar.Controls.Add(filterFlow);
        return bar;
    }

    private AnimatedButton CreateFilterButton(string text, RequestFilter filter, int width)
    {
        var btn = new AnimatedButton
        {
            Text = text,
            Size = new Size(width, 32),
            Margin = new Padding(6, 0, 0, 0),
            CornerRadius = 7,
            IsNavTab = true,
            HasBorder = true,
            NormalBackColor = ExamSlotTheme.PanelBurgundy,
            HoverBackColor = ExamSlotTheme.NavActiveSurface,
            NormalForeColor = ExamSlotTheme.MutedNavText,
            HoverForeColor = ExamSlotTheme.IvoryHeading,
            NormalBorderColor = ExamSlotTheme.SubtleBorder,
            HoverBorderColor = ExamSlotTheme.NavActiveBorder,
            ActiveIndicatorColor = ExamSlotTheme.ChampagnePrimary,
            Font = ExamSlotTheme.CreateUiFont(8.8f, FontStyle.Regular)
        };
        btn.Click += (_, _) =>
        {
            _activeFilter = filter;
            UpdateFilterButtonStates();
            RenderRows(animateRows: true);
        };
        return btn;
    }

    private void UpdateFilterButtonStates()
    {
        _filterAllBtn.SetNavActive(_activeFilter == RequestFilter.All);
        _filterPendingBtn.SetNavActive(_activeFilter == RequestFilter.Pending);
        _filterApprovedBtn.SetNavActive(_activeFilter == RequestFilter.Approved);
        _filterRejectedBtn.SetNavActive(_activeFilter == RequestFilter.Rejected);
    }

    private Control BuildTableCard()
    {
        _tableCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            FillColor = ExamSlotTheme.CardSurface,
            BorderColor = ExamSlotTheme.SubtleBorder,
            Padding = new Padding(1)
        };

        var tableLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = ExamSlotTheme.CardSurface
        };
        tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));

        var headerRow = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.PanelBurgundy,
            Padding = new Padding(32, 0, 34, 0)
        };
        headerRow.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.SubtleBorder, 1);
            e.Graphics.DrawLine(pen, 0, headerRow.Height - 1, headerRow.Width, headerRow.Height - 1);
        };

        var headerColumns = CreateColumnGrid(ExamSlotTheme.PanelBurgundy);
        headerColumns.Controls.Add(CreateHeaderLabel("QUEUE"), 0, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("STUDENT"), 1, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("REQUEST TYPE"), 2, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("SUBMITTED"), 3, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("STATUS"), 4, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("ACTIONS"), 5, 0);
        headerRow.Controls.Add(headerColumns);

        _rowsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = ExamSlotTheme.CardSurface,
            Padding = new Padding(16, 14, 16, 10)
        };
        _rowsPanel.Resize += (_, _) => ResizeRowWidths();

        var tableFooter = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.PanelBurgundy,
            Padding = new Padding(20, 0, 20, 0)
        };
        tableFooter.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.TopbarBorder, 1);
            e.Graphics.DrawLine(pen, 0, 0, tableFooter.Width, 0);
        };

        _tableSummaryLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            Dock = DockStyle.Left,
            AutoSize = false,
            Width = 480,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var fifoPolicyLabel = new Label
        {
            Text = "Oldest pending request stays at the front (FIFO)",
            Font = ExamSlotTheme.CreateUiFont(8.3f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 320,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };

        tableFooter.Controls.Add(_tableSummaryLabel);
        tableFooter.Controls.Add(fifoPolicyLabel);

        tableLayout.Controls.Add(headerRow, 0, 0);
        tableLayout.Controls.Add(_rowsPanel, 0, 1);
        tableLayout.Controls.Add(tableFooter, 0, 2);

        _tableCard.Controls.Add(tableLayout);
        return _tableCard;
    }

    private static TableLayoutPanel CreateColumnGrid(Color backColor)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = backColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        return grid;
    }

    private static Label CreateHeaderLabel(string text) => new()
    {
        Text = text,
        Font = ExamSlotTheme.CreateUiFont(8.1f, FontStyle.Bold),
        ForeColor = ExamSlotTheme.MutedLabel,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false
    };

    private IReadOnlyList<ChangeRequestItem> GetFilteredRequests()
    {
        IEnumerable<ChangeRequestItem> query = _store.GetAllRequestsOrdered();

        query = _activeFilter switch
        {
            RequestFilter.Pending => query.Where(r => r.Status == ChangeRequestStatus.Pending),
            RequestFilter.Approved => query.Where(r => r.Status == ChangeRequestStatus.Approved),
            RequestFilter.Rejected => query.Where(r => r.Status == ChangeRequestStatus.Rejected),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            query = query.Where(r =>
                r.StudentName.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                r.StudentId.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                r.CourseCode.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                r.CourseTitle.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                r.RequestType.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    private void RenderRows(bool animateRows)
    {
        var all = _store.GetAllRequestsOrdered();
        var filtered = GetFilteredRequests();
        var nextPending = _store.PeekNextPendingRequest();

        int pendingCount = all.Count(r => r.Status == ChangeRequestStatus.Pending);
        int approvedCount = all.Count(r => r.Status == ChangeRequestStatus.Approved);
        int rejectedCount = all.Count(r => r.Status == ChangeRequestStatus.Rejected);

        _pendingBadgeLabel.Text = pendingCount == 1 ? "1 Pending" : $"{pendingCount} Pending";
        _processNextBtn.Enabled = pendingCount > 0;
        _tableSummaryLabel.Text =
            $"Showing {filtered.Count} of {all.Count} requests  ·  {pendingCount} pending  ·  {approvedCount} approved  ·  {rejectedCount} rejected";
        _tableSummaryLabel.Refresh();
        _pendingBadgeLabel.Refresh();

        _rowsPanel.SuspendLayout();
        _rowsPanel.Controls.Clear();
        _rowCards.Clear();

        int rowWidth = CalculateRowWidth();

        if (filtered.Count == 0)
        {
            var emptyCard = new RoundedPanel
            {
                Size = new Size(rowWidth, 120),
                CornerRadius = 10,
                FillColor = ExamSlotTheme.PanelBurgundy,
                HoverFillColor = ExamSlotTheme.PanelBurgundy,
                BorderColor = ExamSlotTheme.SubtleBorder,
                HoverBorderColor = ExamSlotTheme.SubtleBorder,
                Margin = new Padding(0, 6, 0, 0),
                Padding = new Padding(24)
            };

            var emptyText = new Label
            {
                Text = all.Count == 0
                    ? "No student change requests in the queue."
                    : "No change requests match the current filter or search.",
                Font = ExamSlotTheme.CreateUiFont(10f, FontStyle.Regular),
                ForeColor = ExamSlotTheme.MutedNavText,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            emptyCard.Controls.Add(emptyText);
            _rowsPanel.Controls.Add(emptyCard);
            _rowsPanel.ResumeLayout(true);
            return;
        }

        foreach (var item in filtered)
        {
            bool isNext = nextPending != null && string.Equals(nextPending.Id, item.Id, StringComparison.OrdinalIgnoreCase);
            var card = CreateRequestRowCard(item, rowWidth, isNext);
            _rowCards.Add(card);
            _rowsPanel.Controls.Add(card);
        }

        _rowsPanel.ResumeLayout(true);

        if (animateRows)
        {
            PlayRowStaggerAnimations();
        }
    }

    private RoundedPanel CreateRequestRowCard(ChangeRequestItem item, int rowWidth, bool isNextInFifo)
    {
        var card = new RoundedPanel
        {
            Size = new Size(rowWidth, 68),
            CornerRadius = 10,
            FillColor = ExamSlotTheme.PanelBurgundy,
            HoverFillColor = ExamSlotTheme.NavActiveSurface,
            BorderColor = isNextInFifo ? ExamSlotTheme.ChampagnePrimary : ExamSlotTheme.SubtleBorder,
            HoverBorderColor = ExamSlotTheme.DrawerAccentBorder,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(16, 8, 16, 8),
            Cursor = Cursors.Hand
        };

        var grid = CreateColumnGrid(Color.Transparent);

        // Col 0: Queue number (+ NEXT pill if front of FIFO)
        var queuePanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var queueLbl = new Label
        {
            Text = $"#{item.QueueNumber:00}",
            Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Bold),
            ForeColor = item.Status == ChangeRequestStatus.Pending ? ExamSlotTheme.ChampagnePrimary : ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, isNextInFifo ? 7 : 15)
        };
        queuePanel.Controls.Add(queueLbl);
        if (isNextInFifo)
        {
            var nextPill = new Label
            {
                Text = "NEXT",
                Font = ExamSlotTheme.CreateUiFont(7f, FontStyle.Bold),
                BackColor = ExamSlotTheme.ChampagnePrimary,
                ForeColor = ExamSlotTheme.TopbarBackground,
                AutoSize = true,
                Padding = new Padding(5, 1, 5, 1),
                Location = new Point(0, 29),
                UseMnemonic = false
            };
            queuePanel.Controls.Add(nextPill);
        }

        // Col 1: Student Name & Roll Number
        var studentPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var studentNameLbl = new Label
        {
            Text = item.StudentName,
            Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            MaximumSize = new Size(210, 20),
            AutoEllipsis = true,
            UseMnemonic = false,
            Location = new Point(0, 7)
        };
        var studentIdLbl = new Label
        {
            Text = $"Roll No: {item.StudentId}",
            Font = ExamSlotTheme.CreateUiFont(8.3f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.RoseCode,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 28)
        };
        studentPanel.Controls.AddRange(new Control[] { studentNameLbl, studentIdLbl });

        // Col 2: Request Type & Course
        var reqPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var reqTypeLbl = new Label
        {
            Text = item.RequestType,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.SoftText,
            AutoSize = true,
            MaximumSize = new Size(210, 20),
            AutoEllipsis = true,
            UseMnemonic = false,
            Location = new Point(0, 7)
        };
        var courseSubLbl = new Label
        {
            Text = $"{item.CourseCode} · {item.CourseTitle}",
            Font = ExamSlotTheme.CreateUiFont(8.1f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            MaximumSize = new Size(210, 18),
            AutoEllipsis = true,
            UseMnemonic = false,
            Location = new Point(0, 28)
        };
        reqPanel.Controls.AddRange(new Control[] { reqTypeLbl, courseSubLbl });

        // Col 3: Submitted timestamp
        var timeLbl = new Label
        {
            Text = item.SubmittedAt.ToString("MMM dd, yyyy\nhh:mm tt"),
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        // Col 4: Status badge
        var statusHost = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var (stBg, stFg) = item.Status switch
        {
            ChangeRequestStatus.Approved => (ExamSlotTheme.ApprovedBg, ExamSlotTheme.ApprovedText),
            ChangeRequestStatus.Rejected => (ExamSlotTheme.ClashBg, ExamSlotTheme.ClashText),
            _ => (ExamSlotTheme.PendingBg, ExamSlotTheme.PendingText)
        };
        var statusPill = new Label
        {
            Text = item.Status.ToString(),
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            BackColor = stBg,
            ForeColor = stFg,
            AutoSize = true,
            Padding = new Padding(9, 4, 9, 4),
            Location = new Point(0, 14),
            UseMnemonic = false
        };
        statusHost.Controls.Add(statusPill);

        // Col 5: Action button
        var actionsPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        var btnReview = item.Status == ChangeRequestStatus.Pending
            ? ExamSlotTheme.CreatePrimaryButton("Review", 8.4f)
            : ExamSlotTheme.CreateSecondaryButton("View", 8.4f);
        btnReview.Size = new Size(76, 30);
        btnReview.Location = new Point(0, 11);
        btnReview.Click += (_, _) => OpenRequestDetails(item, isNextInFifo);
        actionsPanel.Controls.Add(btnReview);

        grid.Controls.Add(queuePanel, 0, 0);
        grid.Controls.Add(studentPanel, 1, 0);
        grid.Controls.Add(reqPanel, 2, 0);
        grid.Controls.Add(timeLbl, 3, 0);
        grid.Controls.Add(statusHost, 4, 0);
        grid.Controls.Add(actionsPanel, 5, 0);

        card.Controls.Add(grid);
        card.AttachHoverTracking();

        void OpenRow(object? s, EventArgs e) => OpenRequestDetails(item, isNextInFifo);
        card.Click += OpenRow;
        foreach (Control child in new Control[] { queueLbl, studentNameLbl, studentIdLbl, reqTypeLbl, courseSubLbl, timeLbl, statusPill })
        {
            child.Cursor = Cursors.Hand;
            child.Click += OpenRow;
        }

        return card;
    }

    private void OpenNextPendingDialog()
    {
        var next = _store.PeekNextPendingRequest();
        if (next == null)
        {
            _notify("No pending change requests remaining in the FIFO queue.", ToastKind.Info);
            return;
        }
        OpenRequestDetails(next, isNextInFifo: true);
    }

    private void OpenRequestDetails(ChangeRequestItem item, bool isNextInFifo)
    {
        using var dialog = new ChangeRequestDetailsDialog(item, _store, isNextInFifo);
        if (WinFormsAnimator.ShowDialogSmooth(dialog, FindForm()) == DialogResult.OK)
        {
            RenderRows(animateRows: true);
            ToastKind kind = item.Status == ChangeRequestStatus.Approved ? ToastKind.Success : ToastKind.Info;
            _notify(dialog.OutcomeMessage, kind);
        }
    }

    private int CalculateRowWidth()
        => Math.Max(640, _rowsPanel.ClientSize.Width - 36);

    private void ResizeRowWidths()
    {
        int rowWidth = CalculateRowWidth();
        foreach (Control c in _rowsPanel.Controls)
        {
            c.Width = rowWidth;
        }
    }

    public void RefreshData()
    {
        RenderRows(animateRows: false);
    }

    public void PlayEntranceAnimations()
    {
        _tableCard.PlayReveal(delayMs: 30, durationMs: 220, slidePixels: 8);
        PlayRowStaggerAnimations();
    }

    private void PlayRowStaggerAnimations()
    {
        int maxStagger = Math.Min(_rowCards.Count, 10);
        for (int i = 0; i < maxStagger; i++)
        {
            _rowCards[i].PlayReveal(delayMs: 60 + i * 35, durationMs: 210, slidePixels: 8);
        }
    }
}
