using System.Net;
using System.Net.Http.Json;

namespace Lumi.Api.Tests;

[Collection("api")]
public sealed class SaveTests(LumiApiFactory factory)
{
    private static object Body(long baseRevision, int coins) => new
    {
        baseRevision,
        world = new { version = 1, tiles = new[] { new { q = 0, r = 0, model = "Tile_Leafwood_Lush" } } },
        economy = new { version = 1, coins }
    };

    [Fact]
    public async Task One_save_per_player_with_revision_check()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var client = factory.As(player);

        var empty = await client.GetAsync("/api/v1/saves/me");
        Assert.Equal(HttpStatusCode.NotFound, empty.StatusCode);
        Assert.Equal("SAVE_NOT_FOUND", await empty.CodeAsync());

        var first = await client.PutAsJsonAsync("/api/v1/saves/me", Body(0, 100));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(1, (await first.JsonAsync()).GetProperty("revision").GetInt64());

        // Máy thứ hai vẫn nghĩ chưa có save: bị từ chối, không ghi đè
        var stale = await client.PutAsJsonAsync("/api/v1/saves/me", Body(0, 999));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var conflict = await stale.JsonAsync();
        Assert.Equal("SAVE_CONFLICT", conflict.GetProperty("code").GetString());
        Assert.Equal(1, conflict.GetProperty("currentRevision").GetInt64());

        var second = await client.PutAsJsonAsync("/api/v1/saves/me", Body(1, 150));
        Assert.Equal(2, (await second.JsonAsync()).GetProperty("revision").GetInt64());

        var loaded = await (await client.GetAsync("/api/v1/saves/me")).JsonAsync();
        Assert.Equal(2, loaded.GetProperty("revision").GetInt64());
        Assert.Equal(150, loaded.GetProperty("economy").GetProperty("coins").GetInt32());
        Assert.Equal("Tile_Leafwood_Lush",
            loaded.GetProperty("world").GetProperty("tiles")[0].GetProperty("model").GetString());
    }

    [Fact]
    public async Task Players_never_see_each_others_save()
    {
        var a = await factory.CreateClient().RegisterAsync();
        var b = await factory.CreateClient().RegisterAsync();

        await factory.As(a).PutAsJsonAsync("/api/v1/saves/me", Body(0, 100));

        var bSave = await factory.As(b).GetAsync("/api/v1/saves/me");
        Assert.Equal(HttpStatusCode.NotFound, bSave.StatusCode);
    }

    [Fact]
    public async Task Save_without_world_version_is_rejected()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var response = await factory.As(player).PutAsJsonAsync("/api/v1/saves/me",
            new { baseRevision = 0, world = new { tiles = Array.Empty<int>() }, economy = new { coins = 1 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("SAVE_INVALID", await response.CodeAsync());
    }

    [Fact]
    public async Task Auto_refresh_only_existing_shares_and_never_expose_private_fields()
    {
        var owner = await factory.CreateClient().RegisterAsync();
        var visitor = await factory.CreateClient().RegisterAsync();
        var client = factory.As(owner);
        var other = factory.As(visitor);
        var route = $"/api/v1/worlds/{owner.PlayerId}";
        object Save(int revision) => new
        {
            baseRevision = revision, islandScore = 27, islandRegion = "starter",
            world = new {
                version = 1, hand = "private-hand",
                tiles = new[] { new { q = 0, r = 0, model = "Leafwood", secret = "private-tile" } },
                placements = new[] { new { q = 0, r = 0, cardID = "Leafwood", placementId = "p-1", buildingLevel = 2 } },
                disasters = new { tiles = new[] { new { q = 0, r = 0, isBurned = true, hasObstacle = true } } }
            },
            economy = new { coins = 200, secret = "private-wallet" }
        };
        async Task<string?> Put(int revision) => (await (await client.PutAsJsonAsync("/api/v1/saves/me", Save(revision)))
            .JsonAsync()).GetProperty("sharing").GetString();
        Assert.Equal("private", await Put(0));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(route)).StatusCode);
        (await client.PutAsJsonAsync("/api/v1/worlds/me", new {
            version=1, score=1, tiles=new[] { new {q=0,r=0} }, placements=Array.Empty<object>()
        })).EnsureSuccessStatusCode();
        Assert.Equal("updated", await Put(1));
        var view = await (await other.GetAsync(route)).JsonAsync();
        Assert.Equal(27,view.GetProperty("score").GetInt32());
        var snapshot = view.GetProperty("snapshot");
        Assert.Equal(1,snapshot.GetProperty("burned").GetArrayLength());
        Assert.True(snapshot.GetProperty("disasterTiles")[0].GetProperty("hasObstacle").GetBoolean());
        Assert.DoesNotContain("private-", snapshot.GetRawText());
        // placementId is public on purpose: visitors match merged biome members by it.
        Assert.Equal("p-1", snapshot.GetProperty("placements")[0].GetProperty("placementId").GetString());
        Assert.Equal("unchanged", await Put(2));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync("/api/v1/saves/me",Save(2))).StatusCode);
        (await client.DeleteAsync("/api/v1/worlds/me")).EnsureSuccessStatusCode();
        Assert.Equal("private", await Put(3));
        Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task New_game_removes_the_old_island_from_the_world_map()
    {
        var owner = await factory.CreateClient().RegisterAsync();
        var visitor = await factory.CreateClient().RegisterAsync();
        var client = factory.As(owner);

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/saves/me", Body(0, 100))).StatusCode);
        var shared = await (await client.PutAsJsonAsync("/api/v1/worlds/me", new
        {
            version = 1,
            score = 50,
            tiles = new[] { new { q = 0, r = 0, model = "Tile_Leafwood_Lush" } },
            placements = new[] { new { cardID = "Leafwood", q = 0, r = 0 } }
        })).JsonAsync();
        Assert.Equal(HttpStatusCode.OK, (await factory.As(visitor).GetAsync($"/api/v1/worlds/{owner.PlayerId}")).StatusCode);

        // Lưu thường không gỡ đảo
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/saves/me", Body(1, 120))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.As(visitor).GetAsync($"/api/v1/worlds/{owner.PlayerId}")).StatusCode);

        // New Game: save mới có initializeNewWorld = true -> đảo cũ biến khỏi World map
        var reset = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision = 2,
            world = new { version = 1, initializeNewWorld = true, tiles = Array.Empty<object>(), placements = Array.Empty<object>() },
            economy = new { version = 4, coins = 0 }
        });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var gone = await factory.As(visitor).GetAsync($"/api/v1/worlds/{owner.PlayerId}");
        Assert.Equal("WORLD_NOT_FOUND", await gone.CodeAsync());

        // Share lại về đúng ô cũ trên bản đồ
        var again = await (await client.PutAsJsonAsync("/api/v1/worlds/me", new
        {
            version = 1,
            score = 0,
            tiles = new[] { new { q = 0, r = 0, model = "Tile_Leafwood_Lush" } },
            placements = Array.Empty<object>()
        })).JsonAsync();
        Assert.Equal(shared.GetProperty("x").GetInt32(), again.GetProperty("x").GetInt32());
        Assert.Equal(shared.GetProperty("y").GetInt32(), again.GetProperty("y").GetInt32());
    }
}
