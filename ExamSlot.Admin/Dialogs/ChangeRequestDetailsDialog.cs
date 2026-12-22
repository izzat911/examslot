using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Warm-cream editorial modal showing complete student change request details
/// and enabling FIFO Approve / Reject actions with mandatory Admin Remarks.
/// </summary>
public sealed class ChangeRequestDetailsDialog : Form
{
    private readonly ChangeRequestItem _request;
    private readonly AdminStore _store;
    private readonly bool _isNextInQueue;

    private TextBox _remarksBox = null!;
    private Label _validationLabel = null!;

    public string OutcomeMessage { get; private set; } = string.Empty;

    public ChangeRequestDetailsDialog(ChangeRequestItem request, AdminStore store, bool isNextInQueue)
    {
        _request = request;
        _store = store;
        _isNextInQueue = isNextInQueue;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.CreamPane;
        ForeColor = ExamSlotTheme.SplitBurgundy;
        ClientSize = new Size(640, 620);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = ExamSlotTheme.CreateUiFont(9.5f, FontStyle.Regular);

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.SplitBurgundy, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi();
    }

    private void BuildUi()
    {
        bool isPending = _request.Status == ChangeRequestStatus.Pending;
        var studentRecord = _store.Students.FirstOrDefault(s =>
            string.Equals(s.StudentId, _request.StudentId, StringComparison.OrdinalIgnoreCase));
        string studentEmail = studentRecord?.Email ?? "Not on file";

        var eyebrow = new Label
        {
            Text = _isNextInQueue && isPending
                ? $"CHANGE REQUEST · QUEUE #{_request.QueueNumber:00} · NEXT IN FIFO"
                : $"CHANGE REQUEST · QUEUE #{_request.QueueNumber:00}",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 24)
        };

        var (pillBg, pillFg) = _request.Status switch
        {
            ChangeRequestStatus.Approved => (ExamSlotTheme.ApprovedBg, ExamSlotTheme.ApprovedText),
            ChangeRequestStatus.Rejected => (ExamSlotTheme.ClashBg, ExamSlotTheme.ClashText),
            _ => (ExamSlotTheme.PendingBg, ExamSlotTheme.PendingText)
        };

        var statusPill = new Label
        {
            Text = _request.Status.ToString().ToUpperInvariant(),
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 4),
            BackColor = pillBg,
            ForeColor = pillFg,
            UseMnemonic = false
        };
        statusPill.Location = new Point(ClientSize.Width - statusPill.PreferredWidth - 30, 20);

        var title = new Label
        {
            Text = $"{_request.CourseCode} — {_request.CourseTitle}",
            Font = ExamSlotTheme.CreateDisplayFont(18.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            MaximumSize = new Size(ClientSize.Width - 60, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, 48)
        };

        int y = Math.Max(94, 48 + title.GetPreferredSize(new Size(ClientSize.Width - 60, 0)).Height + 16);

        AddDetailRow("STUDENT NAME", _request.StudentName, 30, y, 270);
        AddDetailRow("ROLL NUMBER / ID", _request.StudentId, 326, y, 280);

        y += 50;
        AddDetailRow("STUDENT EMAIL", studentEmail, 30, y, 270);
        AddDetailRow("BRANCH", _request.Branch, 326, y, 280);

        y += 50;
        AddDetailRow("REQUEST TYPE", _request.RequestType, 30, y, 270);
        AddDetailRow("SUBMITTED AT", _request.SubmittedAt.ToString("MMM dd, yyyy · hh:mm tt"), 326, y, 280);

        if (!string.IsNullOrWhiteSpace(_request.CurrentSlotSummary) ||
            !string.IsNullOrWhiteSpace(_request.RequestedSlotSummary))
        {
            y += 50;
            AddDetailRow(
                "CURRENT SLOT",
                string.IsNullOrWhiteSpace(_request.CurrentSlotSummary) ? "—" : _request.CurrentSlotSummary,
                30,
                y,
                275,
                allowWrap: true);
            AddDetailRow(
                "REQUESTED SLOT",
                string.IsNullOrWhiteSpace(_request.RequestedSlotSummary) ? "—" : _request.RequestedSlotSummary,
                326,
                y,
                285,
                allowWrap: true);
            y += 22;
        }

        y += 54;
        var detailsLbl = new Label
        {
            Text = "STUDENT REQUEST DESCRIPTION",
            Font = ExamSlotTheme.CreateUiFont(7.8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, y)
        };

        var detailsBox = new RoundedPanel
        {
            Location = new Point(30, y + 19),
            Size = new Size(ClientSize.Width - 60, 68),
            CornerRadius = 8,
            FillColor = ColorTranslator.FromHtml("#f2eae0"),
            HoverFillColor = ColorTranslator.FromHtml("#f2eae0"),
            BorderColor = ColorTranslator.FromHtml("#dfd2c3"),
            HoverBorderColor = ColorTranslator.FromHtml("#dfd2c3"),
            Padding = new Padding(12, 10, 12, 10)
        };

        var detailsText = new Label
        {
            Text = string.IsNullOrWhiteSpace(_request.Details) ? "No additional details provided." : _request.Details,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        detailsBox.Controls.Add(detailsText);

        y += 98;
        var remarksLbl = new Label
        {
            Text = isPending ? "ADMIN REMARKS (REQUIRED BEFORE APPROVING OR REJECTING)" : "RECORDED ADMIN REMARKS",
            Font = ExamSlotTheme.CreateUiFont(7.8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, y)
        };

        var remarksShell = new RoundedPanel
        {
            Location = new Point(30, y + 19),
            Size = new Size(ClientSize.Width - 60, 74),
            CornerRadius = 8,
            FillColor = isPending ? Color.White : ColorTranslator.FromHtml("#f2eae0"),
            HoverFillColor = isPending ? Color.White : ColorTranslator.FromHtml("#f2eae0"),
            BorderColor = ColorTranslator.FromHtml("#cdbcb0"),
            HoverBorderColor = ExamSlotTheme.SplitBurgundy
        };

        string initialRemarks = _request.AdminRemarks;
        bool isDefaultQueuedText = initialRemarks == "Awaiting review" ||
            initialRemarks.StartsWith("Queued for review", StringComparison.OrdinalIgnoreCase) ||
            initialRemarks.StartsWith("Awaiting administrator review", StringComparison.OrdinalIgnoreCase);

        _remarksBox = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = isPending ? Color.White : ColorTranslator.FromHtml("#f2eae0"),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            Font = ExamSlotTheme.CreateUiFont(9.3f, FontStyle.Regular),
            Location = new Point(12, 10),
            Size = new Size(remarksShell.Width - 24, remarksShell.Height - 20),
            ReadOnly = !isPending || !_isNextInQueue,
            Text = isPending && isDefaultQueuedText ? string.Empty : initialRemarks,
            PlaceholderText = isPending ? "Write clear decision remarks for the student..." : string.Empty
        };
        remarksShell.Controls.Add(_remarksBox);

        y += 102;
        _validationLabel = new Label
        {
            Text = isPending ? (_isNextInQueue ? "" : "Process earlier requests first.") : "Decision recorded.",
            Font = ExamSlotTheme.CreateUiFont(8.5f, isPending ? FontStyle.Regular : FontStyle.Italic),
            ForeColor = isPending ? ColorTranslator.FromHtml("#a81f38") : ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, y)
        };

        int footerY = y + 32;
        ClientSize = new Size(ClientSize.Width, footerY + 58);

        var btnClose = new AnimatedButton
        {
            Text = "Close",
            Size = new Size(100, 38),
            CornerRadius = 8,
            HasBorder = true,
            NormalBackColor = ExamSlotTheme.CreamPane,
            HoverBackColor = ColorTranslator.FromHtml("#efe5d8"),
            NormalForeColor = ExamSlotTheme.SplitBurgundy,
            HoverForeColor = ExamSlotTheme.SplitBurgundy,
            NormalBorderColor = ColorTranslator.FromHtml("#cdbcb0"),
            HoverBorderColor = ExamSlotTheme.SplitBurgundy,
            Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular)
        };
        btnClose.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        CancelButton = btnClose;

        Controls.AddRange(new Control[]
        {
            eyebrow,
            statusPill,
            title,
            detailsLbl,
            detailsBox,
            remarksLbl,
            remarksShell,
            _validationLabel,
            btnClose
        });

        if (isPending && _isNextInQueue)
        {
            btnClose.Location = new Point(30, footerY);

            var btnReject = new AnimatedButton
            {
                Text = "Reject Request",
                Size = new Size(146, 38),
                Location = new Point(ClientSize.Width - 338, footerY),
                CornerRadius = 8,
                HasBorder = true,
                NormalBackColor = ExamSlotTheme.ClashBg,
                HoverBackColor = ColorTranslator.FromHtml("#7d2036"),
                NormalForeColor = ExamSlotTheme.ClashText,
                HoverForeColor = Color.White,
                NormalBorderColor = ExamSlotTheme.ClashBorder,
                HoverBorderColor = ExamSlotTheme.ClashText,
                Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Bold)
            };
            btnReject.Click += (_, _) => HandleDecision(ChangeRequestStatus.Rejected);

            var btnApprove = ExamSlotTheme.CreateCreamActionButton("Approve Request", 9.2f);
            btnApprove.Size = new Size(154, 38);
            btnApprove.Location = new Point(ClientSize.Width - 184, footerY);
            btnApprove.Click += (_, _) => HandleDecision(ChangeRequestStatus.Approved);

            Controls.Add(btnReject);
            Controls.Add(btnApprove);
            AcceptButton = btnApprove;
        }
        else
        {
            btnClose.Location = new Point(ClientSize.Width - 130, footerY);
            AcceptButton = btnClose;
        }
    }

    private async void HandleDecision(ChangeRequestStatus decision)
    {
        Enabled = false;
        var (ok, message) = await _store.ProcessChangeRequestAsync(_request.Id, decision, _remarksBox.Text);
        if (IsDisposed) return;
        Enabled = true;
        if (!ok)
        {
            _validationLabel.Text = message;
            return;
        }

        OutcomeMessage = message;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void AddDetailRow(string labelText, string valueText, int x, int y, int maxWidth, bool allowWrap = false)
    {
        var lbl = new Label
        {
            Text = labelText,
            Font = ExamSlotTheme.CreateUiFont(7.6f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };
        var val = new Label
        {
            Text = valueText,
            Font = ExamSlotTheme.CreateUiFont(allowWrap ? 8.8f : 9.8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            MaximumSize = new Size(maxWidth, allowWrap ? 50 : 24),
            AutoEllipsis = !allowWrap,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y + 16)
        };
        Controls.Add(lbl);
        Controls.Add(val);
    }
}
