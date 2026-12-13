using System.Net.Mail;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Dapper;
using Npgsql;

static partial class Portal
{
    record ImportStudent(string Name,string StudentId,string Department,string Email);
    record AccountCode(string Email,string Purpose,string? Code,string? Password);
    static string Digest(string code)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
    static void Accounts(WebApplication app,RouteGroupBuilder admin,NpgsqlDataSource db){
        var cfg=app.Configuration;
        bool mail=!string.IsNullOrWhiteSpace(cfg["Mail:Host"])&&!string.IsNullOrWhiteSpace(cfg["Mail:From"]);
        app.MapGet("/api/auth/options",()=>new {mail});
        admin.MapPost("/import",async (ImportStudent[] records)=>{
            if(records.Length is 0 or >100 || records.Any(r=>string.IsNullOrWhiteSpace(r.Name)||
               string.IsNullOrWhiteSpace(r.Department)|| !System.Text.RegularExpressions.Regex.IsMatch(r.StudentId??"","^[A-Z0-9-]{3,20}$")||
               !System.Text.RegularExpressions.Regex.IsMatch(r.Email??"",@"^[a-z0-9._%+-]+@gmail\.com$")))return Results.BadRequest();
            await using var c=await db.OpenConnectionAsync();
            await using var tx=await c.BeginTransactionAsync();
            foreach(var r in records){
                if(await c.ExecuteAsync("""
                    insert into users(email,name,student_id,department,role,password_hash)
                    values(@Email,@Name,@StudentId,@Department,'student',@hash) on conflict do nothing
                    """,new {r.Email,r.Name,r.StudentId,r.Department,hash=BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString())})!=1)
                    return Results.Conflict();
            }
            await tx.CommitAsync();
            return Results.NoContent();
        });
        admin.MapPost("/recovery/{id}",async (string id)=>{
            await using var c=await db.OpenConnectionAsync();
            var email=await c.QuerySingleOrDefaultAsync<string>("select email from users where student_id=@id and role='student' and active",new {id});
            if(email==null)return Results.BadRequest();
            var code=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            await c.ExecuteAsync("""
                insert into account_tokens values(@email,'reset',@hash,now()+interval '15 minutes')
                on conflict(email,purpose) do update set digest=excluded.digest,expires=excluded.expires
                """,new {email,hash=Digest(code)});
            return Results.Ok(new {code});
        });
        app.MapPost("/api/auth/code",async (AccountCode request,ClaimsPrincipal user)=>{
            var email=request.Email?.Trim().ToLowerInvariant();
            var purpose=request.Purpose;
            if(string.IsNullOrEmpty(email)||purpose is not ("reset" or "verify"))return Results.BadRequest();
            if(purpose=="verify"&&user.FindFirstValue(ClaimTypes.Email)!=email)return Results.Unauthorized();
            await using var c=await db.OpenConnectionAsync();
            if(string.IsNullOrWhiteSpace(request.Code)){
                if(!mail)return Results.BadRequest();
                var code=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var count=await c.ExecuteAsync("""
                    insert into account_tokens select email,@purpose,@hash,now()+interval '15 minutes' from users where email=@email and active
                    on conflict(email,purpose) do update set digest=excluded.digest,expires=excluded.expires
                    where account_tokens.expires < now()+interval '14 minutes'
                    """,new {email,purpose,hash=Digest(code)});
                if(count==1){
                    using var smtp=new SmtpClient(cfg["Mail:Host"],cfg.GetValue("Mail:Port",587)){
                        EnableSsl=true,Credentials=new NetworkCredential(cfg["Mail:User"],cfg["Mail:Password"])
                    };
                    await smtp.SendMailAsync(cfg["Mail:From"]!,email,"ExamSlot "+purpose+" code","Valid for 15 minutes. Do not share this code.\n"+code);
                }
                return Results.NoContent();
            }
            if(purpose=="reset"&&(request.Password?.Length is null or <8 || Encoding.UTF8.GetByteCount(request.Password)>72))return Results.BadRequest();
            await using var tx=await c.BeginTransactionAsync();
            if(await c.ExecuteAsync("delete from account_tokens where email=@email and purpose=@purpose and digest=@hash and expires>now()",
                new {email,purpose,hash=Digest(request.Code.Trim())})!=1)return Results.BadRequest();
            if(purpose=="verify")await c.ExecuteAsync("update users set verified=true where email=@email",new {email});
            else await c.ExecuteAsync("update users set password_hash=@hash,auth_version=auth_version+1 where email=@email",new {email,hash=BCrypt.Net.BCrypt.HashPassword(request.Password!)});
            await tx.CommitAsync();
            return Results.NoContent();
        });
    }
}
