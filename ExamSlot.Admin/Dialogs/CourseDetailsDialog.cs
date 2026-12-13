using System.Drawing.Drawing2D;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Warm-cream editorial modal displaying full course details and scheduled exam slot count.
/// </summary>
public sealed class CourseDetailsDialog : Form
{
    public CourseDetailsDialog(CourseItem course, SampleAdminStore store)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.CreamPane;
        ForeColor = ExamSlotTheme.SplitBurgundy;
        ClientSize = new Size(480, course.IsActive ? 385 : 425);
        DoubleBuffered = true;

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.SplitBurgundy, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi(course, store);
    }

    private void BuildUi(CourseItem course, SampleAdminStore store)
    {
        int scheduledSlots = store.ExamSlots.Count(s =>
            string.Equals(s.CourseCode, course.Code, StringComparison.OrdinalIgnoreCase));

        var eyebrow = new Label
        {
            Text = $"COURSE RECORD  ·  {course.Code}",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.CreamBodyText,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 26)
        };

        var statusPill = new Label
        {
            Text = course.StatusDisplay.ToUpperInvariant(),
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(10, 3, 10, 3),
            Location = new Point(362, 22),
            BackColor = course.IsActive ? ExamSlotTheme.ApprovedBg : ExamSlotTheme.ClashBg,
            ForeColor = course.IsActive ? ExamSlotTheme.ApprovedText : ExamSlotTheme.ClashText,
            UseMnemonic = false
        };

        var title = new Label
        {
            Text = course.Title,
            Font = ExamSlotTheme.CreateDisplayFont(20f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.SplitBurgundy,
            MaximumSize = new Size(416, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 48)
        };

        var titleSize = title.GetPreferredSize(new Size(416, 0));
        int y = Math.Max(118, 48 + titleSize.Height + 22);

        AddDetailRow("COURSE ID", course.Id, 32, y);
        AddDetailRow("COURSE CODE", course.Code, 200, y);
        AddDetailRow("CREDIT HOURS", $"{course.Credits} Credit{(course.Credits == 1 ? "" : "s")}", 344, y);

        y += 58;
        AddDetailRow("DEPARTMENT", course.BranchName, 32, y);

        y += 58;
        AddDetailRow("SCHEDULED EXAM SLOTS", $"{scheduledSlots} slot{(scheduledSlots == 1 ? "" : "s")}", 32, y);

        if (!course.IsActive && course.DeactivatedAt.HasValue)
        {
            y += 58;
            AddDetailRow("DEACTIVATED AT", course.DeactivatedAt.Value.ToString("MMM dd, yyyy · hh:mm tt"), 32, y);
        }

        int neededHeight = y + 114;
        if (neededHeight > ClientSize.Height)
        {
            ClientSize = new Size(ClientSize.Width, neededHeight);
        }

        var btnClose = ExamSlotTheme.CreateCreamActionButton("Close", 9.5f);
        btnClose.Size = new Size(116, 38);
        btnClose.Location = new Point(332, ClientSize.Height - 60);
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
