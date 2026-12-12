using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Auth;

internal static partial class SessionEndpoints
{
    private enum GameAction { Start, Confirm, Status, Heartbeat }

    private static Task<IResult> Start(ClaimsPrincipal user, NpgsqlDataSource db, TokenService tokens, CancellationToken ct)
        => Game(user, db, tokens, GameAction.Start, null, ct);
    private static Task<IResult> Status(ClaimsPrincipal user, NpgsqlDataSource db, TokenService tokens, CancellationToken ct)
        => Game(user, db, tokens, GameAction.Status, null, ct);
    private static Task<IResult> Heartbeat(ClaimsPrincipal user, NpgsqlDataSource db, TokenService tokens, CancellationToken ct)
        => Game(user, db, tokens, GameAction.Heartbeat, null, ct);
    private static Task<IResult> Confirm(Confirmation body, ClaimsPrincipal user, NpgsqlDataSource db, TokenService tokens, CancellationToken ct)
        => Game(user, db, tokens, GameAction.Confirm, body.ChallengeId, ct);

    private static IResult Stale() => ApiProblem.Create(409, "GAME_CONFIRM_STALE", "Request a new confirmation.");

    private static async Task<IResult> Game(ClaimsPrincipal user, NpgsqlDataSource db, TokenService tokens,
        GameAction action, Guid? challenge, CancellationToken ct)
    {
        var player = user.PlayerId();
        var sid = user.Sid();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx, user, ct) is { } denied) return denied;
        await using var state = Command(tx, """
            select g.generation,g.session_id,
                coalesce(a.revoked_at is null and a.expires_at>clock_timestamp() and a.token_version=p.token_version
                    and a.generation=g.generation and a.channel='game',false),
                coalesce(b.challenge=@challenge and b.challenge_until>clock_timestamp() and b.expected_generation=g.generation,false),
                a.device_label,a.seen_at<clock_timestamp()-interval '120 seconds',sv.updated_at,
                p.username,p.display_name,p.role,p.token_version,b.expires_at,b.generation
            from game_slots g join players p on p.id=g.player_id
            join auth_sessions b on b.id=@sid and b.player_id=g.player_id
            left join auth_sessions a on a.id=g.session_id
            left join saves sv on sv.player_id=g.player_id
            where g.player_id=@p
            """, player);
        state.Parameters.AddWithValue("sid", sid);
        state.Parameters.AddWithValue("challenge", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)challenge ?? DBNull.Value);
        await using var r = await state.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return SessionAccess.Revoked();
        long generation = r.GetInt64(0);
        Guid? owner = r.IsDBNull(1) ? null : r.GetGuid(1);
        bool occupied = r.GetBoolean(2), confirmed = r.GetBoolean(3);
        var device = r.IsDBNull(4) ? null : r.GetString(4);
        bool stale = !r.IsDBNull(5) && r.GetBoolean(5);
        DateTime? lastSyncAt = r.IsDBNull(6) ? null : r.GetDateTime(6);
        var username = r.GetString(7);
        var displayName = r.GetString(8);
        var role = r.GetString(9);
        int version = r.GetInt32(10);
        var expires = r.GetFieldValue<DateTimeOffset>(11);
        long ownGeneration = r.GetInt64(12);
        await r.CloseAsync();

        bool mine = occupied && owner == sid && ownGeneration == generation;
        if (!mine && ownGeneration != 0) return SessionAccess.Lost();
        if (action == GameAction.Confirm && (!confirmed || !occupied || mine)) return Stale();
        if (!mine && action == GameAction.Status) return Results.Ok(new { state = "pending" });
        if (!mine && action == GameAction.Heartbeat) return SessionAccess.Lost();
        if (!mine && occupied && action == GameAction.Start)
        {
            var challengeId = Guid.NewGuid();
            await using var ask = Command(tx, """
                update auth_sessions set challenge=@challenge,expected_generation=@gen,
                    challenge_until=least(expires_at,clock_timestamp()+interval '60 seconds')
                where id=@sid and player_id=@p returning challenge_until
                """, player);
            ask.Parameters.AddWithValue("sid", sid);
            ask.Parameters.AddWithValue("challenge", challengeId);
            ask.Parameters.AddWithValue("gen", generation);
            var expiresAt = await ask.ExecuteScalarAsync(ct);
            await tx.CommitAsync(ct);
            return ApiProblem.Create(409, "GAME_SESSION_ACTIVE", "Confirm switching devices.",
                new { challengeId, expiresAt, deviceLabel = device, lastSyncAt, stale });
        }
        if (!mine)
        {
            if (owner != null) await Invalidate(tx, player, owner, occupied ? "replaced" : "expired", ct);
            generation++;
            expires = tokens.Expiry(TokenKinds.Player);
            await using var move = Command(tx, """
                update game_slots set session_id=@sid,generation=@gen where player_id=@p;
                update auth_sessions set generation=@gen,expires_at=@exp,challenge=null,challenge_until=null,
                    expected_generation=null,seen_at=clock_timestamp() where player_id=@p and id=@sid
                """, player);
            move.Parameters.AddWithValue("sid", sid);
            move.Parameters.AddWithValue("gen", generation);
            move.Parameters.AddWithValue("exp", expires);
            await move.ExecuteNonQueryAsync(ct);
            await ActionLog.WriteAsync(conn, player, occupied ? "session.transfer" : "session.start", new { generation }, tx, ct);
        }
        else if (action == GameAction.Heartbeat)
        {
            await using var beat = Command(tx, "update auth_sessions set seen_at=clock_timestamp() where player_id=@p and id=@sid", player);
            beat.Parameters.AddWithValue("sid", sid);
            await beat.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
        if (action == GameAction.Heartbeat) return Results.Ok(new { state = "active", generation, heartbeatSeconds = 30 });
        // A lost confirmation response is recoverable using the same pending JWT via GET status.
        var auth = AuthEndpoints.CreateResponse(tokens, player, username, displayName, role, TokenKinds.Player, version,
            new SessionStamp(sid, "game", generation, expires));
        return Results.Ok(new
        {
            state = "active",
            generation,
            heartbeatSeconds = 30,
            auth.PlayerId,
            auth.Username,
            auth.DisplayName,
            auth.AccessToken,
            auth.ExpiresAt
        });
    }
}
