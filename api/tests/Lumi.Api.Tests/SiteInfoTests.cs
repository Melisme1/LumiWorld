using System.Net;
using System.Net.Http.Json;
using Lumi.Api.Features.Config;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Thông tin bản tải cho trang /tai-game/ (migration 020, GET /api/v1/site/info, không được sửa qua /admin/config).</summary>
[Collection("api")]
public sealed class SiteInfoTests(LumiApiFactory factory)
{
    private const string Sha = "3f2a9c1e5b7d4e8a9c217d4e5f6a8b903f2a9c1e5b7d4e8a9c217d4e5f6a8b90";

    private async Task ClearAsync()
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update game_config set value = case when key = 'site.download.sizeBytes' then '0' else '' end " +
            "where key like 'site.download.%'");
        await cmd.ExecuteNonQueryAsync();
        factory.Services.GetRequiredService<GameConfigService>().Invalidate();
    }

    private async Task<ApiHelpers.Auth> AdminAsync()
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set role = 'admin' where id = @p");
        cmd.Parameters.AddWithValue("p", Guid.Parse(admin.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return await factory.AdminLoginAsync(admin);
    }

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, string key, string value) =>
        client.PutAsJsonAsync("/api/v1/admin/config", new { key, value });

    [Fact]
    public async Task Empty_info_is_not_available_and_needs_no_token()
    {
        await ClearAsync();

        var response = await factory.CreateClient().GetAsync("/api/v1/site/info");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var info = await response.JsonAsync();
        Assert.False(info.GetProperty("available").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, info.GetProperty("downloadUrl").ValueKind);
        Assert.Equal(0, info.GetProperty("sizeBytes").GetInt64());
    }

    [Fact]
    public async Task Even_valid_download_metadata_is_read_only_and_legacy_data_remains_readable()
    {
        await ClearAsync();
        var admin = factory.As(await AdminAsync());

        var values = new Dictionary<string, string>
        {
            ["site.download.version"] = "1.0.0-beta",
            ["site.download.releasedAt"] = "2026-12-20",
            ["site.download.url"] = "https://example.com/LumiWorld_PC.zip",
            ["site.download.sizeBytes"] = "734003200",
            ["site.download.sha256"] = Sha.ToUpperInvariant(),
            ["site.download.minSpecs"] = "Windows 10 64-bit\n8 GB RAM",
            ["site.download.changelog"] = "- Bản beta đầu tiên"
        };
        foreach (var (key, value) in values)
        {
            Assert.Equal("CONFIG_VALUE_INVALID",await (await SetAsync(admin,key,value)).CodeAsync());
            await using var seed=factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
                "update game_config set value=@value where key=@key");
            seed.Parameters.AddWithValue("value",value);
            seed.Parameters.AddWithValue("key",key);
            await seed.ExecuteNonQueryAsync();
        }
        factory.Services.GetRequiredService<GameConfigService>().Invalidate();

        var info = await (await factory.CreateClient().GetAsync("/api/v1/site/info")).JsonAsync();
        Assert.True(info.GetProperty("available").GetBoolean());
        Assert.Equal("1.0.0-beta", info.GetProperty("version").GetString());
        Assert.Equal("2026-12-20", info.GetProperty("releasedAt").GetString());
        Assert.Equal("https://example.com/LumiWorld_PC.zip", info.GetProperty("downloadUrl").GetString());
        Assert.Equal(734003200, info.GetProperty("sizeBytes").GetInt64());
        Assert.Equal(Sha, info.GetProperty("sha256").GetString());
        Assert.Equal("Windows 10 64-bit\n8 GB RAM", info.GetProperty("minSpecs").GetString());
        Assert.Equal("- Bản beta đầu tiên", info.GetProperty("changelog").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(admin, "site.download.url", "")).StatusCode);
        await ClearAsync();
    }

    [Theory]
    [InlineData("site.download.url", "http://example.com/game.zip")]
    [InlineData("site.download.url", "javascript:alert(1)")]
    [InlineData("site.download.url", "not a link")]
    [InlineData("site.download.sha256", "abc123")]
    [InlineData("site.download.sha256", "zz2a9c1e5b7d4e8a9c217d4e5f6a8b903f2a9c1e5b7d4e8a9c217d4e5f6a8b90")]
    [InlineData("site.download.sizeBytes", "-1")]
    [InlineData("site.download.sizeBytes", "1.5")]
    [InlineData("site.download.sizeBytes", "")]
    [InlineData("site.download.releasedAt", "20/12/2026")]
    public async Task Bad_values_are_refused(string key, string value)
    {
        var admin = factory.As(await AdminAsync());

        var response = await SetAsync(admin, key, value);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("CONFIG_VALUE_INVALID", await response.CodeAsync());
    }

    [Fact]
    public async Task Too_long_text_and_unknown_site_keys_are_refused()
    {
        var admin = factory.As(await AdminAsync());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await SetAsync(admin, "site.download.changelog", new string('x', 4001))).StatusCode);
        var unknown = await SetAsync(admin, "site.download.other", "x");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Players_cannot_change_site_info()
    {
        var player = await factory.CreateClient().RegisterAsync();

        var response = await SetAsync(factory.As(player), "site.download.url", "https://evil.example/x.zip");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SetAsync(factory.CreateClient(), "site.download.url", "https://evil.example/x.zip")).StatusCode);
    }
}
