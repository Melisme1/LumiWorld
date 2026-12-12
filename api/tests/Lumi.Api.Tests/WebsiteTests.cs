using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lumi.Api.Tests;

/// <summary>Website ở "/" (wwwroot): trang chủ, trang con dạng thư mục, trang 404, cache asset; /admin, /topup, /api không đổi.</summary>
[Collection("api")]
public sealed class WebsiteTests(LumiApiFactory factory)
{
    private HttpClient NoRedirectClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Home_page_is_html_with_csp()
    {
        var page = await NoRedirectClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.Contains("LumiWorld", await page.Content.ReadAsStringAsync());
        string csp = page.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Equal("no-cache", page.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/dang-nhap", "/dang-nhap/")]
    [InlineData("/tai-khoan", "/tai-khoan/")]
    [InlineData("/huong-dan", "/huong-dan/")]
    [InlineData("/dang-nhap?next=/tai-khoan/", "/dang-nhap/?next=/tai-khoan/")]
    public async Task Page_without_trailing_slash_redirects(string path, string location)
    {
        var response = await NoRedirectClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(location, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/dang-nhap/")]
    [InlineData("/tai-khoan/")]
    [InlineData("/huong-dan/")]
    [InlineData("/xep-hang/")]
    [InlineData("/chinh-sach/")]
    public async Task Sub_pages_are_served(string path)
    {
        var page = await NoRedirectClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Theory]
    [InlineData("/khong-co-trang-nay")]
    [InlineData("/khong-co/")]
    [InlineData("/assets/img/khong-co.png")]
    public async Task Unknown_web_path_returns_404_page(string path)
    {
        var response = await NoRedirectClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Không tìm thấy trang", await response.Content.ReadAsStringAsync());
        Assert.Contains("script-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Unknown_api_path_is_still_problem_json()
    {
        var response = await NoRedirectClient().GetAsync("/api/v1/khong-co");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("NOT_FOUND", await response.CodeAsync());
    }

    [Fact]
    public async Task Admin_and_topup_pages_still_work()
    {
        var client = NoRedirectClient();
        foreach (string path in new[] { "/admin/", "/topup/" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Versioned_assets_are_cached_and_plain_ones_are_not()
    {
        var client = NoRedirectClient();

        var versioned = await client.GetAsync("/assets/css/site.css?v=6");
        Assert.Equal(HttpStatusCode.OK, versioned.StatusCode);
        Assert.Equal(TimeSpan.FromDays(7), versioned.Headers.CacheControl?.MaxAge);

        var plain = await client.GetAsync("/assets/js/api.js");
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.True(plain.Headers.CacheControl?.NoCache);
    }
}
