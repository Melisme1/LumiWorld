using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Admin quản lý người chơi: tìm, khóa / mở khóa (có hiệu lực ngay với token cũ), đổi quyền.</summary>
[Collection("api")]
public sealed class AdminPlayerTests(LumiApiFactory factory)
{
    private async Task<ApiHelpers.Auth> AdminAsync()
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>()
            .CreateCommand("update players set role = 'admin' where id = @p");
        cmd.Parameters.AddWithValue("p", Guid.Parse(admin.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return await factory.AdminLoginAsync(admin);
    }

    private Task<HttpResponseMessage> PostAsync(ApiHelpers.Auth who, string url, object? body = null) =>
        factory.As(who).PostAsJsonAsync(url, body ?? new { });

    private async Task<long> LogCountAsync(string action, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "select count(*) from action_log where action = @a and details ->> 'playerId' = @p");
        cmd.Parameters.AddWithValue("a", action);
        cmd.Parameters.AddWithValue("p", playerId);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Players_cannot_use_admin_player_tools()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var other = await factory.CreateClient().RegisterAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(player).GetAsync("/api/v1/admin/players")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(player, $"/api/v1/admin/players/{other.PlayerId}/suspend")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await PostAsync(player, $"/api/v1/admin/players/{player.PlayerId}/role", new { role = "admin" })).StatusCode);
    }

    [Fact]
    public async Task Admin_finds_players_by_name()
    {
        var admin = await AdminAsync();
        var target = await factory.CreateClient().RegisterAsync();

        var found = await (await factory.As(admin).GetAsync(
            "/api/v1/admin/players?search=" + target.Username.ToUpperInvariant())).JsonAsync();
        var item = Assert.Single(found.GetProperty("items").EnumerateArray());
        Assert.Equal(target.PlayerId, item.GetProperty("playerId").GetString());
        Assert.Equal("player", item.GetProperty("role").GetString());
        Assert.False(item.GetProperty("isSuspended").GetBoolean());

        // % không phải ký tự đại diện
        var none = await (await factory.As(admin).GetAsync("/api/v1/admin/players?search=%25%25%25")).JsonAsync();
        Assert.Empty(none.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Suspension_blocks_the_old_token_at_once_and_unsuspend_restores_it()
    {
        var admin = await AdminAsync();
        var target = await factory.CreateClient().RegisterAsync();
        var targetClient = factory.As(target);
        Assert.Equal(HttpStatusCode.OK, (await targetClient.GetAsync("/api/v1/trades/incoming")).StatusCode);

        var suspend = await PostAsync(admin, $"/api/v1/admin/players/{target.PlayerId}/suspend", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);
        Assert.True((await suspend.JsonAsync()).GetProperty("isSuspended").GetBoolean());
        Assert.Equal(1, await LogCountAsync("admin.suspend", target.PlayerId));

        // Token cũ còn hạn nhưng bị từ chối ngay
        var blocked = await targetClient.GetAsync("/api/v1/trades/incoming");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED", await blocked.CodeAsync());

        var login = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { username = target.Username, password = "password123" });
        Assert.Equal("ACCOUNT_SUSPENDED", await login.CodeAsync());

        var listed = await (await factory.As(admin).GetAsync("/api/v1/admin/players?suspended=true&pageSize=50")).JsonAsync();
        Assert.Contains(listed.GetProperty("items").EnumerateArray(), i => i.GetProperty("playerId").GetString() == target.PlayerId);

        // Mở khóa: token cũ đã bị thu hồi lúc khóa (token_version tăng), đăng nhập lại thì chơi tiếp được
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(admin, $"/api/v1/admin/players/{target.PlayerId}/unsuspend")).StatusCode);
        var stale = await targetClient.GetAsync("/api/v1/trades/incoming");
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        Assert.Equal("TOKEN_REVOKED", await stale.CodeAsync());

        var relogin = await (await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new { username = target.Username, password = "password123" })).Content.ReadFromJsonAsync<ApiHelpers.Auth>();
        Assert.Equal(HttpStatusCode.OK, (await factory.As(relogin!).GetAsync("/api/v1/trades/incoming")).StatusCode);
    }

    [Fact]
    public async Task Role_changes_follow_the_safety_rules()
    {
        var admin = await AdminAsync();
        var target = await factory.CreateClient().RegisterAsync();
        string url = $"/api/v1/admin/players/{target.PlayerId}";

        // Không tự khóa, không tự đổi quyền: luôn còn ít nhất một admin
        Assert.Equal("ADMIN_SELF", await (await PostAsync(admin, $"/api/v1/admin/players/{admin.PlayerId}/suspend")).CodeAsync());
        Assert.Equal("ADMIN_SELF",
            await (await PostAsync(admin, $"/api/v1/admin/players/{admin.PlayerId}/role", new { role = "player" })).CodeAsync());
        Assert.Equal("BAD_REQUEST", await (await PostAsync(admin, url + "/role", new { role = "owner" })).CodeAsync());

        var promote = await PostAsync(admin, url + "/role", new { role = "admin" });
        Assert.Equal("admin", (await promote.JsonAsync()).GetProperty("role").GetString());
        // Token game của admin mới không dùng cho trang admin; phải đăng nhập /api/v1/admin/login
        Assert.Equal("ADMIN_TOKEN_REQUIRED", await (await factory.As(target).GetAsync("/api/v1/admin/config")).CodeAsync());
        var targetAdmin = await factory.AdminLoginAsync(target);
        Assert.Equal(HttpStatusCode.OK, (await factory.As(targetAdmin).GetAsync("/api/v1/admin/config")).StatusCode);
        Assert.Equal(1, await LogCountAsync("admin.role", target.PlayerId));

        // Admin khác phải bị gỡ quyền trước khi khóa
        Assert.Equal("ADMIN_TARGET_IS_ADMIN", await (await PostAsync(admin, url + "/suspend")).CodeAsync());

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(admin, url + "/role", new { role = "player" })).StatusCode);
        // Bị gỡ quyền: token admin cũ bị thu hồi ngay
        Assert.Equal("TOKEN_REVOKED", await (await factory.As(targetAdmin).GetAsync("/api/v1/admin/config")).CodeAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(target).GetAsync("/api/v1/admin/config")).StatusCode);

        // Tài khoản đang bị khóa không được cấp quyền admin
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(admin, url + "/suspend")).StatusCode);
        Assert.Equal("ADMIN_TARGET_SUSPENDED", await (await PostAsync(admin, url + "/role", new { role = "admin" })).CodeAsync());

        Assert.Equal("NOT_FOUND", await (await PostAsync(admin, $"/api/v1/admin/players/{Guid.NewGuid()}/unsuspend")).CodeAsync());
    }

    [Fact]
    public async Task Expiry_uses_database_time_and_old_credentials_stay_revoked()
    {
        var admin=await AdminAsync();
        var target=await factory.CreateClient().RegisterAsync();
        string path="/api/v1/admin/players/"+target.PlayerId;
        var lookup=await (await factory.As(admin).GetAsync("/api/v1/admin/players?search="+target.PlayerId)).JsonAsync();
        var original=Assert.Single(lookup.GetProperty("items").EnumerateArray()).GetProperty("version").GetString();
        Assert.Equal(20,lookup.GetProperty("pageSize").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest,(await PostAsync(admin,path+"/suspend",
            new {reason="expired",until=DateTimeOffset.UtcNow.AddHours(-1)})).StatusCode);
        var locked=await PostAsync(admin,path+"/suspend",new {reason="QA",until=DateTimeOffset.UtcNow.AddMinutes(1),version=original});
        locked.EnsureSuccessStatusCode();
        var credentials=new {username=target.Username,password="password123"};
        var client=factory.CreateClient();
        Assert.Equal("ACCOUNT_SUSPENDED",await (await client.PostAsJsonAsync("/api/v1/auth/login",credentials)).CodeAsync());
        await using var expire=factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set suspended_until=now()-interval '1 second' where id=@p");
        expire.Parameters.AddWithValue("p",Guid.Parse(target.PlayerId));
        await expire.ExecuteNonQueryAsync();
        Assert.True((await client.PostAsJsonAsync("/api/v1/auth/login",credentials)).IsSuccessStatusCode);
        Assert.False((await factory.As(target).GetAsync("/api/v1/trades/incoming")).IsSuccessStatusCode);
        (await PostAsync(admin,path+"/suspend",new {reason="newer"})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await PostAsync(admin,path+"/unsuspend",new {reason="stale",version=original})).StatusCode);
        Assert.Equal("ACCOUNT_SUSPENDED",await (await client.PostAsJsonAsync("/api/v1/auth/login",credentials)).CodeAsync());
    }

    [Fact]
    public async Task Case_transitions_reject_stale_and_cross_player_actions()
    {
        var admin=await AdminAsync();
        var player=await factory.CreateClient().RegisterAsync();
        var other=await factory.CreateClient().RegisterAsync();
        string path="/api/v1/admin/players/"+player.PlayerId+"/cases";
        Assert.Equal(HttpStatusCode.Forbidden,(await PostAsync(player,path,new {status="new",reason="none"})).StatusCode);
        var created=await (await PostAsync(admin,path,new {status="new",reason="QA"})).JsonAsync();
        path+="/"+created.GetProperty("caseId").GetString();
        var skip=new {status="resolved",reason="skip",revision=1};
        Assert.Equal(HttpStatusCode.Conflict,(await PostAsync(admin,path,skip)).StatusCode);
        var review=new {status="review",reason="review",revision=1};
        (await PostAsync(admin,path,review)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await PostAsync(admin,path,review)).StatusCode);
        async Task<string> Action(string id)
        {
            (await PostAsync(admin,"/api/v1/admin/players/"+id+"/suspend",new {reason="QA"})).EnsureSuccessStatusCode();
            var day=DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd");
            var logs=await (await factory.As(admin).GetAsync(
                $"/api/v1/admin/dashboard/history?from={day}&to={day}&target={id}&actor={admin.Username}&kind=ok&period=true")).JsonAsync();
            var entry=logs.GetProperty("items")[0];
            Assert.True(entry.GetProperty("after").GetProperty("Suspended").GetBoolean());
            return entry.GetProperty("logId").GetString()!;
        }
        var wrong=await Action(other.PlayerId);
        Assert.Equal(HttpStatusCode.Conflict,(await PostAsync(admin,path,new {revision=2,status="resolved",reason="QA",actionId=wrong})).StatusCode);
        var correct=await Action(player.PlayerId);
        (await PostAsync(admin,path,new {revision=2,status="resolved",reason="QA",actionId=correct})).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await PostAsync(admin,path,new {revision=3,status="dismissed",reason="QA"})).StatusCode);
        Assert.Equal(2,await LogCountAsync("admin.case.update",player.PlayerId));
    }

    [Fact]
    public async Task Failed_audit_write_rolls_back_suspension_and_token_change()
    {
        var admin = await AdminAsync();
        var target = await factory.CreateClient().RegisterAsync();
        // Only the generated test target is affected. Exercise the real commit path.
        // The table owner adds and drops the test constraint; the API itself still runs as lumi_app.
        var id = Guid.Parse(target.PlayerId);
        await using var owner = new NpgsqlConnection(LumiApiFactory.OwnerConnectionString);
        await owner.OpenAsync();
        await using var install = new NpgsqlCommand($"""
            alter table action_log add constraint qa_audit_failure
            check (action <> 'admin.suspend' or details->>'playerId' <> '{id:D}') not valid
            """, owner);
        await install.ExecuteNonQueryAsync();
        try
        {
            var response = await PostAsync(admin, $"/api/v1/admin/players/{id}/suspend", new { reason = "audit QA" });
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.DoesNotContain("qa_audit_failure", await response.Content.ReadAsStringAsync());
            Assert.Equal(0, await LogCountAsync("admin.suspend", target.PlayerId));
            Assert.Equal(HttpStatusCode.OK, (await factory.As(target).GetAsync("/api/v1/trades/incoming")).StatusCode);
        }
        finally
        {
            await using var cleanup = new NpgsqlCommand("alter table action_log drop constraint if exists qa_audit_failure", owner);
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
