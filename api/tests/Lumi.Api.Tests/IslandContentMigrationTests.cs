using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>
/// Migration 029/030 and the island rules: new island and hybrid cards have base values (admin can edit them,
/// they can be traded and listed), /config publishes those base values, and each disaster may only target a
/// tile of its own island.
/// </summary>
[Collection("api")]
public sealed class IslandContentMigrationTests(LumiApiFactory factory)
{
    private static string Migration029() =>
        File.ReadAllText(Path.Combine(LumiApiFactory.MigrationsDir, "029_new_creature_cards.sql"));

    /// <summary>(card id, base value) from 029, e.g. ("card.creature_lotelle", 50).</summary>
    private static Dictionary<string, int> Cards029() =>
        Regex.Matches(Migration029(), @"\('market\.baseValue\.(card\.creature_[a-z]+)',\s*'(\d+)'\)")
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));

    [Fact]
    public void All_39_new_cards_are_editable_in_admin()
    {
        var cards = Cards029();
        Assert.Equal(39, cards.Count);
        var ruleType = typeof(Program).Assembly.GetType("Lumi.Api.Features.Admin.SettingRule", throwOnError: true)!;
        var allowed = (System.Collections.IDictionary)ruleType
            .GetField("Allowed", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var missing = cards.Keys.Where(id => !allowed.Contains("market.baseValue." + id)).ToArray();
        Assert.True(missing.Length == 0, "Not editable in admin: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task Config_lists_every_card_base_value_sorted_and_the_island_disasters()
    {
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var config = await (await player.GetAsync("/api/v1/config")).JsonAsync();

        var values = config.GetProperty("marketCardBaseValues").EnumerateArray()
            .Select(v => (id: v.GetProperty("id").GetString()!, value: v.GetProperty("baseValue").GetInt32())).ToList();
        Assert.Equal(values.Select(v => v.id).OrderBy(i => i, StringComparer.Ordinal), values.Select(v => v.id));
        Assert.All(values, v => Assert.StartsWith("card.", v.id));
        foreach (var (id, value) in Cards029())
            Assert.Contains((id, value), values);
        Assert.Contains(("card.creature_fox", 50), values);
        Assert.DoesNotContain(values, v => v.id == "wood" || v.id.StartsWith("resource.", StringComparison.Ordinal));

        var kinds = config.GetProperty("obstacleAllowedKinds").EnumerateArray().Select(k => k.GetString()).ToArray();
        Assert.Equal(new[] { "RainSquall", "Drought", "ForestFire", "DampMist", "Cyclone", "MonsoonTempest",
            "Sandstorm", "Heatwave", "VolcanicEruption", "FrostGale", "Blizzard", "Hailstorm" }, kinds);
    }

    [Fact]
    public async Task New_island_card_can_be_offered_in_a_trade()
    {
        var a = await factory.CreateClient().RegisterAsync();
        var b = await factory.CreateClient().RegisterAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trades")
        {
            Content = JsonContent.Create(new { toPlayerId = b.PlayerId, offerCardId = "card.creature_sparkrunner", offerCount = 1,
                requestCardId = "card.creature_smilofrost", requestCount = 1 })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Created, (await factory.As(a).SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Legend_hybrid_lists_inside_its_own_price_range()
    {
        // Legend base value 250, factors 0.5..3: 125..750 Coins for one card.
        var seller = factory.As(await factory.CreateClient().RegisterAsync());
        async Task<HttpStatusCode> List(int price)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/market/listings")
            {
                Content = JsonContent.Create(new { resourceId = "card.creature_prismagale", amount = 1, priceCoins = price })
            };
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            return (await seller.SendAsync(request)).StatusCode;
        }
        Assert.Equal(HttpStatusCode.BadRequest, await List(50));
        Assert.Equal(HttpStatusCode.Created, await List(250));
    }

    // ---- Disasters per island -------------------------------------------------------------------------

    private static readonly (string Island, int Q, int R)[] IslandTiles =
        [("starter", 0, 0), ("wet", 45, 0), ("desert", 90, 0), ("frost", 135, 0)];

    private static readonly Dictionary<string, string[]> FitsOn = new()
    {
        ["RainSquall"] = ["starter"], ["Drought"] = ["starter"], ["ForestFire"] = ["starter"],
        ["DampMist"] = ["wet"], ["Cyclone"] = ["wet"], ["MonsoonTempest"] = ["wet"],
        ["Sandstorm"] = ["desert"], ["Heatwave"] = ["desert"], ["VolcanicEruption"] = ["desert"],
        ["FrostGale"] = ["frost"], ["Blizzard"] = ["frost"], ["Hailstorm"] = ["frost"],
    };

    private async Task<ApiHelpers.Auth> OwnerWithTilesOnEveryIslandAsync()
    {
        var owner = await factory.CreateClient().RegisterAsync();
        await using (var age = factory.Services.GetRequiredService<NpgsqlDataSource>()
            .CreateCommand("update players set created_at = now() - interval '10 days' where id = @p"))
        {
            age.Parameters.AddWithValue("p", Guid.Parse(owner.PlayerId));
            await age.ExecuteNonQueryAsync();
        }
        var snapshot = new
        {
            version = 1,
            score = 10,
            tiles = IslandTiles.Select(t => new { q = t.Q, r = t.R, model = "Tile_Bloomfield_Lush" })
                .Append(new { q = 91, r = 0, model = "Tile_Bloomfield_Lush" }),
            placements = new[] { new { cardID = "Leafwood", q = 0, r = 0, clusterId = 1 } }
        };
        Assert.Equal(HttpStatusCode.OK, (await factory.As(owner).PutAsJsonAsync("/api/v1/worlds/me", snapshot)).StatusCode);
        return owner;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string target, string kind, int q, int r, string key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/worlds/{target}/obstacles")
        {
            Content = JsonContent.Create(new { kind, q, r })
        };
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private async Task<long> CountAsync(string sql, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        cmd.Parameters.AddWithValue("p", Guid.Parse(playerId));
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Disaster_for_another_island_is_refused_without_writing_anything()
    {
        var owner = await OwnerWithTilesOnEveryIslandAsync();
        var sender = await factory.CreateClient().RegisterAsync();
        foreach (var (kind, islands) in FitsOn)
            foreach (var (island, q, r) in IslandTiles.Where(t => !islands.Contains(t.Island)))
            {
                var refused = await SendAsync(factory.As(sender), owner.PlayerId, kind, q, r, Guid.NewGuid().ToString("N"));
                Assert.True(refused.StatusCode == HttpStatusCode.BadRequest, $"{kind} on {island} must be refused");
                Assert.Equal("OBSTACLE_KIND_NOT_ALLOWED", await refused.CodeAsync());
            }
        Assert.Equal(0, await CountAsync("select count(*) from inbox_items where player_id = @p and kind = 'Obstacle'", owner.PlayerId));
        Assert.Equal(0, await CountAsync("select count(*) from action_log where player_id = @p and action = 'obstacle.sent'", sender.PlayerId));
    }

    [Fact]
    public async Task Volcano_on_the_desert_crater_tile_is_refused_without_writing_anything()
    {
        var owner = await OwnerWithTilesOnEveryIslandAsync();
        var sender = await factory.CreateClient().RegisterAsync();
        var refused = await SendAsync(factory.As(sender), owner.PlayerId, "VolcanicEruption", 90, 0, Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal("OBSTACLE_KIND_NOT_ALLOWED", await refused.CodeAsync());
        Assert.Equal(0, await CountAsync("select count(*) from inbox_items where player_id = @p and kind = 'Obstacle'", owner.PlayerId));
        Assert.Equal(0, await CountAsync("select count(*) from action_log where player_id = @p and action = 'obstacle.sent'", sender.PlayerId));

        // Other desert disasters may still target the crater tile.
        var sandstorm = await SendAsync(factory.As(sender), owner.PlayerId, "Sandstorm", 90, 0, Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Created, sandstorm.StatusCode);
    }

    [Theory]
    [InlineData("ForestFire", 0, 0)]
    [InlineData("RainSquall", 0, 0)]
    [InlineData("Drought", 0, 0)]
    [InlineData("Cyclone", 45, 0)]
    [InlineData("DampMist", 45, 0)]
    [InlineData("MonsoonTempest", 45, 0)]
    [InlineData("Sandstorm", 90, 0)]
    [InlineData("VolcanicEruption", 91, 0)]
    [InlineData("Blizzard", 135, 0)]
    [InlineData("Hailstorm", 135, 0)]
    public async Task Disaster_for_its_own_island_is_delivered_and_replays(string kind, int q, int r)
    {
        var owner = await OwnerWithTilesOnEveryIslandAsync();
        var sender = factory.As(await factory.CreateClient().RegisterAsync());
        string key = Guid.NewGuid().ToString("N");
        var first = await SendAsync(sender, owner.PlayerId, kind, q, r, key);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        string body = await first.Content.ReadAsStringAsync();

        // Same Idempotency-Key: the stored result, no second obstacle.
        var again = await SendAsync(sender, owner.PlayerId, kind, q, r, key);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        // The stored body comes back from jsonb (key order may differ): compare the obstacle it names.
        var replayed = JsonDocument.Parse(await again.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(JsonDocument.Parse(body).RootElement.GetProperty("obstacleId").GetString(), replayed.GetProperty("obstacleId").GetString());
        Assert.Equal(1, await CountAsync("select count(*) from inbox_items where player_id = @p and kind = 'Obstacle'", owner.PlayerId));
        Assert.Equal(kind, JsonDocument.Parse(body).RootElement.GetProperty("kind").GetString());
    }

    [Theory]
    [InlineData(0, 0, "starter")]
    [InlineData(22, 0, "starter")]
    [InlineData(23, 0, "wet")]
    [InlineData(45, -20, "wet")]
    [InlineData(90, 30, "desert")]
    [InlineData(200, 0, "frost")]
    [InlineData(-50, 10, "starter")]
    public void Island_is_the_nearest_centre_in_hex_steps(int q, int r, string island)
    {
        var endpoints = typeof(Program).Assembly.GetType("Lumi.Api.Features.Obstacles.ObstacleEndpoints", throwOnError: true)!;
        var islandOf = endpoints.GetMethod("IslandOf", BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.Equal(island, islandOf.Invoke(null, [q, r]));
    }
    // ---- Migration 031: the first two islands' disasters -------------------------------------------------

    private const string Twelve = "RainSquall,Drought,ForestFire,DampMist,Cyclone,MonsoonTempest,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm";

    [Theory]
    [InlineData("ForestFire,Cyclone,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm", Twelve)]
    [InlineData("ForestFire,Cyclone", Twelve)]
    [InlineData("Cyclone,ForestFire", "Cyclone,ForestFire")]
    [InlineData("Sandstorm,Heatwave", "Sandstorm,Heatwave")]
    [InlineData(Twelve, Twelve)]
    public void Migration_031_adds_the_new_kinds_only_to_a_default_list_and_runs_twice(string before, string after)
    {
        string sql = File.ReadAllText(Path.Combine(LumiApiFactory.MigrationsDir, "031_island12_obstacle_kinds.sql"));
        using var conn = new NpgsqlConnection(LumiApiFactory.OwnerConnectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        string Read() { using var c = new NpgsqlCommand("select value from game_config where key='obstacle.allowedKinds'", conn, tx); return (string)c.ExecuteScalar()!; }
        string old = Read();
        using (var set = new NpgsqlCommand("update game_config set value=@v where key='obstacle.allowedKinds'", conn, tx))
        { set.Parameters.AddWithValue("v", before); set.ExecuteNonQuery(); }
        for (int i = 0; i < 2; i++)
        {
            using var run = new NpgsqlCommand(sql, conn, tx);
            run.ExecuteNonQuery();
            Assert.Equal(after, Read());
        }
        tx.Rollback();
        Assert.Equal(Twelve, old);
        Assert.True(Lumi.Api.Tests.IslandKindRules.Valid(after));
    }
}

internal static class IslandKindRules
{
    /// <summary>Every name in the list is one the admin page accepts.</summary>
    internal static bool Valid(string list)
    {
        var rules = typeof(Program).Assembly.GetType("Lumi.Api.Features.Admin.SettingRule", throwOnError: true)!;
        return (bool)rules.GetMethod("IsObstacleKindList", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [list])!;
    }
}