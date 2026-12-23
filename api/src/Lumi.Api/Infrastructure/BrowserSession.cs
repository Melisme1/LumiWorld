using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Lumi.Api.Infrastructure;

// The selector names one host-only HttpOnly cookie. Neither the selector nor a session id
// authenticates the player. The signed claims and the DB row must match every time.
// Player web: one cookie shared by every tab of the site (selector "web"). Admin: one cookie per tab.
internal sealed class BrowserSession
{
    private const string Prefix = "__Host-Lumi-";
    private const string Selector = "X-Lumi-Tab";
    internal const string WebSelector = "web";
    private const string WebCookie = Prefix + "Web";
    internal const string BootstrapPath = "/api/v1/auth/web/session";
    private static string? CookieName(string selector) =>
        selector == WebSelector ? WebCookie :
        Guid.TryParseExact(selector, "N", out var tab) ? Prefix + tab.ToString("N") : null;
    internal static bool IsLogin(HttpContext ctx) =>
        ctx.GetEndpoint()?.Metadata.GetMetadata<BrowserSession>() != null;

    private static CookieOptions Options(bool admin = false) => new()
    {
        Path = "/", HttpOnly = true, Secure = true, SameSite = admin ? SameSiteMode.Strict : SameSiteMode.Lax, IsEssential = true
    };

    internal static IResult Start(HttpContext ctx, AuthResponse response, Guid sid, string? csrf = null, bool admin = false)
    {
        // Admin sessions keep one cookie per tab; the player website shares one.
        string tab = csrf == null && !admin ? WebSelector : Guid.NewGuid().ToString("N");
        ctx.Response.Cookies.Append(CookieName(tab)!, response.AccessToken, Options(csrf!=null));
        ctx.Response.Headers.CacheControl = "private, no-store";
        return Results.Ok(new { tab, csrf, sessionId = sid, response.PlayerId, response.Username,
            response.DisplayName, response.ExpiresAt });
    }

    internal static async Task Protect(HttpContext ctx, RequestDelegate next)
    {
        var headers = ctx.Request.Headers;
        if (!IsLogin(ctx) && !headers.ContainsKey(Selector))
        {
            await next(ctx);
            return;
        }
        ctx.Response.Headers.CacheControl = "private, no-store";
        string site = headers["Sec-Fetch-Site"].ToString();
        if (site is not ("" or "same-origin") || headers["X-Lumi-Web"].ToString() != "1" ||
            headers.ContainsKey("Authorization") || IsLogin(ctx) && headers.ContainsKey(Selector))
        {
            await ApiProblem.Create(403, "WEB_CONTEXT", "Use the website in this tab.").ExecuteAsync(ctx);
            return;
        }
        if (!IsLogin(ctx))
        {
            if (CookieName(headers[Selector].ToString()) is not string name)
            {
                await ApiProblem.Create(401, "WEB_CONTEXT", "Sign in again.").ExecuteAsync(ctx);
                return;
            }
            ctx.Response.OnStarting(() =>
            {
                var path = ctx.Request.Path;
                if ((ctx.Response.StatusCode == 401 && ctx.Items.ContainsKey(typeof(BrowserSession))) ||
                    (ctx.Response.StatusCode == 204 &&
                    (path.StartsWithSegments("/api/v1/auth/logout-current") ||
                     path.StartsWithSegments("/api/v1/admin/logout") ||
                     path.StartsWithSegments("/api/v1/auth/logout-all"))))
                    ctx.Response.Cookies.Delete(name, Options());
                return Task.CompletedTask;
            });
        }
        await next(ctx);
    }

    internal static Task ReadCookie(MessageReceivedContext context)
    {
        if (context.Request.Headers.TryGetValue(Selector, out var tab))
        {
            if (CookieName(tab.ToString().ToLowerInvariant()) is string key && context.Request.Cookies.TryGetValue(key, out var token))
                context.Token = token;
            else context.Fail("Missing browser credential.");
        }
        return Task.CompletedTask;
    }

    internal static bool Matches(HttpRequest request, ClaimsPrincipal user)
    {
        var headers = request.Headers;
        if (!headers.ContainsKey(Selector)) return true;
        bool admin = user.Channel() == "admin" && user.IsAdminToken();
        // The shared cookie carries web tokens only and a per-tab cookie admin tokens only. A web token in a
        // per-tab cookie is left over from before the shared session: refuse it and let the 401 delete it.
        if ((headers[Selector].ToString() == WebSelector) == admin)
        {
            if (!admin && user.Channel() == "web") request.HttpContext.Items[typeof(BrowserSession)] = true;
            return false;
        }
        // A newly opened tab asks which shared web session the cookie holds; it cannot name it yet.
        if (!admin && user.Channel() == "web" && request.Path == BootstrapPath &&
            headers[Selector].ToString() == WebSelector &&
            !headers.ContainsKey("X-Lumi-Session") && !headers.ContainsKey("X-Lumi-Player"))
        {
            request.HttpContext.Items[typeof(BrowserSession)] = true;
            return true;
        }
        bool matches = (admin ? request.Path.StartsWithSegments("/api/v1/admin") ||
                request.Path == "/api/v1/auth/me" : user.Channel() == "web") &&
            Guid.TryParse(headers["X-Lumi-Session"].ToString(), out var sid) && sid == user.Sid() &&
            Guid.TryParse(headers["X-Lumi-Player"].ToString(), out var player) && player == user.PlayerId();
        if (matches) request.HttpContext.Items[typeof(BrowserSession)] = true;
        return matches;
    }
}
