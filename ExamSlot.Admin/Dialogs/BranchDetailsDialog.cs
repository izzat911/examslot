using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Warm-cream editorial modal displaying full branch details and related metrics.
/// </summary>
public sealed class BranchDetailsDialog : Form
{
    public BranchDetailsDialog(BranchItem branch, SampleAdminStore store)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.CreamPane;
        ForeColor = ExamSlotTheme.SplitBurgundy;
        ClientSize = new Size(470, branch.IsDeleted ? 410 : 375);
        DoubleBuffered = true;

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.SplitBurgundy, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi(branch, store);
    }

    private void BuildUi(BranchItem branch, SampleAdminStore store)
    {
        int courseCount = store.Courses.Count(c =>
            string.Equals(c.BranchName, branch.Name, StringComparison.OrdinalIgnoreCase));
        int studentCount = store.Students.Count(s =>
            string.Equals(s.Branch, branch.Name, StringComparison.OrdinalIgnoreCase));

        var eyebrow = new Label
        {
            Text = "BRANCH RECORD",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 26)
        };

        var statusPill = new Label
        {
            Text = branch.StatusDisplay.ToUpperInvariant(),
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
            Location = new Point(352, 22),
            BackColor = branch.IsDeleted ? ExamSlotTheme.ClashBg : ExamSlotTheme.ApprovedBg,
            ForeColor = branch.IsDeleted ? ExamSlotTheme.ClashText : ExamSlotTheme.ApprovedText
        };

        var title = new Label
        {
            Text = branch.Name,
            Font = ExamSlotTheme.CreateDisplayFont(20f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            MaximumSize = new Size(406, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 48)
        };

        var titleSize = title.GetPreferredSize(new Size(406, 0));
        int y = Math.Max(126, 48 + titleSize.Height + 22);
        AddDetailRow("BRANCH ID", branch.Id, 32, y);
        AddDetailRow("CODE", branch.Code, 240, y);

        y += 56;
        AddDetailRow("CAMPUS LOCATION", string.IsNullOrWhiteSpace(branch.Location) ? "Unassigned" : branch.Location, 32, y);

        y += 56;
        AddDetailRow("ASSIGNED COURSES", $"{courseCount} course{(courseCount == 1 ? "" : "s")}", 32, y);
        AddDetailRow("REGISTERED STUDENTS", $"{studentCount} student{(studentCount == 1 ? "" : "s")}", 240, y);

        if (branch.IsDeleted && branch.DeletedAt.HasValue)
        {
            y += 56;
            AddDetailRow("ARCHIVED AT (SOFT-DELETED)", branch.DeletedAt.Value.ToString("MMM dd, yyyy · hh:mm tt"), 32, y);
        }

        var btnClose = ExamSlotTheme.CreateCreamActionButton("Close", 9.5f);
        btnClose.Size = new Size(116, 38);
        int neededHeight = y + 114;
        if (neededHeight > ClientSize.Height)
        {
            ClientSize = new Size(ClientSize.Width, neededHeight);
        }
        btnClose.Location = new Point(322, ClientSize.Height - 60);
        btnClose.Click += (_, _) => Close();
        AcceptButton = btnClose;
        CancelButton = btnClose;

        Controls.AddRange(new Control[] { eyebrow, statusPill, title, btnClose });
    }

    private void AddDetailRow(string labelText, string valueText, int x, int y)
    {
        var lbl = new Label
        {
            Text = labelText,
            Font = ExamSlotTheme.CreateUiFont(7.8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y)
        };
        var val = new Label
        {
            Text = valueText,
            Font = ExamSlotTheme.CreateUiFont(10.2f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(x, y + 17)
        };
        Controls.Add(lbl);
        Controls.Add(val);
    }
}
