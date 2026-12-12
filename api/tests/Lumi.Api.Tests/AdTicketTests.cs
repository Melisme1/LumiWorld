using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lumi.Api.Features.Config;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Quảng cáo có thưởng do server xác nhận (migration 022, Features/Ads).</summary>
[Collection("api")]
public sealed class AdTicketTests(LumiApiFactory factory)
{
    private NpgsqlDataSource Db => factory.Services.GetRequiredService<NpgsqlDataSource>();

    private async Task ExecAsync(string sql, params (string Name, object Value)[] args)
    {
        await using var cmd = Db.CreateCommand(sql);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Đặt cấu hình ads.* về mặc định (cộng các giá trị đổi riêng cho từng test).</summary>
    private async Task ConfigureAsync(string enabled = "true", string dailyLimit = "5", string directLink = "https://example.com/ad")
    {
        await ExecAsync(
            "update game_config set value = case key when 'ads.enabled' then @e when 'ads.dailyLimit' then @l " +
            "when 'ads.watchSeconds' then '20' when 'ads.ticketMinutes' then '10' when 'ads.directLinkUrl' then @u end " +
            "where key like 'ads.%'", ("e", enabled), ("l", dailyLimit), ("u", directLink));
        factory.Services.GetRequiredService<GameConfigService>().Invalidate();
    }

    private sealed record Ticket(string Id, string Secret, JsonElement Body);

    private static async Task<HttpResponseMessage> IssueRawAsync(HttpClient player, string purpose = "lab_speedup") =>
        await player.PostAsJsonAsync("/api/v1/ads/tickets", new { purpose, contextId = "chamber-0" });

    private static async Task<Ticket> IssueAsync(HttpClient player)
    {
        var response = await IssueRawAsync(player);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.JsonAsync();
        string watchUrl = body.GetProperty("watchUrl").GetString()!;
        Assert.StartsWith("/xem-quang-cao/#t=", watchUrl);
        return new Ticket(body.GetProperty("ticketId").GetString()!, watchUrl["/xem-quang-cao/#t=".Length..], body);
    }

    private Task<HttpResponseMessage> StartAsync(string secret) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/ads/tickets/start", new { ticket = secret });

    private Task<HttpResponseMessage> CompleteAsync(string secret) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/ads/tickets/complete", new { ticket = secret });

    /// <summary>Lùi giờ bắt đầu để không phải chờ 20 giây thật.</summary>
    private Task RewindStartAsync(string id, int seconds) =>
        ExecAsync("update ad_tickets set started_at = now() - make_interval(secs => @s) where id = @id",
            ("s", (double)seconds), ("id", Guid.Parse(id)));

    private async Task<string> StatusAsync(HttpClient player, string id) =>
        (await (await player.GetAsync($"/api/v1/ads/tickets/{id}")).JsonAsync()).GetProperty("status").GetString()!;

    [Fact]
    public async Task Full_flow_start_wait_complete_then_claim_once()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());

        var ticket = await IssueAsync(player);
        Assert.Equal(4, ticket.Body.GetProperty("remainingToday").GetInt32());
        Assert.Equal("Issued", await StatusAsync(player, ticket.Id));

        var start = await StartAsync(ticket.Secret);
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        var started = await start.JsonAsync();
        Assert.Equal(20, started.GetProperty("watchSeconds").GetInt32());
        Assert.Equal("https://example.com/ad", started.GetProperty("adUrl").GetString());

        // Chưa đủ 20 giây: từ chối, game vẫn thấy Started và chưa nhận được
        var early = await CompleteAsync(ticket.Secret);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("AD_NOT_FINISHED", await early.CodeAsync());
        Assert.Equal("Started", await StatusAsync(player, ticket.Id));
        var tooSoon = await player.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null);
        Assert.Equal("AD_NOT_FINISHED", await tooSoon.CodeAsync());

        await RewindStartAsync(ticket.Id, 21);
        Assert.Equal(HttpStatusCode.OK, (await CompleteAsync(ticket.Secret)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CompleteAsync(ticket.Secret)).StatusCode);   // gọi lại vẫn OK
        Assert.Equal("Completed", await StatusAsync(player, ticket.Id));

        var claim = await player.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal("chamber-0", (await claim.JsonAsync()).GetProperty("contextId").GetString());

        var again = await player.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("AD_TICKET_USED", await again.CodeAsync());

        // Vé đã nhận thưởng không dùng lại được trên web
        Assert.Equal("AD_TICKET_USED", await (await StartAsync(ticket.Secret)).CodeAsync());

        await using var log = Db.CreateCommand("select count(*) from action_log where player_id = @p and action = 'ads.claimed'");
        log.Parameters.AddWithValue("p", Guid.Parse((await (await player.GetAsync("/api/v1/auth/me")).JsonAsync()).GetProperty("playerId").GetString()!));
        Assert.Equal(1L, (long)(await log.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task Complete_without_start_is_refused()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(player);

        var response = await CompleteAsync(ticket.Secret);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("AD_NOT_STARTED", await response.CodeAsync());
    }

    [Fact]
    public async Task Daily_limit_counts_claimed_and_live_tickets()
    {
        await ConfigureAsync(dailyLimit: "2");
        var player = factory.As(await factory.CreateClient().RegisterAsync());

        // Lượt 1: xem xong và nhận thưởng
        var first = await IssueAsync(player);
        await StartAsync(first.Secret);
        await RewindStartAsync(first.Id, 30);
        await CompleteAsync(first.Secret);
        Assert.Equal(HttpStatusCode.OK, (await player.PostAsync($"/api/v1/ads/tickets/{first.Id}/claim", null)).StatusCode);

        // Lượt 2: xin vé rồi bỏ; xin vé mới thì vé bỏ dở hết hiệu lực, không giữ chỗ
        var abandoned = await IssueAsync(player);
        var second = await IssueAsync(player);
        Assert.Equal("Expired", await StatusAsync(player, abandoned.Id));
        Assert.Equal(0, second.Body.GetProperty("remainingToday").GetInt32());
        await StartAsync(second.Secret);
        await RewindStartAsync(second.Id, 30);
        await CompleteAsync(second.Secret);
        await player.PostAsync($"/api/v1/ads/tickets/{second.Id}/claim", null);

        var third = await IssueRawAsync(player);
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("AD_DAILY_LIMIT", await third.CodeAsync());

        // Vé bỏ dở trên web báo hết hạn
        Assert.Equal("AD_TICKET_EXPIRED", await (await StartAsync(abandoned.Secret)).CodeAsync());
    }

    [Fact]
    public async Task Disabled_ads_refuse_new_tickets_and_starts()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(player);

        await ConfigureAsync(enabled: "false");
        var issue = await IssueRawAsync(player);
        Assert.Equal(HttpStatusCode.Forbidden, issue.StatusCode);
        Assert.Equal("ADS_DISABLED", await issue.CodeAsync());
        Assert.Equal("ADS_DISABLED", await (await StartAsync(ticket.Secret)).CodeAsync());

        await ConfigureAsync();
    }

    [Fact]
    public async Task Other_players_cannot_see_or_claim_a_ticket()
    {
        await ConfigureAsync();
        var owner = factory.As(await factory.CreateClient().RegisterAsync());
        var other = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(owner);
        await StartAsync(ticket.Secret);
        await RewindStartAsync(ticket.Id, 30);
        await CompleteAsync(ticket.Secret);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/ads/tickets/{ticket.Id}")).StatusCode);
        var steal = await other.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null);
        Assert.Equal(HttpStatusCode.NotFound, steal.StatusCode);
        Assert.Equal("Completed", await StatusAsync(owner, ticket.Id));

        // Không đăng nhập thì không xin vé, không xem, không nhận được
        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await IssueRawAsync(anonymous)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null)).StatusCode);
    }

    [Fact]
    public async Task Expired_ticket_cannot_be_started_completed_or_claimed()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(player);
        await StartAsync(ticket.Secret);
        await RewindStartAsync(ticket.Id, 30);
        await CompleteAsync(ticket.Secret);
        await ExecAsync("update ad_tickets set expires_at = now() - interval '1 second' where id = @id", ("id", Guid.Parse(ticket.Id)));

        var claim = await player.PostAsync($"/api/v1/ads/tickets/{ticket.Id}/claim", null);
        Assert.Equal(HttpStatusCode.Gone, claim.StatusCode);
        Assert.Equal("AD_TICKET_EXPIRED", await claim.CodeAsync());
        Assert.Equal("Expired", await StatusAsync(player, ticket.Id));
        Assert.Equal("AD_TICKET_EXPIRED", await (await CompleteAsync(ticket.Secret)).CodeAsync());
    }

    [Fact]
    public async Task Bad_input_and_unknown_tickets_are_refused()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());

        var purpose = await IssueRawAsync(player, "free_gems");
        Assert.Equal(HttpStatusCode.BadRequest, purpose.StatusCode);
        Assert.Equal("AD_PURPOSE_INVALID", await purpose.CodeAsync());

        Assert.Equal("AD_TICKET_NOT_FOUND", await (await StartAsync("not-a-real-ticket")).CodeAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await StartAsync("not-a-real-ticket")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await StartAsync("")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.GetAsync($"/api/v1/ads/tickets/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Ticket_is_stored_only_as_its_hash()
    {
        await ConfigureAsync();
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(player);

        await using var cmd = Db.CreateCommand("select ticket_hash from ad_tickets where id = @id");
        cmd.Parameters.AddWithValue("id", Guid.Parse(ticket.Id));
        byte[] stored = (byte[])(await cmd.ExecuteScalarAsync())!;
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(ticket.Secret)), stored);
        Assert.DoesNotContain(ticket.Secret, Encoding.UTF8.GetString(stored));
        Assert.True(ticket.Secret.Length >= 40);
    }

    [Theory]
    [InlineData("ads.enabled", "maybe")]
    [InlineData("ads.dailyLimit", "0")]
    [InlineData("ads.dailyLimit", "51")]
    [InlineData("ads.watchSeconds", "2")]
    [InlineData("ads.ticketMinutes", "abc")]
    [InlineData("ads.directLinkUrl", "http://insecure.example.com")]
    [InlineData("ads.directLinkUrl", "javascript:alert(1)")]
    public async Task Admin_cannot_save_bad_ads_settings(string key, string value)
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await ExecAsync("update players set role = 'admin' where id = @p", ("p", Guid.Parse(admin.PlayerId)));
        var client = factory.As(await factory.AdminLoginAsync(admin));

        var response = await client.PutAsJsonAsync("/api/v1/admin/config", new { key, value });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("CONFIG_VALUE_INVALID", await response.CodeAsync());
    }

    [Fact]
    public async Task Admin_can_switch_ads_off_and_clear_the_link()
    {
        await ConfigureAsync();
        var admin = await factory.CreateClient().RegisterAsync();
        await ExecAsync("update players set role = 'admin' where id = @p", ("p", Guid.Parse(admin.PlayerId)));
        var client = factory.As(await factory.AdminLoginAsync(admin));

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/admin/config", new { key = "ads.directLinkUrl", value = "" })).StatusCode);
        var player = factory.As(await factory.CreateClient().RegisterAsync());
        var ticket = await IssueAsync(player);
        Assert.Equal("", (await (await StartAsync(ticket.Secret)).JsonAsync()).GetProperty("adUrl").GetString());

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/admin/config", new { key = "ads.enabled", value = "false" })).StatusCode);
        Assert.Equal("ADS_DISABLED", await (await IssueRawAsync(player)).CodeAsync());

        var stats = await (await client.GetAsync("/api/v1/admin/stats/daily")).JsonAsync();
        Assert.True(stats.GetProperty("days")[stats.GetProperty("days").GetArrayLength() - 1].GetProperty("ads").GetProperty("issued").GetInt64() >= 1);

        await ConfigureAsync();
    }
}
