using Lumi.Api.Infrastructure;
using Npgsql;
using NpgsqlTypes;
using System.Text.Json;

namespace Lumi.Api.Features.Admin;

// GET only. No call to a payment provider, credit service, listing expiry or trade resolution.
internal static class AdminCommerce
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/commerce/{section}", List);
        group.MapGet("/commerce/{section}/{id:guid}", Detail);
    }

    internal sealed record Filters(string? Search, string? Status, string? Provider, string? Environment,
        string? Issue, string? DateField, DateOnly? From, DateOnly? To, Guid? PlayerId, int? Page, int? Size);

    private const string Orders = """
        select id,order_code,player_id,username,package_id,provider,payment_environment,status,
          amount_vnd,gems,created_at,paid_at,issues,
          case when @field='paid' then paid_at else created_at end stamp
        from admin_order_checks
        where (@env='' or payment_environment=@env) and (@provider='' or provider=@provider)
          and (@player is null or player_id=@player)
          and (@search='' or strpos(lower(username),@search)>0 or strpos(lower(order_code),@search)>0
               or player_id::text=@search or id::text=@search)
        """;
    private const string Wallets = """
        select w.*,player_id as id,username as stamp from admin_wallet_checks w
        where (@player is null or player_id=@player)
          and (@search='' or strpos(lower(username),@search)>0 or player_id::text=@search)
        """;
    private const string Market = """
        select l.id,s.username as seller,b.username as buyer,l.resource_id,l.amount,l.price_coins,
               l.status,l.created_at,l.expires_at,l.sold_at,l.closed_at,l.created_at as stamp,
               case when l.status='Sold' then purchase.fee end as fee
        from listings l join players s on s.id=l.seller_id left join players b on b.id=l.buyer_id
        left join lateral (
          select case when a.details->>'fee' ~ '^[0-9]{1,10}$'
                       then (a.details->>'fee')::bigint end as fee
          from action_log a where a.action like 'market.%' and a.action='market.buy'
            and a.details->>'listingId'=l.id::text and a.player_id=l.buyer_id
          order by a.at desc,a.id desc limit 1
        ) purchase on true
        where (@player is null or @player in (l.seller_id,l.buyer_id)) and
          (@search='' or l.id::text=@search or strpos(lower(s.username),@search)>0
           or strpos(lower(b.username),@search)>0 or strpos(lower(l.resource_id),@search)>0)
        """;
    private const string Trades = """
        select t.id,s.username as sender,r.username as recipient,t.offer_card_id,t.offer_count,
               t.request_card_id,t.request_count,t.created_at,t.expires_at,t.resolved_at,t.status,t.created_at as stamp
        from card_trades t join players s on s.id=t.from_player join players r on r.id=t.to_player
        where (@player is null or @player in (t.from_player,t.to_player)) and
          (@search='' or t.id::text=@search or strpos(lower(s.username),@search)>0 or strpos(lower(r.username),@search)>0
           or strpos(lower(t.offer_card_id),@search)>0 or strpos(lower(t.request_card_id),@search)>0)
        """;
    private const string OrderTotals = """
        'flagged',count(*) filter(where cardinality(issues)>0),
        'paid',count(*) filter(where status='Paid'),
        'live',coalesce(sum(amount_vnd) filter(where status='Paid' and payment_environment='live'),0),
        'sandbox',coalesce(sum(amount_vnd) filter(where status='Paid' and payment_environment='sandbox'),0),
        'unknown',coalesce(sum(amount_vnd) filter(where status='Paid' and payment_environment='unknown'),0)
        """;
    private const string MarketTotals = """
        'sold',count(*) filter(where status='Sold'),
        'coins',coalesce(sum(price_coins) filter(where status='Sold'),0),
        'fees',coalesce(sum(fee),0),'unknownFees',count(*) filter(where status='Sold' and fee is null)
        """;

    private static IResult Invalid() => ApiProblem.Create(400,ErrorCodes.BadRequest,"Bộ lọc không hợp lệ.");
    private static IResult Missing() => ApiProblem.Create(404,ErrorCodes.NotFound,"Không tìm thấy dữ liệu.");
    private static IResult Json(string text) => Results.Text(text,"application/json");

    private static async Task<IResult> List(string section, [AsParameters] Filters f, NpgsqlDataSource db, CancellationToken ct)
    {
        var source=section switch { "orders"=>Orders, "wallets"=>Wallets, "market"=>Market, "trades"=>Trades, _=>null };
        if (source==null) return Missing();
        var status=f.Status??"";
        var issue=f.Issue??"";
        bool validStatus=status=="" || (section switch {
            "orders"=>status is "Pending" or "Paid" or "Failed" or "Cancelled" or "Expired",
            "market"=>status is "Active" or "Sold" or "Cancelled" or "Expired",
            "trades"=>status is "Pending" or "Accepted" or "Declined" or "Cancelled" or "Expired",
            _=>false
        });
        bool validIssue=issue=="" || (section switch {
            "orders"=>issue is "flagged" or "missing" or "amount" or "overdue" or "mismatch" or "timestamp",
            "wallets"=>issue is "flagged" or "chain" or "balance" or "opening" or "wallet_missing" or "no_ledger" or "orphan",
            _=>false
        });
        if (!validStatus || !validIssue || f.Page is <1 or >1000000 || f.Size is <1 or >50 ||
            f.Search?.Length>96 || f.Provider is not (null or "" or "vnpay" or "sepay") ||
            f.Environment is not (null or "" or "live" or "sandbox" or "unknown") ||
            f.DateField is not (null or "" or "paid" or "created") ||
            section!="orders" && (f.DateField=="paid" || !string.IsNullOrEmpty(f.Provider) || !string.IsNullOrEmpty(f.Environment)) ||
            (f.From==null)!=(f.To==null) || f.From>f.To || f.From?.Year<2000 ||
            f.From.HasValue && (section=="wallets" || f.To!.Value.DayNumber-f.From.Value.DayNumber>=90 || f.To.Value.Year>9998))
            return Invalid();

        var totals=section switch {
            "orders"=>OrderTotals,"market"=>MarketTotals,
            "wallets"=>"'flagged',count(*) filter(where cardinality(issues)>0),'different',count(*) filter(where 'balance'=any(issues))",
            _=>"'accepted',count(*) filter(where status='Accepted'),'pending',count(*) filter(where status='Pending')"
        };
        var conditions=new List<string>{"true"};
        if (status!="") conditions.Add("status=@status");
        if (issue!="") conditions.Add(issue=="flagged" ? "cardinality(issues)>0" : "@issue=any(issues)");
        if (f.From.HasValue) conditions.Add("stamp>=(@from::date at time zone 'Asia/Ho_Chi_Minh') and stamp<((@to::date+1) at time zone 'Asia/Ho_Chi_Minh')");
        var order=section=="wallets" ? "username,id" : "stamp desc nulls last,id";
        // A single statement gives the page and all filtered totals the same snapshot.
        await using var cmd=db.CreateCommand($"""
            with source as ({source}), matches as (select * from source where {string.Join(" and ",conditions)})
            select json_build_object('total',count(*),{totals},'items',
              coalesce((select json_agg(x) from (select * from matches order by {order} limit @take offset @skip) x),'[]'))::text
            from matches
            """);
        int size=f.Size??20;
        cmd.Parameters.AddWithValue("search",f.Search?.Trim().ToLowerInvariant()??"");
        cmd.Parameters.AddWithValue("status",status);
        cmd.Parameters.AddWithValue("issue",issue);
        cmd.Parameters.AddWithValue("field",f.DateField??"created");
        cmd.Parameters.AddWithValue("provider",f.Provider??"");
        cmd.Parameters.AddWithValue("env",f.Environment??"");
        cmd.Parameters.AddWithValue("player",NpgsqlDbType.Uuid,(object?)f.PlayerId??DBNull.Value);
        cmd.Parameters.AddWithValue("from",NpgsqlDbType.Date,(object?)f.From??DBNull.Value);
        cmd.Parameters.AddWithValue("to",NpgsqlDbType.Date,(object?)f.To??DBNull.Value);
        cmd.Parameters.AddWithValue("take",size);
        cmd.Parameters.AddWithValue("skip",((f.Page??1)-1)*size);
        return Json((string)(await cmd.ExecuteScalarAsync(ct))!);
    }

    private const string OrderDetail = """
        select (to_jsonb(c) || jsonb_build_object(
          'ledger_id',c.ledger_id::text,
          'transaction',case when o.provider_txn_id is null then null
             when length(o.provider_txn_id)<=4 then '••••' else '••••' || right(o.provider_txn_id,4) end,
          'source',case when o.provider='vnpay' and o.last_callback->>'source' in ('ipn','return','return-signed','querydr')
                         then o.last_callback->>'source' end,
          'response',case when o.last_callback->>'vnp_ResponseCode' ~ '^[0-9]{2}$' then o.last_callback->>'vnp_ResponseCode' end,
          'transaction_status',case when o.last_callback->>'vnp_TransactionStatus' ~ '^[0-9]{2}$' then o.last_callback->>'vnp_TransactionStatus' end,
          'amount_mismatch',exists(select 1 from action_log where action='payment.amountMismatch' and details->>'orderId'=o.id::text)
        ))::text,case when o.provider='vnpay' and o.last_callback->>'source'='querydr' then o.last_callback->>'raw' end
        from admin_order_checks c join payment_orders o on o.id=c.id where c.id=@id
        """;
    private const string WalletDetail = """
        select (to_jsonb(w) || jsonb_build_object('lines',coalesce((
          select jsonb_agg(x) from (
            select l.id::text as ledger_id,l.at,l.delta,l.balance_after,l.reason,o.order_code,o.id as order_id
            from gem_ledger l left join payment_orders o on o.id=l.order_id
            where l.player_id=@id order by l.id desc limit 20 offset @skip
          ) x),'[]'::jsonb)))::text from admin_wallet_checks w where player_id=@id
        """;
    private static string History(bool market)
    {
        var key=market?"listingId":"tradeId";
        var events=market?"'market.list','market.buy','market.cancel'":"'trade.offer','trade.accepted','trade.declined','trade.cancelled','trade.expired'";
        return $"""
          with record as ({(market?Market:Trades)} and {(market?"l":"t")}.id=@id)
          select (to_jsonb(r) || jsonb_build_object('history',coalesce((
            select jsonb_agg(x) from (
              select a.at,a.action,p.username from action_log a left join players p on p.id=a.player_id
              where a.action like '{(market?"market":"trade")}.%' and a.action in ({events}) and a.details->>'{key}'=@id::text
              order by a.at,a.id
            ) x),'[]'::jsonb)))::text from record r
          """;
    }

    private static async Task<IResult> Detail(string section, Guid id, int? page, NpgsqlDataSource db, CancellationToken ct)
    {
        if (page is <1 or >1000000) return Invalid();
        string? sql=section switch {
            "orders"=>OrderDetail,"wallets"=>WalletDetail,
            "market" or "trades"=>History(section=="market"),_=>null
        };
        if (sql==null) return Missing();
        await using var cmd=db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id",id);
        cmd.Parameters.AddWithValue("search","");
        cmd.Parameters.AddWithValue("player",NpgsqlDbType.Uuid,DBNull.Value);
        cmd.Parameters.AddWithValue("skip",((page??1)-1)*20);
        await using var r=await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return Missing();
        if (section!="orders" || r.IsDBNull(1)) return Json(r.GetString(0));

        // Legacy QueryDR stores a stringified response. Only two short numerical codes may leave the server.
        var data=System.Text.Json.Nodes.JsonNode.Parse(r.GetString(0))!;
        try
        {
            using var doc=JsonDocument.Parse(r.GetString(1));
            string? Code(string key) => doc.RootElement.ValueKind==JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(key,out var v) && v.ToString() is { Length:2 } s && s.All(char.IsAsciiDigit) ? s : null;
            data["response"]=Code("vnp_ResponseCode");
            data["transaction_status"]=Code("vnp_TransactionStatus");
        }
        catch (JsonException) { /* Missing evidence is not a successful query. */ }
        return Json(data.ToJsonString());
    }
}
