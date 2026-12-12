using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Features.Auth;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Lumi.Api.Features.Admin;

internal static class AdminPlayerSessions
{
    internal sealed record RevokeRequest(string? Scope, Guid? SessionId, string? Version,
        string? Password, string? Reason) : IAdminInput;
    private sealed record Device(Guid Id, string Channel, string DeviceLabel, DateTime CreatedAt,
        DateTime LastSeenAt, bool ActiveGame, bool Stale);
    private sealed record Snapshot(string Username, string Version, List<Device> Items);

    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/sessions", List);
        group.MapPost("/{id:guid}/sessions/revoke", Revoke).RequireRateLimiting("auth");
    }

    private static IResult Unavailable() => ApiProblem.Create(404,ErrorCodes.NotFound,"Player unavailable.");

    // Called with actor and target locked. Heartbeat timestamps are not a change of scope.
    private static async Task<Snapshot?> Read(NpgsqlTransaction tx,Guid id,CancellationToken ct)
    {
        await using var player = new NpgsqlCommand(
            "select username,xmin::text from players where id=@p and role='player'",tx.Connection,tx);
        player.Parameters.AddWithValue("p",id);
        await using var row = await player.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct)) return null;
        string name = row.GetString(0);
        var identity = new StringBuilder().Append(id).Append(':').Append(row.GetString(1));
        await row.CloseAsync();
        await using var cmd = new NpgsqlCommand("""
            select s.id,s.channel,s.device_label,s.created_at,s.seen_at,(g.session_id=s.id) is true,
                   s.channel='game' and s.seen_at<clock_timestamp()-interval '120 seconds',s.generation
            from auth_sessions s join players p on p.id=s.player_id join game_slots g using(player_id)
            where s.player_id=@p and s.channel in ('web','game','launcher') and not player_locked(p.is_suspended,p.suspended_until)
              and s.revoked_at is null and s.expires_at>clock_timestamp() and s.token_version=p.token_version
            order by s.created_at desc,s.id
            """,tx.Connection,tx);
        cmd.Parameters.AddWithValue("p",id);
        var items = new List<Device>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            items.Add(new(r.GetGuid(0),r.GetString(1),r.GetString(2),r.GetDateTime(3),
                r.GetDateTime(4),r.GetBoolean(5),r.GetBoolean(6)));
            identity.Append('|').Append(r.GetGuid(0)).Append(':').Append(r.GetInt64(7));
        }
        return new Snapshot(name,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.ToString()))),items);
    }

    private static async Task<IResult> List(Guid id,HttpContext http,NpgsqlDataSource db,CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var op = new AdminChange(http,tx,"admin.sessions.view",id,"Player support");
        if (await op.Guard(ct,false) is { } denied) return denied;
        var current = await Read(tx,id,ct);
        if (current == null) return Unavailable();
        await op.Complete(null,new { count=current.Items.Count },ct);
        return Results.Ok(current);
    }

    private static async Task<IResult> Revoke(Guid id, RevokeRequest body,HttpContext http,NpgsqlDataSource db,
        IPasswordHasher<PlayerAccount> hasher,CancellationToken ct)
    {
        bool all = body.Scope == "all";
        if ((!all && body.Scope != "one") || all == body.SessionId.HasValue)
            return ApiProblem.Create(400,"INVALID_SCOPE","Select one session or all sessions.");
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var proof = new NpgsqlCommand("select password_hash from players where id=@p",conn);
        proof.Parameters.AddWithValue("p",http.User.PlayerId());
        if (body.Password is not {Length: >0 and <=128} || await proof.ExecuteScalarAsync(ct) is not string hash ||
            hasher.VerifyHashedPassword(new PlayerAccount(),hash,body.Password)==PasswordVerificationResult.Failed)
            return ApiProblem.Create(403,"REAUTH_REQUIRED","Confirm your administrator password.");

        await using var tx = await conn.BeginTransactionAsync(ct);
        var op = new AdminChange(http,tx,all ? "admin.sessions.revoke_all" : "admin.sessions.revoke",id,body.Reason);
        if (await op.Guard(ct) is { } denied) return denied;
        proof.Transaction = tx;
        if (await proof.ExecuteScalarAsync(ct) as string != hash) return SessionAccess.Revoked();
        var current = await Read(tx,id,ct);
        if (current == null) return Unavailable();
        if (op.CheckVersion(body.Version,current.Version) is { } stale) return stale;
        var targets = current.Items.Where(x=>all || x.Id==body.SessionId).Select(x=>x.Id).ToArray();
        if (targets.Length==0) return AdminChange.Conflict();
        if (all)
        {
            await using var bump = new NpgsqlCommand("update players set token_version=token_version+1 where id=@p",conn,tx);
            bump.Parameters.AddWithValue("p",id);
            await bump.ExecuteNonQueryAsync(ct);
        }
        if (!await SessionEndpoints.Invalidate(tx,id,body.SessionId,all ? "all" : "remote",ct))
            return AdminChange.Conflict();
        await op.Complete(new {count=current.Items.Count},new {count=current.Items.Count-targets.Length,scope=body.Scope, channel=all ? null : current.Items.Single(x=>x.Id==body.SessionId).Channel},ct);
        return Results.Ok(new {revoked=targets,requestId=http.TraceIdentifier});
    }
}
