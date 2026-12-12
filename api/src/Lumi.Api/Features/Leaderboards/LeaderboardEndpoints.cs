using System.Collections.Concurrent;
using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Leaderboards;

/// <summary>
/// Bảng xếp hạng "mọi thời đại", gộp chung mọi loại đảo (view leaderboard_scores, migration 018).
/// GET /api/v1/leaderboards               : danh sách bảng.
/// GET /api/v1/leaderboards/{board}?limit : top (mặc định 50, tối đa 100), hạng của mình và 3 người trên, 3 người dưới.
/// Bằng điểm thì cùng hạng (rank), thứ tự hiển thị: ai đạt số điểm đó trước đứng trên.
/// </summary>
public static class LeaderboardEndpoints
{
    public sealed record Board(string Id, string Name, string ScoreLabel);

    public static readonly Board[] Boards =
    [
        new("harmony", "Harmony", "Harmony"),
        new("achievements", "Achievements", "Achievements")
    ];

    private const int Around = 3;

    public static void MapLeaderboardsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/leaderboards", () => Results.Ok(new
        {
            items = Boards.Select(b => new { id = b.Id, name = b.Name, scoreLabel = b.ScoreLabel })
        })).RequireAuthorization();
        app.MapGet("/api/v1/leaderboards/{board}", GetBoard).RequireAuthorization();
        // Bản công khai cho website (khách xem được): top 50, chỉ hạng, tên hiển thị và điểm
        app.MapGet("/api/v1/leaderboards/{board}/public", GetPublic).RequireRateLimiting("public");
    }

    public const int PublicSize = 50;

    public sealed record PublicItem(long Rank, string DisplayName, long Score);

    public sealed record PublicBoard(string Board, string Name, string ScoreLabel, long Total, IReadOnlyList<PublicItem> Items);

    /// <summary>
    /// GET /api/v1/leaderboards/{board}/public: không cần token, không trả username hay id người chơi.
    /// Người bị khóa hoặc bị admin ẩn đã bị loại trong view leaderboard_scores. Kết quả giữ trong bộ nhớ
    /// (PublicLeaderboardCache, mặc định 60 giây) để khách mở trang liên tục không truy vấn database mỗi lần.
    /// </summary>
    private static async Task<IResult> GetPublic(
        string board, PublicLeaderboardCache cache, NpgsqlDataSource db, HttpContext http, CancellationToken ct)
    {
        Board? info = Boards.FirstOrDefault(b => b.Id == board);
        if (info == null)
            return ApiProblem.Create(404, ErrorCodes.LeaderboardNotFound, $"Unknown leaderboard '{board}'.");

        var result = await cache.GetAsync(info.Id, async token =>
        {
            const string sql = """
                with ranked as (
                    select display_name, score,
                           rank() over (order by score desc) as rank,
                           row_number() over (order by score desc, reached_at, player_id) as pos
                    from leaderboard_scores
                    where board = @b
                )
                select rank, display_name, score, (select count(*) from ranked) as total
                from ranked where pos <= @n order by pos
                """;
            var items = new List<PublicItem>();
            long total = 0;
            await using var conn = await db.OpenConnectionAsync(token);
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("b", info.Id);
            cmd.Parameters.AddWithValue("n", (long)PublicSize);
            await using var reader = await cmd.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
            {
                items.Add(new PublicItem(reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2)));
                total = reader.GetInt64(3);
            }
            return new PublicBoard(info.Id, info.Name, info.ScoreLabel, total, items);
        }, ct);

        http.Response.Headers.CacheControl = "no-cache";
        return Results.Ok(result);
    }

    private sealed record Row(long Rank, long Position, Guid PlayerId, string DisplayName, long Score);

    private static async Task<IResult> GetBoard(
        string board, int? limit, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        Board? info = Boards.FirstOrDefault(b => b.Id == board);
        if (info == null)
            return ApiProblem.Create(404, ErrorCodes.LeaderboardNotFound, $"Unknown leaderboard '{board}'.");

        int size = Math.Clamp(limit ?? 50, 1, 100);
        Guid me = user.PlayerId();

        // Một truy vấn: xếp hạng cả bảng, lấy top và vùng quanh mình
        const string sql = """
            with ranked as (
                select player_id, display_name, score,
                       rank() over (order by score desc) as rank,
                       row_number() over (order by score desc, reached_at, player_id) as pos
                from leaderboard_scores
                where board = @b
            ), mine as (select pos from ranked where player_id = @me)
            select r.rank, r.pos, r.player_id, r.display_name, r.score, (select count(*) from ranked) as total
            from ranked r
            where r.pos <= @n
               or r.pos between (select pos from mine) - @a and (select pos from mine) + @a
            order by r.pos
            """;

        var rows = new List<Row>();
        long total = 0;
        await using (var conn = await db.OpenConnectionAsync(ct))
        await using (var cmd = new NpgsqlCommand(sql, conn))
        {
            cmd.Parameters.AddWithValue("b", info.Id);
            cmd.Parameters.AddWithValue("me", me);
            cmd.Parameters.AddWithValue("n", (long)size);
            cmd.Parameters.AddWithValue("a", (long)Around);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                rows.Add(new Row(reader.GetInt64(0), reader.GetInt64(1), reader.GetGuid(2), reader.GetString(3), reader.GetInt64(4)));
                total = reader.GetInt64(5);
            }
        }

        object Item(Row r) => new
        {
            rank = r.Rank,
            playerId = r.PlayerId.ToString(),
            displayName = r.DisplayName,
            score = r.Score,
            isMe = r.PlayerId == me
        };

        Row? mine = rows.FirstOrDefault(r => r.PlayerId == me);
        return Results.Ok(new
        {
            board = info.Id,
            name = info.Name,
            scoreLabel = info.ScoreLabel,
            total,
            items = rows.Where(r => r.Position <= size).Select(Item).ToList(),
            // Mình chưa có điểm (chưa có save, Harmony 0, chưa nhận thành tựu) thì me = null, around rỗng
            me = mine == null ? null : Item(mine),
            around = mine == null
                ? new List<object>()
                : rows.Where(r => Math.Abs(r.Position - mine.Position) <= Around).Select(Item).ToList()
        });
    }
}

/// <summary>
/// Giữ bảng xếp hạng công khai trong bộ nhớ theo từng bảng. Thời gian giữ: Leaderboards:PublicCacheSeconds
/// (mặc định 60; test đặt 0 để thấy ngay thay đổi).
/// </summary>
public sealed class PublicLeaderboardCache(IConfiguration configuration)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, LeaderboardEndpoints.PublicBoard Board)> _boards = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public int Seconds { get; } = Math.Max(0, configuration.GetValue("Leaderboards:PublicCacheSeconds", 60));

    public async Task<LeaderboardEndpoints.PublicBoard> GetAsync(
        string board, Func<CancellationToken, Task<LeaderboardEndpoints.PublicBoard>> load, CancellationToken ct)
    {
        if (Fresh(board, out var cached)) return cached;

        // Một request nạp lại, các request cùng lúc chờ rồi dùng chung kết quả
        await _lock.WaitAsync(ct);
        try
        {
            if (Fresh(board, out cached)) return cached;
            var loaded = await load(ct);
            _boards[board] = (DateTimeOffset.UtcNow, loaded);
            return loaded;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Serialize with in-flight loads so a stale read cannot repopulate the cache after commit.
    public async Task InvalidateAsync()
    {
        await _lock.WaitAsync();
        try { _boards.Clear(); }
        finally { _lock.Release(); }
    }

    private bool Fresh(string board, out LeaderboardEndpoints.PublicBoard value)
    {
        if (Seconds > 0 && _boards.TryGetValue(board, out var entry) && DateTimeOffset.UtcNow - entry.At < TimeSpan.FromSeconds(Seconds))
        {
            value = entry.Board;
            return true;
        }
        value = null!;
        return false;
    }
}
