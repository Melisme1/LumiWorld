using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace Lumi.Api.Tests;

/// <summary>
/// The fixed tunnel host origin.lumiworld.id.vn answers only requests carrying the secret header
/// that Vercel's routing rule sets. Other hosts (localhost, Quick Tunnel) are unchanged.
/// </summary>
[Collection("api")]
public sealed class OriginGuardTests(LumiApiFactory factory)
{
    private const string Host = "origin.lumiworld.id.vn";
    // A fresh test-only value per run; never a real secret.
    private static readonly string Secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    private WebApplicationFactory<Program> Guarded(string host, string secret) =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("OriginGuard:Host", host);
            b.UseSetting("OriginGuard:Secret", secret);
        });

    private static HttpRequestMessage Get(string path, string? host, params string[] secrets)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (host != null) request.Headers.Host = host;
        if (secrets.Length > 0) request.Headers.TryAddWithoutValidation("X-Lumi-Origin", secrets);
        return request;
    }

    [Fact]
    public async Task Named_host_requires_the_exact_secret_and_other_hosts_are_unchanged()
    {
        await using var app = Guarded(Host, Secret);
        var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/health", Host, Secret))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/health", "ORIGIN.lumiworld.id.vn", Secret))).StatusCode);

        var denied = new[]
        {
            Get("/health", Host),
            Get("/health", Host, Secret[..^1]),
            Get("/health", Host, Secret + "x"),
            Get("/health", Host, Secret.ToUpperInvariant() == Secret ? Secret.ToLowerInvariant() : Secret.ToUpperInvariant()),
            Get("/health", Host, Secret, Secret),
            Get("/health", Host, ""),
            Get("/api/v1/site/info", Host),
            Get("/api/v1/auth/login", Host),
        };
        foreach (var request in denied)
        {
            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("", await response.Content.ReadAsStringAsync());
        }

        // Forged forwarding headers do not help a direct caller.
        var spoof = Get("/health", Host);
        spoof.Headers.TryAddWithoutValidation("X-Forwarded-For", "127.0.0.1");
        spoof.Headers.TryAddWithoutValidation("X-Forwarded-Host", "lumiworld-tanh.vercel.app");
        spoof.Headers.TryAddWithoutValidation("CF-Connecting-IP", "127.0.0.1");
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(spoof)).StatusCode);

        // Localhost and Quick Tunnel hosts keep working without the header.
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/health", null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/health", "lumi-test.trycloudflare.com"))).StatusCode);
    }

    [Theory]
    [InlineData("api.lumiworld.id.vn", true)]
    [InlineData("origin.lumiworld.id.vn.evil.com", true)]
    [InlineData(Host, false)]
    public void Wrong_host_or_weak_secret_stops_startup(string host, bool strongSecret)
    {
        using var app = Guarded(host, strongSecret ? Secret : "short-secret");
        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        var text = "";
        for (Exception? x = error; x != null; x = x.InnerException) text += x.Message;
        Assert.Contains("Origin guard", text);
    }

    [Fact]
    public void Secret_with_unsafe_characters_stops_startup()
    {
        using var app = Guarded(Host, new string('a', 31) + " $x");
        Assert.ThrowsAny<Exception>(() => app.CreateClient());
    }

    [Fact]
    public async Task This_branch_has_no_world_regions_endpoint()
    {
        var player = await factory.CreateClient().RegisterAsync();
        var client = factory.As(player);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/worlds/map")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/worlds/regions")).StatusCode);
    }
}
