using System.Net;
using System.Net.Http.Json;

namespace Lumi.Api.Tests;

/// <summary>
/// Gem sau khi merge Chitan11: tiêu Gem do server trừ, thành tựu đảo Wet có Gem, và New Game không đụng tới Gem.
/// </summary>
[Collection("api")]
public sealed class GemSpendTests(LumiApiFactory factory)
{
    private static Task<HttpResponseMessage> ClaimAsync(HttpClient client, string id) =>
        client.PostAsync("/api/v1/gems/rewards/achievements/" + Uri.EscapeDataString(id), null);

    private static async Task<HttpResponseMessage> SpendAsync(HttpClient client, long amount, string reason = "lab_speedup", string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/gems/spend") { Content = JsonContent.Create(new { amount, reason }) };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString("N"));
        return await client.SendAsync(request);
    }

    private static async Task<long> BalanceAsync(HttpClient client) =>
        (await (await client.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64();

    /// <summary>Cho tài khoản 14 Gem bằng 14 thành tựu (7 đảo đầu + 7 đảo Wet).</summary>
    private static async Task GiveFourteenGemsAsync(HttpClient client)
    {
        string[] ids = ["ACH_FIRST_NATURE", "ACH_HABITAT_3", "ACH_HABITAT_6", "ACH_FIRST_CREATURE", "ACH_CONNECTION_DANCE", "ACH_FIRST_CARE", "ACH_HARVEST_10"];
        foreach (string id in ids)
        {
            await ClaimAsync(client, id);
            var wet = await (await ClaimAsync(client, "wet:" + id)).JsonAsync();
            Assert.True(wet.GetProperty("granted").GetBoolean());
        }
    }

    [Fact]
    public async Task Spending_is_done_by_the_server_and_never_goes_negative()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        await GiveFourteenGemsAsync(client);
        Assert.Equal(14, await BalanceAsync(client));

        string key = Guid.NewGuid().ToString("N");
        var spent = await (await SpendAsync(client, 10, key: key)).JsonAsync();
        Assert.Equal(4, spent.GetProperty("balance").GetInt64());
        // Gửi lại cùng khóa (mất mạng): không trừ lần hai
        Assert.Equal(HttpStatusCode.OK, (await SpendAsync(client, 10, key: key)).StatusCode);
        Assert.Equal(4, await BalanceAsync(client));

        var notEnough = await SpendAsync(client, 10);
        Assert.Equal(HttpStatusCode.Conflict, notEnough.StatusCode);
        Assert.Equal("GEMS_NOT_ENOUGH", await notEnough.CodeAsync());
        Assert.Equal("INVALID_AMOUNT", await (await SpendAsync(client, 0)).CodeAsync());
        Assert.Equal(4, await BalanceAsync(client));

        // Không giới hạn lý do hay số Gem mỗi lần: tiêu hết số dư cho thứ bất kỳ
        var all = await SpendAsync(client, 4, "any_shop_item");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(0, await BalanceAsync(client));
    }

    [Fact]
    public async Task New_game_keeps_the_gem_balance()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        await GiveFourteenGemsAsync(client);
        await SpendAsync(client, 5);

        var reset = await client.PutAsJsonAsync("/api/v1/saves/me", new
        {
            baseRevision = 0,
            world = new { version = 1, initializeNewWorld = true, tiles = Array.Empty<object>(), placements = Array.Empty<object>() },
            economy = new { version = 4, coins = 0 }
        });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(9, await BalanceAsync(client));

        // Thành tựu nhận lại ở world mới không cho thêm Gem (đã nhận rồi)
        var again = await (await ClaimAsync(client, "ACH_FIRST_NATURE")).JsonAsync();
        Assert.False(again.GetProperty("granted").GetBoolean());
        Assert.Equal(9, await BalanceAsync(client));
    }

    [Fact]
    public async Task Island_milestones_give_one_gem_each_once()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        string[] ids = ["M1_FIRST_HABITAT", "M2_NEW_SPECIES", "M3_RANK_UP", "M4_ISLAND_STORY"];
        foreach (string id in ids)
        {
            Assert.True((await (await ClaimAsync(client, id)).JsonAsync()).GetProperty("granted").GetBoolean());
            Assert.True((await (await ClaimAsync(client, "wet:" + id)).JsonAsync()).GetProperty("granted").GetBoolean());
        }
        Assert.Equal(8, await BalanceAsync(client));
        Assert.False((await (await ClaimAsync(client, "M1_FIRST_HABITAT")).JsonAsync()).GetProperty("granted").GetBoolean());
        Assert.Equal(8, await BalanceAsync(client));
    }
}
