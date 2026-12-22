using ExamSlot.Admin.Data;
using ExamSlot.Admin.Dialogs;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

/// <summary>
/// Clean, spacious Course Management screen consistent with Branch Management:
/// search by code or title, status filter, hoverable table rows, and animated Add/Edit/View/Deactivate dialogs.
/// </summary>
public sealed class CourseManagementControl : UserControl, IAnimatedAdminPage
{
    private enum CourseFilter
    {
        All,
        Active,
        Inactive
    }

    private readonly AdminStore _store;
    private readonly Action<string, ToastKind> _notify;
    private readonly List<RoundedPanel> _rowCards = new();

    private RoundedPanel _tableCard = null!;
    private FlowLayoutPanel _rowsPanel = null!;
    private TextBox _searchBox = null!;
    private Label _tableSummaryLabel = null!;

    private AnimatedButton _filterAllBtn = null!;
    private AnimatedButton _filterActiveBtn = null!;
    private AnimatedButton _filterInactiveBtn = null!;

    private CourseFilter _activeFilter = CourseFilter.All;
    private string _searchQuery = string.Empty;

    public CourseManagementControl(AdminStore store, Action<string, ToastKind> notify)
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
            Text = "Course Management",
            Font = ExamSlotTheme.CreateDisplayFont(23f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 4)
        };

        var subtitle = new Label
        {
            Text = "Manage courses, departments, and academic details.",
            Font = ExamSlotTheme.CreateUiFont(9.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(2, 48)
        };

        var addBtn = ExamSlotTheme.CreatePrimaryButton("+ Add Course", 9.5f);
        addBtn.Size = new Size(138, 40);
        addBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        addBtn.Click += (_, _) => OpenAddCourseDialog();

        header.Resize += (_, _) =>
        {
            addBtn.Location = new Point(Math.Max(340, header.Width - addBtn.Width), 16);
        };

        header.Controls.Add(heading);
        header.Controls.Add(subtitle);
        header.Controls.Add(addBtn);
        return header;
    }

    private Control BuildToolbar()
    {
        var bar = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = ExamSlotTheme.SplitBurgundy,
            Padding = new Padding(0, 6, 0, 10)
        };

        var searchShell = new RoundedPanel
        {
            Size = new Size(344, 36),
            Location = new Point(0, 4),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            BorderColor = ExamSlotTheme.ControlBorder
        };

        _searchBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(9.4f, FontStyle.Regular),
            Location = new Point(12, 8),
            Width = 318,
            PlaceholderText = "Search by course code or title..."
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
            Location = new Point(560, 5)
        };

        _filterAllBtn = CreateFilterButton("All", CourseFilter.All, 58);
        _filterActiveBtn = CreateFilterButton("Active", CourseFilter.Active, 74);
        _filterInactiveBtn = CreateFilterButton("Inactive", CourseFilter.Inactive, 84);

        filterFlow.Controls.Add(_filterAllBtn);
        filterFlow.Controls.Add(_filterActiveBtn);
        filterFlow.Controls.Add(_filterInactiveBtn);

        bar.Resize += (_, _) =>
        {
            filterFlow.Location = new Point(Math.Max(360, bar.Width - filterFlow.Width), 5);
        };

        UpdateFilterButtonStates();

        bar.Controls.Add(searchShell);
        bar.Controls.Add(filterFlow);
        return bar;
    }

    private AnimatedButton CreateFilterButton(string text, CourseFilter filter, int width)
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
        _filterAllBtn.SetNavActive(_activeFilter == CourseFilter.All);
        _filterActiveBtn.SetNavActive(_activeFilter == CourseFilter.Active);
        _filterInactiveBtn.SetNavActive(_activeFilter == CourseFilter.Inactive);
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
            Padding = new Padding(32, 0, 52, 0)
        };
        headerRow.Paint += (_, e) =>
        {
            using var pen = new Pen(ExamSlotTheme.SubtleBorder, 1);
            e.Graphics.DrawLine(pen, 0, headerRow.Height - 1, headerRow.Width, headerRow.Height - 1);
        };

        var headerColumns = CreateColumnGrid(ExamSlotTheme.PanelBurgundy);
        headerColumns.Controls.Add(CreateHeaderLabel("COURSE ID"), 0, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("COURSE CODE"), 1, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("COURSE TITLE"), 2, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("CREDIT HOURS"), 3, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("DEPARTMENT"), 4, 0);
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

        var policyLabel = new Label
        {
            Text = "Unique codes enforced · Safe deactivation preserves slots",
            Font = ExamSlotTheme.CreateUiFont(8.2f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 430,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };

        tableFooter.Controls.Add(_tableSummaryLabel);
        tableFooter.Controls.Add(policyLabel);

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
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23f));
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

    private void RenderRows(bool animateRows)
    {
        var filtered = GetFilteredCourses().ToList();

        _rowsPanel.SuspendLayout();
        _rowsPanel.Controls.Clear();
        _rowCards.Clear();

        int rowWidth = CalculateRowWidth();

        if (filtered.Count == 0)
        {
            var emptyCard = new RoundedPanel
            {
                Size = new Size(rowWidth, 96),
                Margin = new Padding(0, 4, 0, 0),
                CornerRadius = 10,
                FillColor = ExamSlotTheme.InputSurface,
                BorderColor = ExamSlotTheme.SubtleBorder
            };
            var emptyLbl = new Label
            {
                Text = string.IsNullOrWhiteSpace(_searchQuery)
                    ? "No courses match the selected filter."
                    : $"No courses found matching \"{_searchQuery}\".",
                Font = ExamSlotTheme.CreateUiFont(9.8f, FontStyle.Regular),
                ForeColor = ExamSlotTheme.MutedNavText,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            emptyCard.Controls.Add(emptyLbl);
            _rowCards.Add(emptyCard);
            _rowsPanel.Controls.Add(emptyCard);
        }
        else
        {
            foreach (var course in filtered)
            {
                var row = BuildCourseRow(course, rowWidth);
                _rowCards.Add(row);
                _rowsPanel.Controls.Add(row);
            }
        }

        _rowsPanel.ResumeLayout(true);

        int activeCount = _store.Courses.Count(c => c.IsActive);
        int inactiveCount = _store.Courses.Count(c => !c.IsActive);
        _tableSummaryLabel.Text =
            $"Showing {filtered.Count} of {_store.Courses.Count} courses  ·  {activeCount} active  ·  {inactiveCount} inactive";

        if (animateRows && IsHandleCreated)
        {
            PlayRowStaggerAnimations();
        }
    }

    private RoundedPanel BuildCourseRow(CourseItem course, int rowWidth)
    {
        var rowCard = new RoundedPanel
        {
            Size = new Size(rowWidth, 58),
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(16, 4, 14, 4),
            CornerRadius = 9,
            FillColor = course.IsActive ? ExamSlotTheme.InputSurface : ExamSlotTheme.PanelBurgundy,
            HoverFillColor = course.IsActive ? ExamSlotTheme.ButtonActiveSurface : ExamSlotTheme.InputSurface,
            BorderColor = course.IsActive ? ExamSlotTheme.SubtleBorder : ExamSlotTheme.TopbarBorder,
            HoverBorderColor = course.IsActive ? ExamSlotTheme.RoseAccent : ExamSlotTheme.ControlBorder
        };

        var cols = CreateColumnGrid(Color.Transparent);

        var idLbl = new Label
        {
            Text = course.Id,
            Font = ExamSlotTheme.CreateUiFont(8.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var codeLbl = new Label
        {
            Text = course.Code,
            Font = ExamSlotTheme.CreateUiFont(9.3f, FontStyle.Bold),
            ForeColor = course.IsActive ? ExamSlotTheme.RoseCode : ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var titleLbl = new Label
        {
            Text = course.Title,
            Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Bold),
            ForeColor = course.IsActive ? ExamSlotTheme.LightText : ExamSlotTheme.MutedNavText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        // Credit hours + subtle inactive pill when deactivated
        var creditsHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        var creditsLbl = new Label
        {
            Text = $"{course.Credits} Cr",
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(9, 3, 9, 3),
            Location = new Point(0, 13),
            BackColor = course.IsActive ? ExamSlotTheme.CardSurface : ExamSlotTheme.ClashBg,
            ForeColor = course.IsActive ? ExamSlotTheme.ChampagnePrimary : ExamSlotTheme.ClashText,
            UseMnemonic = false
        };
        creditsLbl.Paint += (_, e) =>
        {
            var border = course.IsActive ? ExamSlotTheme.SubtleBorder : ExamSlotTheme.ClashBorder;
            using var pen = new Pen(border, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, creditsLbl.Width - 1, creditsLbl.Height - 1);
        };
        creditsHost.Controls.Add(creditsLbl);

        var deptLbl = new Label
        {
            Text = course.BranchName,
            Font = ExamSlotTheme.CreateUiFont(8.9f, FontStyle.Regular),
            ForeColor = course.IsActive ? ExamSlotTheme.MutedNavText : ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        var actionsHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };

        var viewBtn = ExamSlotTheme.CreateSecondaryButton("View", 8.5f);
        viewBtn.Size = new Size(56, 30);
        viewBtn.Margin = new Padding(0, 0, 6, 0);
        viewBtn.Click += (_, _) => OpenCourseDetailsDialog(course);
        actionsHost.Controls.Add(viewBtn);

        var editBtn = ExamSlotTheme.CreateSecondaryButton("Edit", 8.5f);
        editBtn.Size = new Size(54, 30);
        editBtn.Margin = new Padding(0, 0, 6, 0);
        editBtn.Click += (_, _) => OpenEditCourseDialog(course);
        actionsHost.Controls.Add(editBtn);

        if (course.IsActive)
        {
            var deactivateBtn = new AnimatedButton
            {
                Text = "Deactivate",
                Size = new Size(84, 30),
                CornerRadius = 7,
                HasBorder = true,
                NormalBackColor = ExamSlotTheme.ButtonSecondarySurface,
                HoverBackColor = ExamSlotTheme.ClashBg,
                NormalForeColor = ExamSlotTheme.ClashText,
                HoverForeColor = Color.White,
                NormalBorderColor = ExamSlotTheme.ControlBorder,
                HoverBorderColor = ExamSlotTheme.ClashBorder,
                Font = ExamSlotTheme.CreateUiFont(8.4f, FontStyle.Regular)
            };
            deactivateBtn.Click += (_, _) => ConfirmAndDeactivateCourse(course);
            actionsHost.Controls.Add(deactivateBtn);
        }
        else
        {
            var inactiveTag = new Label
            {
                Text = "Inactive",
                Font = ExamSlotTheme.CreateUiFont(8.3f, FontStyle.Italic),
                ForeColor = ExamSlotTheme.MutedMeta,
                AutoSize = true,
                Padding = new Padding(6, 6, 0, 0),
                UseMnemonic = false
            };
            actionsHost.Controls.Add(inactiveTag);
        }

        cols.Controls.Add(idLbl, 0, 0);
        cols.Controls.Add(codeLbl, 1, 0);
        cols.Controls.Add(titleLbl, 2, 0);
        cols.Controls.Add(creditsHost, 3, 0);
        cols.Controls.Add(deptLbl, 4, 0);
        cols.Controls.Add(actionsHost, 5, 0);

        rowCard.Controls.Add(cols);
        rowCard.AttachHoverTracking();
        return rowCard;
    }

    private IEnumerable<CourseItem> GetFilteredCourses()
    {
        IEnumerable<CourseItem> items = _store.Courses;

        items = _activeFilter switch
        {
            CourseFilter.Active => items.Where(c => c.IsActive),
            CourseFilter.Inactive => items.Where(c => !c.IsActive),
            _ => items
        };

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            items = items.Where(c =>
                c.Code.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                c.Title.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                c.BranchName.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase));
        }

        return items;
    }

    private int CalculateRowWidth()
        => Math.Max(660, _rowsPanel.ClientSize.Width - 36);

    private void ResizeRowWidths()
    {
        int rowWidth = CalculateRowWidth();
        foreach (Control c in _rowsPanel.Controls)
        {
            c.Width = rowWidth;
        }
    }

    private void OpenAddCourseDialog()
    {
        using var dialog = new CourseFormDialog(_store);
        if (WinFormsAnimator.ShowDialogSmooth(dialog, FindForm()) == DialogResult.OK && dialog.SavedCourse != null)
        {
            RenderRows(animateRows: true);
            _notify($"Course {dialog.SavedCourse.Code} — \"{dialog.SavedCourse.Title}\" added.", ToastKind.Success);
        }
    }

    private void OpenEditCourseDialog(CourseItem course)
    {
        using var dialog = new CourseFormDialog(_store, course);
        if (WinFormsAnimator.ShowDialogSmooth(dialog, FindForm()) == DialogResult.OK && dialog.SavedCourse != null)
        {
            RenderRows(animateRows: true);
            _notify($"Course {dialog.SavedCourse.Code} updated.", ToastKind.Success);
        }
    }

    private void OpenCourseDetailsDialog(CourseItem course)
    {
        using var dialog = new CourseDetailsDialog(course, _store);
        WinFormsAnimator.ShowDialogSmooth(dialog, FindForm());
    }

    private async void ConfirmAndDeactivateCourse(CourseItem course)
    {
        int linkedSlots = _store.ExamSlots.Count(s =>
            string.Equals(s.CourseCode, course.Code, StringComparison.OrdinalIgnoreCase));

        string slotNote = linkedSlots > 0
            ? $"\n\nNote: {linkedSlots} scheduled exam slot{(linkedSlots == 1 ? "" : "s")} will remain preserved."
            : "\n\nThe course record will remain safely preserved as Inactive.";

        using var confirm = new ConfirmActionDialog(
            $"Deactivate {course.Code}?",
            $"Deactivate \"{course.Title}\" ({course.Code})?{slotNote}",
            "Deactivate Course");

        if (WinFormsAnimator.ShowDialogSmooth(confirm, FindForm()) != DialogResult.OK)
        {
            return;
        }

        Enabled = false;
        var (ok, message) = await _store.DeactivateCourseAsync(course.Id);
        if (IsDisposed) return;
        Enabled = true;
        if (ok)
        {
            RenderRows(animateRows: true);
            _notify(message, ToastKind.Success);
        }
        else
        {
            _notify(message, ToastKind.Error);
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
