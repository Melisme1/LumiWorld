using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

[Collection("api")]
public sealed class AdminCommerceTests(LumiApiFactory factory)
{
    private const string Root="/api/v1/admin/commerce/";
    private NpgsqlDataSource Db => factory.Services.GetRequiredService<NpgsqlDataSource>();

    private async Task<HttpClient> Admin()
    {
        var user=await factory.CreateClient().RegisterAsync();
        await using var cmd=Db.CreateCommand("update players set role='admin' where id=@id");
        cmd.Parameters.AddWithValue("id",Guid.Parse(user.PlayerId));
        await cmd.ExecuteNonQueryAsync();
        return factory.As(await factory.AdminLoginAsync(user));
    }

    private async Task<string> Run(string sql, string player, string other)
    {
        await using var cmd=Db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("p",Guid.Parse(player));
        cmd.Parameters.AddWithValue("q",Guid.Parse(other));
        return (await cmd.ExecuteScalarAsync())?.ToString()??"";
    }

    private static async Task<JsonElement> Read(HttpClient client,string path)
    {
        var response=await client.GetAsync(Root+path);
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    [Fact]
    public async Task Read_only_admin_routes_validate_input_and_exclude_credentials()
    {
        var player=await factory.CreateClient().RegisterAsync();
        var admin=await Admin();
        foreach (var section in new[]{"orders","wallets","market","trades"})
        {
            Assert.Equal(HttpStatusCode.Unauthorized,(await factory.CreateClient().GetAsync(Root+section)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,(await factory.As(player).GetAsync(Root+section)).StatusCode);
            Assert.False((await admin.PostAsJsonAsync(Root+section,new {})).IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,(await admin.GetAsync(Root+section+"?size=51")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await admin.GetAsync(Root+section+"/"+Guid.NewGuid())).StatusCode);
        }
        foreach(var bad in new[]{"?provider=bad","?environment=bad","?status=Success","?from=2026-02-01","?from=2026-03-01&to=2026-02-01"})
            Assert.Equal(HttpStatusCode.BadRequest,(await admin.GetAsync(Root+"orders"+bad)).StatusCode);
    }

    [Fact]
    public async Task Orders_separate_environments_check_owner_amount_and_preserve_unknown_evidence()
    {
        var p=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var q=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var admin=await Admin();
        await Run("""
            insert into payment_orders(id,order_code,player_id,package_id,gems,amount_vnd,provider,status,
              created_at,expires_at,paid_at,payment_environment,provider_txn_id,last_callback,pay_ticket_hash)
            select gen_random_uuid(),@p::text||n,@p,'gems_55',55,50000,'vnpay',case when n=4 then 'Pending' else 'Paid' end,
             '2025-01-01 15:00Z','2025-01-01 16:00Z',case when n<>4 then timestamptz '2025-01-01 17:00Z' end,
             case when n=1 then 'live' when n=2 then 'sandbox' else 'unknown' end,
             'secret-'||@p::text||n||'4321',
             case when n=1 then jsonb_build_object('source','querydr','raw','{"vnp_ResponseCode":"00","vnp_SecureHash":"DO_NOT_SEND"}')
                  when n=2 then jsonb_build_object('source','return-signed','vnp_TransactionStatus','00','vnp_SecureHash','DO_NOT_SEND')
                  when n=3 then jsonb_build_object('source','ipn','vnp_ResponseCode','00') end,'DO_NOT_SEND'
            from generate_series(1,4) n;
            insert into gem_ledger(player_id,delta,balance_after,reason,order_id)
            select case when right(order_code,1)='3' then @q else @p end,
              case when right(order_code,1)='2' then 54 else 55 end,55,'topup',id from payment_orders
            where player_id=@p and right(order_code,1)<>'1';
            """,p,q);
        string filter="orders?playerId="+p;
        var all=await Read(admin,filter+"&size=2&page=2");
        Assert.Equal(4,all.GetProperty("total").GetInt32());
        Assert.Equal(2,all.GetProperty("items").GetArrayLength());
        Assert.Equal(4,all.GetProperty("flagged").GetInt32());
        foreach(string env in new[]{"live","sandbox","unknown"}) Assert.Equal(50000,all.GetProperty(env).GetInt32());
        foreach(var pair in new[]{("missing",1),("amount",1),("overdue",1),("mismatch",2)})
            Assert.Equal(pair.Item2,(await Read(admin,filter+"&issue="+pair.Item1)).GetProperty("total").GetInt32());
        var byDay=filter+"&from=2025-01-02&to=2025-01-02";
        Assert.Equal(0,(await Read(admin,byDay)).GetProperty("total").GetInt32());
        Assert.Equal(3,(await Read(admin,byDay+"&dateField=paid&status=Paid")).GetProperty("total").GetInt32());
        var sources=new string?[]{"querydr","return-signed","ipn",null};
        for(int i=0;i<4;i++)
        {
            var row=Assert.Single((await Read(admin,filter+"&search="+p+(i+1))).GetProperty("items").EnumerateArray());
            var detail=await Read(admin,"orders/"+row.GetProperty("id").GetString());
            Assert.Equal(sources[i],detail.GetProperty("source").GetString());
            Assert.DoesNotContain("secret-",detail.GetRawText());
            Assert.DoesNotContain("DO_NOT_SEND",detail.GetRawText());
            Assert.DoesNotContain("last_callback",detail.GetRawText());
            Assert.EndsWith("4321",detail.GetProperty("transaction").GetString());
            if(i==0)Assert.Equal("00",detail.GetProperty("response").GetString());
        }
        var split=await Read(admin,filter+"&environment=sandbox&provider=vnpay");
        Assert.Equal(1,split.GetProperty("total").GetInt32());
        Assert.Equal(0,split.GetProperty("live").GetInt32());
    }

    [Fact]
    public async Task Wallet_uses_nonzero_opening_rewards_spend_and_all_pages_without_mutating()
    {
        var p=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var q=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var admin=await Admin();
        await Run("""
            insert into gem_wallets(player_id,balance) values(@p,113),(@q,80);
            insert into gem_ledger(player_id,delta,balance_after,reason)
              select @p,1,100+n,'achievement' from generate_series(1,21) n order by n;
            insert into gem_ledger(player_id,delta,balance_after,reason) values
              (@p,-8,113,'spend'),(@q,2,22,'achievement'),(@q,3,29,'topup');
            """,p,q);
        var first=await Read(admin,"wallets/"+p);
        Assert.Equal(100,first.GetProperty("opening").GetInt32());
        Assert.Equal(113,first.GetProperty("expected").GetInt32());
        Assert.Empty(first.GetProperty("issues").EnumerateArray());
        Assert.Equal(20,first.GetProperty("lines").GetArrayLength());
        Assert.Equal(2,(await Read(admin,"wallets/"+p+"?page=2")).GetProperty("lines").GetArrayLength());
        var bad=await Read(admin,"wallets/"+q);
        var issues=bad.GetProperty("issues").EnumerateArray().Select(x=>x.GetString()).ToList();
        Assert.Contains("chain",issues);Assert.Contains("balance",issues);Assert.Contains("orphan",issues);
        await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Read(admin,"wallets/"+q)));
        Assert.Equal("80",await Run("select balance from gem_wallets where player_id=@q",p,q));
        Assert.Equal("2",await Run("select count(*) from gem_ledger where player_id=@q",p,q));
    }

    [Fact]
    public async Task Market_uses_historical_fee_and_trade_history_with_no_inventory_writes()
    {
        var p=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var q=(await factory.CreateClient().RegisterAsync()).PlayerId;
        var admin=await Admin();
        await Run("""
            insert into listings(id,seller_id,buyer_id,resource_id,amount,price_coins,status,expires_at,sold_at)
            values(gen_random_uuid(),@p,@q,'wood',3,200,'Sold',now()+interval '1 day',now());
            insert into action_log(player_id,action,details)
              select @q,'market.buy',jsonb_build_object('listingId',id,'fee',11,'secret','NOT_PUBLIC') from listings where seller_id=@p;
            insert into card_trades(id,from_player,to_player,offer_card_id,offer_count,request_card_id,request_count,status,expires_at)
            values(gen_random_uuid(),@p,@q,'card.one',2,'card.two',1,'Pending',now()-interval '1 hour');
            insert into action_log(player_id,action,details)
              select @p,'trade.offer',jsonb_build_object('tradeId',id) from card_trades where from_player=@p;
            """,p,q);
        var lots=await Read(admin,"market?playerId="+q+"&status=Sold&search=wood");
        Assert.Equal(11,lots.GetProperty("fees").GetInt32());
        Assert.Equal(200,lots.GetProperty("coins").GetInt32());
        var lot=await Read(admin,"market/"+lots.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.DoesNotContain("NOT_PUBLIC",lot.GetRawText());
        Assert.Single(lot.GetProperty("history").EnumerateArray());
        var offers=await Read(admin,"trades?playerId="+p+"&search=card.two");
        var trade=await Read(admin,"trades/"+offers.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Single(trade.GetProperty("history").EnumerateArray());
        Assert.Equal("Pending",await Run("select status from card_trades where from_player=@p",p,q));
    }
}
