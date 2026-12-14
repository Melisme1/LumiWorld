using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>GET /api/v1/admin/stats/daily: mỗi ngày một dòng (giờ Việt Nam), ngày trống có số 0.</summary>
[Collection("api")]
public sealed class AdminDailyStatsTests(LumiApiFactory factory)
{
    private static object Snapshot(int score) => new
    {
        version = 1,
        score,
        tiles = Enumerable.Range(0, 19).Select(i => new { q = i, r = 0, model = "Tile_Bloomfield_Lush" }),
        placements = new[] { new { cardID = "Leafwood", q = 0, r = 0, clusterId = 1 } }
    };

    private async Task<ApiHelpers.Auth> AdminAsync()
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>()
            .CreateCommand("update players set role = 'admin' where id = @p");
        cmd.Parameters.AddWithValue("p", Guid.Parse(admin.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return await factory.AdminLoginAsync(admin);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object? body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body ?? new { }) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        return await client.SendAsync(request);
    }

    private async Task<JsonElement> TodayAsync(ApiHelpers.Auth admin)
    {
        var stats = await (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily")).JsonAsync();
        return stats.GetProperty("days").EnumerateArray().Last();
    }

    private static long At(JsonElement day, string group, string field) => day.GetProperty(group).GetProperty(field).GetInt64();

    [Fact]
    public async Task Default_range_is_seven_days_ending_today_with_zero_days_filled()
    {
        var admin = await AdminAsync();
        var stats = await (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily")).JsonAsync();

        var days = stats.GetProperty("days").EnumerateArray().ToList();
        Assert.Equal(7, days.Count);
        Assert.Equal(stats.GetProperty("to").GetString(), days[^1].GetProperty("day").GetString());
        Assert.Equal("Asia/Ho_Chi_Minh", stats.GetProperty("timeZone").GetString());

        // Một khoảng chắc chắn không có số liệu: đủ dòng, mọi số là 0
        var old = await (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily?from=2001-01-01&to=2001-01-03")).JsonAsync();
        var oldDays = old.GetProperty("days").EnumerateArray().ToList();
        Assert.Equal(new[] { "2001-01-01", "2001-01-02", "2001-01-03" }, oldDays.Select(d => d.GetProperty("day").GetString()).ToArray());
        Assert.All(oldDays, d =>
        {
            Assert.Equal(0, At(d, "players", "new"));
            Assert.Equal(0, At(d, "market", "sold"));
            Assert.Empty(d.GetProperty("market").GetProperty("topCards").EnumerateArray());
        });

        Assert.True(stats.GetProperty("now").GetProperty("economy").TryGetProperty("totalCoins", out _));
        Assert.True(stats.GetProperty("now").GetProperty("world").TryGetProperty("sharedWorlds", out _));
    }

    [Fact]
    public async Task Todays_row_counts_players_market_trades_and_world()
    {
        var admin = await AdminAsync();
        var before = await TodayAsync(admin);

        var seller = await factory.CreateClient().RegisterAsync();
        var buyer = await factory.CreateClient().RegisterAsync();

        // Một lô tài nguyên và một lô thẻ thú được bán
        foreach (var (resourceId, amount, price) in new[] { ("wood", 10, 50), ("card.creature_fox", 1, 60) })
        {
            var lot = await (await PostAsync(factory.As(seller), "/api/v1/market/listings",
                new { resourceId, amount, priceCoins = price })).JsonAsync();
            var buy = await PostAsync(factory.As(buyer), $"/api/v1/market/listings/{lot.GetProperty("id").GetString()}/buy", null);
            Assert.Equal(HttpStatusCode.OK, buy.StatusCode);
        }

        // Một đề nghị đổi thẻ được đồng ý
        var trade = await (await PostAsync(factory.As(seller), "/api/v1/trades", new
        {
            toPlayerId = buyer.PlayerId,
            offerCardId = "card.creature_fox",
            offerCount = 1,
            requestCardId = "card.creature_deer",
            requestCount = 1
        })).JsonAsync();
        Assert.Equal(HttpStatusCode.OK,
            (await PostAsync(factory.As(buyer), $"/api/v1/trades/{trade.GetProperty("id").GetString()}/accept", null)).StatusCode);

        // Share đảo và một lượt thăm
        await factory.As(seller).PutAsJsonAsync("/api/v1/worlds/me", Snapshot(40));
        Assert.Equal(HttpStatusCode.OK, (await factory.As(buyer).GetAsync($"/api/v1/worlds/{seller.PlayerId}")).StatusCode);

        var after = await TodayAsync(admin);

        Assert.True(At(after, "players", "new") >= At(before, "players", "new") + 2);
        Assert.True(At(after, "players", "active") >= At(before, "players", "active") + 2);
        Assert.Equal(At(before, "market", "listed") + 2, At(after, "market", "listed"));
        Assert.Equal(At(before, "market", "sold") + 2, At(after, "market", "sold"));
        Assert.Equal(At(before, "market", "coinsTraded") + 110, At(after, "market", "coinsTraded"));
        // Phí 5%: 50 -> 3, 60 -> 3
        Assert.Equal(At(before, "market", "fees") + 6, At(after, "market", "fees"));
        Assert.Equal(At(before, "trades", "offered") + 1, At(after, "trades", "offered"));
        Assert.Equal(At(before, "trades", "accepted") + 1, At(after, "trades", "accepted"));
        Assert.Equal(At(before, "world", "shares") + 1, At(after, "world", "shares"));
        Assert.Equal(At(before, "world", "visits") + 1, At(after, "world", "visits"));

        var topCards = after.GetProperty("market").GetProperty("topCards").EnumerateArray().ToList();
        Assert.Contains(topCards, c => c.GetProperty("id").GetString() == "card.creature_fox");
        Assert.True(topCards.Count <= 3);
        Assert.DoesNotContain(after.GetProperty("market").GetProperty("topResources").EnumerateArray(),
            r => r.GetProperty("id").GetString()!.StartsWith("card."));
    }

    [Fact]
    public async Task Bad_ranges_and_players_are_refused()
    {
        var admin = await AdminAsync();
        var player = await factory.CreateClient().RegisterAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(player).GetAsync("/api/v1/admin/stats/daily")).StatusCode);
        Assert.Equal("BAD_REQUEST",
            await (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily?from=2026-10-10&to=2026-10-01")).CodeAsync());
        Assert.Equal("BAD_REQUEST",
            await (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily?from=2026-01-01&to=2026-12-31")).CodeAsync());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await factory.As(admin).GetAsync("/api/v1/admin/stats/daily?from=not-a-date")).StatusCode);

        // /admin/stats cũ vẫn chạy
        Assert.Equal(HttpStatusCode.OK, (await factory.As(admin).GetAsync("/api/v1/admin/stats?days=7")).StatusCode);
    }

    [Fact]
    public async Task Vietnam_midnight_splits_two_adjacent_registrations()
    {
        var admin = await AdminAsync();
        var a = await factory.CreateClient().RegisterAsync();
        var b = await factory.CreateClient().RegisterAsync();
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            update players set created_at = case when id=@a then timestamptz '2003-02-01 16:59:59.999Z'
                else timestamptz '2003-02-01 17:00:00Z' end where id in (@a,@b)
            """);
        cmd.Parameters.AddWithValue("a", Guid.Parse(a.PlayerId));
        cmd.Parameters.AddWithValue("b", Guid.Parse(b.PlayerId));
        Assert.Equal(2, await cmd.ExecuteNonQueryAsync());
        var client = factory.As(admin);
        var daily = await (await client.GetAsync("/api/v1/admin/stats/daily?from=2003-02-01&to=2003-02-02")).JsonAsync();
        var days = daily.GetProperty("days").EnumerateArray().ToList();
        Assert.Equal(2, days.Count);
        foreach (var day in days)
        {
            var date = day.GetProperty("day").GetString();
            Assert.Equal(1, At(day, "players", "new"));
            var dashboard = await (await client.GetAsync($"/api/v1/admin/dashboard/accounts?from={date}&to={date}")).JsonAsync();
            Assert.Equal(1, dashboard.GetProperty("new").GetInt32());
        }
    }

    [Fact]
    public async Task Ad_dashboard_counts_unique_starts_and_attributes_rewards_to_the_ticket_date()
    {
        var admin = await AdminAsync();
        var a = await factory.CreateClient().RegisterAsync();
        var b = await factory.CreateClient().RegisterAsync();
        const string path = "/api/v1/admin/dashboard/ads?from=2004-01-01&to=2004-01-03";
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(a).GetAsync(path)).StatusCode);
        var client = factory.As(admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "&size=51")).StatusCode);

        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            insert into ad_tickets(id,player_id,ticket_hash,purpose,status,created_at,started_at,completed_at,claimed_at,expires_at)
            select gen_random_uuid(),player,uuid_send(gen_random_uuid())||uuid_send(gen_random_uuid()),'lab_speedup',
                   state,t,t+interval '1 second',case when state='Claimed' then t+interval '30 seconds' end,
                   case when state='Claimed' then t+interval '32 seconds' end,expiry
            from (values
                (@a,'Claimed',timestamptz '2004-01-01 16:59:59Z',timestamptz '2004-01-01 17:10Z'),
                (@a,'Started',timestamptz '2004-01-01 17:00Z',timestamptz '2004-01-01 17:10Z'),
                (@b,'Started',timestamptz '2004-01-01 18:00Z',now()+interval '5 minutes'),
                (@b,'Started',timestamptz '2004-01-03 17:00Z',now()+interval '5 minutes')
            ) as v(player,state,t,expiry)
            """);
        cmd.Parameters.AddWithValue("a", Guid.Parse(a.PlayerId));
        cmd.Parameters.AddWithValue("b", Guid.Parse(b.PlayerId));
        Assert.Equal(4, await cmd.ExecuteNonQueryAsync());

        var report = await (await client.GetAsync(path + $"&playerId={a.PlayerId}&size=1&page=2")).JsonAsync();
        Assert.Equal(3, At(report, "summary", "started"));
        Assert.Equal(2, At(report, "summary", "viewers"));
        Assert.Equal(1, At(report, "summary", "dropped"));
        Assert.Equal(1, report.GetProperty("daily")[0].GetProperty("claimed").GetInt32());
        Assert.Equal(2, report.GetProperty("daily")[1].GetProperty("issued").GetInt32());
        Assert.Equal(0, report.GetProperty("daily")[2].GetProperty("issued").GetInt32());
        Assert.Equal(a.Username, report.GetProperty("top")[0].GetProperty("username").GetString());
        Assert.Equal(2, report.GetProperty("total").GetInt32());
        var item = Assert.Single(report.GetProperty("items").EnumerateArray());
        Assert.Equal(a.Username, item.GetProperty("username").GetString());
        Assert.False(item.TryGetProperty("ticket_hash", out _));
        Assert.False(item.TryGetProperty("session_id", out _));
    }

}
