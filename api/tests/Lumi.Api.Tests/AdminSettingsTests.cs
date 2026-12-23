using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

internal static class SettingTestHelpers
{
    internal static async Task<JsonElement> SettingAsync(this HttpClient client,string key) =>
        (await (await client.GetAsync("/api/v1/admin/config")).JsonAsync()).GetProperty("items")
            .EnumerateArray().Single(x=>x.GetProperty("key").GetString()==key);

    internal static async Task<HttpResponseMessage> SetConfigAsync(this HttpClient client,string key,string value) =>
        await client.PutAsJsonAsync("/api/v1/admin/config",new {key,value,reason="QA",
            version=(await client.SettingAsync(key)).GetProperty("version").GetString()});
}

[Collection("api")]
public sealed class AdminSettingsTests(LumiApiFactory factory)
{
    private async Task<HttpClient> Admin()
    {
        var admin=await factory.CreateClient().RegisterAsync();
        await using var cmd=factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set role='admin' where id=@p");
        cmd.Parameters.AddWithValue("p",Guid.Parse(admin.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return factory.As(await factory.AdminLoginAsync(admin));
    }
    private const string Route="/api/v1/admin/config";

    [Fact]
    public async Task Restore_uses_the_original_snapshot_and_records_an_independent_revision()
    {
        var admin=await Admin();
        const string key="world.maxTiles";
        var before=await admin.SettingAsync(key);
        string? version=before.GetProperty("version").GetString(),value=before.GetProperty("value").GetString();
        var updated=await (await admin.SetConfigAsync(key,"501")).JsonAsync();
        var changeId=updated.GetProperty("changeId").GetGuid();
        string? next=updated.GetProperty("version").GetString();
        Assert.Equal("ADMIN_CONFLICT",await (await admin.PutAsJsonAsync(Route,new {key,value,version,reason="stale"})).CodeAsync());
        Task<HttpResponseMessage> Restore(string k,string? v) => admin.PostAsJsonAsync(Route+"/restore",
            new {key=k,changeId,version=v,reason="restore QA",value="1234"});
        Assert.Equal(HttpStatusCode.BadRequest,(await Restore("market.feePercent",next)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Restore("site.download.version",next)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Restore(key,version)).StatusCode);
        var restored=await (await Restore(key,next)).JsonAsync();
        Assert.Equal(value,restored.GetProperty("value").GetString());
        Assert.NotEqual(next,restored.GetProperty("version").GetString());
        Assert.NotEqual(version,restored.GetProperty("version").GetString());
        var history=(await (await admin.GetAsync(Route+"/history?key="+key)).JsonAsync()).GetProperty("items");
        Assert.Equal(changeId,history[0].GetProperty("restoredFrom").GetGuid());
        Assert.Equal("restore QA",history[0].GetProperty("reason").GetString());
        Assert.Equal(history[1].GetProperty("actor").GetGuid(),history[0].GetProperty("actor").GetGuid());
        Assert.Equal(value,(await (await admin.GetAsync("/api/v1/config")).JsonAsync()).GetProperty("worldMaxTiles").ToString());
    }

    [Fact]
    public async Task Only_allowed_keys_valid_pairs_and_current_versions()
    {
        var admin=await Admin();
        Assert.DoesNotContain("site.download.",await admin.GetStringAsync(Route));
        const string key="market.feePercent";
        Assert.Equal("VERSION_REQUIRED",await (await admin.PutAsJsonAsync(Route,new {key,value="7",reason="QA"})).CodeAsync());
        var version=(await admin.SettingAsync(key)).GetProperty("version").GetString();
        Assert.Equal("REASON_REQUIRED",await (await admin.PutAsJsonAsync(Route,new {key,value="7",version})).CodeAsync());
        foreach(var (k,v) in new[]{("market.minPriceFactor","4"),("market.listingHours","721"),
            ("world.maxTiles","-1"),("obstacle.allowedKinds","Unknown"),("obstacle.allowedKinds","ForestFire,ForestFire"),
            ("obstacle.allowedKinds","ForestFire, Cyclone"),("obstacle.allowedKinds","ForestFire,"),("obstacle.allowedKinds","forestfire"),("obstacle.allowedKinds",""),("obstacle.allowedKinds","Meteor,Cyclone"),("site.media.baseUrl","https://a:b@cdn.example/")})
            Assert.Equal("CONFIG_VALUE_INVALID",await (await admin.SetConfigAsync(k,v)).CodeAsync());
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.GetAsync(Route+"/history?key=site.download.url")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync(Route,new {key="market.baseValue.fake",value="1",version,reason="test"})).StatusCode);
    }

    [Fact]
    public async Task Obstacle_kind_list_accepts_any_known_island_disasters()
    {
        var admin=await Admin();
        const string key="obstacle.allowedKinds";
        var original=(await admin.SettingAsync(key)).GetProperty("value").GetString()!;
        try
        {
            foreach(var value in new[]{"Sandstorm","FrostGale,Blizzard,Hailstorm","Drought,ForestFire",
                "ForestFire,Cyclone,Drought,Sandstorm,Heatwave,VolcanicEruption,FrostGale,Blizzard,Hailstorm"})
            {
                (await admin.SetConfigAsync(key,value)).EnsureSuccessStatusCode();
                Assert.Equal(value,(await admin.SettingAsync(key)).GetProperty("value").GetString());
            }
        }
        finally
        {
            (await admin.SetConfigAsync(key,original)).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Cannot_restore_a_value_that_now_violates_another_setting()
    {
        var admin=await Admin();
        const string key="market.maxPriceFactor";
        var original=(await admin.SettingAsync(key)).GetProperty("value").GetString()!;
        var min=(await admin.SettingAsync("market.minPriceFactor")).GetProperty("value").GetString()!;
        var updated=await (await admin.SetConfigAsync(key,"6")).JsonAsync();
        try
        {
            (await admin.SetConfigAsync("market.minPriceFactor","5")).EnsureSuccessStatusCode();
            var response=await admin.PostAsJsonAsync(Route+"/restore",new {key,reason="test",
                version=updated.GetProperty("version"),changeId=updated.GetProperty("changeId")});
            Assert.Equal("CONFIG_VALUE_INVALID",await response.CodeAsync());
            Assert.Equal("6",(await admin.SettingAsync(key)).GetProperty("value").GetString());
        }
        finally
        {
            (await admin.SetConfigAsync("market.minPriceFactor",min)).EnsureSuccessStatusCode();
            (await admin.SetConfigAsync(key,original)).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task Stale_notice_cannot_overwrite_a_newer_draft()
    {
        var admin=await Admin();
        const string route="/api/v1/admin/notices";
        var startsAt=DateTimeOffset.UtcNow;
        var draft=new {title="Draft",body="Initial",channel="game",startsAt,endsAt=startsAt.AddDays(1),reason="QA"};
        var result=await (await admin.PutAsJsonAsync(route,draft)).JsonAsync();
        var edit=new {id=result.GetProperty("id"),version=result.GetProperty("version"),
            draft.title,body="Edited",draft.channel,startsAt,draft.endsAt,draft.reason};
        (await admin.PutAsJsonAsync(route,edit)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await admin.PutAsJsonAsync(route,edit with {body="Stale"})).StatusCode);
        var first=(await (await admin.GetAsync(route)).JsonAsync()).GetProperty("items")[0];
        Assert.Equal("Edited",first.GetProperty("body").GetString());
        Assert.Equal("draft",first.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Draft_only_and_no_publication_endpoint()
    {
        var admin=await Admin();
        const string path="/api/v1/admin/notices";
        var startsAt=DateTimeOffset.UtcNow;
        var draft=new {title="QA",body="Preview",channel="launcher",startsAt,endsAt=startsAt.AddHours(1),reason="test"};
        var saved=await (await admin.PutAsJsonAsync(path,draft)).JsonAsync();
        Assert.Equal("draft",saved.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync(path,draft with {endsAt=startsAt})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync(path,draft with {channel="email"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync(path,new {draft.title,draft.body,draft.channel,
            startsAt,draft.endsAt,draft.reason,publish=true})).StatusCode);
        Assert.True((await admin.PostAsJsonAsync(path+"/publish",draft)).StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound);
        Assert.True((await admin.PutAsJsonAsync("/api/v1/admin/releases/status",draft)).StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound);
        var player=factory.As(await factory.CreateClient().RegisterAsync());
        foreach(string endpoint in new[]{path,Route+"/history?key=market.feePercent","/api/v1/admin/releases/status"})
            Assert.Equal(HttpStatusCode.Forbidden,(await player.GetAsync(endpoint)).StatusCode);
    }
}
