using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Lumi.Api.Features.Auth;

internal static partial class SessionEndpoints
{
    internal sealed record PasswordProof(string? Password);
    internal sealed record Confirmation(Guid ChallengeId);

    internal static void MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth").RequireAuthorization();
        auth.MapGet("/sessions", List);
        auth.MapPost("/sessions/{id:guid}/revoke", Revoke).RequireRateLimiting("auth");
        auth.MapPost("/logout-all", LogoutAll).RequireRateLimiting("auth");
        auth.MapPost("/logout-current", LogoutCurrent).AllowAdminToken();
        auth.MapPost("/game/start", Start).RequireRateLimiting("launcher");
        auth.MapPost("/game/confirm", Confirm).RequireRateLimiting("launcher");
        auth.MapGet("/game/status", Status);
        auth.MapPost("/game/heartbeat", Heartbeat);
        // A tab of the website reads which shared web session its cookie holds (the token stays HttpOnly)
        auth.MapGet("/web/session", (ClaimsPrincipal user) =>
            Results.Ok(new { tab = BrowserSession.WebSelector, sessionId = user.Sid(), playerId = user.PlayerId() }));
    }

    private static NpgsqlCommand Command(NpgsqlTransaction tx, string sql, Guid player)
    {
        var cmd = new NpgsqlCommand(sql, tx.Connection, tx);
        cmd.Parameters.AddWithValue("p", player);
        return cmd;
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.ASCII.GetBytes(value));

    internal static async Task<IResult> Ticket(NpgsqlDataSource db, ClaimsPrincipal user, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx, user, ct) is { } denied) return denied;
        var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var cmd = new NpgsqlCommand("""
            insert into launcher_grants (ticket_hash,source_id,expires_at)
            values (@hash,@source,clock_timestamp()+interval '60 seconds')
            """, conn, tx);
        cmd.Parameters.AddWithValue("source", user.Sid());
        cmd.Parameters.AddWithValue("hash", Hash(ticket));
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { ticket, expiresIn = 60 });
    }

    private static IResult BadTicket() => ApiProblem.Create(401, "LAUNCH_TICKET_INVALID", "Please sign in again.");

    internal static async Task<IResult> Exchange(NpgsqlDataSource db, TokenService tokens, string? ticket, CancellationToken ct)
    {
        if (ticket?.Length != 64 || !ticket.All(char.IsAsciiHexDigit)) return BadTicket();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var find = new NpgsqlCommand("""
            select s.player_id,s.token_version from launcher_grants t join auth_sessions s on s.id=t.source_id
            where t.ticket_hash=@hash and t.consumed_at is null and t.expires_at>clock_timestamp()
            """, conn);
        var hash = Hash(ticket);
        find.Parameters.AddWithValue("hash", hash);
        await using var r = await find.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return BadTicket();
        var player = r.GetGuid(0);
        var version = r.GetInt32(1);
        await r.CloseAsync();
        return await Issue(conn, tokens, player, "game", version, hash, "Launcher", ct);
    }

    internal static async Task<IResult> Issue(NpgsqlConnection conn, TokenService tokens, Guid player, string channel,
        int version, byte[]? ticketHash, string? label, CancellationToken ct, HttpContext? browser = null)
    {
        await using var tx = await conn.BeginTransactionAsync(ct);
        await using (var init = Command(tx, "insert into game_slots(player_id) values(@p) on conflict do nothing", player))
            await init.ExecuteNonQueryAsync(ct);
        await SessionAccess.LockAsync(tx, player, ct);
        object source = DBNull.Value;
        if (ticketHash != null)
        {
            await using var take = Command(tx, """
                update launcher_grants t set consumed_at=clock_timestamp() from auth_sessions s
                where t.ticket_hash=@hash and t.consumed_at is null and t.expires_at>clock_timestamp()
                and s.id=t.source_id and s.channel='launcher' and s.player_id=@p and s.token_version=@v
                and s.expires_at>clock_timestamp() and s.revoked_at is null returning s.id
                """, player);
            take.Parameters.AddWithValue("hash", ticketHash);
            take.Parameters.AddWithValue("v", version);
            if (await take.ExecuteScalarAsync(ct) is not Guid sid) return BadTicket();
            source = sid;
        }
        var kind = channel == "admin" ? TokenKinds.Admin : TokenKinds.Player;
        var expires = channel == "game" ? DateTimeOffset.UtcNow.AddMinutes(5) : tokens.Expiry(kind);
        var stamp = new SessionStamp(Guid.NewGuid(), channel, 0, expires);
        var device = string.Concat((label ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_').Take(32)).Trim();
        await using var create = Command(tx, """
            with account as (
                select id,username,display_name,role from players where id=@p and not player_locked(is_suspended,suspended_until)
                and case when @c='admin' then role='admin' and admin_token_version=@v else token_version=@v end for share
            ), added as (
                insert into auth_sessions(id,player_id,channel,device_label,token_version,source_id,expires_at)
                select @id,id,@c,@label,@v,@source,@exp from account
            ) select username,display_name,role from account
            """, player);
        create.Parameters.AddWithValue("id", stamp.Id);
        create.Parameters.AddWithValue("label", device.Length == 0 ? channel : device);
        create.Parameters.AddWithValue("v", version);
        create.Parameters.AddWithValue("c", channel);
        create.Parameters.AddWithValue("source", NpgsqlTypes.NpgsqlDbType.Uuid, source);
        create.Parameters.AddWithValue("exp", expires);
        await using var r = await create.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return ticketHash == null ? SessionAccess.Revoked() : BadTicket();
        var response = AuthEndpoints.CreateResponse(tokens, player, r.GetString(0), r.GetString(1), r.GetString(2), kind, version, stamp);
        await r.CloseAsync();
        await tx.CommitAsync(ct);
        return browser == null ? Results.Ok(response) : BrowserSession.Start(browser, response, stamp.Id, admin: channel == "admin");
    }

    private static async Task<IResult> List(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("""
            select s.id,channel,device_label,s.created_at,seen_at,expires_at,(g.session_id=s.id) is true,
                   channel='game' and seen_at<clock_timestamp()-interval '120 seconds'
            from auth_sessions s join players p on p.id=s.player_id join game_slots g using(player_id)
            where s.player_id=@p and s.revoked_at is null and s.expires_at>clock_timestamp()
            and s.token_version=case when channel='admin' then p.admin_token_version else p.token_version end
            order by s.created_at desc
            """);
        cmd.Parameters.AddWithValue("p", user.PlayerId());
        var items = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            items.Add(new
            {
                id = r.GetGuid(0),
                current = user.Sid() == r.GetGuid(0),
                channel = r.GetString(1),
                deviceLabel = r.GetString(2),
                createdAt = r.GetDateTime(3),
                lastSeenAt = r.GetDateTime(4),
                expiresAt = r.GetDateTime(5),
                activeGame = r.GetBoolean(6),
                stale = r.GetBoolean(7)
            });
        return Results.Ok(new { items });
    }

    private static async Task<IResult> LogoutCurrent(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        return await End(conn, user, user.Sid(), null, "logout", ct);
    }

    private static Task<IResult> Revoke(Guid id, PasswordProof body, ClaimsPrincipal user, NpgsqlDataSource db,
        IPasswordHasher<PlayerAccount> hasher, CancellationToken ct) => Sensitive(id, body, user, db, hasher, ct);

    private static Task<IResult> LogoutAll(PasswordProof body, ClaimsPrincipal user, NpgsqlDataSource db,
        IPasswordHasher<PlayerAccount> hasher, CancellationToken ct) => Sensitive(null, body, user, db, hasher, ct);

    private static async Task<IResult> Sensitive(Guid? id, PasswordProof proof, ClaimsPrincipal user, NpgsqlDataSource db,
        IPasswordHasher<PlayerAccount> hasher, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var read = new NpgsqlCommand("select password_hash from players where id=@p", conn);
        read.Parameters.AddWithValue("p", user.PlayerId());
        if (proof.Password is not { Length: > 0 and <= 128 } || await read.ExecuteScalarAsync(ct) is not string hash ||
            hasher.VerifyHashedPassword(new PlayerAccount(), hash, proof.Password) == PasswordVerificationResult.Failed)
            return ApiProblem.Create(403, "REAUTH_REQUIRED", "Confirm your password.");
        return await End(conn, user, id, hash, id == null ? "all" : "remote", ct);
    }

    internal static async Task<IResult> End(NpgsqlConnection conn, ClaimsPrincipal user, Guid? id, string? verifiedHash, string reason, CancellationToken ct)
    {
        var player = user.PlayerId();
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx, user, ct) is { } denied) return denied;
        if (verifiedHash != null)
        {
            await using var check = Command(tx, "select password_hash from players where id=@p for update", player);
            if (await check.ExecuteScalarAsync(ct) as string != verifiedHash) return SessionAccess.Revoked();
        }
        if (reason is "all" or "legacy")
        {
            await using var bump = Command(tx, reason == "all"
                ? "update players set token_version=token_version+1,admin_token_version=admin_token_version+1 where id=@p"
                : "update players set token_version=token_version+1 where id=@p", player);
            await bump.ExecuteNonQueryAsync(ct);
        }
        if (!await Invalidate(tx, player, id, reason, ct) && id != null)
            return ApiProblem.Create(404, ErrorCodes.NotFound, "Session unavailable.");
        await ActionLog.WriteAsync(conn, player, "session." + reason, tx: tx, ct: ct);
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    // Caller holds the player's slot. A game issued by the launcher is independent after exchange.
    internal static async Task<bool> Invalidate(NpgsqlTransaction tx, Guid player, Guid? id, string reason, CancellationToken ct)
    {
        await using var cmd = Command(tx, """
            with closed as (
                update auth_sessions set revoked_at=clock_timestamp(),reason=@why,challenge=null,challenge_until=null,expected_generation=null
                where player_id=@p and revoked_at is null and case
                    when @id is not null then id=@id or (channel='admin' and source_id=@id)
                    when @why='legacy' then channel<>'admin'
                    when @why='promoted' then channel in ('web','admin')
                    when @why='role' then channel='admin'
                    else true end returning id
            ), freed as (
                update game_slots set session_id=null where player_id=@p and session_id in (select id from closed)
            ), payment_links as (
                update payment_orders set pay_ticket_hash=null where player_id=@p
                    and @why in ('all','suspended') and pay_ticket_hash is not null
            ), cancelled as (
                update launcher_grants set consumed_at=clock_timestamp()
                where consumed_at is null and source_id in (select id from closed)
            ) select exists(select from closed)
            """, player);
        cmd.Parameters.AddWithValue("id", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)id ?? DBNull.Value);
        cmd.Parameters.AddWithValue("why", reason);
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }
}
