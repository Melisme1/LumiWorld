using System.Security.Claims;
using System.Text.Json;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Settlements;

/// <summary>
/// Làng (thẻ công trình Settlement) trên đảo: mỗi ô làng là một placement có cardID trong CardIds.
/// Client dựng lại hình làng từ tọa độ và thứ tự đặt; server chỉ kiểm tra dữ liệu hợp lệ
/// và tính cụm, cấp làng giống SettlementClusterCalculator phía client.
/// </summary>
public static class SettlementEndpoints
{
    /// <summary>cardID của các thẻ làng (Assets/Data/Cards, isSettlementCard). Thêm thẻ làng mới thì thêm vào đây và view 011.</summary>
    public static readonly HashSet<string> CardIds = new(StringComparer.Ordinal) { "Medieval_Village" };

    // 6 hướng lân cận trên tọa độ trục (q, r), giống HexCoordinates.Directions
    private static readonly (int Q, int R)[] Directions = [(1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1)];

    public static void MapSettlementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/settlements/me", GetMine).RequireAuthorization();
    }

    /// <summary>
    /// Kiểm tra các ô làng trong placements: q, r nguyên, nằm trên một ô đất có trong tiles, mỗi ô tối đa một làng.
    /// Trả null khi hợp lệ, ngược lại là câu báo lỗi. Không có placements hoặc không có làng thì hợp lệ.
    /// </summary>
    public static string? Validate(JsonElement world)
    {
        if (!world.TryGetProperty("placements", out var placements) || placements.ValueKind != JsonValueKind.Array)
            return null;

        HashSet<(int, int)>? tileHexes = null;
        if (world.TryGetProperty("tiles", out var tiles) && tiles.ValueKind == JsonValueKind.Array)
        {
            tileHexes = new HashSet<(int, int)>();
            foreach (var tile in tiles.EnumerateArray())
                if (TryGetHex(tile, out var hex)) tileHexes.Add(hex);
        }

        var seen = new HashSet<(int, int)>();
        foreach (var placement in placements.EnumerateArray())
        {
            if (!IsSettlement(placement)) continue;

            if (!TryGetHex(placement, out var hex))
                return "Every settlement needs integer q and r.";
            if (tileHexes != null && !tileHexes.Contains(hex))
                return $"Settlement at ({hex.Item1}, {hex.Item2}) is not on a land tile.";
            if (!seen.Add(hex))
                return $"Two settlements are on the same tile ({hex.Item1}, {hex.Item2}).";
        }
        return null;
    }

    /// <summary>Làng trong save của chính người chơi (view settlement_tiles, migration 011), gom cụm và tính cấp.</summary>
    private static async Task<IResult> GetMine(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        var tiles = new List<(int Q, int R)>();
        await using (var conn = await db.OpenConnectionAsync(ct))
        await using (var cmd = new NpgsqlCommand("select q, r from settlement_tiles where player_id = @p order by q, r", conn))
        {
            cmd.Parameters.AddWithValue("p", user.PlayerId());
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                tiles.Add((reader.GetInt32(0), reader.GetInt32(1)));
        }

        var clusters = FindClusters(tiles)
            .Select(cluster => new
            {
                size = cluster.Count,
                tier = Tier(cluster),
                tiles = cluster.Select(h => new { q = h.Q, r = h.R }).ToList()
            })
            .OrderByDescending(c => c.size)
            .ToList();

        return Results.Ok(new
        {
            settlementTiles = tiles.Count,
            settlements = clusters.Count,
            largest = clusters.Count > 0 ? clusters[0].size : 0,
            clusters
        });
    }

    /// <summary>Các cụm ô làng liền nhau (BFS theo 6 hướng), giống SettlementClusterCalculator.FindConnectedCluster.</summary>
    public static List<List<(int Q, int R)>> FindClusters(IEnumerable<(int Q, int R)> hexes)
    {
        var remaining = new HashSet<(int Q, int R)>(hexes);
        var result = new List<List<(int Q, int R)>>();
        while (remaining.Count > 0)
        {
            var start = remaining.First();
            remaining.Remove(start);
            var cluster = new List<(int Q, int R)>();
            var queue = new Queue<(int Q, int R)>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                cluster.Add(current);
                foreach (var (dq, dr) in Directions)
                {
                    var next = (current.Q + dq, current.R + dr);
                    if (remaining.Remove(next)) queue.Enqueue(next);
                }
            }
            result.Add(cluster);
        }
        return result;
    }

    /// <summary>Cấp làng theo SettlementClusterCalculator.DetermineTier: 1 ô Hamlet, 2-4 Town, 5+ dải dài TradingAvenue, còn lại GrandCity.</summary>
    public static string Tier(List<(int Q, int R)> cluster)
    {
        if (cluster.Count <= 1) return "Hamlet";
        if (cluster.Count < 5) return "Town";

        var set = new HashSet<(int Q, int R)>(cluster);
        int maxDegree = cluster.Max(h => Directions.Count(d => set.Contains((h.Q + d.Q, h.R + d.R))));
        return maxDegree <= 2 ? "TradingAvenue" : "GrandCity";
    }

    private static bool IsSettlement(JsonElement placement) =>
        placement.ValueKind == JsonValueKind.Object
        && placement.TryGetProperty("cardID", out var id)
        && id.ValueKind == JsonValueKind.String
        && CardIds.Contains(id.GetString()!);

    private static bool TryGetHex(JsonElement element, out (int, int) hex)
    {
        hex = default;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("q", out var q) || !q.TryGetInt32(out int qi)
            || !element.TryGetProperty("r", out var r) || !r.TryGetInt32(out int ri))
            return false;
        hex = (qi, ri);
        return true;
    }
}
