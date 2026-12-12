using System.Security.Claims;
using Lumi.Api.Features.Leaderboards;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

public sealed record LeaderboardVisibilityRequest(bool? Hidden, string? Reason, string? Version) : IAdminInput;

/// <summary>
/// Admin xem bảng xếp hạng và ẩn / hiện người chơi (players.hide_from_leaderboard, migration 018).
/// GET  /api/v1/admin/leaderboards/{board}?limit : bảng như người chơi thấy (kèm username), cùng danh sách người đang bị ẩn.
/// POST /api/v1/admin/players/{id}/leaderboard { hidden } : ẩn hoặc hiện lại, ghi action_log.
/// Người bị ẩn vẫn chơi bình thường, chỉ không có tên trên bảng. Tài khoản bị khóa tự bị ẩn (không cần cờ này).
/// </summary>
public static class AdminLeaderboardEndpoints
{
    public static void MapAdminLeaderboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/admin/leaderboards/{board}", GetBoard).RequireAdmin();
        app.MapPost("/api/v1/admin/players/{id:guid}/leaderboard", SetVisibility).RequireAdmin();
    }

    private static async Task<IResult> GetBoard(
        string board, int? limit, string? search, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;
        if (!LeaderboardEndpoints.Boards.Any(b => b.Id == board))
            return ApiProblem.Create(404, ErrorCodes.LeaderboardNotFound, $"Unknown leaderboard '{board}'.");

        int size = Math.Clamp(limit ?? 100, 1, 500);
        await using var conn = await db.OpenConnectionAsync(ct);

        var items = new List<object>();
        await using (var cmd = new NpgsqlCommand("""
            select rank() over (order by l.score desc), l.player_id, p.username, l.display_name, l.score, l.reached_at,
                   (select count(*) from leaderboard_scores where board = @b), p.xmin::text
            from leaderboard_scores l
            join players p on p.id = l.player_id
            where l.board = @b
            order by l.score desc, l.reached_at, l.player_id
            limit @n
            """, conn))
        {
            cmd.Parameters.AddWithValue("b", board);
            cmd.Parameters.AddWithValue("n", size);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            long total = 0;
            while (await reader.ReadAsync(ct))
            {
                items.Add(new
                {
                    version = reader.GetString(7),
                    rank = reader.GetInt64(0),
                    playerId = reader.GetGuid(1).ToString(),
                    username = reader.GetString(2),
                    displayName = reader.GetString(3),
                    score = reader.GetInt64(4),
                    reachedAt = reader.GetFieldValue<DateTimeOffset>(5)
                });
                total = reader.GetInt64(6);
            }

            await reader.CloseAsync();
            if (search?.Length>64) return ApiProblem.Create(400,ErrorCodes.BadRequest,"Từ khóa quá dài.");
            var hidden = await HiddenAsync(conn, board, search?.Trim() ?? "", ct);
            return Results.Ok(new { board, total, items, hidden });
        }
    }

    /// <summary>Người chơi đang bị admin ẩn, kèm điểm họ đáng lẽ có trên bảng này.</summary>
    private static async Task<List<object>> HiddenAsync(NpgsqlConnection conn, string board, string search, CancellationToken ct)
    {
        string score = board == "harmony"
            ? "coalesce((select s.harmony from saves s where s.player_id = p.id), 0)"
            : "(select count(*) from gem_ledger g where g.player_id = p.id and g.reason = 'achievement')";
        await using var cmd = new NpgsqlCommand(
            $"select p.id, p.username, coalesce(nullif(p.display_name, ''), p.username), {score}, player_locked(p.is_suspended,p.suspended_until), p.xmin::text " +
            "from players p where p.hide_from_leaderboard and (@q='' or strpos(lower(p.username),lower(@q))>0 " +
            "or strpos(lower(p.display_name),lower(@q))>0 or p.id::text=lower(@q)) order by p.username_normalized", conn);
        cmd.Parameters.AddWithValue("q",search);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<object>();
        while (await reader.ReadAsync(ct))
            list.Add(new
            {
                playerId = reader.GetGuid(0).ToString(),
                username = reader.GetString(1),
                displayName = reader.GetString(2),
                score = reader.GetInt64(3),
                version = reader.GetString(5),
                isSuspended = reader.GetBoolean(4)
            });
        return list;
    }

    private static async Task<IResult> SetVisibility(
        Guid id, LeaderboardVisibilityRequest? body, HttpContext http, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;
        if (body?.Hidden is not bool hidden)
            return ApiProblem.Create(400, ErrorCodes.BadRequest, "Send { \"hidden\": true } or { \"hidden\": false }.");

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var change = new AdminChange(http,tx,hidden ? "admin.leaderboard_hide" : "admin.leaderboard_show",id,body.Reason);
        if (await change.Guard(ct) is { } deniedWrite) return deniedWrite;
        await using var read = new NpgsqlCommand(
            "select username,hide_from_leaderboard,xmin::text from players where id=@p",conn,tx);
        read.Parameters.AddWithValue("p",id);
        await using var r = await read.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return ApiProblem.Create(404,ErrorCodes.NotFound,"Player not found.");
        var username = r.GetString(0);
        var before = r.GetBoolean(1);
        var version = r.GetString(2);
        await r.CloseAsync();
        if (change.CheckVersion(body.Version,version) is { } stale) return stale;
        await using var cmd = new NpgsqlCommand(
            "update players set hide_from_leaderboard=@h where id=@p returning xmin::text",conn,tx);
        cmd.Parameters.AddWithValue("p",id);
        cmd.Parameters.AddWithValue("h",hidden);
        string next = (string)(await cmd.ExecuteScalarAsync(ct))!;
        await change.Complete(new {hidden=before,version},new {hidden,version=next},ct);
        await http.RequestServices.GetRequiredService<PublicLeaderboardCache>().InvalidateAsync();
        return Results.Ok(new {playerId=id,username,hidden,version=next,requestId=http.TraceIdentifier});
    }
}
