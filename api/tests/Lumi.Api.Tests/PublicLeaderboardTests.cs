using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Bảng xếp hạng công khai cho website: GET /api/v1/leaderboards/{board}/public.</summary>
[Collection("api")]
public sealed class PublicLeaderboardTests(LumiApiFactory factory)
{
    // Điểm rất cao để người chơi của test nằm trong top 50 (database test dùng chung)
    private static readonly long Base = 1_900_000_000L + Random.Shared.Next(0, 1_000_000) * 10L;

    private static async Task SaveHarmonyAsync(HttpClient client, long harmony)
    {
        var response = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision = 0,
            world = new { version = 1, initializeNewWorld = true, tiles = Array.Empty<object>(), placements = Array.Empty<object>() },
            economy = new { version = 4, coins = 0, totalHarmony = harmony }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task ExecAsync(string sql, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        cmd.Parameters.AddWithValue("p", Guid.Parse(playerId));
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<ApiHelpers.Auth> PlayerWithNameAsync(string displayName, long harmony)
    {
        var player = await factory.CreateClient().RegisterAsync();
        await SaveHarmonyAsync(factory.As(player), harmony);
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set display_name = @n where id = @p");
        cmd.Parameters.AddWithValue("n", displayName);
        cmd.Parameters.AddWithValue("p", Guid.Parse(player.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return player;
    }

    [Fact]
    public async Task Guests_see_top_players_without_username_or_id()
    {
        string tag = Guid.NewGuid().ToString("N")[..6];
        var high = await PlayerWithNameAsync("Cao " + tag, Base + 5);
        var low = await PlayerWithNameAsync("Thap " + tag, Base + 1);

        var response = await factory.CreateClient().GetAsync("/api/v1/leaderboards/harmony/public");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string raw = await response.Content.ReadAsStringAsync();
        var board = JsonDocument.Parse(raw).RootElement;

        Assert.Equal("harmony", board.GetProperty("board").GetString());
        var items = board.GetProperty("items").EnumerateArray().ToList();
        Assert.InRange(items.Count, 2, 50);
        foreach (var item in items)
        {
            var names = item.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.Equal(new[] { "displayName", "rank", "score" }, names);
        }
        Assert.DoesNotContain(high.Username, raw);
        Assert.DoesNotContain(high.PlayerId, raw);

        var names2 = items.Select(i => i.GetProperty("displayName").GetString()).ToList();
        Assert.True(names2.IndexOf("Cao " + tag) < names2.IndexOf("Thap " + tag));
        Assert.Equal(Base + 5, items[names2.IndexOf("Cao " + tag)].GetProperty("score").GetInt64());
        _ = low;
    }

    [Fact]
    public async Task Suspended_and_hidden_players_are_left_out()
    {
        string tag = Guid.NewGuid().ToString("N")[..6];
        var suspended = await PlayerWithNameAsync("Khoa " + tag, Base + 9);
        var hidden = await PlayerWithNameAsync("An " + tag, Base + 8);
        await ExecAsync("update players set is_suspended = true where id = @p", suspended.PlayerId);
        await ExecAsync("update players set hide_from_leaderboard = true where id = @p", hidden.PlayerId);

        string raw = await (await factory.CreateClient().GetAsync("/api/v1/leaderboards/harmony/public")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Khoa " + tag, raw);
        Assert.DoesNotContain("An " + tag, raw);
    }

    [Fact]
    public async Task Achievements_board_works_and_unknown_board_is_404_problem()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/leaderboards/achievements/public")).StatusCode);

        var missing = await client.GetAsync("/api/v1/leaderboards/khong-co/public");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        Assert.Equal("LEADERBOARD_NOT_FOUND", await missing.CodeAsync());
    }

    [Fact]
    public async Task Full_board_still_needs_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/v1/leaderboards/harmony")).StatusCode);
    }
}
