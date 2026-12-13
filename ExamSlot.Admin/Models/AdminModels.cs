namespace ExamSlot.Admin.Models;

public sealed class AdminSession
{
    public string Name { get; set; } = "Test Admin";
    public string Email { get; set; } = "admin.test@gmail.com";
    public string Department { get; set; } = "Examinations Office";
    public string Role { get; set; } = "admin";
}

public sealed class BranchItem
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public string StatusDisplay => IsDeleted ? "Archived" : (IsActive ? "Active" : "Inactive");
}

public sealed class CourseItem
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public int Credits { get; set; } = 3;
    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }

    public string StatusDisplay => IsActive ? "Active" : "Inactive";
}

public sealed class StudentItem
{
    public string StudentId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public bool BranchLocked { get; set; }
    public bool DateSheetLocked { get; set; }
    public string? ReferenceId { get; set; }
}

public sealed class ExamSlotItem
{
    public string Id { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public DateOnly ExamDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Hall { get; set; } = string.Empty;
    public int Capacity { get; set; } = 60;

    public string TimeRangeDisplay =>
        $"{DateTime.Today.Add(StartTime.ToTimeSpan()):hh:mm tt} – {DateTime.Today.Add(EndTime.ToTimeSpan()):hh:mm tt}";

    public string DateDisplay => ExamDate.ToString("MMM dd, yyyy");
}

public enum ChangeRequestStatus
{
    Pending,
    Approved,
    Rejected
}

public sealed class ChangeRequestItem
{
    public string Id { get; set; } = string.Empty;
    public int QueueNumber { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string CurrentSlotSummary { get; set; } = string.Empty;
    public string RequestedSlotSummary { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; }
    public ChangeRequestStatus Status { get; set; } = ChangeRequestStatus.Pending;
    public string AdminRemarks { get; set; } = string.Empty;
}

public sealed record SlotClashPair(ExamSlotItem First, ExamSlotItem Second, string Reason);
