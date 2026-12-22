using System.Security.Claims;
using System.Text.Json.Nodes;
using Dapper;
using Npgsql;

static partial class Portal
{
    record Announcement(string Audience, string Message, DateTimeOffset? When);

    record CatalogChange(int Revision, JsonObject Data);

    static async Task<JsonNode> Catalog(NpgsqlConnection c) =>
        JsonNode.Parse(
            await c.QuerySingleAsync<string>(
                "select json_build_object('revision',revision,'data',data)::text from catalog where id=1"
            )
        )!;

    static async Task<IEnumerable<JsonNode?>> Records(NpgsqlConnection c, string sql) =>
        (await c.QueryAsync<string>(sql)).Select(x => JsonNode.Parse(x)).ToArray();

    static void Office(WebApplication app, NpgsqlDataSource db, RouteGroupBuilder admin)
    {
        app.MapGet("/api/notices", async (ClaimsPrincipal user) =>
            {
                await using var c = await db.OpenConnectionAsync();
                return await c.QueryAsync(
                    "select id,kind,body,seen,created from notices where recipient=@email and created<=now() order by created desc,id desc",
                    new { email = Email(user) }
                );
            })
            .RequireAuthorization();
        app.MapPost("/api/notices/{id:long}", async (ClaimsPrincipal user, long id) =>
            {
                await using var c = await db.OpenConnectionAsync();
                await c.ExecuteAsync(
                    "update notices set seen=true where recipient=@email and (id=@id or @id=0)",
                    new { email = Email(user), id }
                );
                return Results.NoContent();
            })
            .RequireAuthorization();
        admin.MapGet("/office", async () =>
        {
            await using var c = await db.OpenConnectionAsync();
            return new
            {
                catalog = await Catalog(c),
                activity = await c.QueryAsync(
                    "select actor,action,created from audit order by id desc limit 50"
                ),
                waiting = await c.QueryAsync(
                    "select ticket,name,student_id from waitlist join users using(email) order by ticket"
                ),
                students = await Records(
                    c,
                    """
                    select json_build_object('email',email,'name',name,'id',student_id,'department',department,
                    'active',active,'state',payload)::text from users left join schedules using(email)
                    where role='student' order by name
                    """
                ),
                requests = await Records(c, ReadRequests + " order by r.id"),
            };
        });
        admin.MapPost("/announce", async (Announcement note) =>
        {
            if (string.IsNullOrWhiteSpace(note.Message) || note.Message.Length > 1000)
                return Results.BadRequest();
            await using var c = await db.OpenConnectionAsync();
            int sent = await c.ExecuteAsync(
                """
                insert into notices(recipient,kind,body,created)
                select email,'Announcement',@Message,coalesce(@When,now()) from users left join schedules using(email)
                where role='student' and active and (@Audience='all' or @Audience='student:'||email
                or @Audience='department:'||department or @Audience='branch:'||(payload#>>'{profile,branch}')
                or exists(select 1 from jsonb_array_elements(payload->'courseRows') x where @Audience='course:'||(x->>'id')))
                """,
                new
                {
                    note.Audience,
                    note.Message,
                    When = note.When?.UtcDateTime ?? DateTime.UtcNow,
                }
            );
            return Results.Ok(new { sent });
        });
        admin.MapPost("/students/{id}/{action}", async (string id, string action) =>
        {
            await using var c = await db.OpenConnectionAsync();
            await using var tx = await c.BeginTransactionAsync();
            await c.ExecuteAsync("select pg_advisory_xact_lock(71234)");
            var sql = action switch
            {
                "unlock" =>
                    """update schedules set version=version+1,payload=jsonb_set(payload,'{dateSheet}','{"isLocked":false,"savedAt":null,"referenceId":null}') where email=(select email from users where student_id=@id) and payload#>>'{dateSheet,isLocked}'='true'""",
                "enable" or "disable" =>
                    "update users set active=@enabled where student_id=@id and role='student'",
                _ => null,
            };
            if (
                sql == null
                || await c.ExecuteAsync(sql, new { id, enabled = action == "enable" }) != 1
            )
                return Results.Conflict();
            if (action is "unlock" or "enable")
                await Promote(c);
            await tx.CommitAsync();
            return Results.NoContent();
        });
        admin.MapPut("/catalog", async (CatalogChange change) =>
        {
            var data = change.Data;
            if (data == null || !ValidCatalog(data))
                return Results.BadRequest();
            await using var c = await db.OpenConnectionAsync();
            await using var tx = await c.BeginTransactionAsync();
            await c.ExecuteAsync("select pg_advisory_xact_lock(71234)");
            // A student cannot change a locked branch. Protect that branch in both clients.
            var assigned = await c.QueryAsync<string>(
                "select distinct payload#>>'{profile,branch}' from schedules where payload#>>'{profile,branchLocked}'='true'"
            );
            if (assigned.Any(branch => !Has(data, "branches", branch)))
                return Results.Conflict(new { error = "This branch already has registered students." });
            var locked = await Records(
                c,
                "select payload::text from schedules where payload#>>'{dateSheet,isLocked}'='true'"
            );
            foreach (var sheet in locked)
                if (!ValidLock(sheet!["courseRows"]!.AsArray(), data, false))
                    return Results.Conflict();
            foreach (var r in locked.SelectMany(x => x!["courseRows"]!.AsArray()))
                if (
                    int.TryParse(Text(r!["seat"]), out var seat)
                    && seat
                        > int.Parse(
                            Text(
                                data["halls"]!
                                    .AsArray()
                                    .First(h => Text(h!["id"]) == Text(r["hall"]))!["capacity"]
                            )!
                        )
                )
                    return Results.Conflict();
            if (!Fits(locked.SelectMany(x => x!["courseRows"]!.AsArray()), data))
                return Results.Conflict();
            if (
                await c.ExecuteAsync(
                    "update catalog set data=cast(@json as jsonb), revision=revision+1 where id=1 and revision=@Revision",
                    new { json = data.ToJsonString(DbJson), change.Revision }
                ) != 1
            )
                return Results.Conflict();
            await c.ExecuteAsync(
                "insert into notices(recipient,kind,body) select email,'Catalog','Exam options updated. Refresh to see changes.' from users where role='student' and active"
            );
            await Promote(c);
            await tx.CommitAsync();
            return Results.NoContent();
        });
    }

    static bool ValidCatalog(JsonObject data)
    {
        if (data["deadline"] != null && !DateTimeOffset.TryParse(Text(data["deadline"]), out _))
            return false;
        var courseCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in new[] { "branches", "dates", "times", "courses", "halls" })
        {
            if (data[field] is not JsonArray list || list.Count is 0 or > 200)
                return false;
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in list)
            {
                if (field is "courses" or "halls")
                {
                    if (
                        x is not JsonObject
                        || x["id"]?.GetValueKind() != System.Text.Json.JsonValueKind.String
                    )
                        return false;
                }
                else if (x?.GetValueKind() != System.Text.Json.JsonValueKind.String)
                    return false;
                var key = Text(x is JsonObject ? x["id"] : x);
                if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                    return false;
                if (
                    field == "halls"
                    && (
                        x is not JsonObject
                        || !int.TryParse(Text(x["capacity"]), out var n)
                        || n < 1
                        || n > 2000
                    )
                )
                    return false;
                if (
                    field == "courses"
                    && (
                        x is not JsonObject
                        || string.IsNullOrWhiteSpace(Text(x["title"]))
                        || string.IsNullOrWhiteSpace(Text(x["code"]))
                        || !courseCodes.Add(Text(x["code"])!.Trim())
                    )
                )
                    return false;
                if (field == "times" && Minutes(key) < 0)
                    return false;
                if (field == "dates" && !DateOnly.TryParseExact(key, "yyyy-MM-dd", out _))
                    return false;
            }
        }
        return true;
    }

    static int Minutes(string? id) =>
        id switch
        {
            "0900" => 540,
            "1000" => 600,
            "1030" => 630,
            "1100" => 660,
            "1400" => 840,
            _ => -1,
        };

    static bool Has(JsonObject data, string field, string? key) =>
        data[field]!.AsArray().Any(x => Text(x is JsonObject ? x["id"] : x) == key);

    static bool Fits(IEnumerable<JsonNode?> rows, JsonObject data)
    {
        foreach (var group in rows.GroupBy(x => (hall: Text(x!["hall"]), date: Text(x["date"]))))
        {
            var limit = data["halls"]!
                .AsArray()
                .FirstOrDefault(h => Text(h!["id"]) == group.Key.hall);
            if (!int.TryParse(Text(limit?["capacity"]), out var max))
                return false;
            var ends = new Queue<int>();
            foreach (var start in group.Select(x => Minutes(Text(x!["timeId"]))).Order())
            {
                while (ends.Count > 0 && ends.Peek() <= start)
                    ends.Dequeue();
                ends.Enqueue(start + 120);
                if (ends.Count > max)
                    return false;
            }
        }
        return true;
    }
}
