using System.Security.Claims;
using System.Text.Json.Nodes;
using Dapper;
using Npgsql;

static partial class Portal
{
    static bool Closed(JsonObject data) =>
        DateTimeOffset.TryParse(Text(data["deadline"]), out var end)
        && DateTimeOffset.UtcNow >= end;

    static async Task<JsonNode[]> Occupied(NpgsqlConnection c) =>
        (
            await Records(
                c,
                """
                select jsonb_build_object('date',x->>'date','timeId',x->>'timeId','hall',x->>'hall','seat',x->'seat')::text
                from schedules cross join lateral jsonb_array_elements(payload->'courseRows') x
                where payload#>>'{dateSheet,isLocked}'='true'
                """
            )
        )
            .OfType<JsonNode>()
            .ToArray();

    // Each candidate must have the same seat free for its entire two-hour window.
    static bool Assign(
        JsonObject state,
        JsonObject data,
        JsonNode[] occupied,
        bool automatic = false
    )
    {
        var rows = state["courseRows"]!.AsArray();
        foreach (var row in rows.OfType<JsonObject>())
        {
            var course = data["courses"]!.AsArray().First(x => Text(x!["id"]) == Text(row["id"]))!;
            row["title"] = Text(course["title"]);
            row["code"] = Text(course["code"]);
            var capacity = int.Parse(
                Text(
                    data["halls"]!.AsArray().First(x => Text(x!["id"]) == Text(row["hall"]))![
                        "capacity"
                    ]
                )!
            );
            var used = new HashSet<int>();
            foreach (var x in occupied)
            {
                if (
                    Text(x["hall"]) != Text(row["hall"])
                    || Text(x["date"]) != Text(row["date"])
                    || Math.Abs(Minutes(Text(x["timeId"])) - Minutes(Text(row["timeId"]))) >= 120
                )
                    continue;
                if (int.TryParse(Text(x["seat"]), out int seat))
                    used.Add(seat);
                else
                    return false;
            }
            int choice = 0;
            if (!automatic && row["seat"] != null)
            {
                if (
                    !int.TryParse(Text(row["seat"]), out choice)
                    || choice < 1
                    || choice > capacity
                    || used.Contains(choice)
                )
                    return false;
            }
            else
            {
                choice = Enumerable.Range(1, capacity).FirstOrDefault(i => !used.Contains(i));
                if (choice == 0)
                    return false;
            }
            row["seat"] = choice;
        }
        state["dateSheet"] = new JsonObject
        {
            ["isLocked"] = true,
            ["referenceId"] = Guid.NewGuid().ToString("N"),
            ["savedAt"] = DateTime.UtcNow,
        };
        return true;
    }

    // Called inside the same transaction that releases seats or increases capacity.
    static async Task Promote(NpgsqlConnection c)
    {
        var data = (await Catalog(c))["data"]!.AsObject();
        if (Closed(data))
            return;
        var queue = await c.QueryAsync<(string email, string json)>(
            """
            select email,payload::text from waitlist join schedules using(email) join users using(email)
            where active order by ticket
            """
        );
        foreach (var (email, json) in queue)
        {
            var state = JsonNode.Parse(json)!.AsObject();
            if (
                !ValidLock(state["courseRows"]!.AsArray(), data)
                || !Assign(state, data, await Occupied(c), true)
            )
                continue;
            await c.ExecuteAsync(
                """
                update schedules set version=version+1,payload=cast(@json as jsonb) where email=@email;
                delete from waitlist where email=@email;
                insert into notices(recipient,kind,body) values(@email,'Timetable','Seats became available. Your waiting list booking is confirmed.')
                """,
                new { email, json = state.ToJsonString(DbJson) }
            );
        }
    }

    static void BookingRoutes(
        RouteGroupBuilder students,
        RouteGroupBuilder admin,
        NpgsqlDataSource db
    )
    {
        students.MapGet("/seats", async (ClaimsPrincipal user) =>
        {
            await using var c = await db.OpenConnectionAsync();
            var ticket = await c.QuerySingleOrDefaultAsync<long?>(
                "select ticket from waitlist where email=@email",
                new { email = Email(user) }
            );
            return new { ticket, occupied = await Occupied(c) };
        });
        students.MapDelete("/waitlist", async (ClaimsPrincipal user) =>
        {
            await using var c = await db.OpenConnectionAsync();
            await c.ExecuteAsync(
                "delete from waitlist where email=@email",
                new { email = Email(user) }
            );
            return Results.NoContent();
        });
        admin.MapGet("/verify/{id:guid}", async (Guid id) =>
        {
            await using var c = await db.OpenConnectionAsync();
            var record = await c.QuerySingleOrDefaultAsync<string>(
                """
                select json_build_object('student',name,'id',student_id,'rows',payload->'courseRows')::text
                from schedules join users using(email) where active and payload#>>'{dateSheet,isLocked}'='true'
                and payload#>>'{dateSheet,referenceId}'=@code
                """,
                new { code = id.ToString("N") }
            );
            return Results.Ok(record == null ? null : JsonNode.Parse(record));
        });
    }
}
