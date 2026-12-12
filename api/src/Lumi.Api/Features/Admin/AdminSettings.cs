using Lumi.Api.Features.Config;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

internal sealed record ConfigUpdateRequest(string? Key, string? Value, string? Reason, string? Version) : IAdminInput;
internal sealed record ConfigRestoreRequest(string Key, Guid ChangeId, string Reason, string Version) : IAdminInput;

internal static class AdminSettings
{
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/config", List);
        group.MapGet("/config/history", History);
        group.MapPut("/config", (ConfigUpdateRequest request, HttpContext http, NpgsqlDataSource db,
            GameConfigService cache, CancellationToken ct) => Save(request,null,http,db,cache,ct));
        group.MapPost("/config/restore", (ConfigRestoreRequest request, HttpContext http, NpgsqlDataSource db,
            GameConfigService cache, CancellationToken ct) => Save(new(request.Key,null,request.Reason,request.Version),
                request.ChangeId,http,db,cache,ct));
    }

    private static IResult Invalid() => ApiProblem.Create(400,ErrorCodes.ConfigValueInvalid,
        "Khóa chỉ đọc hoặc giá trị không hợp lệ.");

    private static async Task<IResult> List(NpgsqlDataSource db,CancellationToken ct)
    {
        await using var cmd=db.CreateCommand(
            "select key,value,updated_at,xmin::text from game_config where key=any(@allowed) order by key");
        cmd.Parameters.AddWithValue("allowed",SettingRule.Allowed.Keys.ToArray());
        await using var reader=await cmd.ExecuteReaderAsync(ct);
        var items=new List<object>();
        while(await reader.ReadAsync(ct))
        {
            string key=reader.GetString(0);
            items.Add(new {key,value=reader.GetString(1),updatedAt=reader.GetDateTime(2),
                version=reader.GetString(3),rule=SettingRule.Allowed[key]});
        }
        return Results.Ok(new {items,checkedAt=DateTimeOffset.UtcNow});
    }

    private static async Task<IResult> History(string key,int? page,NpgsqlDataSource db,CancellationToken ct)
    {
        if(!SettingRule.Allowed.ContainsKey(key) || page is <1 or >100000) return Invalid();
        await using var cmd=db.CreateCommand("""
            select c.id,c.prior_value,c.new_value,c.prior_version,c.new_version,c.changed_at,
                p.username,c.reason,c.restored_from,c.actor
            from admin_config_changes c join players p on c.actor=p.id
            where c.key=@k order by c.changed_at desc,c.id limit 11 offset @skip
            """);
        cmd.Parameters.AddWithValue("k",key);
        cmd.Parameters.AddWithValue("skip",((page??1)-1)*10);
        await using var reader=await cmd.ExecuteReaderAsync(ct);
        var items=new List<object>();
        while(await reader.ReadAsync(ct))
        {
            if(items.Count==10) return Results.Ok(new {items,more=true});
            items.Add(new {id=reader.GetGuid(0),previous=reader.GetString(1),value=reader.GetString(2),
                priorVersion=reader.GetString(3),version=reader.GetString(4),at=reader.GetDateTime(5),
                username=reader.GetString(6),reason=reader.GetString(7),
                restoredFrom=reader.IsDBNull(8)?(Guid?)null:reader.GetGuid(8),actor=reader.GetGuid(9)});
        }
        return Results.Ok(new {items,more=false});
    }

    private static async Task<IResult> Save(ConfigUpdateRequest body,Guid? source,HttpContext http,
        NpgsqlDataSource db,GameConfigService cache,CancellationToken ct)
    {
        string key=body.Key?.Trim()??"";
        if(!SettingRule.Allowed.TryGetValue(key,out var rule))
            return key.StartsWith("market.",StringComparison.Ordinal) || key.StartsWith("trade.",StringComparison.Ordinal)
                ? ApiProblem.Create(400,ErrorCodes.ConfigKeyUnknown,"Khóa chưa được hỗ trợ.") : Invalid();
        await using var conn=await db.OpenConnectionAsync(ct);
        await using var tx=await conn.BeginTransactionAsync(ct);
        var change=new AdminChange(http,tx,source==null?"admin.config.update":"admin.config.restore",null,body.Reason,key);
        if(await change.Guard(ct) is { } refused) return refused;
        string? value=body.Value?.Trim();
        if(source is Guid id)
        {
            await using var prior=new NpgsqlCommand("select prior_value from admin_config_changes where id=@id and key=@key",conn,tx);
            prior.Parameters.AddWithValue("id",id);
            prior.Parameters.AddWithValue("key",key);
            value=await prior.ExecuteScalarAsync(ct) as string;
        }
        if(value==null) return Invalid();
        if(rule.Type=="bool") value=value.ToLowerInvariant();
        if(!rule.Valid(key,value)) return Invalid();

        // Both sides of a constraint must be checked in the same locked snapshot.
        var values=new Dictionary<string,string>();
        string current="";
        await using(var read=new NpgsqlCommand(
            "select key,value,xmin::text from game_config where key=any(@keys) order by key for update",conn,tx))
        {
            read.Parameters.AddWithValue("keys",SettingRule.Related(key));
            await using var reader=await read.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))
            {
                values[reader.GetString(0)]=reader.GetString(1);
                if(reader.GetString(0)==key) current=reader.GetString(2);
            }
        }
        if(!values.TryGetValue(key,out string? previous)) return Invalid();
        if(string.IsNullOrWhiteSpace(body.Version)) return ApiProblem.Create(428,"VERSION_REQUIRED","Hãy tải lại cấu hình.");
        if(change.Reason.Length==0 || change.Reason.Contains('\0')) return ApiProblem.Create(400,"REASON_REQUIRED","Cần nhập lý do.");
        if(change.CheckVersion(body.Version,current) is { } conflict) return conflict;
        values[key]=value;
        if(!SettingRule.Compatible(key,values)) return ApiProblem.Create(400,ErrorCodes.ConfigValueInvalid,"Giá trị xung đột với cấu hình liên quan.");
        if(previous==value) return Results.Ok(new {key,value,version=current,previousValue=previous,unchanged=true});

        await using var write=new NpgsqlCommand(
            "update game_config set value=@v,updated_at=clock_timestamp(),updated_by=@a where key=@k returning xmin::text",conn,tx);
        write.Parameters.AddWithValue("v",value);
        write.Parameters.AddWithValue("a",change.Actor);
        write.Parameters.AddWithValue("k",key);
        string version=(string)(await write.ExecuteScalarAsync(ct))!;
        Guid changeId=Guid.NewGuid();
        await using var append=new NpgsqlCommand("""
            insert into admin_config_changes(id,key,prior_value,new_value,prior_version,new_version,restored_from,actor,reason)
            values(@id,@key,@old,@new,@before,@after,@source,@actor,@why)
            """,conn,tx);
        append.Parameters.AddWithValue("id",changeId);
        append.Parameters.AddWithValue("key",key);
        append.Parameters.AddWithValue("old",previous);
        append.Parameters.AddWithValue("new",value);
        append.Parameters.AddWithValue("before",current);
        append.Parameters.AddWithValue("after",version);
        append.Parameters.AddWithValue("source",NpgsqlTypes.NpgsqlDbType.Uuid,(object?)source??DBNull.Value);
        append.Parameters.AddWithValue("actor",change.Actor);
        append.Parameters.AddWithValue("why",change.Reason);
        await append.ExecuteNonQueryAsync(ct);
        await change.Complete(new {configKey=key,version=current},new {configKey=key,version,changeId,restoredFrom=source},ct);
        cache.Invalidate();
        return Results.Ok(new {key,value,version,changeId,previousValue=previous});
    }
}
