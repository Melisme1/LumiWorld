using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

/// <summary>
/// Công cụ admin (giai đoạn 5): xem và đổi game_config mà không cần build lại client,
/// xem số liệu cho dashboard, và bảng xếp hạng theo điểm world.
/// Quyền admin đọc từ bảng players mỗi lần gọi, nên hạ quyền có hiệu lực ngay (không đợi token hết hạn).
/// Tạo admin: update players set role = 'admin' where username = '...'.
/// </summary>
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin").RequireAdmin();

        AdminDashboard.Map(group);
        AdminCommerce.Map(group);
        AdminSettings.Map(group);
        AdminNotices.Map(group);
        group.MapGet("/releases/status", ReleaseStatus.Read);
        group.MapGet("/stats", Stats);
    }

    public static void MapLeaderboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/leaderboard", Leaderboard).RequireAuthorization();
    }

    /// <summary>
    /// Kiểm tra admin dùng chung: AdminOnlyFilter gọi hàm này cho mọi route /api/v1/admin/*;
    /// các handler admin vẫn gọi lại ở đầu hàm như lớp bảo vệ thứ hai.
    /// </summary>
    internal static async Task<IResult?> RequireAdminAsync(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select role from players where id = @p and not player_locked(is_suspended,suspended_until)", conn);
        cmd.Parameters.AddWithValue("p", user.PlayerId());

        string? role = (string?)await cmd.ExecuteScalarAsync(ct);
        return role == "admin"
            ? null
            : ApiProblem.Create(403, ErrorCodes.Forbidden, "Only admins can do this.");
    }

    private static async Task<IResult> Stats(int? days, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await RequireAdminAsync(user, db, ct) is { } denied) return denied;

        int window = Math.Clamp(days ?? 7, 1, 90);
        await using var conn = await db.OpenConnectionAsync(ct);

        long totalPlayers, activePlayers, newPlayers, worlds;
        await using (var cmd = new NpgsqlCommand(
            "select count(*), " +
            "count(*) filter (where last_login_at >= now() - make_interval(days => @d)), " +
            "count(*) filter (where created_at >= now() - make_interval(days => @d)) " +
            "from players", conn))
        {
            cmd.Parameters.AddWithValue("d", window);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            totalPlayers = reader.GetInt64(0);
            activePlayers = reader.GetInt64(1);
            newPlayers = reader.GetInt64(2);
        }

        await using (var cmd = new NpgsqlCommand("select count(*) from world_snapshots", conn))
            worlds = (long)(await cmd.ExecuteScalarAsync(ct))!;

        long sales, coinsTraded, activeListings;
        await using (var cmd = new NpgsqlCommand(
            "select count(*) filter (where status = 'Sold' and sold_at >= now() - make_interval(days => @d)), " +
            "coalesce(sum(price_coins) filter (where status = 'Sold' and sold_at >= now() - make_interval(days => @d)), 0), " +
            "count(*) filter (where status = 'Active' and expires_at > now()) " +
            "from listings", conn))
        {
            cmd.Parameters.AddWithValue("d", window);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            sales = reader.GetInt64(0);
            coinsTraded = Convert.ToInt64(reader.GetValue(1));
            activeListings = reader.GetInt64(2);
        }

        // Số lần mỗi hành động xảy ra trong khoảng ngày; hành động chưa có (thăm, obstacle) vẫn hiện số 0
        var counts = new Dictionary<string, long>();
        await using (var cmd = new NpgsqlCommand(
            "select action, count(*) from action_log where at >= now() - make_interval(days => @d) group by action", conn))
        {
            cmd.Parameters.AddWithValue("d", window);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                counts[reader.GetString(0)] = reader.GetInt64(1);
        }

        long Count(string action) => counts.TryGetValue(action, out long n) ? n : 0;

        return Results.Ok(new
        {
            days = window,
            players = new { total = totalPlayers, active = activePlayers, @new = newPlayers },
            worldsPublished = worlds,
            market = new { sales, coinsTraded, activeListings, listed = Count("market.list"), cancelled = Count("market.cancel") },
            visits = Count("world.visit"),
            obstacles = Count("obstacle.sent"),
            actions = counts.Select(pair => new { action = pair.Key, count = pair.Value }).OrderBy(a => a.action).ToList()
        });
    }

    /// <summary>Bảng xếp hạng world theo điểm. Người bị khóa hoặc bị admin ẩn (hide_from_leaderboard) không hiện.</summary>
    private static async Task<IResult> Leaderboard(int? limit, NpgsqlDataSource db, CancellationToken ct)
    {
        int size = Math.Clamp(limit ?? 10, 1, 50);

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select w.player_id, p.display_name, w.score from world_snapshots w " +
            "join players p on p.id = w.player_id where not player_locked(p.is_suspended,p.suspended_until) and not p.hide_from_leaderboard " +
            "order by w.score desc, w.updated_at limit @n", conn);
        cmd.Parameters.AddWithValue("n", size);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var items = new List<object>();
        int rank = 0;
        while (await reader.ReadAsync(ct))
        {
            rank++;
            items.Add(new { rank, playerId = reader.GetGuid(0).ToString(), displayName = reader.GetString(1), score = reader.GetInt32(2) });
        }

        return Results.Ok(new { items });
    }
}
