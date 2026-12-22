using System.Net.Http.Json;
using System.Text.Json.Nodes;
using ExamSlot.Admin.Data;
using ExamSlot.Admin.Models;

// Uses the actual WinForms data layer without requiring a graphical session.
if (Environment.GetEnvironmentVariable("ISOLATED_TEST") != "yes"
    || !new Uri(AdminStore.Endpoint).IsLoopback)
    throw new Exception("Use an isolated, empty local test database.");
var email = Environment.GetEnvironmentVariable("ADMIN_EMAIL") ?? "examoffice.demo@gmail.com";
var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD") ?? throw new Exception("Set ADMIN_PASSWORD.");
using var web = new HttpClient { BaseAddress = new Uri(AdminStore.Endpoint) };
using var desktop = new AdminStore();
using var other = new AdminStore();
int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("Failed: " + name);
    Console.WriteLine($"{++count}. {name}");
}
Check(!(await desktop.LoginAsync(email, "incorrect")).Ok, "Reject invalid login");
Check((await desktop.LoginAsync(email, password)).Ok, "Office sign-in");
Check((await other.LoginAsync(email, password)).Ok, "Second sign-in");
var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
var name = "Test " + tag;
var added = await desktop.AddBranchAsync(tag, name, "Block A");
Check(added.Ok, "Add branch");
Check(!(await other.AddBranchAsync("QQ"+tag, name+" 2", "Block B")).Ok, "Reject outdated revision");
Check(!(await desktop.AddBranchAsync(tag, name, "Block C")).Ok, "Prevent duplicates");
var create = await desktop.SaveCourseAsync(null, tag, "Scheduling", name, "3", true);
Check(create.Ok, "Add course");
var course = create.Course!;
Check(!(await desktop.SoftDeleteBranchAsync(tag)).Ok, "Protect assigned branch");
Check((await desktop.SaveCourseAsync(course.Id, tag, "Scheduling lab", name, "4", true)).Ok, "Edit course");
Check((await other.RefreshAsync()).Ok && other.Courses.Any(c => c.Id == course.Id && c.Credits == 4), "Read saved course from second session");
Check((await desktop.DeactivateCourseAsync(course.Id)).Ok, "Deactivate course");
Check((await desktop.SaveCourseAsync(course.Id, tag, "Scheduling lab", name, "4", true)).Ok, "Reactivate course");
Check((await desktop.DeactivateCourseAsync(course.Id)).Ok, "Remove course from active catalog");
Check((await desktop.SoftDeleteBranchAsync(tag)).Ok, "Archive branch");
Check((await other.RefreshAsync()).Ok && other.Branches.Any(b => b.Id == tag && b.IsDeleted), "Persist archive");
var student = new { email = "office"+tag.ToLowerInvariant()+"@gmail.com", name = "Example Student",
    department = "CS", studentId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
    password = Guid.NewGuid().ToString("N") + "Aa3", role = "student" };
using var registration = await web.PostAsJsonAsync("/api/auth/register", student);
Check(registration.IsSuccessStatusCode, "Register student");
using var studentStore = new AdminStore();
Check(!(await studentStore.LoginAsync(student.email, student.password)).Ok, "Student cannot enter the desktop portal");
var signIn = await web.PostAsJsonAsync("/api/auth/login", student);
var token = (await signIn.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.ToString();
web.DefaultRequestHeaders.Authorization = new("Bearer", token);
var stateUrl = "/api/student/state";
var snapshot = await web.GetFromJsonAsync<JsonObject>(stateUrl);
var data = snapshot!["catalog"]!["data"]!;
var rows = data["courses"]!.DeepClone().AsArray();
Check(!rows.Any(c => c!["code"]!.ToString() == tag), "Student sees active courses only");
foreach (var row in rows) row!["status"] = "done";
rows[1]!["timeId"] = "1100";
var body = new JsonObject {
    ["profile"] = new JsonObject { ["branch"] = data["branches"]![0]!.DeepClone(), ["branchLocked"] = true },
    ["dateSheet"] = new JsonObject { ["isLocked"] = true }, ["courseRows"] = rows
};
for (int version = 0; version < 3; version++)
{
    using var response = await web.PutAsJsonAsync(stateUrl, new {
        state = body, version, request = version == 0 ? null : new { details = "Test " + version } });
    Check(response.IsSuccessStatusCode, version == 0 ? "Student locks schedule" : "Submit request " + version);
    body = (await response.Content.ReadFromJsonAsync<JsonObject>())!["state"]!.AsObject();
}
Check((await desktop.RefreshAsync()).Ok && desktop.PendingRequestQueue.Count == 2, "Receive both requests");
var queue = desktop.PendingRequestQueue.ToArray();
Check(!(await desktop.ProcessChangeRequestAsync(queue[1].Id, ChangeRequestStatus.Approved, "Go ahead")).Ok, "Reject out-of-order decision");
Check((await desktop.ProcessChangeRequestAsync(queue[0].Id, ChangeRequestStatus.Rejected, "Please revise")).Ok, "Reject the oldest");
Check((await desktop.ProcessChangeRequestAsync(queue[1].Id, ChangeRequestStatus.Approved, "Go ahead")).Ok, "Approve the next");
Check((await other.RefreshAsync()).Ok && other.PendingRequestQueue.Count == 0 && other.ProcessedRequests.Count >= 2, "Closed queue and decision history");
var latest = await web.GetFromJsonAsync<JsonObject>(stateUrl);
Check(latest!["state"]!["dateSheet"]!["isLocked"]!.GetValue<bool>() == false, "Student receives unlocked sheet");
