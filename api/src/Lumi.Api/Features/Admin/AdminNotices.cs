using System.Text.Json.Serialization;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record NoticeDraft(Guid? Id,string? Version,string? Title,string? Body,string? Channel,
    DateTimeOffset StartsAt,DateTimeOffset EndsAt,string? Reason):IAdminInput;

// Editorial workspace only. There is no publication state, queue, delivery task or public reader.
internal static class AdminNotices
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/notices",List);
        group.MapPut("/notices",Save);
    }

    private static async Task<IResult> List(int? page,NpgsqlDataSource db,CancellationToken ct)
    {
        if(page is <1 or >100000) return ApiProblem.Create(400,ErrorCodes.BadRequest,"Trang không hợp lệ.");
        await using var cmd=db.CreateCommand("""
            select n.id,n.title,n.body,n.channel,n.starts_at,n.ends_at,n.updated_at,p.username,n.xmin::text
            from admin_notice_drafts n join players p on p.id=n.actor
            order by n.updated_at desc,n.id limit 11 offset @skip
            """);
        cmd.Parameters.AddWithValue("skip",((page??1)-1)*10);
        await using var reader=await cmd.ExecuteReaderAsync(ct);
        var items=new List<object>();
        while(await reader.ReadAsync(ct))
        {
            if(items.Count==10) return Results.Ok(new {items,more=true});
            items.Add(new {id=reader.GetGuid(0),title=reader.GetString(1),body=reader.GetString(2),channel=reader.GetString(3),
                startsAt=reader.GetDateTime(4),endsAt=reader.GetDateTime(5),updatedAt=reader.GetDateTime(6),
                username=reader.GetString(7),version=reader.GetString(8),status="draft"});
        }
        return Results.Ok(new {items,more=false});
    }

    private static async Task<IResult> Save(NoticeDraft input,HttpContext http,NpgsqlDataSource db,CancellationToken ct)
    {
        string title=input.Title?.Trim()??"",body=input.Body?.Trim()??"";
        if(title.Length is 0 or >120 || body.Length is 0 or >2000 || title.Contains('\0') || body.Contains('\0')
            || input.Channel is not ("web" or "launcher" or "game") || input.StartsAt==default || input.EndsAt<=input.StartsAt
            || string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Contains('\0') || input.Id==null && input.Version!=null)
            return ApiProblem.Create(400,ErrorCodes.BadRequest,"Kiểm tra nội dung, thời gian, kênh dự kiến và lý do.");
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        var change=new AdminChange(http,tx,"admin.notice.draft",null,input.Reason);
        if(await change.Guard(ct) is { } denied) return denied;
        var draftId=input.Id??Guid.NewGuid();
        if(input.Id!=null && string.IsNullOrEmpty(input.Version)) return AdminChange.Conflict();
        await using var cmd=new NpgsqlCommand(input.Id==null ? """
            insert into admin_notice_drafts(id,title,body,channel,starts_at,ends_at,actor)
            values(@id,@title,@body,@channel,@start,@end,@actor) returning xmin::text
            """ : """
            update admin_notice_drafts set title=@title,body=@body,channel=@channel,starts_at=@start,ends_at=@end,
                actor=@actor,updated_at=clock_timestamp() where id=@id and xmin::text=@version returning xmin::text
            """,conn,tx);
        cmd.Parameters.AddWithValue("id",draftId);
        cmd.Parameters.AddWithValue("version",input.Version??"");
        cmd.Parameters.AddWithValue("title",title);
        cmd.Parameters.AddWithValue("body",body);
        cmd.Parameters.AddWithValue("channel",input.Channel);
        cmd.Parameters.AddWithValue("start",input.StartsAt.UtcDateTime);
        cmd.Parameters.AddWithValue("end",input.EndsAt.UtcDateTime);
        cmd.Parameters.AddWithValue("actor",change.Actor);
        if(await cmd.ExecuteScalarAsync(ct) is not string version) return AdminChange.Conflict();
        await change.Complete(input.Id==null?null:new {draftId,version=input.Version},
            new {draftId,version,channel=input.Channel,status="draft"},ct);
        return Results.Ok(new {id=draftId,version,status="draft"});
    }
}
