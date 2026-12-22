using System.Security.Claims;
using System.Text.Json.Nodes;
using Dapper;
using Npgsql;

static partial class Portal
{
    // Preserve Unicode slot labels when binding JSON as a PostgreSQL parameter.
    static readonly System.Text.Json.JsonSerializerOptions DbJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    static string Email(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Email)!;

    static string? Text(JsonNode? node) => node?.ToString();

    const string ReadRequests = """
        select (r.details || jsonb_build_object('id',r.id,'queueNumber',r.id,'status',r.status,
        'studentId',u.student_id,'studentName',u.name,'submittedAt',r.submitted,'adminRemarks',r.remarks))::text
        from requests r join users u using(email)
        """;

    static bool ValidLock(JsonArray rows, JsonObject data, bool complete = true)
    {
        if (complete && rows.Count != data["courses"]!.AsArray().Count)
            return false;
        var ids = new HashSet<string>();
        var taken = new List<(string? date, int start)>();
        foreach (var row in rows)
        {
            var id = Text(row!["id"]);
            var date = Text(row["date"]);
            var time = Text(row["timeId"]);
            int start = Minutes(time);
            if (
                id == null
                || !ids.Add(id)
                || Text(row["status"]) != "done"
                || !Has(data, "courses", id)
                || !Has(data, "dates", date)
                || !Has(data, "times", time)
                || !Has(data, "halls", Text(row["hall"]))
                || taken.Any(t => t.date == date && Math.Abs(start - t.start) < 120)
            )
                return false;
            taken.Add((date, start));
        }
        return true;
    }

    public static void Map(WebApplication app, NpgsqlDataSource db)
    {
        app.Use(
            async (context, next) =>
            {
                if (
                    context.Request.Path.StartsWithSegments("/api")
                    && context.User.Identity?.IsAuthenticated == true
                )
                {
                    await using var conn = await db.OpenConnectionAsync();
                    if (
                        !await conn.ExecuteScalarAsync<bool>(
                            "select active and auth_version::text=@av from users where email=@email",
                            new
                            {
                                email = Email(context.User),
                                av = context.User.FindFirstValue("av") ?? "0",
                            }
                        )
                    )
                    {
                        context.Response.StatusCode = 403;
                        return;
                    }
                }
                await next();
            }
        );
        app.Use(
            async (context, next) =>
            {
                await next();
                if (
                    context.User.IsInRole("admin")
                    && context.Request.Path.StartsWithSegments("/api/admin")
                    && !HttpMethods.IsGet(context.Request.Method)
                    && context.Response.StatusCode < 300
                )
                {
                    await using var c = await db.OpenConnectionAsync();
                    await c.ExecuteAsync(
                        "insert into audit(actor,action) values(@actor,@action)",
                        new { actor = Email(context.User), action = context.Request.Path.Value }
                    );
                }
            }
        );
        var students = app.MapGroup("/api/student")
            .RequireAuthorization(p => p.RequireRole("student"));
        students.MapGet("/state", async (ClaimsPrincipal user) =>
        {
            var email = Email(user);
            await using var c = await db.OpenConnectionAsync();
            await c.ExecuteAsync(
                "insert into schedules(email) values(@email) on conflict do nothing",
                new { email }
            );
            var row = await c.QuerySingleAsync<(int version, string? json)>(
                "select version,payload::text from schedules where email=@email",
                new { email }
            );
            var history = await c.QueryAsync<string>(
                ReadRequests + " where r.email=@email order by r.id",
                new { email }
            );
            return Results.Ok(
                new
                {
                    verified = await c.ExecuteScalarAsync<bool>(
                        "select verified from users where email=@email",
                        new { email }
                    ),
                    catalog = await Catalog(c),
                    row.version,
                    state = row.json == null ? null : JsonNode.Parse(row.json),
                    changeRequests = history.Select(x => JsonNode.Parse(x)),
                }
            );
        });
        students.MapPut("/state", async (ClaimsPrincipal user, Save input) =>
        {
            var email = Email(user);
            var next = input.State;
            if (
                next == null
                || next["courseRows"] is not JsonArray rows
                || rows.Any(x => x is not JsonObject)
                || next["profile"] is not JsonObject profile
                || next["dateSheet"] is not JsonObject sheet
                || sheet["isLocked"]?.GetValueKind()
                    is not (
                        System.Text.Json.JsonValueKind.True
                        or System.Text.Json.JsonValueKind.False
                    )
            )
                return Results.BadRequest();
            if (
                rows.Count is 0 or > 200
                || rows.Any(r =>
                    new[] { "id", "timeId", "hall", "date", "title", "code", "status" }.Any(k =>
                        r![k]?.GetValueKind() != System.Text.Json.JsonValueKind.String
                    )
                )
                || profile["branchLocked"]?.GetValueKind()
                    is not (
                        System.Text.Json.JsonValueKind.True
                        or System.Text.Json.JsonValueKind.False
                    )
                || profile["branch"]?.GetValueKind() != System.Text.Json.JsonValueKind.String
            )
                return Results.BadRequest();
            next.Remove("changeRequests");
            await using var c = await db.OpenConnectionAsync();
            await using var tx = await c.BeginTransactionAsync();
            await c.ExecuteAsync("select pg_advisory_xact_lock(71234)");
            var row = await c.QuerySingleOrDefaultAsync<(int version, string? json)>(
                "select version,payload::text from schedules where email=@email for update",
                new { email },
                tx
            );
            if (input.Version != row.version)
                return Results.Conflict();
            var identity = await c.QuerySingleAsync<(string name, string sid)>(
                "select name,student_id from users where email=@email",
                new { email }
            );
            profile["name"] = identity.name;
            profile["studentId"] = identity.sid;
            profile["email"] = email;
            var old = row.json == null ? null : JsonNode.Parse(row.json);
            if (
                old?["profile"]?["branchLocked"]?.GetValue<bool>() == true
                && !JsonNode.DeepEquals(old["profile"], profile)
            )
                return Results.Conflict();
            if (
                old?["dateSheet"]?["isLocked"]?.GetValue<bool>() == true
                && (
                    !JsonNode.DeepEquals(old["courseRows"], rows)
                    || !JsonNode.DeepEquals(old["dateSheet"], sheet)
                )
            )
                return Results.Conflict();

            var data = (await Catalog(c))["data"]!.AsObject();
            if (
                old?["profile"]?["branchLocked"]?.GetValue<bool>() != true
                && profile["branchLocked"]?.GetValue<bool>() == true
                && !Has(data, "branches", Text(profile["branch"]))
            )
                return Results.BadRequest();
            if (
                sheet["isLocked"]!.GetValue<bool>()
                && old?["dateSheet"]?["isLocked"]?.GetValue<bool>() != true
            )
            {
                if (profile["branchLocked"]?.GetValue<bool>() != true || !ValidLock(rows, data))
                    return Results.BadRequest();
                if (Closed(data))
                    return Results.Json(
                        new { error = "The booking deadline has passed." },
                        statusCode: 422
                    );
                if (!Assign(next, data, await Occupied(c), input.Wait))
                {
                    if (!input.Wait)
                        return Results.Json(
                            new
                            {
                                error = "No seat is available. Choose a different time or hall in Branch & Slots.",
                            },
                            statusCode: 422
                        );
                    next["dateSheet"] = new JsonObject { ["isLocked"] = false };
                    await c.ExecuteAsync(
                        "insert into waitlist(email) values(@email) on conflict do nothing",
                        new { email }
                    );
                }
            }
            if (!input.Wait || next["dateSheet"]!["isLocked"]!.GetValue<bool>())
                await c.ExecuteAsync("delete from waitlist where email=@email", new { email });
            if (input.Request is JsonObject request)
            {
                if (string.IsNullOrWhiteSpace(Text(request["details"])))
                    return Results.BadRequest();
                var details = new JsonObject();
                foreach (
                    var field in new[]
                    {
                        "details",
                        "courseCode",
                        "courseTitle",
                        "requestType",
                        "currentSlotSummary",
                        "requestedSlotSummary",
                    }
                )
                    details[field] = Text(request[field]);
                await c.ExecuteAsync("select pg_advisory_xact_lock(71233)", transaction: tx);
                await c.ExecuteAsync(
                    "insert into requests(email,details) values(@email,cast(@data as jsonb))",
                    new { email, data = details.ToJsonString(DbJson) },
                    tx
                );
            }
            var count = await c.ExecuteAsync(
                "update schedules set payload=cast(@data as jsonb),version=version+1 where email=@email",
                new { email, data = next.ToJsonString(DbJson) },
                tx
            );
            if (count != 1)
                return Results.Conflict();
            await tx.CommitAsync();
            return Results.Ok(new { version = row.version + 1, state = next });
        });
        var admin = app.MapGroup("/api/admin").RequireAuthorization(p => p.RequireRole("admin"));
        Office(app, db, admin);
        BookingRoutes(students, admin, db);
        Accounts(app, admin, db);
        admin.MapGet("/queue", async () =>
        {
            await using var c = await db.OpenConnectionAsync();
            var items = await c.QueryAsync<string>(
                ReadRequests + " where r.status='Pending' order by r.id"
            );
            return items.Select(x => JsonNode.Parse(x));
        });
        admin.MapPost("/queue/{id:long}", async (long id, Decision decision) =>
        {
            if (decision.Status is not ("Approved" or "Rejected"))
                return Results.BadRequest();
            await using var c = await db.OpenConnectionAsync();
            await using var tx = await c.BeginTransactionAsync();
            await c.ExecuteAsync("select pg_advisory_xact_lock(71234)");
            var head = await c.QueryFirstOrDefaultAsync<(long id, string email)>(
                "select id,email from requests where status='Pending' order by id limit 1 for update",
                transaction: tx
            );
            if (head.email == null || head.id != id)
                return Results.Conflict();
            await c.ExecuteAsync(
                "update requests set status=@Status,remarks=@Remarks where id=@id",
                new
                {
                    id,
                    decision.Status,
                    Remarks = decision.Remarks ?? "",
                },
                tx
            );
            if (decision.Status == "Approved")
                await c.ExecuteAsync(
                    """
                    update schedules set version=version+1,
                    payload=jsonb_set(payload,'{dateSheet}','{"isLocked":false,"savedAt":null,"referenceId":null}')
                    where email=@email
                    """,
                    new { head.email },
                    tx
                );
            if (decision.Status == "Approved")
                await Promote(c);
            await tx.CommitAsync();
            return Results.NoContent();
        });
    }

    public record Save(int Version, JsonObject State, JsonObject? Request, bool Wait = false);

    public record Decision(string Status, string? Remarks);
}
