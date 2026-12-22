using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var b = WebApplication.CreateBuilder(args);
var cfg = b.Configuration;
using var local = cfg["EXAMSLOT_LOCAL"] == "1" ? new LocalDatabase() : null;
if (local != null)
{
    try
    {
        await local.ConfigureAsync(b);
    }
    catch (Exception problem)
    {
        Console.Error.WriteLine("Local database could not start. " + problem.Message);
        Console.Error.WriteLine("Check the network and the steps in README.md. Your saved data has been left in place.");
        Environment.ExitCode = 1;
        return;
    }
}
var signingKey = cfg["Jwt:Key"];
var connection = cfg["Db:ConnectionString"];
if (string.IsNullOrWhiteSpace(signingKey) || string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine(
        "Missing database or signing configuration. For the local demo, run "
        + "dotnet run --project EXAMSLOT1.0.csproj --launch-profile ExamSlot"
    );
    Environment.ExitCode = 1;
    return;
}
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
var db = NpgsqlDataSource.Create(connection);
var gmail = new Regex(@"^[A-Za-z0-9._%+\-]+@gmail\.com$", RegexOptions.IgnoreCase);

b.Services.AddCors(o =>
    o.AddDefaultPolicy(p =>
        p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod()
    )
);
b.Services.AddAuthentication("Bearer")
    .AddJwtBearer(o =>
        o.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key,
            ValidateIssuer = false,
            ValidateAudience = false,
        }
    );
b.Services.AddAuthorization();

var app = b.Build();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

string MakeToken(User u) =>
    new JsonWebTokenHandler().CreateToken(
        new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
                new[]
                {
                    new Claim("av", u.AuthVersion.ToString()),
                    new Claim(ClaimTypes.Email, u.Email),
                    new Claim(ClaimTypes.Name, u.Name),
                    new Claim(ClaimTypes.Role, u.Role),
                }
            ),
            Expires = DateTime.UtcNow.AddHours(2),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        }
    );

await using (var conn = await db.OpenConnectionAsync())
{
    await conn.ExecuteAsync(
        await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql"))
    );
    if (
        cfg["Admin:Email"] is string address
        && cfg["Admin:Password"] is string password
        && password.Length >= 12
    )
        await conn.ExecuteAsync(
            """
            insert into users(email,name,role,password_hash) values(@email,'Exam office','admin',@hash)
            on conflict(email) do nothing
            """,
            new
            {
                email = address.Trim().ToLowerInvariant(),
                hash = BCrypt.Net.BCrypt.HashPassword(password),
            }
        );
}
app.UseDefaultFiles();
app.UseStaticFiles();
Portal.Map(app, db);

app.MapPost("/api/auth/login", async (LoginReq r) =>
{
    var email = (r.Email ?? "").Trim().ToLowerInvariant();
    await using var conn = await db.OpenConnectionAsync();

    var u = await conn.QuerySingleOrDefaultAsync<User>(
        "select auth_version as AuthVersion,email as Email, student_id as StudentId, name as Name, role as Role, password_hash as PasswordHash "
            + "from users where email = @email and active",
        new { email, role = r.Role ?? "" }
    );
    if (u is null || !BCrypt.Net.BCrypt.Verify(r.Password ?? "", u.PasswordHash))
        return Results.Json(
            new { error = "Wrong email or password for this account type." },
            statusCode: 401
        );
    if (u.Role != r.Role)
        return Results.Json(
            new
            {
                error = "These details are valid. Switch the card to "
                    + (u.Role == "admin" ? "Administrator" : "Student")
                    + " and sign in there.",
            },
            statusCode: 401
        );
    return Results.Ok(
        new
        {
            token = MakeToken(u),
            studentId = u.StudentId,
            name = u.Name,
            role = u.Role,
        }
    );
});

app.MapPost("/api/auth/register", async (RegisterReq r) =>
{
    var name = (r.Name ?? "").Trim();
    var sid = (r.StudentId ?? "").Trim().ToUpperInvariant();
    var dept = (r.Department ?? "").Trim();
    var email = (r.Email ?? "").Trim().ToLowerInvariant();
    var pw = r.Password ?? "";

    string? err =
        name.Length < 2 ? "Enter your full name."
        : !Regex.IsMatch(sid, @"^[A-Z0-9\-]{3,20}$")
            ? "Student ID must be 3 to 20 letters, numbers or dashes."
        : dept.Length < 2 ? "Enter your department."
        : !gmail.IsMatch(email) ? "Use a Gmail address ending in @gmail.com."
        : Encoding.UTF8.GetByteCount(pw) > 72 ? "Password exceeds 72 bytes."
        : pw.Length < 8 ? "Password must be at least 8 characters."
        : null;
    if (err is not null)
        return Results.Json(new { error = err }, statusCode: 400);

    await using var conn = await db.OpenConnectionAsync();
    if (
        await conn.ExecuteScalarAsync<bool>(
            "select exists(select 1 from users where email = @email)",
            new { email }
        )
    )
        return Results.Json(
            new { error = "That email already has an account. Try signing in." },
            statusCode: 409
        );
    if (
        await conn.ExecuteScalarAsync<bool>(
            "select exists(select 1 from users where student_id = @sid)",
            new { sid }
        )
    )
        return Results.Json(
            new { error = "That student ID is already registered." },
            statusCode: 409
        );

    try
    {
        await conn.ExecuteAsync(
            "insert into users (email, name, role, student_id, department, password_hash) "
                + "values (@email, @name, 'student', @sid, @dept, @hash)",
            new
            {
                email,
                name,
                sid,
                dept,
                hash = BCrypt.Net.BCrypt.HashPassword(pw),
            }
        );
    }
    catch (PostgresException e) when (e.SqlState == "23505")
    {
        return Results.Json(
            new { error = "That email or student ID is already registered." },
            statusCode: 409
        );
    }
    var u = new User
    {
        Email = email,
        Name = name,
        Role = "student",
    };
    return Results.Json(
        new
        {
            token = MakeToken(u),
            name,
            role = "student",
        },
        statusCode: 201
    );
});

app.MapFallbackToFile("index.html");
if (local != null)
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var address = app.Urls.First();
        local.OpenBrowser(address);
        local.OpenDesktop(address);
    });
app.Run();

record LoginReq(string? Email, string? Password, string? Role);

record RegisterReq(
    string? Name,
    string? StudentId,
    string? Department,
    string? Email,
    string? Password
);

class User
{
    public int AuthVersion { get; set; }
    public string? StudentId { get; set; }
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}
