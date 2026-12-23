using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lumi.Api.Tests;

/// <summary>
/// Public player process during the domain move: exactly the Vercel link and https://lumiworld.id.vn
/// may start the admin transfer. Admin stays on its own Vercel origin; other hosts fail at startup.
/// </summary>
[Collection("api")]
public sealed class PublicSiteOriginTests(LumiApiFactory factory)
{
    private const string Vercel = "https://lumiworld-tanh.vercel.app";
    private const string Domain = "https://lumiworld.id.vn";
    private const string Admin = "https://lumiworld-admin-tanh.vercel.app";

    private WebApplicationFactory<Program> Player(string web, string aliases, string admin = Admin) =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("AdminPortal:Enabled", "true");
            b.UseSetting("AdminPortal:Mode", "Player");
            b.UseSetting("AdminPortal:Web", web);
            b.UseSetting("AdminPortal:WebAliases", aliases);
            b.UseSetting("AdminPortal:Origin", admin);
            b.UseSetting("Sessions:Enabled", "true");
            b.UseSetting("Demo:Instance", "0123456789abcdef0123456789abcdef");
        });

    private static async Task<HttpResponseMessage> Transfer(HttpClient client, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/admin-transfer")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add("X-Lumi-Web", "1");
        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData(Domain, Vercel)]
    [InlineData(Vercel, Domain)]
    public async Task Both_exact_website_origins_reach_the_transfer_and_other_origins_are_refused(string web, string alias)
    {
        await using var app = Player(web, alias);
        var client = app.CreateClient();

        // Both listed origins pass the origin guard; the endpoint then still requires a signed-in web session.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Transfer(client, Domain)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Transfer(client, Vercel)).StatusCode);

        foreach (var origin in new[] { Admin, "https://www.lumiworld.id.vn", "https://origin.lumiworld.id.vn",
                     "http://lumiworld.id.vn", "https://lumiworld.id.vn.evil.com", "https://LUMIWORLD.id.vn", "null", "" })
        {
            var refused = await Transfer(client, origin);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Contains("ORIGIN", await refused.Content.ReadAsStringAsync());
        }

        // The player process still hides every admin path.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/admin/entry")).StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example", "")]
    [InlineData(Domain, "https://www.lumiworld.id.vn")]
    [InlineData(Domain, "https://lumiworld.id.vn.evil.com")]
    [InlineData(Domain, Domain)]
    [InlineData(Domain, Vercel + "," + Admin)]
    [InlineData("http://lumiworld.id.vn", Vercel)]
    public void Unlisted_or_duplicate_website_hosts_stop_startup(string web, string aliases)
    {
        using var app = Player(web, aliases);
        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("Unexpected admin origins", Flatten(error));
    }

    [Fact]
    public void Admin_origin_stays_on_vercel_for_this_round()
    {
        using var app = Player(Domain, Vercel, "https://admin.lumiworld.id.vn");
        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());
        Assert.Contains("Unexpected admin origins", Flatten(error));
    }

    private static string Flatten(Exception e)
    {
        var text = new StringBuilder();
        for (Exception? x = e; x != null; x = x.InnerException) text.AppendLine(x.Message);
        return text.ToString();
    }
}
