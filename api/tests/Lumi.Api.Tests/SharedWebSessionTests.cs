using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lumi.Api.Tests;

/// <summary>
/// Player website: one HttpOnly session cookie shared by every tab ("web" selector). A tab learns the
/// session from /api/v1/auth/web/session. Ending the web session never touches the game session.
/// </summary>
[Collection("api")]
public sealed class SharedWebSessionTests(LumiApiFactory factory)
{
    private const string WebCookie = "__Host-Lumi-Web";
    private const string Password = "password123";

    private WebApplicationFactory<Program> Sessions() =>
        factory.WithWebHostBuilder(b => b.UseSetting("Sessions:Enabled", "true"));

    private static HttpClient Client(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });

    private static HttpRequestMessage Web(HttpMethod method, string path, string? cookie, object? body = null,
        string? tab = "web", string? sessionId = null, string? playerId = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Lumi-Web", "1");
        if (cookie != null) request.Headers.Add("Cookie", cookie);
        if (tab != null) request.Headers.Add("X-Lumi-Tab", tab);
        if (sessionId != null) request.Headers.Add("X-Lumi-Session", sessionId);
        if (playerId != null) request.Headers.Add("X-Lumi-Player", playerId);
        if (body != null) request.Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return request;
    }

    private static async Task<string> RegisterAsync(HttpClient client)
    {
        string username = "sw" + Guid.NewGuid().ToString("N")[..10];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { username, password = Password, confirmPassword = Password, birthYear = 2000, acceptTerms = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return username;
    }

    private sealed record WebLogin(string Cookie, string SessionId, string PlayerId, IEnumerable<string> SetCookies);

    private static async Task<WebLogin> WebLoginAsync(HttpClient client, string username)
    {
        var response = await client.SendAsync(Web(HttpMethod.Post, "/api/v1/auth/web/login", null,
            new { username, password = Password, deviceLabel = "Chrome - Windows" }, tab: null));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.Equal("web", body.GetProperty("tab").GetString());
        Assert.False(body.TryGetProperty("accessToken", out _));
        var setCookies = response.Headers.GetValues("Set-Cookie").ToArray();
        string cookie = setCookies.Single(c => c.StartsWith(WebCookie + "=")).Split(';')[0];
        return new WebLogin(cookie, body.GetProperty("sessionId").GetString()!, body.GetProperty("playerId").GetString()!, setCookies);
    }

    [Fact]
    public async Task Web_login_sets_one_shared_cookie_that_every_tab_can_bootstrap()
    {
        await using var app = Sessions();
        var client = Client(app);
        var login = await WebLoginAsync(client, await RegisterAsync(client));

        string setCookie = login.SetCookies.Single(c => c.StartsWith(WebCookie + "="));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);

        // A new tab knows only the cookie: the bootstrap names the session
        var boot = await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/web/session", login.Cookie));
        Assert.Equal(HttpStatusCode.OK, boot.StatusCode);
        var info = await boot.JsonAsync();
        Assert.Equal(login.SessionId, info.GetProperty("sessionId").GetString());
        Assert.Equal(login.PlayerId, info.GetProperty("playerId").GetString());

        var me = await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/me", login.Cookie, sessionId: login.SessionId, playerId: login.PlayerId));
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Bootstrap_and_calls_are_refused_without_the_matching_cookie_or_headers()
    {
        await using var app = Sessions();
        var client = Client(app);
        var login = await WebLoginAsync(client, await RegisterAsync(client));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/web/session", null))).StatusCode);
        // The bootstrap is only the bare "web" request; naming a session there is a normal call and must match
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/web/session", login.Cookie,
            sessionId: Guid.NewGuid().ToString(), playerId: login.PlayerId))).StatusCode);
        // Other endpoints still need the session and player headers
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/me", login.Cookie))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/me", login.Cookie,
            sessionId: Guid.NewGuid().ToString(), playerId: login.PlayerId))).StatusCode);
        // Cross-site requests are refused before authentication
        var crossSite = Web(HttpMethod.Get, "/api/v1/auth/web/session", login.Cookie);
        crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(crossSite)).StatusCode);
    }

    [Fact]
    public async Task A_web_token_in_a_per_tab_cookie_from_before_the_shared_session_is_refused_and_deleted()
    {
        await using var app = Sessions();
        var client = Client(app);
        var login = await WebLoginAsync(client, await RegisterAsync(client));
        string tab = Guid.NewGuid().ToString("N");
        string legacy = "__Host-Lumi-" + tab + "=" + login.Cookie[(WebCookie.Length + 1)..];

        var response = await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/me", legacy, tab: tab,
            sessionId: login.SessionId, playerId: login.PlayerId));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-Lumi-" + tab + "="));
    }

    [Fact]
    public async Task Web_logout_ends_every_tab_but_not_the_game_session()
    {
        await using var app = Sessions();
        var client = Client(app);
        string username = await RegisterAsync(client);

        var gameLogin = await (await client.PostAsJsonAsync("/api/v1/auth/game/login",
            new { username, password = Password, deviceLabel = "Game - Windows" })).JsonAsync();
        var start = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/game/start") { Content = JsonContent.Create(new { }) };
        start.Headers.Authorization = new("Bearer", gameLogin.GetProperty("accessToken").GetString());
        var game = await (await client.SendAsync(start)).JsonAsync();
        string gameToken = game.GetProperty("accessToken").GetString()!;

        var login = await WebLoginAsync(client, username);
        var logout = await client.SendAsync(Web(HttpMethod.Post, "/api/v1/auth/logout-current", login.Cookie, new { },
            sessionId: login.SessionId, playerId: login.PlayerId));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains(logout.Headers.GetValues("Set-Cookie"), c => c.StartsWith(WebCookie + "=;") || c.StartsWith(WebCookie + "=") && c.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

        // Every tab bootstraps from the same cookie, so all of them are signed out
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Web(HttpMethod.Get, "/api/v1/auth/web/session", login.Cookie))).StatusCode);

        var beat = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/game/heartbeat") { Content = JsonContent.Create(new { }) };
        beat.Headers.Authorization = new("Bearer", gameToken);
        var heartbeat = await client.SendAsync(beat);
        Assert.Equal(HttpStatusCode.OK, heartbeat.StatusCode);
        Assert.Equal("active", (await heartbeat.JsonAsync()).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Game_tokens_cannot_bootstrap_a_web_session()
    {
        await using var app = Sessions();
        var client = Client(app);
        string username = await RegisterAsync(client);
        var gameLogin = await (await client.PostAsJsonAsync("/api/v1/auth/game/login",
            new { username, password = Password, deviceLabel = "Game - Windows" })).JsonAsync();
        var start = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/game/start") { Content = JsonContent.Create(new { }) };
        start.Headers.Authorization = new("Bearer", gameLogin.GetProperty("accessToken").GetString());
        string gameToken = (await (await client.SendAsync(start)).JsonAsync()).GetProperty("accessToken").GetString()!;

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/web/session");
        request.Headers.Authorization = new("Bearer", gameToken);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
