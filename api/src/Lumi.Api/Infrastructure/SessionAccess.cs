using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Npgsql;

namespace Lumi.Api.Infrastructure;

internal sealed record SessionPolicy(bool Enabled);
internal sealed record SessionStamp(Guid Id, string Channel, long Generation, DateTimeOffset ExpiresAt);

internal static class SessionAccess
{
    internal const string Replaced = "GAME_SESSION_REPLACED";
    internal static IResult Lost() => ApiProblem.Create(401, Replaced, "Another device has taken over this game.");
    internal static IResult Revoked() => ApiProblem.Create(401, ErrorCodes.TokenRevoked, "Sign in again.");
    internal static Guid Sid(this ClaimsPrincipal u) => Guid.Parse(u.FindFirstValue("sid")!);
    internal static long Generation(this ClaimsPrincipal u) => long.Parse(u.FindFirstValue("gen")!, System.Globalization.CultureInfo.InvariantCulture);
    internal static string? Channel(this ClaimsPrincipal u) => u.FindFirstValue("channel");

    // Every ownership change and client mutation locks the same row FIRST.
    // Re-read the session in a separate statement after waiting for concurrent commits.
    internal static async Task LockAsync(NpgsqlTransaction tx, Guid player, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("select player_id from game_slots where player_id=@p for update", tx.Connection, tx);
        cmd.Parameters.AddWithValue("p", player);
        await cmd.ExecuteScalarAsync(ct);
    }

    internal static async Task<string?> FailureAsync(NpgsqlConnection conn, ClaimsPrincipal u, CancellationToken ct, bool recordActivity = false)
    {
        if (!Guid.TryParse(u.FindFirstValue("sid"), out var id) ||
            !long.TryParse(u.FindFirstValue("gen"), out var gen) ||
            !int.TryParse(u.FindFirstValue("tv"), out var version) ||
            u.Channel() is not string channel || (channel == "admin") != u.IsAdminToken())
            return ErrorCodes.TokenRevoked;
        await using var cmd = new NpgsqlCommand("""
            select s.reason, s.revoked_at is null and s.expires_at>clock_timestamp() and not player_locked(p.is_suspended,p.suspended_until)
                and s.token_version=@v and case when s.channel='admin'
                    then p.role='admin' and p.admin_token_version=@v and (s.source_id is null or exists(
                        select 1 from auth_sessions w where w.id=s.source_id and w.player_id=p.id
                        and w.channel='web' and w.token_version=p.token_version
                        and w.revoked_at is null and w.expires_at>clock_timestamp())) else p.token_version=@v end
                and (@g=0 or (s.channel='game' and s.generation=@g and g.session_id=s.id and g.generation=@g)),
                player_locked(p.is_suspended,p.suspended_until), s.seen_at < clock_timestamp()-interval '60 seconds'
            from auth_sessions s join players p on p.id=s.player_id join game_slots g using (player_id)
            where s.player_id=@p and s.id=@id and s.channel=@c
            """, conn);
        cmd.Parameters.AddWithValue("p", u.PlayerId());
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("c", channel);
        cmd.Parameters.AddWithValue("v", version);
        cmd.Parameters.AddWithValue("g", gen);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return ErrorCodes.TokenRevoked;
        if (r.GetBoolean(2)) return ErrorCodes.AccountSuspended;
        if (!r.IsDBNull(0) && r.GetString(0) == "replaced") return Replaced;
        if (r.IsDBNull(1) || !r.GetBoolean(1)) return ErrorCodes.TokenRevoked;
        if (recordActivity && channel is not ("game" or "admin") && r.GetBoolean(3))
        {
            await r.CloseAsync();
            await using var touch = new NpgsqlCommand("""
                update auth_sessions set seen_at=clock_timestamp() where id=@id and revoked_at is null
                and seen_at<clock_timestamp()-interval '60 seconds'
                """, conn);
            touch.Parameters.AddWithValue("id", id);
            await touch.ExecuteNonQueryAsync(ct);
        }
        return null;
    }

    internal static async Task<IResult?> GuardAsync(NpgsqlTransaction tx, ClaimsPrincipal user, CancellationToken ct)
    {
        // Legacy JWTs only reach a handler when session enforcement is disabled.
        if (user.Channel() is null) return null;
        await LockAsync(tx, user.PlayerId(), ct);
        return await FailureAsync(tx.Connection!, user, ct) switch
        {
            null => null,
            Replaced => Lost(),
            _ => Revoked()
        };
    }

    // Classify matched endpoints, never a client-supplied header or raw URL.
    internal static async Task Gate(HttpContext http, RequestDelegate next)
    {
        if (http.Request.Path.StartsWithSegments("/api/v1/auth") || http.Request.Path.StartsWithSegments("/api/v1/admin"))
            http.Response.Headers.CacheControl = "private, no-store";
        var u = http.User;
        if (http.GetEndpoint() is RouteEndpoint ep && ep.Metadata.GetMetadata<IAuthorizeData>() != null)
        {
            var path = ep.RoutePattern.RawText!.TrimEnd('/');
            bool game = u.Channel() == "game", active = game && u.Generation() > 0;
            bool allowed = path switch
            {
                "/api/v1/auth/admin-transfer" => u.Channel() == "web",
                BrowserSession.BootstrapPath => u.Channel() == "web",
                "/api/v1/auth/logout-current" => true,
                "/api/v1/auth/game/status" or "/api/v1/auth/game/start" or "/api/v1/auth/game/confirm" => game,
                "/api/v1/auth/launcher/ticket" => u.Channel() == "launcher",
                "/api/v1/auth/me" => !game || active,
                "/api/v1/auth/logout" or "/api/v1/auth/logout-all" or "/api/v1/auth/sessions"
                    or "/api/v1/auth/sessions/{id:guid}/revoke" => u.Channel() is "web" or "launcher" || active,
                "/api/v1/leaderboards" or "/api/v1/leaderboards/{board}" => u.Channel() == "web" || active,
                "/api/v1/gems/me" => u.Channel() == "web" || active,
                _ when path.StartsWith("/api/v1/payments/", StringComparison.Ordinal) => u.Channel() == "web" || active,
                _ when path.StartsWith("/api/v1/admin/", StringComparison.Ordinal) => u.IsAdminToken(),
                _ => active
            };
            if (!allowed)
            {
                await ApiProblem.Create(403, "SESSION_SCOPE", "This session cannot perform that action.").ExecuteAsync(http);
                return;
            }
        }
        await next(http);
    }
}
