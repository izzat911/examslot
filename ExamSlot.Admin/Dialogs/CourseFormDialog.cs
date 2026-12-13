using System.Drawing.Drawing2D;
using ExamSlot.Admin.Controls;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;
using ExamSlot.Admin.Theme;

namespace ExamSlot.Admin.Dialogs;

/// <summary>
/// Smoothly animated modal dialog for adding or editing a course with
/// unique code and credit-hour validation.
/// </summary>
public sealed class CourseFormDialog : Form
{
    private readonly SampleAdminStore _store;
    private readonly CourseItem? _editingCourse;

    private TextBox _codeBox = null!;
    private TextBox _titleBox = null!;
    private ComboBox _departmentCombo = null!;
    private TextBox _creditsBox = null!;
    private CheckBox? _activeCheckBox;
    private Label _errorLabel = null!;
    private RoundedPanel _errorBanner = null!;

    public CourseItem? SavedCourse { get; private set; }

    public CourseFormDialog(SampleAdminStore store, CourseItem? editingCourse = null)
    {
        _store = store;
        _editingCourse = editingCourse;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = ExamSlotTheme.PanelBurgundy;
        ForeColor = ExamSlotTheme.LightText;
        ClientSize = new Size(490, editingCourse == null ? 458 : 506);
        DoubleBuffered = true;

        Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ExamSlotTheme.ControlBorder, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        BuildUi();
    }

    private void BuildUi()
    {
        bool isEdit = _editingCourse != null;

        var eyebrow = new Label
        {
            Text = isEdit ? $"CURRICULUM CATALOG  ·  {_editingCourse!.Id}" : "CURRICULUM CATALOG",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.RoseAccent,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 26)
        };

        var title = new Label
        {
            Text = isEdit ? "Edit Course" : "Add New Course",
            Font = ExamSlotTheme.CreateDisplayFont(21f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.IvoryHeading,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(30, 44)
        };

        var subtitle = new Label
        {
            Text = isEdit
                ? "Update course details, department assignment, or status."
                : "Register a new course with a unique code, department, and credits.",
            Font = ExamSlotTheme.CreateUiFont(9.1f, FontStyle.Regular),
            ForeColor = ExamSlotTheme.MutedNavText,
            MaximumSize = new Size(426, 0),
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(32, 82)
        };

        // Row 1: Course Code (left) + Credit Hours (right)
        var codeGroup = CreateTextField(
            "COURSE CODE",
            "e.g. CS-401",
            32, 132, 250,
            out _codeBox);
        _codeBox.CharacterCasing = CharacterCasing.Upper;
        _codeBox.MaxLength = 16;

        var creditsGroup = CreateTextField(
            "CREDIT HOURS (1–6)",
            "e.g. 3",
            298, 132, 160,
            out _creditsBox);
        _creditsBox.MaxLength = 2;

        // Row 2: Course Title
        var titleGroup = CreateTextField(
            "COURSE TITLE",
            "e.g. Distributed Systems",
            32, 204, 426,
            out _titleBox);
        _titleBox.MaxLength = 100;

        // Row 3: Department Combo
        var deptGroup = CreateDepartmentField(32, 276, 426);

        int nextTop = 348;
        if (isEdit)
        {
            _activeCheckBox = new CheckBox
            {
                Text = "Course is active for exam scheduling",
                Font = ExamSlotTheme.CreateUiFont(9.2f, FontStyle.Regular),
                ForeColor = ExamSlotTheme.SoftText,
                BackColor = ExamSlotTheme.PanelBurgundy,
                AutoSize = true,
                UseMnemonic = false,
                Checked = _editingCourse!.IsActive,
                Location = new Point(32, nextTop)
            };
            Controls.Add(_activeCheckBox);
            nextTop += 34;
        }

        _errorBanner = new RoundedPanel
        {
            Location = new Point(32, nextTop),
            Size = new Size(426, 36),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.ClashBg,
            BorderColor = ExamSlotTheme.ClashBorder,
            Visible = false
        };
        _errorLabel = new Label
        {
            Text = string.Empty,
            Font = ExamSlotTheme.CreateUiFont(8.5f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.ClashText,
            AutoSize = false,
            Size = new Size(402, 28),
            Location = new Point(12, 4),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
        _errorBanner.Controls.Add(_errorLabel);

        int btnTop = ClientSize.Height - 62;
        var btnCancel = ExamSlotTheme.CreateSecondaryButton("Cancel", 9.5f);
        btnCancel.Size = new Size(106, 38);
        btnCancel.Location = new Point(214, btnTop);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnSave = ExamSlotTheme.CreatePrimaryButton(isEdit ? "Save Changes" : "Save Course", 9.5f);
        btnSave.Size = new Size(132, 38);
        btnSave.Location = new Point(326, btnTop);
        btnSave.Click += (_, _) => SubmitCourse();

        CancelButton = btnCancel;
        AcceptButton = btnSave;

        Controls.AddRange(new Control[]
        {
            eyebrow, title, subtitle,
            codeGroup, creditsGroup, titleGroup, deptGroup,
            _errorBanner, btnCancel, btnSave
        });

        if (isEdit)
        {
            _codeBox.Text = _editingCourse!.Code;
            _titleBox.Text = _editingCourse.Title;
            _creditsBox.Text = _editingCourse.Credits.ToString();
            SelectDepartment(_editingCourse.BranchName);
        }
        else
        {
            _creditsBox.Text = "3";
        }
    }

    private Control CreateTextField(string labelText, string placeholder, int left, int top, int width, out TextBox box)
    {
        var panel = new DoubleBufferedPanel
        {
            Location = new Point(left, top),
            Size = new Size(width, 62),
            BackColor = ExamSlotTheme.PanelBurgundy
        };

        var label = new Label
        {
            Text = labelText,
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.MutedLabel,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 0)
        };

        var shell = new RoundedPanel
        {
            Location = new Point(0, 20),
            Size = new Size(width, 38),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            BorderColor = ExamSlotTheme.ControlBorder
        };

        box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(10f, FontStyle.Regular),
            Location = new Point(12, 9),
            Width = width - 26,
            PlaceholderText = placeholder
        };

        box.Enter += (_, _) =>
        {
            shell.BorderColor = ExamSlotTheme.ChampagnePrimary;
            shell.Invalidate();
        };
        box.Leave += (_, _) =>
        {
            shell.BorderColor = ExamSlotTheme.ControlBorder;
            shell.Invalidate();
        };

        shell.Controls.Add(box);
        panel.Controls.Add(label);
        panel.Controls.Add(shell);
        return panel;
    }

    private Control CreateDepartmentField(int left, int top, int width)
    {
        var panel = new DoubleBufferedPanel
        {
            Location = new Point(left, top),
            Size = new Size(width, 62),
            BackColor = ExamSlotTheme.PanelBurgundy
        };

        var label = new Label
        {
            Text = "DEPARTMENT / BRANCH",
            Font = ExamSlotTheme.CreateUiFont(8f, FontStyle.Bold),
            ForeColor = ExamSlotTheme.MutedLabel,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(0, 0)
        };

        var shell = new RoundedPanel
        {
            Location = new Point(0, 20),
            Size = new Size(width, 38),
            CornerRadius = 8,
            FillColor = ExamSlotTheme.InputSurface,
            BorderColor = ExamSlotTheme.ControlBorder
        };

        _departmentCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = ExamSlotTheme.InputSurface,
            ForeColor = ExamSlotTheme.LightText,
            Font = ExamSlotTheme.CreateUiFont(9.6f, FontStyle.Regular),
            Location = new Point(8, 7),
            Width = width - 16
        };

        var deptNames = _store.Branches
            .Where(b => !b.IsDeleted && b.IsActive)
            .Select(b => b.Name)
            .ToList();

        if (_editingCourse != null &&
            !string.IsNullOrWhiteSpace(_editingCourse.BranchName) &&
            !deptNames.Any(n => string.Equals(n, _editingCourse.BranchName, StringComparison.OrdinalIgnoreCase)))
        {
            deptNames.Add(_editingCourse.BranchName);
        }

        foreach (var name in deptNames)
        {
            _departmentCombo.Items.Add(name);
        }
        if (_departmentCombo.Items.Count > 0)
        {
            _departmentCombo.SelectedIndex = 0;
        }

        _departmentCombo.Enter += (_, _) =>
        {
            shell.BorderColor = ExamSlotTheme.ChampagnePrimary;
            shell.Invalidate();
        };
        _departmentCombo.Leave += (_, _) =>
        {
            shell.BorderColor = ExamSlotTheme.ControlBorder;
            shell.Invalidate();
        };

        shell.Controls.Add(_departmentCombo);
        panel.Controls.Add(label);
        panel.Controls.Add(shell);
        return panel;
    }

    private void SelectDepartment(string branchName)
    {
        for (int i = 0; i < _departmentCombo.Items.Count; i++)
        {
            if (string.Equals(_departmentCombo.Items[i]?.ToString(), branchName, StringComparison.OrdinalIgnoreCase))
            {
                _departmentCombo.SelectedIndex = i;
                return;
            }
        }
    }

    private void SubmitCourse()
    {
        string selectedDept = _departmentCombo.SelectedItem?.ToString() ?? string.Empty;

        (bool ok, string message, CourseItem? saved) = _editingCourse == null
            ? _store.AddCourse(_codeBox.Text, _titleBox.Text, selectedDept, _creditsBox.Text)
            : _store.UpdateCourse(
                _editingCourse.Id,
                _codeBox.Text,
                _titleBox.Text,
                selectedDept,
                _creditsBox.Text,
                _activeCheckBox?.Checked ?? _editingCourse.IsActive);

        if (!ok)
        {
            _errorLabel.Text = message;
            _errorBanner.Visible = true;
            _errorBanner.PlayReveal(delayMs: 0, durationMs: 180, slidePixels: 6);
            return;
        }

        SavedCourse = saved;
        DialogResult = DialogResult.OK;
        Close();
    }
}
