using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

internal static class AdminAudit
{
    internal static object Context(HttpContext http) => new {
        requestId=http.TraceIdentifier,
        environment=http.RequestServices.GetRequiredService<IHostEnvironment>().EnvironmentName
    };

    // Capture access checks which finish before the endpoint filter. Never read headers, query or body.
    internal static async Task Observe(HttpContext http, RequestDelegate next)
    {
        await next(http);
        if (http.Response.StatusCode is not (401 or 403 or 429) ||
            !(http.Request.Path.StartsWithSegments("/api/v1/admin") || http.Request.Path=="/api/v1/auth/admin-transfer") ||
            http.Items.ContainsKey(typeof(AdminAudit))) return;
        var db=http.RequestServices.GetRequiredService<NpgsqlDataSource>();
        var actor=http.User.Identity?.IsAuthenticated==true ? http.User.PlayerId() : (Guid?)null;
        await using var conn=await db.OpenConnectionAsync();
        await ActionLog.WriteAsync(conn,actor,"admin.access.denied",new {
            requestId=http.TraceIdentifier, result=http.Response.StatusCode,
            environment=http.RequestServices.GetRequiredService<IHostEnvironment>().EnvironmentName,
            operation=(http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText,
            playerId=http.Request.RouteValues["id"]
        });
    }

    // Project only known, non-secret fields. Never return raw action_log.details.
    internal const string History = """
        , filtered as (
          select l.id,l.at,coalesce(p.username,'Chưa xác thực') as username,l.action,
            coalesce(t.username,left(l.details->>'key',80)) as target,
            l.player_id as "actorId",t.id as "targetId",l.details->>'requestId' as "requestId",
            l.details->>'environment' as environment, left(l.details->>'reason',200) as reason,
            l.details->>'operation' as operation, l.details->>'result' as result,
            l.details->'before' as old_state,l.details->'after' as new_state,
            l.action not in ('admin.rejected','admin.access.denied','admin.mfa.failed','admin.reauth.failed') as success
          from action_log l left join players p on p.id=l.player_id
          left join players t on t.id::text=l.details->>'playerId' cross join bounds
          where l.action like 'admin.%'
            and (@log='' or l.id::text=@log)
            and (@req='' or l.details->>'requestId'=@req)
            and (not @period or (l.at>=a and l.at<b))
            and (@actor='' or p.id::text=@actor or strpos(lower(p.username),lower(@actor))>0)
            and (@target='' or t.id::text=@target or strpos(lower(t.username),lower(@target))>0)
            and (@q='' or strpos(lower(p.username),lower(@q))>0 or strpos(lower(t.username),lower(@q))>0
              or l.id::text=@q or l.details->>'requestId'=@q)
            and (@kind='all' or (@kind='failed')=(l.action in ('admin.rejected','admin.access.denied','admin.mfa.failed','admin.reauth.failed')))
        ), page_rows as (select * from filtered order by at desc,id desc limit @take offset @skip)
        select json_build_object('total',(select count(*) from filtered),'items',
          coalesce((select json_agg(x) from (select id::text as "logId",at,username,action,target,success,
            "actorId","targetId","requestId",environment,reason,operation,result,
            (select jsonb_object_agg(key,value) from jsonb_each(case when jsonb_typeof(old_state)='object' then old_state else '{}' end)
             where key in ('Role','Suspended','Until','hidden','caseId','status','actionId','count','scope','channel','changeId','restoredFrom','configKey','version','draftId')
             and jsonb_typeof(value) in ('boolean','number','string')) as before,
            (select jsonb_object_agg(key,value) from jsonb_each(case when jsonb_typeof(new_state)='object' then new_state else '{}' end)
             where key in ('Role','Suspended','Until','hidden','caseId','status','actionId','count','scope','channel','changeId','restoredFrom','configKey','version','draftId')
             and jsonb_typeof(value) in ('boolean','number','string')) as after
            from page_rows order by at desc,id desc) x),'[]'))::text
        """;
}
