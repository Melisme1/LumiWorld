using System.Security.Cryptography;
using System.Text;

namespace Lumi.Api.Infrastructure;

// The named tunnel host is a fixed public address. Only Vercel's routing rule (which sets the
// secret header) and the local start script may use it. Other hosts (localhost, Quick Tunnel)
// are unaffected. Disabled unless both OriginGuard:Host and OriginGuard:Secret are configured.
internal sealed class OriginGuard
{
    internal const string Header = "X-Lumi-Origin";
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
        }
        // Never pass the secret further into the app, its logs or diagnostics.
        req.Headers.Remove(Header);
        await next(ctx);
    }
}
