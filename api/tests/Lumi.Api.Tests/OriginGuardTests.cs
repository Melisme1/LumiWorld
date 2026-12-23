using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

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

    // cloudflared runs on this machine, so every tunnel request arrives from loopback.
    private sealed class FromLoopback : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((ctx, nxt) => { ctx.Connection.RemoteIpAddress = IPAddress.Loopback; return nxt(ctx); });
            next(app);
        };
    }

    private WebApplicationFactory<Program> Limited(bool guarded) =>
        factory.WithWebHostBuilder(b =>
        {
            if (guarded)
            {
                b.UseSetting("OriginGuard:Host", Host);
                b.UseSetting("OriginGuard:Secret", Secret);
            }
            b.UseSetting("RateLimit:PublicPerMinute", "2");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, FromLoopback>());
        });

    private static async Task<HttpStatusCode> Board(HttpClient client, string? host, string forwarded, bool secret = true)
    {
        var request = secret ? Get("/api/v1/leaderboards/harmony/public", host, Secret) : Get("/api/v1/leaderboards/harmony/public", host);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwarded);
        return (await client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Verified_tunnel_requests_are_limited_per_visitor_not_per_vercel_address()
    {
        await using var app = Limited(true);
        var client = app.CreateClient();
        const string vercel = "76.76.21.21";
        // Two visitors behind the same Vercel egress have their own limits.
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "203.0.113.1, " + vercel));
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "203.0.113.1, " + vercel));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(client, Host, "203.0.113.1, " + vercel));
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "203.0.113.2, " + vercel));
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "2001:db8::7, " + vercel));
        // The same visitor through another Vercel egress is still the same visitor.
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(client, Host, "203.0.113.1, 76.76.21.99"));
        // The IPv4-mapped form of a visitor shares that visitor's limit.
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "203.0.113.3, " + vercel));
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "::ffff:203.0.113.3, " + vercel));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(client, Host, "203.0.113.3, " + vercel));
    }

    [Theory]
    // Anything but exactly "visitor, proxy" falls back to the last address, as before.
    [InlineData("198.51.100.1")]
    [InlineData("198.51.100.1, 198.51.100.2, " + "76.76.21.22")]
    [InlineData("not-an-ip, 76.76.21.22")]
    [InlineData("1, 76.76.21.22")]
    [InlineData("10.1, 76.76.21.22")]
    [InlineData("fe80::1%1, 76.76.21.22")]
    public async Task Unexpected_forwarding_chains_keep_the_previous_behaviour(string first)
    {
        await using var app = Limited(true);
        var client = app.CreateClient();
        var last = first.Split(',')[^1].Trim();
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, first));
        Assert.Equal(HttpStatusCode.OK, await Board(client, Host, "203.0.113.9, garbage, " + last));
        // Both counted against the last address, so a third request from it is refused.
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(client, Host, last));
    }

    [Fact]
    public async Task Forwarded_visitor_is_ignored_without_the_verified_named_host()
    {
        // Quick Tunnel and localhost: a caller may write any X-Forwarded-For, so only the last address counts.
        await using var app = Limited(true);
        var client = app.CreateClient();
        Assert.Equal(HttpStatusCode.OK, await Board(client, "lumi-test.trycloudflare.com", "203.0.113.1, 76.76.21.23", secret: false));
        Assert.Equal(HttpStatusCode.OK, await Board(client, null, "203.0.113.2, 76.76.21.23", secret: false));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(client, "lumi-test.trycloudflare.com", "203.0.113.3, 76.76.21.23", secret: false));
        // Without the secret the named host refuses the request before any limit or forwarding logic.
        Assert.Equal(HttpStatusCode.NotFound, await Board(client, Host, "203.0.113.4, 76.76.21.24", secret: false));

        // No guard configured (Quick Tunnel runs): nothing changes either.
        await using var plain = Limited(false);
        var other = plain.CreateClient();
        Assert.Equal(HttpStatusCode.OK, await Board(other, null, "203.0.113.1, 76.76.21.25", secret: false));
        Assert.Equal(HttpStatusCode.OK, await Board(other, null, "203.0.113.2, 76.76.21.25", secret: false));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Board(other, null, "203.0.113.3, 76.76.21.25", secret: false));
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
