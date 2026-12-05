using System.Net;
using System.Net.Http.Json;
using Lumi.Api.Features.Settlements;

namespace Lumi.Api.Tests;

/// <summary>Làng (thẻ Medieval_Village) trong save: server kiểm tra vị trí, gom cụm và tính cấp giống client.</summary>
[Collection("api")]
public sealed class SettlementTests(LumiApiFactory factory)
{
    private const string Village = "Medieval_Village";

    private static object[] Tiles(int count) =>
        Enumerable.Range(0, count).Select(i => (object)new { q = i, r = 0, model = "Tile_Leafwood_Lush" }).ToArray();

    private static object Save(object[] tiles, object[] placements) => new
    {
        baseRevision = 0,
        world = new { version = 1, tiles, placements },
        economy = new { version = 1, coins = 0 }
    };

    [Fact]
    public async Task Server_reads_settlements_and_their_tier_from_the_save()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());

        // Cụm 2 ô liền nhau (Town) và một ô lẻ (Hamlet)
        var put = await client.PutAsJsonAsync("/api/v1/saves/me", Save(Tiles(6),
        [
            new { cardID = "Leafwood", q = 0, r = 0 },
            new { cardID = Village, q = 0, r = 0, clusterId = 7 },
            new { cardID = Village, q = 1, r = 0, clusterId = 7 },
            new { cardID = Village, q = 4, r = 0, clusterId = 8 },
        ]));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var result = await (await client.GetAsync("/api/v1/settlements/me")).JsonAsync();
        Assert.Equal(3, result.GetProperty("settlementTiles").GetInt32());
        Assert.Equal(2, result.GetProperty("settlements").GetInt32());
        Assert.Equal(2, result.GetProperty("largest").GetInt32());
        var clusters = result.GetProperty("clusters").EnumerateArray().ToList();
        Assert.Equal("Town", clusters[0].GetProperty("tier").GetString());
        Assert.Equal("Hamlet", clusters[1].GetProperty("tier").GetString());
    }

    [Fact]
    public async Task Settlement_off_the_island_or_doubled_is_rejected()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());

        var off = await client.PutAsJsonAsync("/api/v1/saves/me", Save(Tiles(3), [new { cardID = Village, q = 9, r = 9 }]));
        Assert.Equal("SAVE_INVALID", await off.CodeAsync());

        var doubled = await client.PutAsJsonAsync("/api/v1/saves/me", Save(Tiles(3),
            [new { cardID = Village, q = 1, r = 0 }, new { cardID = Village, q = 1, r = 0 }]));
        Assert.Equal("SAVE_INVALID", await doubled.CodeAsync());

        var share = await client.PutAsJsonAsync("/api/v1/worlds/me", new
        {
            version = 1,
            score = 0,
            tiles = Tiles(3),
            placements = new[] { new { cardID = Village, q = 5, r = 5 } }
        });
        Assert.Equal("SNAPSHOT_INVALID", await share.CodeAsync());
    }

    [Fact]
    public void Tier_follows_the_client_rules()
    {
        Assert.Equal("Hamlet", SettlementEndpoints.Tier([(0, 0)]));
        Assert.Equal("Town", SettlementEndpoints.Tier([(0, 0), (1, 0), (2, 0), (3, 0)]));
        // 5 ô thẳng hàng: mỗi ô có tối đa 2 hàng xóm -> dải phố dài
        Assert.Equal("TradingAvenue", SettlementEndpoints.Tier([(0, 0), (1, 0), (2, 0), (3, 0), (4, 0)]));
        // 5 ô tụ lại quanh (0, 0) -> đại đô thị
        Assert.Equal("GrandCity", SettlementEndpoints.Tier([(0, 0), (1, 0), (1, -1), (0, -1), (-1, 0)]));

        var clusters = SettlementEndpoints.FindClusters([(0, 0), (1, 0), (5, 5)]);
        Assert.Equal(2, clusters.Count);
    }
}
