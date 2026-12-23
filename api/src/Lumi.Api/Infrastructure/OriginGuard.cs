using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Primitives;

namespace Lumi.Api.Infrastructure;

// The named tunnel host is a fixed public address. Only Vercel's routing rule (which sets the
// secret header) and the local start script may use it. Other hosts (localhost, Quick Tunnel)
// are unaffected. Disabled unless both OriginGuard:Host and OriginGuard:Secret are configured.
internal sealed class OriginGuard
{
    internal const string Header = "X-Lumi-Origin";
    // Optional diagnostic: SHA-256 (hex) of the caller's own public address. Only the comparison is logged.
    internal const string ProbeHeader = "X-Lumi-Ip-Probe";
    private const int MaxProbeLogs = 20;
    private static int probeLogs;
    private static readonly object VisitorKey = new();
    private readonly string host;
    private readonly byte[] secret;

    private OriginGuard(string host, byte[] secret)
    {
        this.host = host;
        this.secret = secret;
    }

    internal static OriginGuard? Create(IConfiguration config)
    {
        var host = config["OriginGuard:Host"];
        var secret = config["OriginGuard:Secret"];
        if (string.IsNullOrEmpty(host) && string.IsNullOrEmpty(secret)) return null;
        if (host != "origin.lumiworld.id.vn" || secret is not { Length: >= 32 and <= 256 } ||
            !secret.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new InvalidOperationException("Origin guard needs the exact origin host and a 32+ character URL-safe secret.");
        return new OriginGuard(host, Encoding.ASCII.GetBytes(secret));
    }

    internal async Task Protect(HttpContext ctx, RequestDelegate next)
    {
        var req = ctx.Request;
        if (string.Equals(req.Host.Host, host, StringComparison.OrdinalIgnoreCase))
        {
            var values = req.Headers[Header];
            var supplied = values.Count == 1 ? Encoding.ASCII.GetBytes(values.ToString()) : [];
            if (!CryptographicOperations.FixedTimeEquals(supplied, secret))
            {
                // Same answer as an unknown path; nothing reveals that a secret exists.
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            // Only a request proven to come through Vercel, delivered by the local cloudflared, names its visitor.
            if (ctx.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote))
            {
                var forwarded = req.Headers["X-Forwarded-For"];
                var visitor = Visitor(forwarded);
                if (visitor != null) ctx.Items[VisitorKey] = visitor;
                LogProbe(ctx, forwarded, visitor);
            }
        }
        // Never pass the secret further into the app, its logs or diagnostics.
        req.Headers.Remove(Header);
        req.Headers.Remove(ProbeHeader);
        await next(ctx);
    }

    // Vercel replaces X-Forwarded-For with the visitor's address; Cloudflare then appends the address that
    // called it (a Vercel egress). Exactly "visitor, vercel" is expected; anything else keeps the default.
    internal static IPAddress? Visitor(StringValues forwarded)
    {
        var parts = Entries(forwarded);
        return parts.Length == 2 && Strict(parts[0]) is { } visitor && Strict(parts[1]) != null ? visitor : null;
    }

    private static string[] Entries(StringValues forwarded) =>
        forwarded.SelectMany(v => (v ?? "").Split(',')).Select(p => p.Trim()).ToArray();

    private static IPAddress? Strict(string text)
    {
        if (!IPAddress.TryParse(text, out var ip)) return null;
        // TryParse also accepts shorthand such as "1" or "1.2.3"; require the canonical spelling.
        return ip.AddressFamily switch
        {
            AddressFamily.InterNetwork when ip.ToString() == text => ip,
            // One visitor, one limit: "::ffff:1.2.3.4" counts as 1.2.3.4.
            AddressFamily.InterNetworkV6 when text.Contains(':') && !text.Contains('%') =>
                ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip,
            _ => null,
        };
    }

    // Runs after UseForwardedHeaders, before authentication and the rate limiter.
    internal static Task ApplyVisitor(HttpContext ctx, RequestDelegate next)
    {
        if (ctx.Items.TryGetValue(VisitorKey, out var value) && value is IPAddress visitor)
            ctx.Connection.RemoteIpAddress = visitor;
        return next(ctx);
    }

    // At most a few log lines per process, only for requests carrying the probe, and no address in them.
    private static void LogProbe(HttpContext ctx, StringValues forwarded, IPAddress? visitor)
    {
        var probe = ctx.Request.Headers[ProbeHeader].ToString();
        if (probe.Length != 64 || !probe.All(char.IsAsciiHexDigit)) return;
        // Saturating count: never more than MaxProbeLogs lines for the life of the process.
        int used;
        do
        {
            used = Volatile.Read(ref probeLogs);
            if (used >= MaxProbeLogs) return;
        }
        while (Interlocked.CompareExchange(ref probeLogs, used + 1, used) != used);
        var parts = Entries(forwarded);
        bool Matches(string? ip) => ip != null &&
            string.Equals(Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(ip))), probe, StringComparison.OrdinalIgnoreCase);
        ctx.RequestServices.GetRequiredService<ILogger<OriginGuard>>().LogInformation(
            "Client IP probe: forwarded entries {Count}, visitor resolved {Resolved}, visitor matches probe {Visitor}, last entry matches probe {Last}",
            parts.Length, visitor != null, Matches(visitor?.ToString()), Matches(parts.LastOrDefault()));
    }
}
