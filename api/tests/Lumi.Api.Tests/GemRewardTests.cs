using System.Net;

namespace Lumi.Api.Tests;

/// <summary>Gem thưởng thành tựu (migration 014): 1 Gem mỗi thành tựu, mỗi tài khoản đúng một lần.</summary>
[Collection("api")]
public sealed class GemRewardTests(LumiApiFactory factory)
{
    private static Task<HttpResponseMessage> ClaimAsync(HttpClient client, string id) =>
        client.PostAsync("/api/v1/gems/rewards/achievements/" + id, null);

    [Fact]
    public async Task Each_achievement_gives_one_gem_once()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());

        var first = await (await ClaimAsync(client, "ACH_FIRST_NATURE")).JsonAsync();
        Assert.True(first.GetProperty("granted").GetBoolean());
        Assert.Equal(1, first.GetProperty("gems").GetInt32());
        Assert.Equal(1, first.GetProperty("balance").GetInt64());

        // Gửi lại (mất mạng, mở lại game): không cộng thêm
        var again = await (await ClaimAsync(client, "ACH_FIRST_NATURE")).JsonAsync();
        Assert.False(again.GetProperty("granted").GetBoolean());
        Assert.True(again.GetProperty("alreadyClaimed").GetBoolean());

        await ClaimAsync(client, "ACH_HARVEST_10");
        var me = await (await client.GetAsync("/api/v1/gems/me")).JsonAsync();
        Assert.Equal(2, me.GetProperty("balance").GetInt64());
        Assert.Contains(me.GetProperty("history").EnumerateArray(), h => h.GetProperty("reason").GetString() == "achievement");

        // Thành tựu không có trong bảng thưởng: không có Gem
        var unknown = await ClaimAsync(client, "ACH_NOT_A_REAL_ONE");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("GEM_REWARD_UNKNOWN", await unknown.CodeAsync());
    }

    [Fact]
    public async Task Rewards_need_login_and_are_per_account()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await ClaimAsync(factory.CreateClient(), "ACH_FIRST_CARE")).StatusCode);

        var a = factory.As(await factory.CreateClient().RegisterAsync());
        var b = factory.As(await factory.CreateClient().RegisterAsync());
        await ClaimAsync(a, "ACH_FIRST_CARE");
        var forB = await (await ClaimAsync(b, "ACH_FIRST_CARE")).JsonAsync();
        Assert.True(forB.GetProperty("granted").GetBoolean());
    }
}
