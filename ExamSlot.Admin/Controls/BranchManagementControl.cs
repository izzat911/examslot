using System.Drawing.Drawing2D;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Dialogs;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Controls;

public enum ToastKind
{
    Info,
    Success,
    Error
}

/// <summary>
/// Clean, spacious Branch Management screen with search/filter, custom hoverable
/// table rows, animated Add/Details/Confirm dialogs, and soft-delete archiving.
/// </summary>
public sealed class BranchManagementControl : UserControl, IAnimatedAdminPage
{
    private enum BranchFilter
    {
        All,
        Active,
        Archived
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
    private AnimatedButton _filterArchivedBtn = null!;

    private BranchFilter _activeFilter = BranchFilter.All;
    private string _searchQuery = string.Empty;

    public BranchManagementControl(AdminStore store, Action<string, ToastKind> notify)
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
            Text = "Branch Management",
            Font = ExamSlotTheme.CreateDisplayFont(23f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 4)
        };

        var subtitle = new Label
        {
            Text = "Manage and monitor all registered branches.",
            Font = ExamSlotTheme.CreateUiFont(9.8f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(2, 48)
        };

        var addBtn = ExamSlotTheme.CreatePrimaryButton("+ Add Branch", 9.5f);
        addBtn.Size = new Size(138, 40);
        addBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        addBtn.Click += (_, _) => OpenAddBranchDialog();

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
            PlaceholderText = "Search by Branch ID, name, or location..."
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

        _filterAllBtn = CreateFilterButton("All", BranchFilter.All, 58);
        _filterActiveBtn = CreateFilterButton("Active", BranchFilter.Active, 74);
        _filterArchivedBtn = CreateFilterButton("Archived", BranchFilter.Archived, 86);

        filterFlow.Controls.Add(_filterAllBtn);
        filterFlow.Controls.Add(_filterActiveBtn);
        filterFlow.Controls.Add(_filterArchivedBtn);

        bar.Resize += (_, _) =>
        {
            filterFlow.Location = new Point(Math.Max(320, bar.Width - filterFlow.Width), 5);
        };

        UpdateFilterButtonStates();

        bar.Controls.Add(searchShell);
        bar.Controls.Add(filterFlow);
        return bar;
    }

    private AnimatedButton CreateFilterButton(string text, BranchFilter filter, int width)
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
        _filterAllBtn.SetNavActive(_activeFilter == BranchFilter.All);
        _filterActiveBtn.SetNavActive(_activeFilter == BranchFilter.Active);
        _filterArchivedBtn.SetNavActive(_activeFilter == BranchFilter.Archived);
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

        // Column header row (left/right padding matches rowsPanel + rowCard padding for exact alignment)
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
        headerColumns.Controls.Add(CreateHeaderLabel("BRANCH ID"), 0, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("BRANCH NAME"), 1, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("LOCATION"), 2, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("STATUS"), 3, 0);
        headerColumns.Controls.Add(CreateHeaderLabel("ACTIONS"), 4, 0);
        headerRow.Controls.Add(headerColumns);

        // Scrollable rows area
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

        // Bottom table summary strip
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
            Width = 460,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var archivePolicyLabel = new Label
        {
            Text = "Soft-delete preserves historical branch records",
            Font = ExamSlotTheme.CreateUiFont(8.3f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedMeta,
            Dock = DockStyle.Right,
            AutoSize = false,
            Width = 320,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };

        tableFooter.Controls.Add(_tableSummaryLabel);
        tableFooter.Controls.Add(archivePolicyLabel);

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
            ColumnCount = 5,
            RowCount = 1,
            BackColor = backColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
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
        var filtered = GetFilteredBranches().ToList();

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
                    ? "No branches match the selected filter."
                    : $"No branches found matching \"{_searchQuery}\".",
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
            foreach (var branch in filtered)
            {
                var row = BuildBranchRow(branch, rowWidth);
                _rowCards.Add(row);
                _rowsPanel.Controls.Add(row);
            }
        }

        _rowsPanel.ResumeLayout(true);

        int activeCount = _store.Branches.Count(b => !b.IsDeleted && b.IsActive);
        int archivedCount = _store.Branches.Count(b => b.IsDeleted);
        _tableSummaryLabel.Text =
            $"Showing {filtered.Count} of {_store.Branches.Count} branches  ·  {activeCount} active  ·  {archivedCount} archived";

        if (animateRows && IsHandleCreated)
        {
            PlayRowStaggerAnimations();
        }
    }

    private RoundedPanel BuildBranchRow(BranchItem branch, int rowWidth)
    {
        var rowCard = new RoundedPanel
        {
            Size = new Size(rowWidth, 58),
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(16, 4, 14, 4),
            CornerRadius = 9,
            FillColor = branch.IsDeleted ? ExamSlotTheme.PanelBurgundy : ExamSlotTheme.InputSurface,
            HoverFillColor = branch.IsDeleted ? ExamSlotTheme.InputSurface : ExamSlotTheme.ButtonActiveSurface,
            BorderColor = branch.IsDeleted ? ExamSlotTheme.TopbarBorder : ExamSlotTheme.SubtleBorder,
            HoverBorderColor = branch.IsDeleted ? ExamSlotTheme.ControlBorder : ExamSlotTheme.RoseAccent
        };

        var cols = CreateColumnGrid(Color.Transparent);

        var idLbl = new Label
        {
            Text = branch.Id,
            Font = ExamSlotTheme.CreateUiFont(9.3f, FontStyle.Bold),
            ForeColor = branch.IsDeleted ? ExamSlotTheme.MutedMeta : ExamSlotTheme.RoseCode,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        var nameLbl = new Label
        {
            Text = branch.Name,
            Font = ExamSlotTheme.CreateUiFont(9.6f, FontStyle.Bold),
            ForeColor = branch.IsDeleted ? ExamSlotTheme.MutedNavText : ExamSlotTheme.LightText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        var locLbl = new Label
        {
            Text = string.IsNullOrWhiteSpace(branch.Location) ? "—" : branch.Location,
            Font = ExamSlotTheme.CreateUiFont(9f, FontStyle.Regular),
            ForeColor = branch.IsDeleted ? ExamSlotTheme.MutedMeta : ExamSlotTheme.MutedNavText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        // Status pill cell
        var statusHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        var statusPill = new Label
        {
            Text = branch.StatusDisplay,
            Font = ExamSlotTheme.CreateUiFont(8.2f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
            Location = new Point(0, 13),
            BackColor = branch.IsDeleted ? ExamSlotTheme.ClashBg : ExamSlotTheme.ApprovedBg,
            ForeColor = branch.IsDeleted ? ExamSlotTheme.ClashText : ExamSlotTheme.ApprovedText,
            UseMnemonic = false
        };
        statusPill.Paint += (_, e) =>
        {
            var borderColor = branch.IsDeleted ? ExamSlotTheme.ClashBorder : ExamSlotTheme.ApprovedBorder;
            using var pen = new Pen(borderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, statusPill.Width - 1, statusPill.Height - 1);
        };
        statusHost.Controls.Add(statusPill);

        // Actions cell: View + Soft-Delete
        var actionsHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 8, 0, 0)
        };

        var viewBtn = ExamSlotTheme.CreateSecondaryButton("View", 8.6f);
        viewBtn.Size = new Size(64, 30);
        viewBtn.Margin = new Padding(0, 0, 8, 0);
        viewBtn.Click += (_, _) => OpenBranchDetailsDialog(branch);
        actionsHost.Controls.Add(viewBtn);

        if (!branch.IsDeleted)
        {
            var deleteBtn = new AnimatedButton
            {
                Text = "Delete",
                Size = new Size(70, 30),
                CornerRadius = 7,
                HasBorder = true,
                NormalBackColor = ExamSlotTheme.ButtonSecondarySurface,
                HoverBackColor = ExamSlotTheme.ClashBg,
                NormalForeColor = ExamSlotTheme.ClashText,
                HoverForeColor = Color.White,
                NormalBorderColor = ExamSlotTheme.ControlBorder,
                HoverBorderColor = ExamSlotTheme.ClashBorder,
                Font = ExamSlotTheme.CreateUiFont(8.6f, FontStyle.Regular)
            };
            deleteBtn.Click += (_, _) => ConfirmAndSoftDeleteBranch(branch);
            actionsHost.Controls.Add(deleteBtn);
        }
        else
        {
            var archivedTag = new Label
            {
                Text = "Archived",
                Font = ExamSlotTheme.CreateUiFont(8.4f, FontStyle.Italic),
                ForeColor = ExamSlotTheme.MutedMeta,
                AutoSize = true,
                Padding = new Padding(4, 6, 0, 0),
                UseMnemonic = false
            };
            actionsHost.Controls.Add(archivedTag);
        }

        cols.Controls.Add(idLbl, 0, 0);
        cols.Controls.Add(nameLbl, 1, 0);
        cols.Controls.Add(locLbl, 2, 0);
        cols.Controls.Add(statusHost, 3, 0);
        cols.Controls.Add(actionsHost, 4, 0);

        rowCard.Controls.Add(cols);
        rowCard.AttachHoverTracking();
        return rowCard;
    }

    private IEnumerable<BranchItem> GetFilteredBranches()
    {
        IEnumerable<BranchItem> items = _store.Branches;

        items = _activeFilter switch
        {
            BranchFilter.Active => items.Where(b => !b.IsDeleted && b.IsActive),
            BranchFilter.Archived => items.Where(b => b.IsDeleted),
            _ => items
        };

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            items = items.Where(b =>
                b.Id.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                b.Code.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                b.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) ||
                b.Location.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase));
        }

        return items;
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

    private void OpenAddBranchDialog()
    {
        using var dialog = new AddBranchDialog(_store);
        var result = WinFormsAnimator.ShowDialogSmooth(dialog, FindForm());
        if (result == DialogResult.OK && dialog.CreatedBranch != null)
        {
            RenderRows(animateRows: true);
            _notify($"Branch \"{dialog.CreatedBranch.Name}\" ({dialog.CreatedBranch.Id}) added.", ToastKind.Success);
        }
    }

    private void OpenBranchDetailsDialog(BranchItem branch)
    {
        using var dialog = new BranchDetailsDialog(branch, _store);
        WinFormsAnimator.ShowDialogSmooth(dialog, FindForm());
    }

    private async void ConfirmAndSoftDeleteBranch(BranchItem branch)
    {
        using var confirm = new ConfirmActionDialog(
            $"Archive {branch.Id}?",
            $"Soft-delete \"{branch.Name}\" ({branch.Id})?\n\nIts status will change to Archived and the record will remain safely preserved in the system.",
            "Archive Branch");

        if (WinFormsAnimator.ShowDialogSmooth(confirm, FindForm()) != DialogResult.OK)
        {
            return;
        }

        Enabled = false;
        var (ok, message) = await _store.SoftDeleteBranchAsync(branch.Id);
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
