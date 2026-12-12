using System.Security.Claims;
using Lumi.Api.Features.Leaderboards;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

public sealed record LeaderboardVisibilityRequest(bool? Hidden);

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
        string board, int? limit, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;
        if (!LeaderboardEndpoints.Boards.Any(b => b.Id == board))
            return ApiProblem.Create(404, ErrorCodes.LeaderboardNotFound, $"Unknown leaderboard '{board}'.");

        int size = Math.Clamp(limit ?? 100, 1, 500);
        await using var conn = await db.OpenConnectionAsync(ct);

        var items = new List<object>();
        await using (var cmd = new NpgsqlCommand("""
            select rank() over (order by l.score desc), l.player_id, p.username, l.display_name, l.score, l.reached_at,
                   (select count(*) from leaderboard_scores where board = @b)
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
            var hidden = await HiddenAsync(conn, board, ct);
            return Results.Ok(new { board, total, items, hidden });
        }
    }

    /// <summary>Người chơi đang bị admin ẩn, kèm điểm họ đáng lẽ có trên bảng này.</summary>
    private static async Task<List<object>> HiddenAsync(NpgsqlConnection conn, string board, CancellationToken ct)
    {
        string score = board == "harmony"
            ? "coalesce((select s.harmony from saves s where s.player_id = p.id), 0)"
            : "(select count(*) from gem_ledger g where g.player_id = p.id and g.reason = 'achievement')";
        await using var cmd = new NpgsqlCommand(
            $"select p.id, p.username, coalesce(nullif(p.display_name, ''), p.username), {score}, p.is_suspended " +
            "from players p where p.hide_from_leaderboard order by p.username_normalized", conn);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<object>();
        while (await reader.ReadAsync(ct))
            list.Add(new
            {
                playerId = reader.GetGuid(0).ToString(),
                username = reader.GetString(1),
                displayName = reader.GetString(2),
                score = reader.GetInt64(3),
                isSuspended = reader.GetBoolean(4)
            });
        return list;
    }

    private static async Task<IResult> SetVisibility(
        Guid id, LeaderboardVisibilityRequest? body, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;
        if (body?.Hidden is not bool hidden)
            return ApiProblem.Create(400, ErrorCodes.BadRequest, "Send { \"hidden\": true } or { \"hidden\": false }.");

        Guid adminId = user.PlayerId();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        string? username;
        await using (var cmd = new NpgsqlCommand(
            "update players set hide_from_leaderboard = @h where id = @p returning username", conn, tx))
        {
            cmd.Parameters.AddWithValue("h", hidden);
            cmd.Parameters.AddWithValue("p", id);
            username = (string?)await cmd.ExecuteScalarAsync(ct);
        }
        if (username == null)
            return ApiProblem.Create(404, ErrorCodes.NotFound, "This player does not exist.");

        await ActionLog.WriteAsync(conn, adminId, hidden ? "admin.leaderboard_hide" : "admin.leaderboard_show",
            new { playerId = id, username }, tx, ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { playerId = id.ToString(), username, hidden });
    }
}
