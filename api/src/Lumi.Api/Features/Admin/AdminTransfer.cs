using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using System.Text;
using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace Lumi.Api.Features.Admin;

internal static class AdminTransfer
{
    internal sealed record Grant(string Challenge,string State,string Callback);
    internal sealed record Redeem(string Code,string State,string Verifier,string Callback,string? Proof);
    internal sealed record ProofRequest(string Proof);
    private static byte[] Hash(string value) => SHA256.HashData(Encoding.ASCII.GetBytes(value));
    private static bool Valid(string? value) => value is { Length:43 } && value.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    private static IResult Denied() => ApiProblem.Create(403,"ADMIN_REQUIRED","Cần tài khoản quản trị trên website.");
    private static IResult Expired() => ApiProblem.Create(409,"TRANSFER_EXPIRED","Yêu cầu hết hạn hoặc đã dùng. Hãy trở về website để thử lại.");
    internal static void Map(WebApplication app,AdminPortal settings)
    {
        if(!settings.AdminOnly) app.MapPost("/api/v1/auth/admin-transfer", Authorize).RequireAuthorization().RequireRateLimiting("otp");
        if(settings.PlayerOnly) return;
        app.MapGet("/api/v1/admin/entry",(AdminPortal portal, IHostEnvironment env)=>Results.Ok(new {portal.Web, portal.Webs, portal.Callback, environment=env.IsEnvironment("Testing")?"Sandbox":portal.AdminOnly?"Máy chủ thật":"Nội bộ",passwordCheck=portal.AdminOnly}));
        app.MapPost("/api/v1/admin/exchange",Exchange).RequireRateLimiting("otp");
        app.MapGet("/api/v1/admin/me",AuthEndpoints.Me).RequireAdmin();
        app.MapPost("/api/v1/admin/verify",Verify).RequireAdmin().RequireRateLimiting("otp");
    }

    private static async Task<IResult> Authorize(HttpContext http,Grant grant,AdminPortal portal,NpgsqlDataSource db,CancellationToken ct)
    {
        var u=http.User;
        if (u.Channel()!="web" || !http.Items.ContainsKey(typeof(BrowserSession)) || grant.Callback!=portal.Callback ||
            !Valid(grant.Challenge) || !Valid(grant.State)) return Denied();
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        if(await SessionAccess.GuardAsync(tx,u,ct) is {} refused) return refused;
        var code=WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await using var cmd=new NpgsqlCommand("""
            delete from admin_transfers where source_id=@sid or expires_at<clock_timestamp()-interval '1 day';
            insert into admin_transfers(code_hash,source_id,admin_version,state_hash,challenge)
            select @code,@sid,admin_token_version,@state,@challenge from players
            where id=@id and role='admin' and not player_locked(is_suspended,suspended_until) returning true
            """,conn,tx);
        cmd.Parameters.AddWithValue("code",Hash(code));
        cmd.Parameters.AddWithValue("sid",u.Sid());
        cmd.Parameters.AddWithValue("id",u.PlayerId());
        cmd.Parameters.AddWithValue("state",Hash(grant.State));
        cmd.Parameters.AddWithValue("challenge",grant.Challenge);
        if(await cmd.ExecuteScalarAsync(ct) is not true) return Denied();
        await tx.CommitAsync(ct);
        return Results.Ok(new {code});
    }

    private static async Task<IResult> Exchange(HttpContext http,Redeem input,AdminPortal portal,
        NpgsqlDataSource db,TokenService tokens,CancellationToken ct)
    {
        if(input.Callback!=portal.Callback || !Valid(input.State) || !Valid(input.Code) || !Valid(input.Verifier)) return Expired();
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        await using var find=new NpgsqlCommand("""
            select s.player_id from admin_transfers t join auth_sessions s on s.id=t.source_id where code_hash=@code
            """,conn,tx);
        find.Parameters.AddWithValue("code",Hash(input.Code));
        if(await find.ExecuteScalarAsync(ct) is not Guid player) return Expired();
        await SessionAccess.LockAsync(tx,player,ct);
        await using var claim=new NpgsqlCommand("""
            select s.id,p.admin_token_version,p.username,p.display_name,s.expires_at
            from admin_transfers t join auth_sessions s on s.id=t.source_id join players p on p.id=s.player_id
            where code_hash=@code and state_hash=@state and t.challenge=@challenge and t.consumed_at is null
            and t.expires_at>clock_timestamp() and s.channel='web' and s.revoked_at is null
            and s.expires_at>clock_timestamp() and s.token_version=p.token_version and p.role='admin'
            and not player_locked(p.is_suspended,p.suspended_until) and p.admin_token_version=t.admin_version and p.id=@p
            for update of t,s,p
            """,conn,tx);
        claim.Parameters.AddWithValue("p",player);
        claim.Parameters.AddWithValue("code",Hash(input.Code));
        claim.Parameters.AddWithValue("state",Hash(input.State));
        claim.Parameters.AddWithValue("challenge",WebEncoders.Base64UrlEncode(Hash(input.Verifier)));
        await using var r=await claim.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return Expired();
        var source=r.GetGuid(0);
        var version=r.GetInt32(1);
        var username=r.GetString(2);
        var display=r.GetString(3);
        var end=r.GetFieldValue<DateTimeOffset>(4);
        await r.CloseAsync();
        var user=http.User;
        bool reuse=false;
        if(user.IsAdminToken() && user.PlayerId()==player && http.Items.ContainsKey(typeof(BrowserSession)) &&
            http.Request.Headers["X-Lumi-CSRF"]==portal.Csrf(user.Sid()) && await SessionAccess.FailureAsync(conn,user,ct)==null)
        {
            await using var existing=new NpgsqlCommand("select source_id from auth_sessions where id=@id",conn,tx);
            existing.Parameters.AddWithValue("id",user.Sid());
            reuse=await existing.ExecuteScalarAsync(ct) is Guid linked && linked==source;
        }
        if (!reuse && !portal.AdminOnly)
        {
            if(string.IsNullOrEmpty(input.Proof)) return Results.Ok(new {needsProof=true});
            if (await Limit(tx,player,ct) is {} throttled) return throttled;
            if(!await AdminFactor.Verify(http,portal,tx,player,input.Proof,ct))
                return await Failed(http,conn,tx,player,ct);
        }
        await using var consume=new NpgsqlCommand("update admin_transfers set consumed_at=clock_timestamp() where code_hash=@code and consumed_at is null and expires_at>clock_timestamp()",conn,tx);
        consume.Parameters.AddWithValue("code",Hash(input.Code));
        if(await consume.ExecuteNonQueryAsync(ct)!=1) return Expired();
        if(reuse) {await tx.CommitAsync(ct); return Results.Ok(new {reused=true});}
        var expires=tokens.Expiry(TokenKinds.Admin);
        if (expires>end) expires=end;
        var sid=Guid.NewGuid();
        await using var insert=new NpgsqlCommand("""
            -- Every tab of the player site shares one web session, so keep a few admin tabs side by side.
            update auth_sessions set revoked_at=clock_timestamp(),reason='renewed'
                where id in (select id from auth_sessions where channel='admin' and source_id=@source and revoked_at is null
                    order by created_at desc offset 3);
            insert into auth_sessions(id,player_id,channel,source_id,device_label,token_version,expires_at,verified_at)
            select @id,@p,'admin',@source,'Admin',@v,@exp,case when @shared then created_at else clock_timestamp() end
            from auth_sessions where id=@source
            """,conn,tx);
        insert.Parameters.AddWithValue("shared",portal.AdminOnly);
        insert.Parameters.AddWithValue("source",source);
        insert.Parameters.AddWithValue("id",sid);
        insert.Parameters.AddWithValue("p",player);
        insert.Parameters.AddWithValue("v",version);
        insert.Parameters.AddWithValue("exp",expires);
        await insert.ExecuteNonQueryAsync(ct);
        var response=AuthEndpoints.CreateResponse(tokens,player,username,display,"admin",TokenKinds.Admin,version,
            new SessionStamp(sid,"admin",0,expires));
        await ActionLog.WriteAsync(conn,player,"admin.enter",AdminAudit.Context(http),tx:tx,ct:ct);
        await tx.CommitAsync(ct);
        return BrowserSession.Start(http,response,sid,portal.Csrf(sid));
    }

    // Both proof paths hold the player's slot. Count only failed proofs, never page loads or redirects.
    private static async Task<IResult?> Limit(NpgsqlTransaction tx,Guid player,CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            select count(*) >= 5 from action_log
            where player_id=@p and action in ('admin.mfa.failed','admin.reauth.failed') and at > now()-interval '1 minute'
            """,tx.Connection,tx);
        cmd.Parameters.AddWithValue("p",player);
        return await cmd.ExecuteScalarAsync(ct) is true
            ? ApiProblem.Create(429,"OTP_LIMIT","Vui lòng chờ một phút rồi thử lại từ website.") : null;
    }

    private static async Task<IResult> Failed(HttpContext http,NpgsqlConnection conn,NpgsqlTransaction tx,Guid player,CancellationToken ct)
    {
        http.Items[typeof(AdminAudit)]=true;
        await ActionLog.WriteAsync(conn,player,"admin.mfa.failed",AdminAudit.Context(http),tx:tx,ct:ct);
        await tx.CommitAsync(ct);
        return ApiProblem.Create(403,"OTP_INVALID","Mã không đúng, đã hết hạn hoặc đã dùng.");
    }

    private static async Task<IResult> Verify(HttpContext http,ClaimsPrincipal user,ProofRequest body,AdminPortal portal,NpgsqlDataSource db,CancellationToken ct)
    {
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx,user,ct) is {} failure) return failure;
        if (await Limit(tx,user.PlayerId(),ct) is {} throttled) return throttled;
        if (portal.AdminOnly)
        {
            await using var read=new NpgsqlCommand("select password_hash from players where id=@id and role='admin' and not player_locked(is_suspended,suspended_until)",conn,tx);
            read.Parameters.AddWithValue("id",user.PlayerId());
            if (body.Proof is not { Length: >=1 and <=128 } || await read.ExecuteScalarAsync(ct) is not string hash ||
                http.RequestServices.GetRequiredService<IPasswordHasher<PlayerAccount>>()
                    .VerifyHashedPassword(new PlayerAccount(),hash,body.Proof)==PasswordVerificationResult.Failed)
            {
                http.Items[typeof(AdminAudit)]=true;
                await ActionLog.WriteAsync(conn,user.PlayerId(),"admin.reauth.failed",AdminAudit.Context(http),tx:tx,ct:ct);
                await tx.CommitAsync(ct);
                return ApiProblem.Create(403,"REAUTH_REQUIRED","Không thể xác nhận mật khẩu.");
            }
            await ActionLog.WriteAsync(conn,user.PlayerId(),"admin.reauth.ok",AdminAudit.Context(http),tx:tx,ct:ct);
        }
        else if (!await AdminFactor.Verify(http,portal,tx,user.PlayerId(),body.Proof??"",ct)) return await Failed(http,conn,tx,user.PlayerId(),ct);
        await using var update=new NpgsqlCommand("update auth_sessions set verified_at=clock_timestamp() where id=@id",conn,tx);
        update.Parameters.AddWithValue("id",user.Sid());
        await update.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }
}
