using Lumi.Api.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Lumi.Api.Features.Admin;

internal static class ModerationCases
{
    internal sealed record Decision(string? Status, string? Reason, int? Revision, string? ActionId) : IAdminInput;
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/cases", List);
        group.MapPost("/{id:guid}/cases", Create);
        group.MapPost("/{id:guid}/cases/{caseId:guid}", Advance);
    }

    private static async Task<IResult> List(string? status, string? search, Guid? playerId, int? page,
        NpgsqlDataSource db, CancellationToken ct)
    {
        if (status is not (null or "" or "new" or "review" or "resolved" or "dismissed") ||
            search?.Length>64 || page is <1 or >1000000)
            return ApiProblem.Create(400,ErrorCodes.BadRequest,"Bộ lọc không hợp lệ.");
        await using var cmd=db.CreateCommand("""
            with cases as (
              select c.id,c.player_id as "playerId",p.username,c.status,c.reason,c.decision,c.revision,
                c.opened_at as "openedAt",c.updated_at as "updatedAt",a.username as author,b.username as reviewer,
                c.action_id::text as "actionId"
              from moderation_cases c join players p on p.id=c.player_id
              join players a on a.id=c.opened_by join players b on b.id=c.updated_by
              where (@p is null or c.player_id=@p) and (@status='' or c.status=@status)
              and (@q='' or strpos(lower(p.username),lower(@q))>0 or c.id::text=lower(@q) or p.id::text=lower(@q))
            )
            select json_build_object('total',(select count(*) from cases),'items',
              coalesce((select json_agg(x) from (select * from cases order by "updatedAt" desc,id limit 20 offset @offset) x),'[]'))::text
            """);
        cmd.Parameters.AddWithValue("p",NpgsqlDbType.Uuid,(object?)playerId??DBNull.Value);
        cmd.Parameters.AddWithValue("status",status??"");
        cmd.Parameters.AddWithValue("q",search?.Trim()??"");
        cmd.Parameters.AddWithValue("offset",((page??1)-1)*20);
        return Results.Text((string)(await cmd.ExecuteScalarAsync(ct))!,"application/json");
    }

    private static async Task<IResult> Create(Guid id, Decision body, HttpContext http, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        var change=new AdminChange(http,tx,"admin.case.create",id,body.Reason);
        if (await change.Guard(ct) is {} denied) return denied;
        if (change.Reason.Length==0 || body.Status!="new" || body.ActionId!=null) return Invalid();
        await using var cmd=new NpgsqlCommand("""
            insert into moderation_cases(player_id,reason,opened_by,updated_by)
            select id,@reason,@actor,@actor from players where id=@p returning id
            """,conn,tx);
        cmd.Parameters.AddWithValue("p",id);
        cmd.Parameters.AddWithValue("actor",change.Actor);
        cmd.Parameters.AddWithValue("reason",change.Reason);
        if (await cmd.ExecuteScalarAsync(ct) is not Guid caseId)
            return ApiProblem.Create(404,ErrorCodes.NotFound,"Không tìm thấy tài khoản.");
        await change.Complete(null,new {caseId,status="new"},ct);
        return Results.Ok(new {caseId,status="new",requestId=http.TraceIdentifier});
    }

    private static IResult Invalid() => ApiProblem.Create(400,"CASE_INVALID","Kiểm tra lý do, trạng thái và hành động liên kết.");

    private static async Task<IResult> Advance(Guid id, Guid caseId, Decision body, HttpContext http,
        NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        var change=new AdminChange(http,tx,"admin.case.update",id,body.Reason);
        if (await change.Guard(ct) is {} denied) return denied;
        var status=body.Status;
        if (change.Reason.Length==0 || status is not ("review" or "resolved" or "dismissed") || body.Revision==null)
            return Invalid();
        string previous=status=="review" ? "new" : "review";
        long? link=null;
        if (!string.IsNullOrEmpty(body.ActionId))
        {
            if (status!="resolved" || !long.TryParse(body.ActionId,out long value) || value<1) return Invalid();
            link=value;
        }
        // Link only an actual change for this account, never a denial, a read or a different player.
        await using var cmd=new NpgsqlCommand("""
            update moderation_cases c set status=@next, updated_by=@actor,updated_at=clock_timestamp(),
              decision=case when @next='review' then null else @reason end,action_id=@link,revision=revision+1
            where c.id=@id and player_id=@p and revision=@revision and status=@previous
              and (@link is null or exists(select 1 from action_log l where l.id=@link
                and l.details->>'playerId'=@p::text and l.details->>'result'='ok'
                and l.action in ('admin.suspend','admin.unsuspend','admin.leaderboard_hide',
                  'admin.leaderboard_show','admin.sessions.revoke','admin.sessions.revoke_all','admin.role')))
            """,conn,tx);
        cmd.Parameters.AddWithValue("id",caseId);
        cmd.Parameters.AddWithValue("p",id);
        cmd.Parameters.AddWithValue("actor",change.Actor);
        cmd.Parameters.AddWithValue("next",status);
        cmd.Parameters.AddWithValue("previous",previous);
        cmd.Parameters.AddWithValue("revision",body.Revision.Value);
        cmd.Parameters.AddWithValue("link",NpgsqlDbType.Bigint,(object?)link??DBNull.Value);
        cmd.Parameters.AddWithValue("reason",change.Reason);
        if (await cmd.ExecuteNonQueryAsync(ct)!=1) return AdminChange.Conflict();
        await change.Complete(new {caseId,status=previous},new {caseId,status,actionId=body.ActionId},ct);
        return Results.Ok(new {caseId,status,requestId=http.TraceIdentifier});
    }
}
