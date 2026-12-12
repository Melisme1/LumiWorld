using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Lumi.Api.Infrastructure;

// A tab selects one host-only HttpOnly cookie. Neither the selector nor a session id
// authenticates the player. The signed claims and the DB row must match every time.
internal sealed class BrowserSession
{
    private const string Prefix = "__Host-Lumi-";
    private const string Selector = "X-Lumi-Tab";
    internal static bool IsLogin(HttpContext ctx) =>
        ctx.GetEndpoint()?.Metadata.GetMetadata<BrowserSession>() != null;

    private static CookieOptions Options(bool admin = false) => new()
    {
        Path = "/", HttpOnly = true, Secure = true, SameSite = admin ? SameSiteMode.Strict : SameSiteMode.Lax, IsEssential = true
    };

    internal static IResult Start(HttpContext ctx, AuthResponse response, Guid sid, string? csrf = null)
    {
        string tab = Guid.NewGuid().ToString("N");
        ctx.Response.Cookies.Append(Prefix + tab, response.AccessToken, Options(csrf!=null));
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
            if (!Guid.TryParseExact(headers[Selector].ToString(), "N", out var tab))
            {
                await ApiProblem.Create(401, "WEB_CONTEXT", "Sign in again.").ExecuteAsync(ctx);
                return;
            }
            string name = Prefix + tab.ToString("N");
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
            var key = Prefix + tab.ToString().ToLowerInvariant();
            if (context.Request.Cookies.TryGetValue(key, out var token)) context.Token = token;
            else context.Fail("Missing browser credential.");
        }
        return Task.CompletedTask;
    }

    internal static bool Matches(HttpRequest request, ClaimsPrincipal user)
    {
        var headers = request.Headers;
        if (!headers.ContainsKey(Selector)) return true;
        bool admin = user.Channel() == "admin" && user.IsAdminToken();
        bool matches = (admin ? request.Path.StartsWithSegments("/api/v1/admin") ||
                request.Path == "/api/v1/auth/me" : user.Channel() == "web") &&
            Guid.TryParse(headers["X-Lumi-Session"].ToString(), out var sid) && sid == user.Sid() &&
            Guid.TryParse(headers["X-Lumi-Player"].ToString(), out var player) && player == user.PlayerId();
        if (matches) request.HttpContext.Items[typeof(BrowserSession)] = true;
        return matches;
    }
}
