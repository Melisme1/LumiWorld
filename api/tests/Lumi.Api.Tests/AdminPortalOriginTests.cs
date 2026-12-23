using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lumi.Api.Tests;

/// <summary>
/// Remote admin and player processes: a write must carry the mode's own Origin, Sec-Fetch-Site: same-origin
/// and X-Lumi-Web: 1, and no Authorization header. Runs the Separate middleware directly (no database).
/// </summary>
public sealed class AdminPortalOriginTests
{
    private const string Web = "http://localhost:18130";
    private const string Admin = "http://127.0.0.1:18131";
    private const int AdminPort = 18132;
    private static readonly byte[] Bridge = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();

    private static readonly Type PortalType =
        typeof(Program).Assembly.GetType("Lumi.Api.Features.Admin.AdminPortal", throwOnError: true)!;

    private static object Portal(string mode)
    {
        var settings = new Dictionary<string, string?>
        {
            ["AdminPortal:Mode"] = mode,
            ["AdminPortal:Web"] = Web,
            ["AdminPortal:Origin"] = Admin,
            ["AdminPortal:Key"] = Convert.ToBase64String(new byte[32]),
            ["Sessions:Enabled"] = "true",
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
        };
        if (mode == "Admin")
        {
            settings["AdminPortal:Bridge"] = Convert.ToBase64String(Bridge);
            settings["urls"] = $"http://127.0.0.1:{AdminPort}";
        }
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return Activator.CreateInstance(PortalType, BindingFlags.Instance | BindingFlags.NonPublic, null, [config], null)!;
    }

    /// <summary>Sends one request through the middleware. Returns the status, or 200 when it reached the next step.</summary>
    private static async Task<int> Send(string mode, string method, Action<IHeaderDictionary> headers)
    {
        var portal = Portal(mode);
        var ctx = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider()
        };
        ctx.Response.Body = new MemoryStream();
        var req = ctx.Request;
        req.Method = method;
        req.Scheme = "http";
        if (mode == "Admin")
        {
            ctx.Connection.LocalPort = AdminPort;
            ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
            req.Host = new HostString($"127.0.0.1:{AdminPort}");
            req.Path = "/api/v1/admin/players/x/suspend";
            req.Headers["X-Lumi-Bridge"] = Convert.ToBase64String(Bridge);
        }
        else
        {
            req.Host = new HostString("localhost:18080");
            req.Path = "/api/v1/auth/admin-transfer";
        }
        headers(req.Headers);
        bool reached = false;
        RequestDelegate next = _ => { reached = true; return Task.CompletedTask; };
        var separate = PortalType.GetMethod("Separate", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)separate.Invoke(portal, [ctx, next])!;
        return reached ? 200 : ctx.Response.StatusCode;
    }

    private static Action<IHeaderDictionary> Browser(string origin, string? fetchSite = "same-origin",
        string? lumiWeb = "1", string? authorization = null) => h =>
    {
        h.Origin = origin;
        if (fetchSite != null) h["Sec-Fetch-Site"] = fetchSite;
        if (lumiWeb != null) h["X-Lumi-Web"] = lumiWeb;
        if (authorization != null) h.Authorization = authorization;
    };

    public static TheoryData<string> Modes => new() { "Admin", "Player" };

    private static string Own(string mode) => mode == "Admin" ? Admin : Web;
    private static string Other(string mode) => mode == "Admin" ? Web : Admin;

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Valid_browser_write_reaches_the_endpoint(string mode)
    {
        Assert.Equal(200, await Send(mode, "POST", Browser(Own(mode))));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Write_without_or_with_wrong_browser_headers_is_refused(string mode)
    {
        var refused = new (string Name, Action<IHeaderDictionary> Headers)[]
        {
            ("missing Sec-Fetch-Site", Browser(Own(mode), fetchSite: null)),
            ("cross-site Sec-Fetch-Site", Browser(Own(mode), fetchSite: "cross-site")),
            ("same-site Sec-Fetch-Site", Browser(Own(mode), fetchSite: "same-site")),
            ("missing X-Lumi-Web", Browser(Own(mode), lumiWeb: null)),
            ("wrong X-Lumi-Web", Browser(Own(mode), lumiWeb: "0")),
            ("other mode's origin", Browser(Other(mode))),
            ("unknown origin", Browser("https://evil.example")),
            ("no origin", Browser("")),
            ("Authorization header", Browser(Own(mode), authorization: "Bearer x")),
        };
        foreach (var (name, headers) in refused)
            Assert.True(await Send(mode, "POST", headers) == 403, $"{mode}: {name} must be refused");
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task Reads_skip_the_browser_headers_but_never_allow_Authorization(string mode)
    {
        Assert.Equal(200, await Send(mode, "GET", _ => { }));
        Assert.Equal(403, await Send(mode, "GET", h => h.Authorization = "Bearer x"));
    }
}
