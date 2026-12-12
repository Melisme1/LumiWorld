using System.Net;
using System.Net.Http.Json;
using Lumi.Api.Features.Config;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>
/// Kho video giới thiệu ngoài wwwroot (site.media.baseUrl, migration 023): admin đặt link https,
/// /api/v1/site/info trả link, CSP của trang web thêm đúng nguồn đó vào media-src. Kèm SEO cơ bản (robots, favicon).
/// </summary>
[Collection("api")]
public sealed class SiteMediaTests(LumiApiFactory factory)
{
    private const string Key = "site.media.baseUrl";

    private async Task SetDirectAsync(string value)
    {
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update game_config set value = @v where key = @k");
        cmd.Parameters.AddWithValue("k", Key);
        cmd.Parameters.AddWithValue("v", value);
        await cmd.ExecuteNonQueryAsync();
        factory.Services.GetRequiredService<GameConfigService>().Invalidate();
    }

    private async Task<HttpClient> AdminAsync()
    {
        var admin = await factory.CreateClient().RegisterAsync();
        await using var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set role = 'admin' where id = @p");
        cmd.Parameters.AddWithValue("p", Guid.Parse(admin.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return factory.As(await factory.AdminLoginAsync(admin));
    }

    private HttpClient NoRedirectClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Empty_media_link_keeps_the_strict_csp()
    {
        await SetDirectAsync("");

        var info = await (await factory.CreateClient().GetAsync("/api/v1/site/info")).JsonAsync();
        Assert.Equal(System.Text.Json.JsonValueKind.Null, info.GetProperty("mediaBaseUrl").ValueKind);

        var page = await NoRedirectClient().GetAsync("/");
        Assert.DoesNotContain("media-src", page.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Admin_sets_media_link_and_csp_allows_only_that_origin()
    {
        await SetDirectAsync("");
        var admin = await AdminAsync();

        var set = await admin.PutAsJsonAsync("/api/v1/admin/config", new { key = Key, value = "https://cdn.example.com/lumi/videos/" });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);

        var info = await (await factory.CreateClient().GetAsync("/api/v1/site/info")).JsonAsync();
        Assert.Equal("https://cdn.example.com/lumi/videos", info.GetProperty("mediaBaseUrl").GetString());

        foreach (string path in new[] { "/", "/huong-dan/", "/khong-co-trang-nay" })
        {
            string csp = (await NoRedirectClient().GetAsync(path)).Headers.GetValues("Content-Security-Policy").Single();
            Assert.Contains("media-src 'self' https://cdn.example.com", csp);
            Assert.DoesNotContain("/lumi/videos", csp);
            Assert.Contains("script-src 'self'", csp);
        }

        // Xoá link: trang quay về ảnh poster, CSP không còn nguồn ngoài
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/v1/admin/config", new { key = Key, value = "" })).StatusCode);
        string after = (await NoRedirectClient().GetAsync("/")).Headers.GetValues("Content-Security-Policy").Single();
        Assert.DoesNotContain("cdn.example.com", after);
    }

    [Theory]
    [InlineData("http://cdn.example.com/videos")]
    [InlineData("https://cdn.example.com/videos?sig=1")]
    [InlineData("https://cdn.example.com/videos#a")]
    [InlineData("https://cdn.example.com/a b")]
    [InlineData("https://cdn.example.com/'; script-src *")]
    [InlineData("javascript:alert(1)")]
    [InlineData("cdn.example.com/videos")]
    public async Task Bad_media_links_are_refused(string value)
    {
        await SetDirectAsync("");
        var admin = await AdminAsync();

        var response = await admin.PutAsJsonAsync("/api/v1/admin/config", new { key = Key, value });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string csp = (await NoRedirectClient().GetAsync("/")).Headers.GetValues("Content-Security-Policy").Single();
        Assert.DoesNotContain("media-src", csp);
    }

    [Fact]
    public async Task Robots_and_icons_are_served()
    {
        var client = NoRedirectClient();

        var robots = await client.GetAsync("/robots.txt");
        Assert.Equal(HttpStatusCode.OK, robots.StatusCode);
        string text = await robots.Content.ReadAsStringAsync();
        Assert.Contains("Disallow: /admin/", text);
        Assert.Contains("Disallow: /api/", text);
        Assert.Contains("Disallow: /topup/", text);

        foreach (string path in new[] { "/favicon.ico", "/assets/img/favicon.svg", "/assets/img/apple-touch-icon.png", "/assets/img/og-cover.jpg" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/", "<link rel=\"canonical\" href=\"/\">")]
    [InlineData("/huong-dan/", "<link rel=\"canonical\" href=\"/huong-dan/\">")]
    public async Task Public_pages_have_canonical_and_share_tags(string path, string canonical)
    {
        string html = await (await NoRedirectClient().GetAsync(path)).Content.ReadAsStringAsync();

        Assert.Contains("<html lang=\"vi\">", html);
        Assert.Contains(canonical, html);
        Assert.Contains("og:image\" content=\"/assets/img/og-cover.jpg\"", html);
        Assert.Contains("twitter:card", html);
        Assert.DoesNotContain("noindex", html);
    }

    [Fact]
    public async Task Not_found_page_is_noindex_without_canonical()
    {
        string html = await (await NoRedirectClient().GetAsync("/khong-co-trang-nay")).Content.ReadAsStringAsync();

        Assert.Contains("noindex", html);
        Assert.DoesNotContain("rel=\"canonical\"", html);
    }
}
