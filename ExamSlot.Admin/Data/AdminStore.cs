using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ExamSlot.Admin.Models;

namespace ExamSlot.Admin.Data;

/// <summary>One signed-in desktop session. The web API owns all persistent data.</summary>
public sealed partial class AdminStore : IDisposable
{
    private readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private JsonObject catalog = new();
    private int revision;
    private bool busy;

    public static string Endpoint => Environment.GetEnvironmentVariable("EXAMSLOT_API")
        ?? "http://127.0.0.1:5088";
    public AdminSession CurrentAdmin { get; private set; } = new();
    public List<BranchItem> Branches { get; private set; } = [];
    public List<CourseItem> Courses { get; private set; } = [];
    public List<StudentItem> Students { get; private set; } = [];
    public List<ExamSlotItem> ExamSlots { get; private set; } = [];
    public Queue<ChangeRequestItem> PendingRequestQueue { get; private set; } = new();
    public List<ChangeRequestItem> ProcessedRequests { get; private set; } = [];

    public void Dispose() => client.Dispose();

    public async Task<(bool Ok, string Message)> LoginAsync(string email, string password)
    {
        if (!Uri.TryCreate(Endpoint, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "https" && !(uri.IsLoopback && uri.Scheme == "http")))
            return (false, "Set EXAMSLOT_API to HTTPS or local HTTP.");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "Enter the administrator email and password.");

        client.BaseAddress ??= uri;
        client.DefaultRequestHeaders.Authorization = null;
        try
        {
            using var response = await client.PostAsJsonAsync("/api/auth/login",
                new { email = email.Trim(), password, role = "admin" });
            if (!response.IsSuccessStatusCode)
                return (false, "Check the login details. Only administrators can sign in.");
            var info = await response.Content.ReadFromJsonAsync<JsonObject>();
            if (info?["role"]?.ToString() != "admin" || info["token"] == null)
                return (false, "The API did not return an administrator session.");

            client.DefaultRequestHeaders.Authorization = new("Bearer", info["token"]!.ToString());
            CurrentAdmin = new AdminSession { Email = email.Trim(), Name = info["name"]!.ToString() };
            return await RefreshAsync();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return (false, "Start the ExamSlot website and check the server address.");
        }
    }

    public async Task<(bool Ok, string Message)> RefreshAsync()
    {
        if (busy) return (false, "Wait for the previous operation.");
        busy = true;
        try
        {
            var office = await client.GetFromJsonAsync<JsonObject>("/api/admin/office");
            ReadOffice(office!);
            return (true, "Updated from the shared database.");
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return (false, "Your session expired. Sign out and sign in again.");
        }
        catch (Exception)
        {
            return (false, "Could not read the office data. Check the server and press F5.");
        }
        finally { busy = false; }
    }

    // Prepare an entire snapshot before replacing the view, so a failed refresh leaves it intact.
    private void ReadOffice(JsonObject office)
    {
        var data = office["catalog"]!["data"]!.AsObject();
        var info = data["branchInfo"]?.Deserialize<List<BranchItem>>(Json) ?? [];
        var branches = new List<BranchItem>();
        foreach (var name in data["branches"]!.Deserialize<string[]>()!)
        {
            var branch = info.Find(b => b.Name == name && !b.IsDeleted);
            if (branch == null)
            {
                // Stable ID for branches originally created in the web editor.
                var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name));
                var id = "BR-" + Convert.ToHexString(hash)[..8];
                branch = new BranchItem { Name = name, Location = "Main campus", Id = id, Code = id };
            }
            branches.Add(branch);
        }
        branches.AddRange(info.Where(b => b.IsDeleted));

        var courses = new List<CourseItem>();
        var slots = new List<ExamSlotItem>();
        foreach (var row in data["courses"]!.AsArray())
        {
            var course = ReadCourse(row!, true);
            courses.Add(course);
            if (!DateOnly.TryParseExact(row!["date"]?.ToString(), "yyyy-MM-dd", out var date) ||
                !TimeOnly.TryParseExact(row["timeId"]?.ToString(), "HHmm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
                continue;
            var hall = row["hall"]?.ToString() ?? "";
            var room = data["halls"]!.AsArray().FirstOrDefault(h => h!["id"]?.ToString() == hall);
            slots.Add(new ExamSlotItem
            {
                Id = course.Id, CourseCode = course.Code, CourseTitle = course.Title,
                BranchName = course.BranchName, Hall = hall, ExamDate = date,
                StartTime = start, EndTime = start.AddHours(2),
                Capacity = int.TryParse(room?["capacity"]?.ToString(), out var seats) ? seats : 0
            });
        }
        if (data["inactiveCourses"] is JsonArray inactive)
            courses.AddRange(inactive.Select(x => ReadCourse(x!, false)));

        var students = office["students"]!.AsArray().Select(s =>
        {
            var profile = s!["state"]?["profile"];
            var sheet = s["state"]?["dateSheet"];
            return new StudentItem
            {
                StudentId = s["id"]?.ToString() ?? "", Email = s["email"]!.ToString(),
                Name = s["name"]!.ToString(), Branch = profile?["branch"]?.ToString() ?? "Unassigned",
                BranchLocked = profile?["branchLocked"]?.GetValue<bool>() == true,
                DateSheetLocked = sheet?["isLocked"]?.GetValue<bool>() == true,
                ReferenceId = sheet?["referenceId"]?.ToString()
            };
        }).ToList();
        var byId = students.ToDictionary(s => s.StudentId);
        var pending = new Queue<ChangeRequestItem>();
        var history = new List<ChangeRequestItem>();
        // The server orders by increasing ticket ID, even if timestamps coincide.
        foreach (var row in office["requests"]!.AsArray())
        {
            var copy = row!.DeepClone().AsObject();
            copy["id"] = row["id"]!.ToString();
            var request = copy.Deserialize<ChangeRequestItem>(Json)!;
            request.Branch = byId.GetValueOrDefault(request.StudentId)?.Branch ?? "Unassigned";
            request.SubmittedAt = request.SubmittedAt.ToLocalTime();
            if (request.Status == ChangeRequestStatus.Pending) pending.Enqueue(request);
            else history.Add(request);
        }

        revision = office["catalog"]!["revision"]!.GetValue<int>();
        catalog = data;
        Branches = branches;
        Courses = courses;
        ExamSlots = slots;
        Students = students;
        PendingRequestQueue = pending;
        ProcessedRequests = history;
    }

    private static CourseItem ReadCourse(JsonNode row, bool active) => new()
    {
        Id = row["id"]!.ToString(), Code = row["code"]!.ToString(), Title = row["title"]!.ToString(),
        Credits = row["credits"]?.GetValue<int>() ?? 3,
        BranchName = row["branch"]?.ToString() ?? "All branches",
        IsActive = active, DeactivatedAt = row["deactivatedAt"]?.GetValue<DateTime?>()
    };

    private async Task<(bool Ok, string Message)> SendAsync(Func<Task<HttpResponseMessage>> send)
    {
        if (busy) return (false, "Wait for the previous operation.");
        busy = true;
        try
        {
            using var result = await send();
            if (result.StatusCode == HttpStatusCode.Conflict)
                return (false, "Record changed or in use. Press F5 and check locked bookings.");
            if (result.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return (false, "Sign out and sign in again.");
            if (!result.IsSuccessStatusCode)
                return (false, "Check duplicates and keep at least one active branch and course.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return (false, "Cannot confirm the change. Press F5 before trying again.");
        }
        finally { busy = false; }

        var refreshed = await RefreshAsync();
        return refreshed.Ok ? (true, "Saved.") : (false, "Saved on the server. Press F5 to reload.");
    }
}
