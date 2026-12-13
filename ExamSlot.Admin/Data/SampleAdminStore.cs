using ExamSlot.Admin.Models;

namespace ExamSlot.Admin.Data;

/// <summary>
/// In-memory sample data store mirroring the ExamSlot Student Portal entities
/// (branches, courses, students, exam slots, and FIFO change request queue).
/// Temporary demonstration data store used until backend/database integration.
/// </summary>
public sealed class SampleAdminStore
{
    public const string DemoAdminEmail = "admin.test@gmail.com";
    public const string DemoAdminPassword = "admin123";

    public AdminSession CurrentAdmin { get; set; } = new();

    public List<BranchItem> Branches { get; } = new();
    public List<CourseItem> Courses { get; } = new();
    public List<StudentItem> Students { get; } = new();
    public List<ExamSlotItem> ExamSlots { get; } = new();

    /// <summary>
    /// Strict FIFO queue for pending student change requests (arrival order).
    /// </summary>
    public Queue<ChangeRequestItem> PendingRequestQueue { get; } = new();

    /// <summary>
    /// Completed (Approved / Rejected) requests for audit history.
    /// </summary>
    public List<ChangeRequestItem> ProcessedRequests { get; } = new();

    public SampleAdminStore()
    {
        SeedSampleData();
    }

    public void ResetSampleData()
    {
        Branches.Clear();
        Courses.Clear();
        Students.Clear();
        ExamSlots.Clear();
        PendingRequestQueue.Clear();
        ProcessedRequests.Clear();
        SeedSampleData();
    }

    public (bool Ok, string Message, BranchItem? Branch) AddBranch(string branchId, string branchName, string location)
    {
        string cleanId = (branchId ?? string.Empty).Trim().ToUpperInvariant();
        string cleanName = (branchName ?? string.Empty).Trim();
        string cleanLocation = (location ?? string.Empty).Trim();

        if (cleanId.Length < 2 || cleanId.Length > 16)
        {
            return (false, "Branch ID must be 2 to 16 characters (e.g., BR-107 or AI).", null);
        }
        if (cleanName.Length < 3)
        {
            return (false, "Branch Name must be at least 3 characters.", null);
        }
        if (cleanLocation.Length < 2)
        {
            return (false, "Enter a campus location or building for this branch.", null);
        }

        if (Branches.Any(b =>
                string.Equals(b.Id, cleanId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(b.Code, cleanId, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, $"Branch ID \"{cleanId}\" already exists. Use a unique Branch ID.", null);
        }

        if (Branches.Any(b => string.Equals(b.Name, cleanName, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, $"A branch named \"{cleanName}\" already exists.", null);
        }

        var item = new BranchItem
        {
            Id = cleanId,
            Code = cleanId,
            Name = cleanName,
            Location = cleanLocation,
            IsActive = true,
            IsDeleted = false,
            DeletedAt = null
        };
        Branches.Add(item);
        return (true, $"Branch \"{cleanName}\" ({cleanId}) added.", item);
    }

    public (bool Ok, string Message) SoftDeleteBranch(string branchId)
    {
        var branch = Branches.FirstOrDefault(b =>
            string.Equals(b.Id, branchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null)
        {
            return (false, "Branch record could not be found.");
        }
        if (branch.IsDeleted)
        {
            return (false, $"Branch \"{branch.Name}\" is already archived.");
        }

        branch.IsDeleted = true;
        branch.IsActive = false;
        branch.DeletedAt = DateTime.Now;
        return (true, $"Branch \"{branch.Name}\" ({branch.Id}) soft-deleted and archived.");
    }

    public (bool Ok, string Message, CourseItem? Course) AddCourse(
        string code,
        string title,
        string branchName,
        string creditsText)
    {
        var validation = ValidateCourseFields(code, title, branchName, creditsText, excludeCourseId: null);
        if (!validation.Ok)
        {
            return (false, validation.Message, null);
        }

        int nextNumber = 101;
        foreach (var existing in Courses)
        {
            if (existing.Id.StartsWith("CRS-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(existing.Id[4..], out int parsed) &&
                parsed >= nextNumber)
            {
                nextNumber = parsed + 1;
            }
        }

        var item = new CourseItem
        {
            Id = $"CRS-{nextNumber}",
            Code = validation.CleanCode,
            Title = validation.CleanTitle,
            BranchName = validation.CleanBranch,
            Credits = validation.Credits,
            IsActive = true,
            DeactivatedAt = null
        };
        Courses.Add(item);
        return (true, $"Course {item.Code} — \"{item.Title}\" added.", item);
    }

    public (bool Ok, string Message, CourseItem? Course) UpdateCourse(
        string courseId,
        string code,
        string title,
        string branchName,
        string creditsText,
        bool isActive)
    {
        var course = Courses.FirstOrDefault(c =>
            string.Equals(c.Id, courseId, StringComparison.OrdinalIgnoreCase));
        if (course == null)
        {
            return (false, "Course record could not be found.", null);
        }

        var validation = ValidateCourseFields(code, title, branchName, creditsText, excludeCourseId: course.Id);
        if (!validation.Ok)
        {
            return (false, validation.Message, null);
        }

        string previousCode = course.Code;
        course.Code = validation.CleanCode;
        course.Title = validation.CleanTitle;
        course.BranchName = validation.CleanBranch;
        course.Credits = validation.Credits;
        course.IsActive = isActive;
        course.DeactivatedAt = isActive ? null : (course.DeactivatedAt ?? DateTime.Now);

        // Keep any scheduled exam slots referencing this course code synchronized
        foreach (var slot in ExamSlots.Where(s =>
                     string.Equals(s.CourseCode, previousCode, StringComparison.OrdinalIgnoreCase)))
        {
            slot.CourseCode = course.Code;
            slot.CourseTitle = course.Title;
            slot.BranchName = course.BranchName;
        }

        return (true, $"Course {course.Code} updated.", course);
    }

    public (bool Ok, string Message) DeactivateCourse(string courseId)
    {
        var course = Courses.FirstOrDefault(c =>
            string.Equals(c.Id, courseId, StringComparison.OrdinalIgnoreCase));
        if (course == null)
        {
            return (false, "Course record could not be found.");
        }
        if (!course.IsActive)
        {
            return (false, $"Course {course.Code} is already inactive.");
        }

        course.IsActive = false;
        course.DeactivatedAt = DateTime.Now;
        return (true, $"Course {course.Code} — \"{course.Title}\" safely deactivated.");
    }

    private (bool Ok, string Message, string CleanCode, string CleanTitle, string CleanBranch, int Credits) ValidateCourseFields(
        string code,
        string title,
        string branchName,
        string creditsText,
        string? excludeCourseId)
    {
        string cleanCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        string cleanTitle = (title ?? string.Empty).Trim();
        string cleanBranch = (branchName ?? string.Empty).Trim();
        string cleanCredits = (creditsText ?? string.Empty).Trim();

        if (cleanCode.Length < 3 || cleanCode.Length > 16)
        {
            return (false, "Course Code must be 3 to 16 characters (e.g., CS-401).", "", "", "", 0);
        }
        if (cleanTitle.Length < 3)
        {
            return (false, "Course Title is required (at least 3 characters).", "", "", "", 0);
        }
        if (string.IsNullOrWhiteSpace(cleanBranch))
        {
            return (false, "Select a Department / Branch for this course.", "", "", "", 0);
        }
        if (!int.TryParse(cleanCredits, out int credits) || credits < 1 || credits > 6)
        {
            return (false, "Credit Hours must be a whole number between 1 and 6.", "", "", "", 0);
        }

        bool duplicateCode = Courses.Any(c =>
            !string.Equals(c.Id, excludeCourseId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.Code, cleanCode, StringComparison.OrdinalIgnoreCase));

        if (duplicateCode)
        {
            return (false, $"Course Code \"{cleanCode}\" already exists. Use a unique code.", "", "", "", 0);
        }

        return (true, string.Empty, cleanCode, cleanTitle, cleanBranch, credits);
    }

    public IReadOnlyList<SlotClashPair> DetectAllSlotClashes()
    {
        var clashes = new List<SlotClashPair>();
        for (int i = 0; i < ExamSlots.Count; i++)
        {
            for (int j = i + 1; j < ExamSlots.Count; j++)
            {
                var a = ExamSlots[i];
                var b = ExamSlots[j];
                if (a.ExamDate != b.ExamDate) continue;

                // Same interval overlap rule as scheduleUtils.js: Start1 < End2 && Start2 < End1
                bool timeOverlaps = a.StartTime < b.EndTime && b.StartTime < a.EndTime;
                if (!timeOverlaps) continue;

                if (string.Equals(a.Hall, b.Hall, StringComparison.OrdinalIgnoreCase))
                {
                    clashes.Add(new SlotClashPair(a, b, $"Same hall ({a.Hall}) & overlapping time"));
                }
                else if (string.Equals(a.BranchName, b.BranchName, StringComparison.OrdinalIgnoreCase))
                {
                    clashes.Add(new SlotClashPair(a, b, $"Same branch ({a.BranchName}) & overlapping time"));
                }
            }
        }
        return clashes;
    }

    /// <summary>
    /// DEMO ONLY: Validates login against the temporary offline administrator sample account.
    /// Rejects student accounts and invalid credentials. Replace with backend API auth in integration.
    /// </summary>
    public (bool Ok, string Message, AdminSession? Session) AuthenticateDemoAdmin(string email, string password)
    {
        string cleanEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
        string rawPassword = password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@'))
        {
            return (false, "Enter a valid administrator email address.", null);
        }
        if (string.IsNullOrWhiteSpace(rawPassword))
        {
            return (false, "Enter your administrator password.", null);
        }

        // Explicitly reject known student accounts so students cannot enter the Admin Portal
        if (string.Equals(cleanEmail, "student.test@gmail.com", StringComparison.OrdinalIgnoreCase) ||
            Students.Any(s => string.Equals(s.Email, cleanEmail, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, "Student accounts are not permitted to sign in to the Admin Portal.", null);
        }

        if (!string.Equals(cleanEmail, DemoAdminEmail, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(rawPassword, DemoAdminPassword, StringComparison.Ordinal))
        {
            return (false, "Invalid administrator credentials for the offline demo account.", null);
        }

        var session = new AdminSession
        {
            Name = "Test Admin",
            Email = DemoAdminEmail,
            Department = "Examinations Office (Demo Mode)",
            Role = "admin"
        };
        CurrentAdmin = session;
        return (true, "Signed in to Admin Portal (Offline Demo Mode).", session);
    }

    public IReadOnlyList<ChangeRequestItem> GetAllRequestsOrdered()
    {
        var pending = PendingRequestQueue
            .OrderBy(r => r.SubmittedAt)
            .ThenBy(r => r.QueueNumber);

        var processed = ProcessedRequests
            .OrderByDescending(r => r.SubmittedAt)
            .ThenByDescending(r => r.QueueNumber);

        return pending.Concat(processed).ToList();
    }

    public ChangeRequestItem? PeekNextPendingRequest()
        => PendingRequestQueue.Count > 0
            ? PendingRequestQueue.OrderBy(r => r.SubmittedAt).ThenBy(r => r.QueueNumber).First()
            : null;

    public (bool Ok, string Message, ChangeRequestItem? Updated) ProcessChangeRequest(
        string requestId,
        ChangeRequestStatus decision,
        string adminRemarks)
    {
        if (decision != ChangeRequestStatus.Approved && decision != ChangeRequestStatus.Rejected)
        {
            return (false, "Decision must be Approved or Rejected.", null);
        }

        string cleanRemarks = (adminRemarks ?? string.Empty).Trim();
        if (cleanRemarks.Length < 3)
        {
            return (false, "Enter brief admin remarks (at least 3 characters) before confirming.", null);
        }

        if (ProcessedRequests.Any(r => string.Equals(r.Id, requestId, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, "This request has already been processed.", null);
        }

        var remaining = new List<ChangeRequestItem>();
        ChangeRequestItem? target = null;
        while (PendingRequestQueue.Count > 0)
        {
            var item = PendingRequestQueue.Dequeue();
            if (target == null && string.Equals(item.Id, requestId, StringComparison.OrdinalIgnoreCase))
            {
                target = item;
            }
            else
            {
                remaining.Add(item);
            }
        }

        foreach (var item in remaining.OrderBy(r => r.SubmittedAt).ThenBy(r => r.QueueNumber))
        {
            PendingRequestQueue.Enqueue(item);
        }

        if (target == null)
        {
            return (false, "Pending request record could not be found.", null);
        }

        target.Status = decision;
        target.AdminRemarks = cleanRemarks;
        ProcessedRequests.Add(target);

        if (decision == ChangeRequestStatus.Approved &&
            string.Equals(target.RequestType, "Full Date Sheet Unlock", StringComparison.OrdinalIgnoreCase))
        {
            var student = Students.FirstOrDefault(s =>
                string.Equals(s.StudentId, target.StudentId, StringComparison.OrdinalIgnoreCase));
            if (student != null)
            {
                student.DateSheetLocked = false;
            }
        }

        string verb = decision == ChangeRequestStatus.Approved ? "approved" : "rejected";
        return (true, $"Request #{target.QueueNumber:00} for {target.StudentName} ({target.StudentId}) {verb}.", target);
    }

    private void SeedSampleData()
    {
        Branches.AddRange(new[]
        {
            new BranchItem { Id = "BR-101", Code = "CSE", Name = "Computer Science & Engineering", Location = "Block A · Computing Wing", IsActive = true },
            new BranchItem { Id = "BR-102", Code = "SE", Name = "Software Engineering", Location = "Block A · Level 2", IsActive = true },
            new BranchItem { Id = "BR-103", Code = "DSAI", Name = "Data Science & Artificial Intelligence", Location = "Block C · Research Hub", IsActive = true },
            new BranchItem { Id = "BR-104", Code = "EE", Name = "Electrical Engineering", Location = "Block B · Engineering Hall", IsActive = true },
            new BranchItem { Id = "BR-105", Code = "ME", Name = "Mechanical Engineering", Location = "Block D · Applied Labs", IsActive = true },
            new BranchItem { Id = "BR-106", Code = "BBA", Name = "Business Administration", Location = "Block E · Management Wing", IsActive = true }
        });

        Courses.AddRange(new[]
        {
            new CourseItem { Id = "CRS-101", Code = "CS-301", Title = "Design & Analysis of Algorithms", BranchName = "Computer Science & Engineering", Credits = 3, IsActive = true },
            new CourseItem { Id = "CRS-102", Code = "CS-304", Title = "Operating Systems", BranchName = "Computer Science & Engineering", Credits = 3, IsActive = true },
            new CourseItem { Id = "CRS-103", Code = "CS-312", Title = "Database Management Systems", BranchName = "Computer Science & Engineering", Credits = 3, IsActive = true },
            new CourseItem { Id = "CRS-104", Code = "CS-318", Title = "Computer Networks", BranchName = "Software Engineering", Credits = 3, IsActive = true },
            new CourseItem { Id = "CRS-105", Code = "CS-322", Title = "Software Engineering", BranchName = "Software Engineering", Credits = 3, IsActive = true },
            new CourseItem { Id = "CRS-106", Code = "MA-302", Title = "Probability & Statistics", BranchName = "Data Science & Artificial Intelligence", Credits = 3, IsActive = true }
        });

        Students.AddRange(new[]
        {
            new StudentItem
            {
                StudentId = "S1001",
                Name = "Test Student",
                Email = "student.test@gmail.com",
                Branch = "Computer Science & Engineering",
                BranchLocked = true,
                DateSheetLocked = true,
                ReferenceId = "DS-S1001-4821"
            },
            new StudentItem
            {
                StudentId = "S1002",
                Name = "Ayesha Khan",
                Email = "ayesha.khan@gmail.com",
                Branch = "Computer Science & Engineering",
                BranchLocked = true,
                DateSheetLocked = true,
                ReferenceId = "DS-S1002-1940"
            },
            new StudentItem
            {
                StudentId = "S1003",
                Name = "Hamza Tariq",
                Email = "hamza.tariq@gmail.com",
                Branch = "Software Engineering",
                BranchLocked = true,
                DateSheetLocked = false,
                ReferenceId = null
            },
            new StudentItem
            {
                StudentId = "S1004",
                Name = "Sara Ahmed",
                Email = "sara.ahmed@gmail.com",
                Branch = "Data Science & Artificial Intelligence",
                BranchLocked = false,
                DateSheetLocked = false,
                ReferenceId = null
            }
        });

        ExamSlots.AddRange(new[]
        {
            new ExamSlotItem
            {
                Id = "slot-1",
                CourseCode = "CS-301",
                CourseTitle = "Design & Analysis of Algorithms",
                BranchName = "Computer Science & Engineering",
                ExamDate = new DateOnly(2026, 12, 14),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(11, 0),
                Hall = "Hall A-102",
                Capacity = 80
            },
            new ExamSlotItem
            {
                Id = "slot-2",
                CourseCode = "CS-304",
                CourseTitle = "Operating Systems",
                BranchName = "Computer Science & Engineering",
                ExamDate = new DateOnly(2026, 12, 14),
                StartTime = new TimeOnly(11, 30),
                EndTime = new TimeOnly(13, 30),
                Hall = "Hall C-301",
                Capacity = 75
            },
            new ExamSlotItem
            {
                Id = "slot-3",
                CourseCode = "CS-312",
                CourseTitle = "Database Management Systems",
                BranchName = "Computer Science & Engineering",
                ExamDate = new DateOnly(2026, 12, 15),
                StartTime = new TimeOnly(10, 30),
                EndTime = new TimeOnly(12, 30),
                Hall = "Hall B-108",
                Capacity = 70
            },
            new ExamSlotItem
            {
                Id = "slot-4",
                CourseCode = "CS-318",
                CourseTitle = "Computer Networks",
                BranchName = "Software Engineering",
                ExamDate = new DateOnly(2026, 12, 17),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(11, 0),
                Hall = "Hall B-202",
                Capacity = 65
            },
            new ExamSlotItem
            {
                Id = "slot-5",
                CourseCode = "CS-322",
                CourseTitle = "Software Engineering",
                BranchName = "Software Engineering",
                ExamDate = new DateOnly(2026, 12, 18),
                StartTime = new TimeOnly(14, 0),
                EndTime = new TimeOnly(16, 0),
                Hall = "Hall A-105",
                Capacity = 90
            }
        });

        ProcessedRequests.Add(new ChangeRequestItem
        {
            Id = "req-101",
            QueueNumber = 1,
            StudentId = "S1001",
            StudentName = "Test Student",
            Branch = "Computer Science & Engineering",
            CourseCode = "CS-304",
            CourseTitle = "Operating Systems",
            RequestType = "Seating / Hall Preference",
            CurrentSlotSummary = "10:00 AM – 12:00 PM · Dec 14, 2026 · Hall C-301",
            RequestedSlotSummary = "11:30 AM – 01:30 PM · Dec 14, 2026 · Hall C-302",
            Details = "Requested ground-floor seating in Hall C if available.",
            SubmittedAt = new DateTime(2026, 12, 5, 10, 15, 0),
            Status = ChangeRequestStatus.Approved,
            AdminRemarks = "Accommodated — ground-floor desk reserved in Hall C-302."
        });

        PendingRequestQueue.Enqueue(new ChangeRequestItem
        {
            Id = "req-102",
            QueueNumber = 2,
            StudentId = "S1001",
            StudentName = "Test Student",
            Branch = "Computer Science & Engineering",
            CourseCode = "CS-312",
            CourseTitle = "Database Management Systems",
            RequestType = "Locked Slot Time Change",
            CurrentSlotSummary = "10:30 AM – 12:30 PM · Dec 15, 2026 · Hall B-108",
            RequestedSlotSummary = "02:00 PM – 04:00 PM · Dec 15, 2026 · Hall B-108",
            Details = "Requesting afternoon session due to medical appointment.",
            SubmittedAt = new DateTime(2026, 12, 6, 14, 40, 0),
            Status = ChangeRequestStatus.Pending,
            AdminRemarks = "Queued for review in arrival order."
        });

        PendingRequestQueue.Enqueue(new ChangeRequestItem
        {
            Id = "req-103",
            QueueNumber = 3,
            StudentId = "S1002",
            StudentName = "Ayesha Khan",
            Branch = "Computer Science & Engineering",
            CourseCode = "General",
            CourseTitle = "Full Date Sheet",
            RequestType = "Full Date Sheet Unlock",
            CurrentSlotSummary = "Locked (DS-S1002-1940)",
            RequestedSlotSummary = "Unlock for branch re-selection",
            Details = "Accidentally locked date sheet before verifying elective slot.",
            SubmittedAt = new DateTime(2026, 12, 8, 9, 20, 0),
            Status = ChangeRequestStatus.Pending,
            AdminRemarks = "Awaiting administrator review (FIFO queue)."
        });
    }
}
