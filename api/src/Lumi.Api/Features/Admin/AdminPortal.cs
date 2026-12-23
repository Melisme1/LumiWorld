using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;

namespace Lumi.Api.Features.Admin;

// Local QA shares one process. Remote administration has its own loopback listener.
internal sealed class AdminPortal
{
    // Exact public website origins. The Vercel link stays valid while players move to the domain.
    private static readonly string[] LiveWebs = ["https://lumiworld-tanh.vercel.app", "https://lumiworld.id.vn"];
    private const string LiveAdmin = "https://lumiworld-admin-tanh.vercel.app";
    internal string Web { get; }
    // Web first, then AdminPortal:WebAliases. Only remote player/admin modes accept aliases.
    internal IReadOnlyList<string> Webs { get; }
    internal string Origin { get; }
    internal string Callback => Origin + "/admin/";
    internal byte[] Key { get; }
    private readonly int port;
    internal bool PlayerOnly { get; }
    internal bool AdminOnly { get; }
    private readonly byte[] bridge = [];
    internal bool Remote => PlayerOnly || AdminOnly;
    internal AdminPortal(IConfiguration config)
    {
        Web = config["AdminPortal:Web"]!;
        Origin = config["AdminPortal:Origin"]!;
        var mode = config["AdminPortal:Mode"] ?? "Local";
        PlayerOnly = mode == "Player";
        AdminOnly = mode == "Admin";
        Key = Convert.FromBase64String(config["AdminPortal:Key"] ?? "");
        var aliases = (config["AdminPortal:WebAliases"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Webs = [Web, ..aliases];
        if (Remote)
        {
            bool live = Webs.All(LiveWebs.Contains) && Webs.Distinct(StringComparer.Ordinal).Count() == Webs.Count
                && Origin == LiveAdmin;
            bool lab = Web == "http://localhost:18130" && aliases.Length == 0 && Origin == "http://127.0.0.1:18131"
                && config["ASPNETCORE_ENVIRONMENT"]=="Testing";
            if ((!live && !lab) || !config.GetValue<bool>("Sessions:Enabled"))
                throw new InvalidOperationException("Unexpected admin origins.");
            if (AdminOnly)
            {
                port=live?18081:18132;
                bridge=Convert.FromBase64String(config["AdminPortal:Bridge"]??"");
                if (bridge.Length!=32 || Key.Length!=32 || !string.IsNullOrEmpty(config["Demo:Instance"]) ||
                    config["urls"]!=$"http://127.0.0.1:{port}")
                    throw new InvalidOperationException("Admin service requires dedicated loopback binding and keys.");
            }
            else if (live && string.IsNullOrEmpty(config["Demo:Instance"]))
                throw new InvalidOperationException("Public player guard is required.");
            return;
        }
        if (mode!="Local") throw new InvalidOperationException("Invalid portal mode.");
        var web = new Uri(Web);
        var admin = new Uri(Origin);
        port = admin.Port;
        if (aliases.Length != 0 || Web != $"http://localhost:{web.Port}" || Origin != $"http://127.0.0.1:{port}" ||
            port == web.Port || Key.Length != 32 || !config.GetValue<bool>("Sessions:Enabled") ||
            !string.IsNullOrEmpty(config["Demo:Instance"]))
            throw new InvalidOperationException("Admin requires isolated loopback origins, sessions and a separate key.");
    }

    internal string Csrf(Guid id) => WebEncoders.Base64UrlEncode(
        HMACSHA256.HashData(Key, Encoding.ASCII.GetBytes("csrf:" + id.ToString("N"))));

    internal async Task Separate(HttpContext ctx, RequestDelegate next)
    {
        var req = ctx.Request;
        if (Remote)
        {
            if (AdminOnly)
            {
                var supplied=Encoding.ASCII.GetBytes(req.Headers["X-Lumi-Bridge"].ToString());
                if (ctx.Connection.LocalPort!=port || ctx.Connection.RemoteIpAddress is not {} remote ||
                    !System.Net.IPAddress.IsLoopback(remote) || req.Host.Value!=$"127.0.0.1:{port}" ||
                    !req.Path.StartsWithSegments("/api/v1/admin") ||
                    !CryptographicOperations.FixedTimeEquals(supplied,Encoding.ASCII.GetBytes(Convert.ToBase64String(bridge))))
                {
                    ctx.Response.StatusCode=404;
                    return;
                }
                req.Headers.Remove("X-Lumi-Bridge");
            }
            else if(req.Path.StartsWithSegments("/admin") || req.Path.StartsWithSegments("/api/v1/admin"))
            {
                ctx.Response.StatusCode=404;
                return;
            }
            if (AdminOnly || req.Path.StartsWithSegments("/api/v1/auth/admin-transfer"))
            {
                ctx.Response.Headers.CacheControl="private, no-store";
                // Each mode has its own allowed origins; both modes require the same browser headers.
                var sentOrigin = req.Headers.Origin.ToString();
                bool knownOrigin = AdminOnly ? sentOrigin == Origin : Webs.Contains(sentOrigin, StringComparer.Ordinal);
                if (req.Headers.ContainsKey("Authorization") ||
                    (!HttpMethods.IsGet(req.Method) && (!knownOrigin
                      || req.Headers["Sec-Fetch-Site"]!="same-origin" || req.Headers["X-Lumi-Web"]!="1")))
                {
                    await ApiProblem.Create(403,"ORIGIN","Invalid request origin.").ExecuteAsync(ctx);
                    return;
                }
            }
            await next(ctx);
            return;
        }
        bool admin = ctx.Connection.LocalPort == port;
        string origin = admin ? Origin : Web;
        bool adminApi = req.Path.StartsWithSegments("/api/v1/admin");
        bool portal = adminApi || req.Path.StartsWithSegments("/admin");
        if (origin != req.Scheme + "://" + req.Host || ctx.Connection.RemoteIpAddress is not {} ip ||
            !System.Net.IPAddress.IsLoopback(ip) || req.Headers.ContainsKey("X-Forwarded-For") ||
            req.Headers.ContainsKey("CF-Connecting-IP") ||
            (admin != portal && !(admin && (req.Path == "/assets/js/api.js" ||
                req.Path == "/assets/js/release.js" || req.Path == "/assets/js/release-config.js" ||
                req.Path.StartsWithSegments("/assets/fonts") || req.Path == "/assets/img/favicon.svg"))))
        {
            ctx.Response.StatusCode = 404;
            return;
        }
        if (admin || req.Path.StartsWithSegments("/api/v1/auth"))
        {
            ctx.Response.OnStarting(() =>
            {
                ctx.Response.Headers.CacheControl = "private, no-store";
                ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            if (!HttpMethods.IsGet(req.Method) && !HttpMethods.IsHead(req.Method) &&
                (adminApi || req.Path.StartsWithSegments("/api/v1/auth/admin-transfer")) &&
                (req.Headers.Origin.ToString() != origin || req.Headers["X-Lumi-Web"] != "1" ||
                 req.Headers.ContainsKey("Authorization") || req.Headers["Sec-Fetch-Site"] != "same-origin"))
            {
                await ApiProblem.Create(403,"ORIGIN","Invalid request origin.").ExecuteAsync(ctx);
                return;
            }
        }
        await next(ctx);
    }
}
