using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>
/// Phiên admin tách khỏi phiên game (claim kind) và thu hồi token (claim tv so với players.token_version /
/// admin_token_version, migration 019).
/// </summary>
[Collection("api")]
public sealed class AdminTokenTests(LumiApiFactory factory)
{
    private async Task ExecAsync(string sql, string playerId)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        cmd.Parameters.AddWithValue("p", Guid.Parse(playerId));
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<ApiHelpers.Auth> NewAdminAccountAsync()
    {
        var account = await factory.CreateClient().RegisterAsync();
        await ExecAsync("update players set role = 'admin' where id = @p", account.PlayerId);
        return account;
    }

    private static Task<HttpResponseMessage> AdminLogin(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/v1/admin/login", new { username, password });

    private static async Task<ApiHelpers.Auth> GameLoginAsync(HttpClient client, string username)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = "password123" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ApiHelpers.Auth>())!;
    }

    private static Dictionary<string, string> Claims(string token) =>
        new JsonWebToken(token).Claims.ToDictionary(c => c.Type, c => c.Value);

    [Fact]
    public async Task Admin_login_gives_a_short_admin_token_that_works_only_on_admin_routes()
    {
        var account = await NewAdminAccountAsync();
        var response = await AdminLogin(factory.CreateClient(), account.Username, "password123");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var admin = (await response.Content.ReadFromJsonAsync<ApiHelpers.Auth>())!;

        var claims = Claims(admin.AccessToken);
        Assert.Equal("admin", claims["kind"]);
        Assert.Equal("0", claims["tv"]);

        // Hạn khoảng 8 giờ (Jwt:AdminLifetimeHours mặc định)
        var hours = (DateTimeOffset.Parse(admin.ExpiresAt, CultureInfo.InvariantCulture) - DateTimeOffset.UtcNow).TotalHours;
        Assert.InRange(hours, 7.9, 8.01);

        var client = factory.As(admin);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/config")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/players")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        // API gameplay không nhận token admin
        var save = await client.GetAsync("/api/v1/saves/me");
        Assert.Equal(HttpStatusCode.Forbidden, save.StatusCode);
        Assert.Equal("ADMIN_TOKEN_NOT_ALLOWED", await save.CodeAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Game_token_of_an_admin_cannot_use_admin_routes()
    {
        var account = await NewAdminAccountAsync();
        var game = await GameLoginAsync(factory.CreateClient(), account.Username);
        Assert.Equal("player", Claims(game.AccessToken)["kind"]);

        var response = await factory.As(game).GetAsync("/api/v1/admin/config");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("ADMIN_TOKEN_REQUIRED", await response.CodeAsync());

        // Token game vẫn chơi được bình thường
        Assert.Equal(HttpStatusCode.OK, (await factory.As(game).GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Admin_login_refuses_players_and_wrong_passwords()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var notAdmin = await AdminLogin(factory.CreateClient(), player.Username, "password123");
        Assert.Equal(HttpStatusCode.Forbidden, notAdmin.StatusCode);
        Assert.Equal("FORBIDDEN", await notAdmin.CodeAsync());

        var account = await NewAdminAccountAsync();
        var wrong = await AdminLogin(factory.CreateClient(), account.Username, "wrong-password");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("INVALID_CREDENTIALS", await wrong.CodeAsync());

        var unknown = await AdminLogin(factory.CreateClient(), "nobody_" + Guid.NewGuid().ToString("N")[..8], "password123");
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Fact]
    public async Task Game_logout_revokes_every_game_token_but_not_the_admin_token()
    {
        var account = await NewAdminAccountAsync();
        var first = await GameLoginAsync(factory.CreateClient(), account.Username);
        var admin = await factory.AdminLoginAsync(account);

        Assert.Equal(HttpStatusCode.NoContent, (await factory.As(account).PostAsync("/api/v1/auth/logout", null)).StatusCode);

        // Mọi token game cấp trước đó (token lúc đăng ký và lúc đăng nhập) đều chết
        foreach (var old in new[] { account, first })
        {
            var response = await factory.As(old).GetAsync("/api/v1/gems/me");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("TOKEN_REVOKED", await response.CodeAsync());
        }

        // Token admin không bị ảnh hưởng; đăng nhập lại thì có token game mới dùng được
        Assert.Equal(HttpStatusCode.OK, (await factory.As(admin).GetAsync("/api/v1/admin/config")).StatusCode);
        var again = await GameLoginAsync(factory.CreateClient(), account.Username);
        Assert.Equal("1", Claims(again.AccessToken)["tv"]);
        Assert.Equal(HttpStatusCode.OK, (await factory.As(again).GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Admin_logout_revokes_admin_tokens_but_not_game_tokens()
    {
        var account = await NewAdminAccountAsync();
        var admin = await factory.AdminLoginAsync(account);

        // Token admin không đăng xuất phiên game, và token game không gọi được /admin/logout
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(account).PostAsync("/api/v1/admin/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(admin).PostAsync("/api/v1/auth/logout", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await factory.As(admin).PostAsync("/api/v1/admin/logout", null)).StatusCode);

        var revoked = await factory.As(admin).GetAsync("/api/v1/admin/config");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Equal("TOKEN_REVOKED", await revoked.CodeAsync());

        Assert.Equal(HttpStatusCode.OK, (await factory.As(account).GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Removing_admin_rights_revokes_the_old_admin_token()
    {
        var boss = await factory.AdminLoginAsync(await NewAdminAccountAsync());
        var other = await NewAdminAccountAsync();
        var otherAdmin = await factory.AdminLoginAsync(other);

        var demote = await factory.As(boss).PostAsJsonAsync($"/api/v1/admin/players/{other.PlayerId}/role", new { role = "player" });
        Assert.Equal(HttpStatusCode.OK, demote.StatusCode);

        var response = await factory.As(otherAdmin).GetAsync("/api/v1/admin/config");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("TOKEN_REVOKED", await response.CodeAsync());

        // Token game của người bị hạ quyền vẫn chơi được
        Assert.Equal(HttpStatusCode.OK, (await factory.As(other).GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Suspending_revokes_game_tokens_and_unsuspending_needs_a_new_login()
    {
        var admin = await factory.AdminLoginAsync(await NewAdminAccountAsync());
        var player = await factory.CreateClient().RegisterAsync();

        Assert.Equal(HttpStatusCode.OK,
            (await factory.As(admin).PostAsJsonAsync($"/api/v1/admin/players/{player.PlayerId}/suspend", new { reason = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.As(player).GetAsync("/api/v1/gems/me")).StatusCode);

        Assert.Equal(HttpStatusCode.OK,
            (await factory.As(admin).PostAsync($"/api/v1/admin/players/{player.PlayerId}/unsuspend", null)).StatusCode);
        var stale = await factory.As(player).GetAsync("/api/v1/gems/me");
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        Assert.Equal("TOKEN_REVOKED", await stale.CodeAsync());
    }

    // Token ký đúng khóa nhưng cấp trước bản này (không có kind / tv): coi như đã thu hồi, phải đăng nhập lại
    [Fact]
    public async Task Tokens_without_kind_or_version_claims_are_rejected()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var handler = new JsonWebTokenHandler();
        string Sign(params Claim[] extra) => handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "lumi",
            Audience = "lumi-client",
            Expires = DateTime.UtcNow.AddHours(1),
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", player.PlayerId), new Claim("name", player.Username), new Claim("role", "player")
            }.Concat(extra)),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("test-only-key-0123456789abcdef0123456789")),
                SecurityAlgorithms.HmacSha256)
        });

        foreach (string token in new[]
                 {
                     Sign(),
                     Sign(new Claim("kind", "player")),
                     Sign(new Claim("tv", "0")),
                     Sign(new Claim("kind", "superuser"), new Claim("tv", "0")),
                     Sign(new Claim("kind", "player"), new Claim("tv", "7"))
                 })
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var response = await client.GetAsync("/api/v1/gems/me");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("TOKEN_REVOKED", await response.CodeAsync());
        }

        // Cùng cách ký nhưng đủ claim đúng version thì qua: chứng minh các token trên bị từ chối vì thiếu / sai claim
        var ok = factory.CreateClient();
        ok.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", Sign(new Claim("kind", "player"), new Claim("tv", "0")));
        Assert.Equal(HttpStatusCode.OK, (await ok.GetAsync("/api/v1/gems/me")).StatusCode);
    }

    [Fact]
    public async Task Player_session_of_admin_account_cannot_read_admin_dashboard_or_wallets()
    {
        var account = await NewAdminAccountAsync();
        var player = factory.As(await GameLoginAsync(factory.CreateClient(), account.Username));
        foreach (var route in new[] { "dashboard/accounts?from=2003-02-01&to=2003-02-01", "commerce/wallets", "config/history", "notices" })
            Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync("/api/v1/admin/" + route)).StatusCode);
    }
}
