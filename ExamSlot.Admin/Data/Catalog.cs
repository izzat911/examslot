using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ExamSlot.Admin.Models;

namespace ExamSlot.Admin.Data;

public sealed partial class AdminStore
{
    // Work on a copy and submit the original revision. A simultaneous web edit
    // is detected in the database and can never be silently overwritten.
    private Task<(bool Ok, string Message)> SaveCatalogAsync(JsonObject data) =>
        SendAsync(() => client.PutAsJsonAsync("/api/admin/catalog", new { revision, data }));

    private Task<(bool Ok, string Message)> SaveBranchesAsync(List<BranchItem> branches)
    {
        var data = catalog.DeepClone().AsObject();
        data["branches"] = JsonSerializer.SerializeToNode(
            branches.Where(b => !b.IsDeleted).Select(b => b.Name), Json);
        data["branchInfo"] = JsonSerializer.SerializeToNode(branches, Json);
        return SaveCatalogAsync(data);
    }

    public async Task<(bool Ok, string Message, BranchItem? Branch)> AddBranchAsync(
        string branchId, string name, string location)
    {
        var id = branchId.Trim().ToUpperInvariant();
        name = name.Trim();
        location = location.Trim();
        if (id.Length is < 2 or > 16 || name.Length < 3 || location.Length < 2)
            return (false, "Enter a 2–16 character ID, a full branch name and location.", null);
        if (Branches.Any(b => b.Id.Equals(id, StringComparison.OrdinalIgnoreCase)
                || b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return (false, "That branch name or ID already exists.", null);

        var branch = new BranchItem { Id = id, Code = id, Name = name, Location = location };
        var result = await SaveBranchesAsync([.. Branches, branch]);
        return (result.Ok, result.Message, result.Ok ? branch : null);
    }

    public async Task<(bool Ok, string Message)> SoftDeleteBranchAsync(string id)
    {
        var branch = Branches.Find(b => b.Id == id && !b.IsDeleted);
        if (branch == null) return (false, "This branch is unavailable.");
        if (Courses.Any(c => c.IsActive && c.BranchName == branch.Name) ||
            Students.Any(s => s.BranchLocked && s.Branch == branch.Name))
            return (false, "This branch has active courses or enrolled students.");
        if (Branches.Count(b => !b.IsDeleted) == 1) return (false, "Keep one branch active.");

        var archived = new BranchItem
        {
            Id = branch.Id, Code = branch.Code, Name = branch.Name, Location = branch.Location,
            IsDeleted = true, IsActive = false, DeletedAt = DateTime.Now
        };
        var result = await SaveBranchesAsync(Branches.Select(b => b.Id == id ? archived : b).ToList());
        return result.Ok ? (true, "Branch archived.") : result;
    }

    public async Task<(bool Ok, string Message, CourseItem? Course)> SaveCourseAsync(
        string? id, string code, string title, string branch, string creditsText, bool active)
    {
        code = code.Trim().ToUpperInvariant();
        title = title.Trim();
        if (code.Length is < 3 or > 16 || title.Length < 3)
            return (false, "Enter a 3–16 character course code and a title.", null);
        if (!int.TryParse(creditsText, out var credits) || credits is < 1 or > 6)
            return (false, "Use 1–6 credit hours.", null);
        if (active && branch != "All branches" && !Branches.Any(b => !b.IsDeleted && b.Name == branch))
            return (false, "Select an active branch.", null);
        if (Courses.Any(c => c.Id != id && c.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
            return (false, "Course code already exists.", null);

        var data = catalog.DeepClone().AsObject();
        var courses = data["courses"]!.AsArray();
        data["inactiveCourses"] ??= new JsonArray();
        var inactive = data["inactiveCourses"]!.AsArray();
        JsonObject row;
        if (id == null)
        {
            id = Guid.NewGuid().ToString();
            row = new JsonObject { ["id"] = id, ["status"] = "none" };
        }
        else
        {
            var original = courses.Concat(inactive).FirstOrDefault(c => c!["id"]!.ToString() == id);
            if (original == null) return (false, "Course missing. Press F5 to refresh.", null);
            row = original.AsObject();
        }
        var target = active ? courses : inactive;
        if (row.Parent != target)
        {
            if (row.Parent is JsonArray previous) previous.Remove(row);
            target.Add(row);
        }
        if (courses.Count == 0) return (false, "Keep one course active.", null);
        row["code"] = code;
        row["title"] = title;
        row["branch"] = branch;
        row["credits"] = credits;
        row["deactivatedAt"] = active ? null : DateTime.UtcNow;
        row["date"] ??= data["dates"]![0]!.DeepClone();
        row["timeId"] ??= data["times"]![0]!.DeepClone();
        row["hall"] ??= data["halls"]![0]!["id"]!.DeepClone();

        var result = await SaveCatalogAsync(data);
        return (result.Ok, result.Message, result.Ok ? ReadCourse(row, active) : null);
    }

    public async Task<(bool Ok, string Message)> DeactivateCourseAsync(string id)
    {
        var course = Courses.Find(c => c.Id == id && c.IsActive);
        if (course == null) return (false, "Course is already inactive or missing.");
        var result = await SaveCourseAsync(id, course.Code, course.Title, course.BranchName,
            course.Credits.ToString(), false);
        return result.Ok ? (true, "Course deactivated.") : (false, result.Message);
    }
}
