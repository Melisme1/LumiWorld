using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

// Read-only projections. Never expose payment tickets, callback bodies, credentials or raw log details.
internal static class AdminDashboard
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/dashboard/{section}", Read);
    }

    private const string Period = """
        with bounds as (
          select @f::date::timestamp at time zone 'Asia/Ho_Chi_Minh' as a,
            least((@t::date+1)::timestamp at time zone 'Asia/Ho_Chi_Minh', now()) as b,
            (@t::date-@f::date+1)*interval '24 hours' as span
        )
        """;
    // Group by issuance in Vietnam. Stage timestamps survive later transitions and midnight.
    private const string Ads = """
        , tickets as (
          select t.id, player_id, created_at, started_at, completed_at, claimed_at,
                 (created_at at time zone 'Asia/Ho_Chi_Minh')::date as day,
                 status='Expired' or expires_at<=now() as expired
          from ad_tickets t cross join bounds
          where created_at>=a and created_at<b
        ), totals as (
          select count(*) as issued, count(started_at) as started, count(completed_at) as completed,
                 count(claimed_at) as claimed, count(distinct player_id) filter(where started_at is not null) as viewers,
                 count(*) filter(where started_at is not null and completed_at is null and expired) as dropped
          from tickets
        ), daily as (
          select @f::date+n as day, count(id) as issued, count(started_at) as started,
                 count(completed_at) as completed, count(claimed_at) as claimed
          from generate_series(0,@t::date-@f::date) as days(n)
          left join tickets on day=@f::date+n
          group by n
        ), leaders as (
          select player_id, count(*) as started, count(completed_at) as completed, count(claimed_at) as claimed
          from tickets where started_at is not null group by player_id
        ), ranked as (
          select l.*, p.username from leaders l join players p on p.id=l.player_id
          order by started desc, completed desc, username, player_id limit 10
        ), filtered as (
          select t.*, p.username from tickets t join players p on p.id=t.player_id
          where (@player is null or t.player_id=@player)
            and (@q='' or strpos(lower(p.username),lower(@q))>0)
        )
        select json_build_object(
          'summary',(select row_to_json(totals) from totals),
          'daily',(select json_agg(daily order by day) from daily),
          'top',coalesce((select json_agg(ranked order by started desc, completed desc, username, player_id) from ranked),'[]'),
          'total',(select count(*) from filtered),
          'items',coalesce((select json_agg(x) from (
            select username, created_at, started_at, completed_at, claimed_at, expired
            from filtered order by created_at desc, id desc limit @take offset @skip
          ) x),'[]'))::text
        """;

    private const string Accounts = """
        select json_build_object(
          'total',count(*) filter(where role='player'),
          'locked',count(*) filter(where role='player' and player_locked(is_suspended,suspended_until)),
          'new',count(*) filter(where created_at>=a and created_at<b),
          'previous',count(*) filter(where created_at>=a-span and created_at<b-span),
          'active', (select count(distinct player_id) from action_log where action not like 'admin.%'
              and at>=date_trunc('day',now(),'Asia/Ho_Chi_Minh') and at<now()),
          'yesterday', (select count(distinct player_id) from action_log where action not like 'admin.%'
              and at>=date_trunc('day',now(),'Asia/Ho_Chi_Minh')-interval '24 hours' and at<now()-interval '24 hours')
        )::text from players cross join bounds
        """;
    private const string Payments = """
        select json_build_object(
          'paid',count(*) filter(where paid_at>=a and paid_at<b),
          'previous',count(*) filter(where paid_at>=a-span and paid_at<b-span),
          'amount',coalesce(sum(amount_vnd) filter(where paid_at>=a and paid_at<b and payment_environment='live'),0),
          'sandbox',coalesce(sum(amount_vnd) filter(where paid_at>=a and paid_at<b and payment_environment='sandbox'),0),
          'unknown',coalesce(sum(amount_vnd) filter(where paid_at>=a and paid_at<b and payment_environment='unknown'),0)
        )::text from payment_orders cross join bounds where status='Paid'
        """;
    private const string Issues = """
        , orders as (
          select id,player_id,order_code,username,gems,amount_vnd,status,paid_at,created_at,
                 case when 'missing'=any(issues) then 'missing'
                      when 'overdue'=any(issues) then 'overdue' end as issue
          from admin_order_checks
        )
        """;
    private const string Queue = """
        select json_build_object('openCases',(select count(*) from moderation_cases where status in ('new','review')),
                                 'missing', count(*) filter(where issue='missing'),
                                 'overdue', count(*) filter(where issue='overdue'))::text from orders
        """;
    private const string Orders = """
        , filtered as (
          select order_code, username, gems, amount_vnd, status, issue, coalesce(paid_at,created_at) as stamp, id
          from orders cross join bounds
          where (@player is null or player_id=@player)
            and case when @kind='all' then true when @kind='paid' then status='Paid' and paid_at>=a and paid_at<b else issue=@kind end
            and (@q='' or strpos(lower(username),lower(@q))>0 or strpos(lower(order_code),lower(@q))>0)
        )
        select json_build_object('total',(select count(*) from filtered),'items',
          coalesce((select json_agg(row_to_json(x)) from (select order_code,username,gems,amount_vnd,status,issue,stamp
            from filtered order by stamp desc,id desc limit @take offset @skip) x),'[]'))::text
        """;

    private static async Task<IResult> Read(string section, DateOnly from, DateOnly to, string? kind,
        string? search, string? actor, string? target, string? logId, string? requestId, bool? period, Guid? playerId, int? page, int? size, NpgsqlDataSource db, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var sql = section switch
        {
            "accounts" => Accounts,
            "ads" => Ads,
            "payments" => Payments,
            "queue" => Issues + Queue,
            "orders" when kind is "all" or "paid" or "missing" or "overdue" => Issues + Orders,
            "history" when kind is "all" or "ok" or "failed" => AdminAudit.History,
            _ => null
        };
        if (sql == null || from>to || to>today || to.DayNumber-from.DayNumber>=90 ||
            from.Year<2000 || new[]{search,actor,target,logId,requestId}.Any(x=>x?.Length>96) || page is <1 or >1000000 || size is <1 or >50)
            return ApiProblem.Create(400,ErrorCodes.BadRequest,"Bộ lọc không hợp lệ.");
        await using var cmd = db.CreateCommand(Period + "\n" + sql);
        cmd.Parameters.AddWithValue("f",from);
        cmd.Parameters.AddWithValue("t",to);
        cmd.Parameters.AddWithValue("kind",kind ?? "");
        cmd.Parameters.AddWithValue("q",search?.Trim() ?? "");
        cmd.Parameters.AddWithValue("actor",actor?.Trim()??"");
        cmd.Parameters.AddWithValue("target",target?.Trim()??"");
        cmd.Parameters.AddWithValue("log",logId??"");
        cmd.Parameters.AddWithValue("req",requestId??"");
        cmd.Parameters.AddWithValue("period",period??false);
        cmd.Parameters.AddWithValue("player",NpgsqlTypes.NpgsqlDbType.Uuid,(object?)playerId??DBNull.Value);
        cmd.Parameters.AddWithValue("take",size ?? 15);
        cmd.Parameters.AddWithValue("skip",((page ?? 1)-1)*(size ?? 15));
        return Results.Text((string)(await cmd.ExecuteScalarAsync(ct))!,"application/json");
    }
}
