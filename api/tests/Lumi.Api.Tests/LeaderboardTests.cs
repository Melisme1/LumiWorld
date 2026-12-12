using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Bảng xếp hạng Harmony và Achievements (migration 018, /api/v1/leaderboards).</summary>
[Collection("api")]
public sealed class LeaderboardTests(LumiApiFactory factory)
{
    // Điểm rất cao để các người chơi của test nằm trên đầu bảng (database test dùng chung với test khác)
    private static readonly long Base = 900_000_000L + Random.Shared.Next(0, 1_000_000) * 10L;

    private static async Task SaveHarmonyAsync(HttpClient client, long harmony, long baseRevision = 0)
    {
        var response = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision,
            world = new { version = 1, initializeNewWorld = true, tiles = Array.Empty<object>(), placements = Array.Empty<object>() },
            economy = new { version = 4, coins = 0, totalHarmony = harmony }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<JsonElement> BoardAsync(HttpClient client, string board, int limit = 100) =>
        await (await client.GetAsync($"/api/v1/leaderboards/{board}?limit={limit}")).JsonAsync();

    private static List<string?> Ids(JsonElement list) =>
        list.EnumerateArray().Select(i => i.GetProperty("playerId").GetString()).ToList();

    private async Task ExecAsync(string sql, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        cmd.Parameters.AddWithValue("p", Guid.Parse(playerId));
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Harmony_board_ranks_players_and_hides_suspended_and_hidden_ones()
    {
        var low = await factory.CreateClient().RegisterAsync();
        var high = await factory.CreateClient().RegisterAsync();
        var suspended = await factory.CreateClient().RegisterAsync();
        var hidden = await factory.CreateClient().RegisterAsync();
        await SaveHarmonyAsync(factory.As(low), Base + 1);
        await SaveHarmonyAsync(factory.As(high), Base + 5);
        await SaveHarmonyAsync(factory.As(suspended), Base + 9);
        await SaveHarmonyAsync(factory.As(hidden), Base + 8);
        await ExecAsync("update players set is_suspended = true where id = @p", suspended.PlayerId);
        await ExecAsync("update players set hide_from_leaderboard = true where id = @p", hidden.PlayerId);

        var board = await BoardAsync(factory.As(low), "harmony");
        var ids = Ids(board.GetProperty("items"));
        Assert.DoesNotContain(suspended.PlayerId, ids);
        Assert.DoesNotContain(hidden.PlayerId, ids);
        Assert.True(ids.IndexOf(high.PlayerId) < ids.IndexOf(low.PlayerId));

        var me = board.GetProperty("me");
        Assert.Equal(low.PlayerId, me.GetProperty("playerId").GetString());
        Assert.Equal(Base + 1, me.GetProperty("score").GetInt64());
        Assert.True(me.GetProperty("isMe").GetBoolean());
        Assert.Contains(high.PlayerId, Ids(board.GetProperty("around")));
    }

    [Fact]
    public async Task Ties_share_a_rank_and_new_game_lowers_harmony()
    {
        var a = await factory.CreateClient().RegisterAsync();
        var b = await factory.CreateClient().RegisterAsync();
        long tie = Base + 7;
        await SaveHarmonyAsync(factory.As(a), tie);
        await SaveHarmonyAsync(factory.As(b), tie);

        var items = (await BoardAsync(factory.As(a), "harmony")).GetProperty("items").EnumerateArray().ToList();
        var ra = items.First(i => i.GetProperty("playerId").GetString() == a.PlayerId);
        var rb = items.First(i => i.GetProperty("playerId").GetString() == b.PlayerId);
        Assert.Equal(ra.GetProperty("rank").GetInt64(), rb.GetProperty("rank").GetInt64());

        // New Game: Harmony về mức đầu thì điểm trên bảng cũng theo save mới
        await SaveHarmonyAsync(factory.As(a), 29, baseRevision: 1);
        var me = (await BoardAsync(factory.As(a), "harmony", 1)).GetProperty("me");
        Assert.Equal(29, me.GetProperty("score").GetInt64());
    }

    [Fact]
    public async Task Achievement_board_counts_server_recorded_achievements_and_milestones_of_every_island()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var client = factory.As(player);

        // Chưa nhận gì: không có trên bảng
        var empty = await BoardAsync(client, "achievements", 1);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("me").ValueKind);
        Assert.Empty(empty.GetProperty("around").EnumerateArray());

        foreach (string id in new[] { "ACH_FIRST_NATURE", "wet:ACH_FIRST_NATURE", "M1_FIRST_HABITAT", "wet:M2_NEW_SPECIES" })
            await client.PostAsync("/api/v1/gems/rewards/achievements/" + Uri.EscapeDataString(id), null);
        // Gửi lại không tính thêm
        await client.PostAsync("/api/v1/gems/rewards/achievements/ACH_FIRST_NATURE", null);

        var me = (await BoardAsync(client, "achievements", 1)).GetProperty("me");
        Assert.Equal(4, me.GetProperty("score").GetInt64());
    }

    [Fact]
    public async Task Admin_hides_and_shows_a_player_and_sees_hidden_players()
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await ExecAsync("update players set role = 'admin' where id = @p", admin.PlayerId);
        var adminClient = factory.As(await factory.AdminLoginAsync(admin));
        var player = await factory.CreateClient().RegisterAsync();
        await SaveHarmonyAsync(factory.As(player), Base + 3);

        // Không phải admin thì không xem, không ẩn được
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(player).GetAsync("/api/v1/admin/leaderboards/harmony")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(player).PostAsJsonAsync(
            $"/api/v1/admin/players/{player.PlayerId}/leaderboard", new { hidden = true })).StatusCode);

        var before = await (await adminClient.GetAsync("/api/v1/admin/leaderboards/harmony?limit=500")).JsonAsync();
        Assert.Contains(player.PlayerId, Ids(before.GetProperty("items")));

        var hide = await adminClient.PostAsJsonAsync($"/api/v1/admin/players/{player.PlayerId}/leaderboard", new { hidden = true });
        Assert.Equal(HttpStatusCode.OK, hide.StatusCode);

        var after = await (await adminClient.GetAsync("/api/v1/admin/leaderboards/harmony?limit=500")).JsonAsync();
        Assert.DoesNotContain(player.PlayerId, Ids(after.GetProperty("items")));
        var hidden = after.GetProperty("hidden").EnumerateArray().First(h => h.GetProperty("playerId").GetString() == player.PlayerId);
        Assert.Equal(Base + 3, hidden.GetProperty("score").GetInt64());
        // Người chơi cũng không thấy mình trên bảng
        Assert.Equal(JsonValueKind.Null, (await BoardAsync(factory.As(player), "harmony", 1)).GetProperty("me").ValueKind);

        await adminClient.PostAsJsonAsync($"/api/v1/admin/players/{player.PlayerId}/leaderboard", new { hidden = false });
        Assert.Contains(player.PlayerId, Ids((await BoardAsync(factory.As(player), "harmony")).GetProperty("items")));

        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/players/{player.PlayerId}/leaderboard", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/players/{Guid.NewGuid()}/leaderboard", new { hidden = true })).StatusCode);
    }

    [Fact]
    public async Task Boards_need_login_and_unknown_board_is_404()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/v1/leaderboards/harmony")).StatusCode);

        var client = factory.As(await factory.CreateClient().RegisterAsync());
        var list = await (await client.GetAsync("/api/v1/leaderboards")).JsonAsync();
        Assert.Equal(["harmony", "achievements"], list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).ToArray());

        var unknown = await client.GetAsync("/api/v1/leaderboards/trader");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("LEADERBOARD_NOT_FOUND", await unknown.CodeAsync());
    }
}
