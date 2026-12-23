using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

[Collection("api")]
public sealed class WorldRegionsTests(LumiApiFactory factory)
{
    private const string Worlds = "/api/v1/worlds";

    private static object Snapshot(object? highestIslandId, int score = 1) => new
    {
        version = 1, highestIslandId, score,
        tiles = new[] { new { q = 0, r = 0 } }, placements = Array.Empty<object>()
    };

    private static async Task<JsonElement> Get(HttpClient client, string path) =>
        await (await client.GetAsync(Worlds + path)).EnsureSuccessStatusCode().JsonAsync();

    private async Task Update(string sql, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        cmd.Parameters.AddWithValue("p", Guid.Parse(playerId));
        Assert.Equal(1, await cmd.ExecuteNonQueryAsync());
    }

    [Fact]
    public async Task Regions_require_authentication_and_reject_invalid_filters_and_snapshots()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Worlds + "/regions")).StatusCode);
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        Assert.Equal("BAD_REQUEST", await (await client.GetAsync(Worlds + "?region=missing")).CodeAsync());
        foreach (object invalid in new object[] { "all", "unknown", 42 })
        {
            var result = await client.PutAsJsonAsync(Worlds + "/me", Snapshot(invalid));
            Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
            Assert.Equal("SNAPSHOT_INVALID", await result.CodeAsync());
        }
    }

    [Fact]
    public async Task Counts_include_all_visible_players_even_when_pins_or_pages_are_limited()
    {
        var viewer = factory.As(await factory.CreateClient().RegisterAsync());
        int before = (await Get(viewer, "?region=ALL")).GetProperty("totalCount").GetInt32();
        var owners = new List<ApiHelpers.Auth>();
        for (int i = 0; i < 10; i++)
        {
            var owner = await factory.CreateClient().RegisterAsync();
            owners.Add(owner);
            var published = await (await factory.As(owner).PutAsJsonAsync(Worlds + "/me",
                Snapshot(" WET ", Math.Min(i, 7)))).EnsureSuccessStatusCode().JsonAsync();
            Assert.Equal("wet", published.GetProperty("highestIslandId").GetString());
            await Update("update world_snapshots set updated_at='2026-01-01 00:00:00Z' where player_id=@p", owner.PlayerId);
        }
        await Update("update players set is_suspended=true where id=@p", owners[9].PlayerId);
        var ordered = owners.Take(9).Select((a, i) => (a.PlayerId, Score: Math.Min(i, 7)))
            .OrderByDescending(a => a.Score).ThenBy(a => a.PlayerId, StringComparer.Ordinal).Select(a => a.PlayerId).ToArray();
        foreach (var (query, limit) in new[] { ("", 6), ("?perRegion=0", 1), ("?perRegion=99", 8) })
        {
            var summary = await Get(viewer, "/regions" + query);
            Assert.Equal(before + 9, summary.GetProperty("totalShared").GetInt32());
            var regions = summary.GetProperty("regions").EnumerateArray().ToList();
            Assert.Equal(before + 9, regions.Sum(r => r.GetProperty("count").GetInt32()));
            var wet = regions.Single(r => r.GetProperty("regionId").GetString() == "wet");
            Assert.Equal(9, wet.GetProperty("count").GetInt32());
            var pins = wet.GetProperty("topPlayers").EnumerateArray().ToList();
            Assert.Equal(ordered.Take(limit), pins.Select(p => p.GetProperty("playerId").GetString()));
            Assert.All(pins, pin => Assert.Equal("wet", pin.GetProperty("highestIslandId").GetString()));
        }

        foreach (int page in new[] { 1, 2, 3, int.MaxValue })
        {
            var gallery = await Get(viewer, $"?region=%20Wet%20&sort=score&page={page}&pageSize=5");
            Assert.Equal(9, gallery.GetProperty("totalCount").GetInt32());
            Assert.Equal(page == 1, gallery.GetProperty("hasMore").GetBoolean());
            var expected = page > 2 ? Array.Empty<string>() : ordered.Skip((page - 1) * 5).Take(5);
            var items = gallery.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal(expected, items.Select(i => i.GetProperty("playerId").GetString()));
            Assert.All(items, item => Assert.Equal("wet", item.GetProperty("highestIslandId").GetString()));
        }
        Assert.Equal(before + 9, (await Get(viewer, "")).GetProperty("totalCount").GetInt32());
        foreach (var owner in owners.Take(9))
            (await factory.As(owner).DeleteAsync(Worlds + "/me")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Legacy_share_moves_on_save_and_stays_private_after_remove()
    {
        var owner = await factory.CreateClient().RegisterAsync();
        var client = factory.As(owner);
        var visitor = factory.As(await factory.CreateClient().RegisterAsync());
        var share = await (await client.PutAsJsonAsync(Worlds + "/me", Snapshot(null))).EnsureSuccessStatusCode().JsonAsync();
        int x = share.GetProperty("x").GetInt32(), y = share.GetProperty("y").GetInt32();
        Assert.Equal("starter", share.GetProperty("highestIslandId").GetString());
        await Update("update world_snapshots set data=data-'highestIslandId' where player_id=@p", owner.PlayerId);
        var route = "/" + owner.PlayerId;
        Assert.Equal("starter", (await Get(visitor, route)).GetProperty("highestIslandId").GetString());
        int starter = (await Get(visitor, "?region=starter")).GetProperty("totalCount").GetInt32();

        async Task<string?> Save(int baseRevision, string? islandRegion)
        {
            var response = await client.PutAsJsonAsync("/api/v1/saves/me", new
            {
                baseRevision, islandRegion, islandScore = 80,
                world = new { version = 1, tiles = new[] { new { q = 0, r = 0 } }, placements = Array.Empty<object>() },
                economy = new { coins = 120 }
            });
            return (await response.EnsureSuccessStatusCode().JsonAsync()).GetProperty("sharing").GetString();
        }

        Assert.Equal("updated", await Save(0, " Desert "));
        Assert.Equal("unchanged", await Save(1, null));
        Assert.Equal("unchanged", await Save(2, "unknown"));
        Assert.Equal(starter - 1, (await Get(visitor, "?region=starter")).GetProperty("totalCount").GetInt32());
        var one = await Get(visitor, route);
        Assert.Equal("desert", one.GetProperty("highestIslandId").GetString());
        Assert.Equal("desert", one.GetProperty("snapshot").GetProperty("highestIslandId").GetString());
        foreach (var (path, field) in new[] {
            ($"/map?x={x}&y={y}&w=1&h=1", "islands"), ($"/search?q={x}:{y}", "items"),
            ($"/search?q={owner.Username}", "items"), ("?region=desert", "items")
        })
        {
            var pin = Assert.Single((await Get(visitor, path)).GetProperty(field).EnumerateArray());
            Assert.Equal(owner.PlayerId, pin.GetProperty("playerId").GetString());
            Assert.Equal("desert", pin.GetProperty("highestIslandId").GetString());
            Assert.Equal(x, pin.GetProperty("x").GetInt32());
            Assert.Equal(y, pin.GetProperty("y").GetInt32());
        }
        (await client.DeleteAsync(Worlds + "/me")).EnsureSuccessStatusCode();
        Assert.Equal("private", await Save(3, "desert"));
        Assert.Equal(0, (await Get(visitor, "?region=desert")).GetProperty("totalCount").GetInt32());
        Assert.DoesNotContain((await Get(visitor, "/regions")).GetProperty("regions").EnumerateArray(),
            r => r.GetProperty("regionId").GetString() == "desert");
    }

    [Fact]
    public async Task Frost_island_saves_shares_and_groups_as_its_own_region()
    {
        // The game's IslandCatalog sends "frost" for its fourth island (centre q 135).
        var viewer = factory.As(await factory.CreateClient().RegisterAsync());
        var owner = await factory.CreateClient().RegisterAsync();
        var published = await (await factory.As(owner).PutAsJsonAsync(Worlds + "/me", Snapshot(" Frost ", 5)))
            .EnsureSuccessStatusCode().JsonAsync();
        Assert.Equal("frost", published.GetProperty("highestIslandId").GetString());
        var one = await Get(viewer, "/" + owner.PlayerId);
        Assert.Equal("frost", one.GetProperty("highestIslandId").GetString());
        Assert.Contains((await Get(viewer, "?region=frost")).GetProperty("items").EnumerateArray(),
            pin => pin.GetProperty("playerId").GetString() == owner.PlayerId);
        Assert.DoesNotContain((await Get(viewer, "?region=starter&pageSize=100")).GetProperty("items").EnumerateArray(),
            pin => pin.GetProperty("playerId").GetString() == owner.PlayerId);
        Assert.Contains((await Get(viewer, "/regions")).GetProperty("regions").EnumerateArray(),
            r => r.GetProperty("regionId").GetString() == "frost");

        // Sharing through the save keeps the frost region instead of falling back to starter.
        var sharer = await factory.CreateClient().RegisterAsync();
        var client = factory.As(sharer);
        (await client.PutAsJsonAsync(Worlds + "/me", Snapshot("starter"))).EnsureSuccessStatusCode();
        var save = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision = 0, islandRegion = "frost", islandScore = 30,
            world = new { version = 1, tiles = new[] { new { q = 135, r = 0 } }, placements = Array.Empty<object>() },
            economy = new { coins = 10 }
        });
        Assert.Equal("updated", (await save.EnsureSuccessStatusCode().JsonAsync()).GetProperty("sharing").GetString());
        Assert.Equal("frost", (await Get(viewer, "/" + sharer.PlayerId)).GetProperty("highestIslandId").GetString());
    }
    [Fact]
    public async Task Refreshed_snapshot_keeps_biomes_ids_levels_and_frozen_ruins_but_not_production()
    {
        var viewer = factory.As(await factory.CreateClient().RegisterAsync());
        var owner = await factory.CreateClient().RegisterAsync();
        var client = factory.As(owner);
        (await client.PutAsJsonAsync(Worlds + "/me", Snapshot("frost"))).EnsureSuccessStatusCode();
        string longId = new('x', 65);
        var save = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision = 0, islandRegion = "frost", islandScore = 40,
            world = new
            {
                version = 1,
                tiles = new[] { new { q = 135, r = 0 }, new { q = 136, r = 0 } },
                placements = new[] { new { cardID = "Leafwood", q = 135, r = 0, clusterId = 1, placementId = "p-1", buildingLevel = 3 } },
                habitats = new object[]
                {
                    new { confirmedFormation = true, habitatId = "h-1", islandId = "wet", natureCardId = "Leafwood", affinity = 2, island = 2,
                        memberIds = new object[] { "p-1", "", longId, 7 }, slots = new[] { new { tier = 1, index = 0, resourceId = "wood" } },
                        secret = "private" },
                    new { habitatId = "h-2", memberIds = "not-an-array" },
                    "not-an-object"
                },
                disasters = new { tiles = new object[] { new { q = 136, r = 0, isFrozenRuins = true }, new { q = 135, r = 0, isBurned = true } } }
            },
            economy = new { coins = 10 }
        });
        Assert.Equal("updated", (await save.EnsureSuccessStatusCode().JsonAsync()).GetProperty("sharing").GetString());

        var snapshot = (await Get(viewer, "/" + owner.PlayerId)).GetProperty("snapshot");
        var placement = Assert.Single(snapshot.GetProperty("placements").EnumerateArray());
        Assert.Equal("p-1", placement.GetProperty("placementId").GetString());
        Assert.Equal(3, placement.GetProperty("buildingLevel").GetInt32());
        var habitats = snapshot.GetProperty("habitats").EnumerateArray().ToArray();
        Assert.Equal(2, habitats.Length);
        Assert.Equal(new[] { "p-1" }, habitats[0].GetProperty("memberIds").EnumerateArray().Select(m => m.GetString()).ToArray());
        Assert.Equal("wet", habitats[0].GetProperty("islandId").GetString());
        Assert.Equal(2, habitats[0].GetProperty("affinity").GetInt32());
        Assert.True(habitats[0].GetProperty("confirmedFormation").GetBoolean());
        Assert.False(habitats[0].TryGetProperty("slots", out _));
        Assert.False(habitats[0].TryGetProperty("secret", out _));
        Assert.Empty(habitats[1].GetProperty("memberIds").EnumerateArray());
        var ruins = Assert.Single(snapshot.GetProperty("frozenRuins").EnumerateArray());
        Assert.Equal((136, 0), (ruins.GetProperty("q").GetInt32(), ruins.GetProperty("r").GetInt32()));
        Assert.Single(snapshot.GetProperty("burned").EnumerateArray());
        Assert.DoesNotContain("economy", snapshot.GetRawText());
        Assert.DoesNotContain("resourceId", snapshot.GetRawText());
    }
}