using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

public sealed record SuspendRequest(string? Reason, string? Version, DateTimeOffset? Until) : IAdminInput;

public sealed record RoleRequest(string? Role, string? Reason, string? Version, string? ConfirmUsername) : IAdminInput;

/// <summary>
/// Admin quản lý người chơi: tìm, khóa / mở khóa, cấp / gỡ quyền admin.
/// Khóa có hiệu lực ngay: token còn hạn bị từ chối ở request kế tiếp (OnTokenValidated trong Program.cs).
/// Admin không tự khóa hay tự đổi quyền của mình, và không khóa admin khác (gỡ quyền trước),
/// nên lúc nào cũng còn ít nhất một admin dùng được. Mọi thay đổi ghi action_log kèm admin đã làm.
/// </summary>
public static class AdminPlayerEndpoints
{
    private const int MaxPageSize = 50;
    private const int MaxSearchLength = 64;
    private const int MaxReasonLength = 200;

    public static void MapAdminPlayerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/players").RequireAdmin();
        group.MapGet("/", List);
        ModerationCases.Map(group);
        if (app.ServiceProvider.GetRequiredService<SessionPolicy>().Enabled) AdminPlayerSessions.Map(group);
        group.MapPost("/{id:guid}/suspend", Suspend);
        group.MapPost("/{id:guid}/unsuspend", Unsuspend);
        group.MapPost("/{id:guid}/role", SetRole);
    }

    /// <summary>
    /// Danh sách người chơi, mới nhất trước. search lọc theo username hoặc tên hiển thị (không phân biệt hoa thường);
    /// suspended=true chỉ lấy tài khoản bị khóa.
    /// </summary>
    private static async Task<IResult> List(
        string? search, bool? suspended, int? page, int? pageSize,
        string? role, DateOnly? from, DateOnly? to, string? sort, Guid? playerId,
        ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;

        int size = Math.Clamp(pageSize ?? 20, 1, MaxPageSize);
        int pageNo = Math.Max(1, page ?? 1);

        var where = new List<string>();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand { Connection = conn };

        string text = (search ?? string.Empty).Trim();
        if (text.Length > MaxSearchLength)
            return ApiProblem.Create(400, ErrorCodes.SearchInvalid, $"Search text is at most {MaxSearchLength} characters.");
        if (Guid.TryParse(text,out var exact))
        {
            where.Add("p.id=@exact");
            cmd.Parameters.AddWithValue("exact",exact);
        }
        else if (text.Length > 0)
        {
            where.Add("(p.username_normalized like @q or lower(p.display_name) like @q)");
            cmd.Parameters.AddWithValue("q", "%" + EscapeLike(text.ToLowerInvariant()) + "%");
        }
        if (suspended is bool locked) where.Add(locked ? "player_locked(p.is_suspended,p.suspended_until)" : "not player_locked(p.is_suspended,p.suspended_until)");
        if (role != null && role is not ("player" or "admin") || pageNo>1000000 ||
            (from == null) != (to == null) || from>to ||
            from.HasValue && to!.Value.DayNumber-from.Value.DayNumber>=90)
            return ApiProblem.Create(400,ErrorCodes.BadRequest,"Bộ lọc không hợp lệ.");
        if (playerId.HasValue) { where.Add("p.id=@id"); cmd.Parameters.AddWithValue("id",playerId.Value); }
        if (role != null) { where.Add("p.role=@role"); cmd.Parameters.AddWithValue("role",role); }
        if (from.HasValue)
        {
            where.Add("p.created_at >= (@f::date at time zone 'Asia/Ho_Chi_Minh') and p.created_at < ((@t::date+1) at time zone 'Asia/Ho_Chi_Minh')");
            cmd.Parameters.AddWithValue("f",from.Value);
            cmd.Parameters.AddWithValue("t",to!.Value);
        }
        string order = sort switch {
            "username" => "p.username_normalized", "oldest" => "p.created_at",
            "login" => "p.last_login_at desc nulls last", _ => "p.created_at desc"
        };

        cmd.CommandText =
            "select p.id, p.username, p.display_name, p.role, player_locked(p.is_suspended,p.suspended_until), p.created_at, p.last_login_at, " +
            "w.score, s.updated_at, p.xmin::text, p.hide_from_leaderboard, (select balance from gem_wallets where player_id=p.id), s.revision, count(*) over(), p.suspended_until " +
            "from players p left join world_snapshots w on w.player_id = p.id left join saves s on s.player_id = p.id" +
            (where.Count > 0 ? " where " + string.Join(" and ", where) : string.Empty) +
            " order by " + order + ", p.id limit @take offset @skip";
        cmd.Parameters.AddWithValue("take", size + 1);
        cmd.Parameters.AddWithValue("skip", (pageNo - 1) * size);

        long total = 0;
        var items = new List<object>();
        await using (var reader = await cmd.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                total = reader.GetInt64(13);
                items.Add(new
                {
                    playerId = reader.GetGuid(0).ToString(),
                    username = reader.GetString(1),
                    displayName = reader.GetString(2),
                    role = reader.GetString(3),
                    isSuspended = reader.GetBoolean(4),
                    until = reader.IsDBNull(14) || !reader.GetBoolean(4) ? null : (DateTimeOffset?)reader.GetFieldValue<DateTimeOffset>(14),
                    createdAt = reader.GetFieldValue<DateTimeOffset>(5),
                    lastLoginAt = reader.IsDBNull(6) ? (DateTimeOffset?)null : reader.GetFieldValue<DateTimeOffset>(6),
                    score = reader.IsDBNull(7) ? (int?)null : reader.GetInt32(7),
                    version = reader.GetString(9),
                    hidden = reader.GetBoolean(10),
                    gems = reader.IsDBNull(11) ? null : (long?)Convert.ToInt64(reader.GetValue(11)),
                    revision = reader.IsDBNull(12) ? null : (long?)Convert.ToInt64(reader.GetValue(12)),
                    savedAt = reader.IsDBNull(8) ? (DateTimeOffset?)null : reader.GetFieldValue<DateTimeOffset>(8)
                });
            }
        }

        bool hasMore = items.Count > size;
        if (hasMore) items.RemoveAt(items.Count - 1);
        return Results.Ok(new { items, page = pageNo, pageSize = size, hasMore, total });
    }

    private static async Task<IResult> Suspend(
        Guid id, SuspendRequest? body, HttpContext http, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;

        string reason = (body?.Reason ?? string.Empty).Trim();
        if (reason.Length > MaxReasonLength)
            return ApiProblem.Create(400, ErrorCodes.BadRequest, $"Reason is at most {MaxReasonLength} characters.");

        Guid adminId = user.PlayerId();
        if (id == adminId)
            return ApiProblem.Create(400, ErrorCodes.AdminSelf, "You cannot suspend your own account.");

        return await ChangeAsync(db, id, http, body?.Version, body?.Reason, "admin.suspend", ct, async (conn, tx, target) =>
        {
            if (target.Role == "admin")
                return ApiProblem.Create(409, ErrorCodes.AdminTargetIsAdmin, "Remove admin rights before suspending this account.");

            // Khóa thì thu hồi luôn mọi token (game và admin) của người đó
            if (target.Suspended && user.Channel()!=null) return AdminChange.Conflict();
            var until = body?.Until?.ToUniversalTime();
            await using var cmd = new NpgsqlCommand("""
                update players set is_suspended=true, suspended_until=@until,
                token_version=token_version+1, admin_token_version=admin_token_version+1
                where id=@p and (@until is null or @until>clock_timestamp())
                """,conn,tx);
            cmd.Parameters.AddWithValue("p",id);
            cmd.Parameters.AddWithValue("until",NpgsqlTypes.NpgsqlDbType.TimestampTz,(object?)until ?? DBNull.Value);
            if (await cmd.ExecuteNonQueryAsync(ct)!=1)
                return ApiProblem.Create(400,"INVALID_UNTIL","Thời hạn phải ở tương lai.");
            if (user.Channel()!=null)
                await Lumi.Api.Features.Auth.SessionEndpoints.Invalidate(tx,id,null,"suspended",ct);
            return null;
        });
    }

    private static async Task<IResult> Unsuspend(Guid id, SuspendRequest? body, HttpContext http, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;

        Guid adminId = user.PlayerId();
        return await ChangeAsync(db, id, http, body?.Version, body?.Reason, "admin.unsuspend", ct, async (conn, tx, target) =>
        {
            if (!target.Suspended && user.Channel()!=null) return AdminChange.Conflict();
            await UpdateAsync(conn, tx, "update players set suspended_until=null, is_suspended = false where id = @p", id, ct);
            return null;
        });
    }

    private static async Task<IResult> SetRole(
        Guid id, RoleRequest? body, HttpContext http, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        if (await AdminEndpoints.RequireAdminAsync(user, db, ct) is { } denied) return denied;

        string role = (body?.Role ?? string.Empty).Trim();
        if (role != "admin" && role != "player")
            return ApiProblem.Create(400, ErrorCodes.BadRequest, "role must be \"admin\" or \"player\".");

        Guid adminId = user.PlayerId();
        if (id == adminId)
            return ApiProblem.Create(400, ErrorCodes.AdminSelf, "You cannot change your own role.");

        return await ChangeAsync(db, id, http, body?.Version, body?.Reason, "admin.role", ct, async (conn, tx, target) =>
        {
            if (http.RequestServices.GetService<AdminPortal>() != null && body?.ConfirmUsername != target.Username)
                return ApiProblem.Create(400,"USERNAME_CONFIRM","Nhập đúng tên tài khoản để xác nhận.");
            if (role == "admin" && target.Suspended)
                return ApiProblem.Create(409, ErrorCodes.AdminTargetSuspended, "Unsuspend this account before making it an admin.");

            if (user.Channel()!=null && role == target.Role) return AdminChange.Conflict();
            // Khi cấp quyền, thu hồi phiên web cũ để không thể dùng nó làm nguồn chuyển cổng.
            await using (var cmd = new NpgsqlCommand(
                "update players set role = @r, admin_token_version = admin_token_version + 1 where id = @p", conn, tx))
            {
                cmd.Parameters.AddWithValue("r", role);
                cmd.Parameters.AddWithValue("p", id);
                await cmd.ExecuteNonQueryAsync(ct);
            }
            if (user.Channel()!=null)
                await Lumi.Api.Features.Auth.SessionEndpoints.Invalidate(tx,id,null,role=="admin" ? "promoted" : "role",ct);
            return null;
        });
    }

    private sealed record Target(string Username, string Role, bool Suspended, string Version, DateTime? Until);

    /// <summary>
    /// Khóa dòng người chơi, chạy thay đổi trong một transaction rồi trả về trạng thái mới.
    /// change trả về IResult khi từ chối (không ghi gì), null khi đã ghi.
    /// </summary>
    private static async Task<IResult> ChangeAsync(
        NpgsqlDataSource db, Guid id, HttpContext http, string? version, string? reason, string action, CancellationToken ct,
        Func<NpgsqlConnection, NpgsqlTransaction, Target, Task<IResult?>> change)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var changeLog = new AdminChange(http,tx,action,id,reason);
        if (await changeLog.Guard(ct) is { } denied) return denied;
        Target? target;
        await using (var read = new NpgsqlCommand(
            "select username, role, player_locked(is_suspended,suspended_until), xmin::text, suspended_until from players where id = @p for update", conn, tx))
        {
            read.Parameters.AddWithValue("p", id);
            await using var reader = await read.ExecuteReaderAsync(ct);
            target = await reader.ReadAsync(ct) ? new Target(reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetDateTime(4)) : null;
        }
        if (target == null)
            return ApiProblem.Create(404, ErrorCodes.NotFound, "This player does not exist.");

        if (changeLog.CheckVersion(version,target.Version) is { } conflict) return conflict;
        if (await change(conn, tx, target) is { } refused) return refused;

        string role, nextVersion;
        bool suspended;
        DateTime? until;
        await using (var after = new NpgsqlCommand("select role, player_locked(is_suspended,suspended_until), xmin::text, suspended_until from players where id = @p", conn, tx))
        {
            after.Parameters.AddWithValue("p", id);
            await using var reader = await after.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            role = reader.GetString(0);
            suspended = reader.GetBoolean(1);
            nextVersion = reader.GetString(2);
            until = reader.IsDBNull(3) ? null : reader.GetDateTime(3);
        }
        await changeLog.Complete(target,new Target(target.Username,role,suspended,nextVersion,until),ct);
        if (action is "admin.suspend" or "admin.unsuspend")
            await http.RequestServices.GetRequiredService<Lumi.Api.Features.Leaderboards.PublicLeaderboardCache>().InvalidateAsync();

        return Results.Ok(new { playerId = id.ToString(), username = target.Username, version = nextVersion, role, isSuspended = suspended, until, requestId=http.TraceIdentifier });
    }

    private static async Task UpdateAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, Guid id, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("p", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // Tìm theo chuỗi người dùng gõ: % và _ là ký tự thường, không phải ký tự đại diện
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
