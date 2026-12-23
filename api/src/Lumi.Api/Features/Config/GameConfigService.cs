using System.Globalization;
using Npgsql;

namespace Lumi.Api.Features.Config;

/// <summary>
/// Tham số game client cần biết. Tên trường camelCase khớp JsonUtility phía client.
/// Giá trị mặc định dùng khi bảng game_config thiếu key.
/// </summary>
public sealed record GameConfig
{
    public int MarketFeePercent { get; init; } = 5;
    public int MarketMaxActiveListings { get; init; } = 5;
    public int MarketListingHours { get; init; } = 72;
    public double MarketMinPriceFactor { get; init; } = 0.5;
    public double MarketMaxPriceFactor { get; init; } = 3;
    public int MarketMaxCardsPerListing { get; init; } = 10;
    public int MarketMaxActiveCardListings { get; init; } = 3;
    public int TradeOfferHours { get; init; } = 72;
    public int TradeMaxPendingOutgoing { get; init; } = 5;
    public int TradeMaxCardsPerSide { get; init; } = 10;
    public int PaymentOrderMinutes { get; init; } = 15;
    public int PaymentMaxPendingOrders { get; init; } = 5;
    public string[] ObstacleAllowedKinds { get; init; } = ["ForestFire", "Cyclone"];
    public int ObstacleFeeCoins { get; init; } = 20;
    public int ObstacleDailyLimit { get; init; } = 3;
    public int ObstacleMaxPendingPerWorld { get; init; } = 2;
    public int ObstacleNewPlayerProtectionHours { get; init; } = 72;
    public int SyncInboxSeconds { get; init; } = 60;
    public int SaveUploadSeconds { get; init; } = 300;
    public int WorldMaxTiles { get; init; } = 500;
    /// <summary>Market base value of every creature card (market.baseValue.card.*), sorted by id. Older games ignore it.</summary>
    public MarketCardBaseValue[] MarketCardBaseValues { get; init; } = [];
}

/// <summary>One card base value: id is "card.creature_x", as the game names market items.</summary>
public sealed record MarketCardBaseValue(string Id, int BaseValue);

/// <summary>
/// Đọc game_config. Giữ trong bộ nhớ 30 giây để mỗi request không phải đọc bảng;
/// admin đổi tham số thì sau tối đa 30 giây là có hiệu lực.
/// </summary>
public sealed class GameConfigService(NpgsqlDataSource db)
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private volatile GameConfig? _cached;
    private readonly object _publish = new();
    private int _generation;
    private IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>();
    private DateTimeOffset _loadedAt;

    /// <summary>Bỏ cache để lần đọc kế tiếp lấy giá trị mới (dùng sau khi admin đổi tham số).</summary>
    public void Invalidate()
    {
        lock (_publish)
        {
            _generation++;
            _cached = null;
        }
    }

    public async Task<GameConfig> GetAsync(CancellationToken ct = default)
    {
        if (_cached is { } snapshot && DateTimeOffset.UtcNow - _loadedAt < CacheFor)
            return snapshot;

        await _lock.WaitAsync(ct);
        try
        {
            if (_cached is { } current && DateTimeOffset.UtcNow - _loadedAt < CacheFor)
                return current;
            var generation = Volatile.Read(ref _generation);

            var values = new Dictionary<string, string>();
            await using (var conn = await db.OpenConnectionAsync(ct))
            await using (var cmd = new NpgsqlCommand("select key, value from game_config", conn))
            await using (var reader = await cmd.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                    values[reader.GetString(0)] = reader.GetString(1);
            }

            var defaults = new GameConfig();
            _values = values;
            var loaded = new GameConfig
            {
                MarketFeePercent = Int(values, "market.feePercent", defaults.MarketFeePercent),
                MarketMaxActiveListings = Int(values, "market.maxActiveListings", defaults.MarketMaxActiveListings),
                MarketListingHours = Int(values, "market.listingHours", defaults.MarketListingHours),
                MarketMinPriceFactor = Double(values, "market.minPriceFactor", defaults.MarketMinPriceFactor),
                MarketMaxPriceFactor = Double(values, "market.maxPriceFactor", defaults.MarketMaxPriceFactor),
                MarketMaxCardsPerListing = Int(values, "market.maxCardsPerListing", defaults.MarketMaxCardsPerListing),
                MarketMaxActiveCardListings = Int(values, "market.maxActiveCardListings", defaults.MarketMaxActiveCardListings),
                TradeOfferHours = Int(values, "trade.offerHours", defaults.TradeOfferHours),
                TradeMaxPendingOutgoing = Int(values, "trade.maxPendingOutgoing", defaults.TradeMaxPendingOutgoing),
                TradeMaxCardsPerSide = Int(values, "trade.maxCardsPerSide", defaults.TradeMaxCardsPerSide),
                PaymentOrderMinutes = Int(values, "payment.orderMinutes", defaults.PaymentOrderMinutes),
                PaymentMaxPendingOrders = Int(values, "payment.maxPendingOrders", defaults.PaymentMaxPendingOrders),
                ObstacleAllowedKinds = values.TryGetValue("obstacle.allowedKinds", out var kinds)
                    ? kinds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    : defaults.ObstacleAllowedKinds,
                ObstacleFeeCoins = Int(values, "obstacle.feeCoins", defaults.ObstacleFeeCoins),
                ObstacleDailyLimit = Int(values, "obstacle.dailyLimit", defaults.ObstacleDailyLimit),
                ObstacleMaxPendingPerWorld = Int(values, "obstacle.maxPendingPerWorld", defaults.ObstacleMaxPendingPerWorld),
                ObstacleNewPlayerProtectionHours = Int(values, "obstacle.newPlayerProtectionHours", defaults.ObstacleNewPlayerProtectionHours),
                SyncInboxSeconds = Int(values, "sync.inboxSeconds", defaults.SyncInboxSeconds),
                SaveUploadSeconds = Int(values, "save.uploadSeconds", defaults.SaveUploadSeconds),
                WorldMaxTiles = Int(values, "world.maxTiles", defaults.WorldMaxTiles),
                MarketCardBaseValues = CardBaseValues(values)
            };
            _loadedAt = DateTimeOffset.UtcNow;
            // A read started before an admin commit must not repopulate the cache afterwards.
            lock (_publish)
            {
                if (generation == _generation) _cached = loaded;
            }
            return loaded;
        }
        finally
        {
            _lock.Release();
        }
    }

    private const string CardBaseValuePrefix = "market.baseValue.card.";

    private static MarketCardBaseValue[] CardBaseValues(Dictionary<string, string> values) =>
        values.Where(kv => kv.Key.StartsWith(CardBaseValuePrefix, StringComparison.Ordinal))
            .Select(kv => (id: kv.Key["market.baseValue.".Length..],
                ok: int.TryParse(kv.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int v), v))
            .Where(x => x.ok)
            .OrderBy(x => x.id, StringComparer.Ordinal)
            .Select(x => new MarketCardBaseValue(x.id, x.v))
            .ToArray();

    /// <summary>
    /// Toàn bộ cặp key/value của game_config (cùng cache 30 giây với GetAsync), cho các khóa không nằm trong
    /// GameConfig như site.download.* của trang Tải game.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string>> GetValuesAsync(CancellationToken ct = default)
    {
        await GetAsync(ct);
        return _values;
    }

    /// <summary>
    /// Giá trị trong lần đọc gần nhất (không chạm DB), cho chỗ không await được như header của file tĩnh.
    /// Middleware SitePages.UseSiteConfigWarmup đã gọi GetValuesAsync trước đó nên giá trị không quá 30 giây.
    /// </summary>
    public string? CachedValue(string key) => _values.TryGetValue(key, out var v) ? v : null;

    private static int Int(Dictionary<string, string> values, string key, int fallback) =>
        values.TryGetValue(key, out var raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v
            : fallback;

    private static double Double(Dictionary<string, string> values, string key, double fallback) =>
        values.TryGetValue(key, out var raw) && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v
            : fallback;
}

public static class ConfigEndpoints
{
    public static void MapConfigEndpoints(this IEndpointRouteBuilder app)
    {
        // Không cần đăng nhập: client đọc được cả trước khi vào game
        app.MapGet("/api/v1/config", async (GameConfigService config, CancellationToken ct) =>
            Results.Ok(await config.GetAsync(ct)));
    }
}
