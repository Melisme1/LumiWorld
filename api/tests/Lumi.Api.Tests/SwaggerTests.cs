using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Lumi.Api.Tests;

/// <summary>Trang /swagger chỉ có khi bật Swagger:Enabled; mặc định (Testing, Production) thì 404.</summary>
[Collection("api")]
public sealed class SwaggerTests(LumiApiFactory factory)
{
    [Fact]
    public async Task Swagger_is_off_by_default()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }

    [Fact]
    public async Task Swagger_lists_endpoints_and_bearer_scheme_when_enabled()
    {
        using var enabled = factory.WithWebHostBuilder(b => b.UseSetting("Swagger:Enabled", "true"));
        var client = enabled.CreateClient();

        var doc = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, doc.StatusCode);
        string json = await doc.Content.ReadAsStringAsync();
        Assert.Contains("\"/api/v1/saves/me\"", json);
        Assert.Contains("\"Bearer\"", json);
        Assert.Contains("Idempotency-Key", json);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }
}
