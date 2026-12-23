using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>
/// Migration 032: resource base prices follow the game's ResourceData. New keys are added; an old key changes only
/// while it still holds 0 or the previous default, never a price an admin set; running it again changes nothing.
/// Resources of the newer islands can then be listed.
/// </summary>
[Collection("api")]
public sealed class MarketPriceMigrationTests(LumiApiFactory factory)
{
    private const string Prefix = "market.baseValue.resource.";

    [Fact]
    public async Task Migration_032_sets_new_and_default_prices_but_keeps_custom_and_admin_prices()
    {
        Guid actor = Guid.Parse((await factory.CreateClient().RegisterAsync()).PlayerId);
        string sql = File.ReadAllText(Path.Combine(LumiApiFactory.MigrationsDir, "032_sync_resource_prices.sql"));
        using var conn = new NpgsqlConnection(LumiApiFactory.OwnerConnectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        void Exec(string text, params (string, object)[] args)
        {
            using var c = new NpgsqlCommand(text, conn, tx);
            foreach (var (n, v) in args) c.Parameters.AddWithValue(n, v);
            c.ExecuteNonQuery();
        }
        string? Price(string id)
        {
            using var c = new NpgsqlCommand("select value from game_config where key=@k", conn, tx);
            c.Parameters.AddWithValue("k", Prefix + id);
            return c.ExecuteScalar() as string;
        }
        void Set(string id, string value) => Exec(
            "insert into game_config(key,value) values(@k,@v) on conflict (key) do update set value=excluded.value",
            ("k", Prefix + id), ("v", value));

        // After all migrations: the game's prices
        Assert.Equal("40", Price("plain.wheat_flour"));
        Assert.Equal("3", Price("bloomfield.dandelion_flowers"));
        Assert.Equal("25", Price("frostspire.spire_ice_quartz"));

        Exec("delete from game_config where key=@k", ("k", Prefix + "ember.magma_core")); // missing key
        Set("bloomfield.dandelion_flowers", "0");     // never priced
        Set("leafwood.roasted_acorns", "18");          // previous default
        Set("plain.wheat_flour", "22");                // someone's own price
        Set("food.wild_berry_nut_cake", "160");        // previous default, but changed by an admin
        Exec("""
            insert into admin_config_changes(id,key,prior_value,new_value,prior_version,new_version,actor,reason)
            values(@id,@k,'290','160','a','b',@actor,'test')
            """, ("id", Guid.NewGuid()), ("k", Prefix + "food.wild_berry_nut_cake"), ("actor", actor));

        for (int run = 0; run < 2; run++)
        {
            Exec(sql);
            Assert.Equal("20", Price("ember.magma_core"));
            Assert.Equal("3", Price("bloomfield.dandelion_flowers"));
            Assert.Equal("36", Price("leafwood.roasted_acorns"));
            Assert.Equal("22", Price("plain.wheat_flour"));
            Assert.Equal("160", Price("food.wild_berry_nut_cake"));
        }
        tx.Rollback();
    }

    [Fact]
    public async Task Frostveil_resource_can_be_listed_within_its_game_price_range()
    {
        var seller = factory.As(await factory.CreateClient().RegisterAsync());
        async Task<HttpResponseMessage> List(int price)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/market/listings")
            { Content = JsonContent.Create(new { resourceId = "resource.frostspire.spire_ice_quartz", amount = 2, priceCoins = price }) };
            req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            return await seller.SendAsync(req);
        }
        // base 25 × 2 units: 25..150 Coins
        Assert.Equal(HttpStatusCode.BadRequest, (await List(151)).StatusCode);
        var lot = await List(150);
        Assert.Equal(HttpStatusCode.Created, lot.StatusCode);
        Assert.Equal(75.0, (await lot.JsonAsync()).GetProperty("pricePerUnit").GetDouble());
    }
}
