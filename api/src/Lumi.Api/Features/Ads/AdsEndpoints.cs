using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Features.Config;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Ads;

public sealed record AdTicketRequest(string? Purpose, string? ContextId);
public sealed record AdTicketBody(string? Ticket);

/// <summary>
/// Quảng cáo có thưởng do server xác nhận (bảng ad_tickets, migration 022).
///   POST /api/v1/ads/tickets              (game, đăng nhập) xin vé → { ticketId, watchUrl, expiresAt, remainingToday, watchSeconds }
///   POST /api/v1/ads/tickets/start        (web, công khai, vé trong body) đánh dấu bắt đầu → { watchSeconds, remainingSeconds, adUrl }
///   POST /api/v1/ads/tickets/complete     (web, công khai) chỉ nhận khi đã qua ads.watchSeconds kể từ lúc bắt đầu
///   GET  /api/v1/ads/tickets/{id}         (game, chủ vé) trạng thái để game hỏi định kỳ
///   POST /api/v1/ads/tickets/{id}/claim   (game, chủ vé) Completed → Claimed đúng một lần; game chỉ tăng tốc khi nhận OK
/// Vé gốc nằm sau dấu # của watchUrl nên không đi vào log server; bảng chỉ lưu SHA-256 của vé.
/// Link quảng cáo trực tiếp không báo về server: server chỉ chắc thời gian chờ và số lượt.
/// </summary>
public static class AdsEndpoints
{
    public const string Prefix = "ads.";
    public const string EnabledKey = "ads.enabled";
    public const string DailyLimitKey = "ads.dailyLimit";
    public const string WatchSecondsKey = "ads.watchSeconds";
    public const string TicketMinutesKey = "ads.ticketMinutes";
    public const string DirectLinkKey = "ads.directLinkUrl";

    public static readonly string[] Purposes = ["lab_speedup"];
    private const int ContextIdMax = 64;
    private const int TicketMaxLength = 100;
    private const string WatchPath = "/xem-quang-cao/#t=";

    public sealed record AdsSettings(bool Enabled, int DailyLimit, int WatchSeconds, int TicketMinutes, string DirectLinkUrl);

    public static void MapAdsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/ads/tickets", Issue).RequireAuthorization();
        app.MapPost("/api/v1/ads/tickets/start", Start).RequireRateLimiting("public");
        app.MapPost("/api/v1/ads/tickets/complete", Complete).RequireRateLimiting("public");
        app.MapGet("/api/v1/ads/tickets/{id:guid}", Get).RequireAuthorization();
        app.MapPost("/api/v1/ads/tickets/{id:guid}/claim", Claim).RequireAuthorization();
    }

    // ------------------------------------------------------------------ cấu hình

    public static async Task<AdsSettings> ReadSettingsAsync(GameConfigService config, CancellationToken ct)
    {
        var values = await config.GetValuesAsync(ct);
        string Value(string key) => values.TryGetValue(key, out string? v) ? v.Trim() : "";
        int Number(string key, int fallback, int min, int max) =>
            int.TryParse(Value(key), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max ? n : fallback;

        return new AdsSettings(
            Enabled: !string.Equals(Value(EnabledKey), "false", StringComparison.OrdinalIgnoreCase),
            DailyLimit: Number(DailyLimitKey, 5, 1, 50),
            WatchSeconds: Number(WatchSecondsKey, 20, 5, 300),
            TicketMinutes: Number(TicketMinutesKey, 10, 1, 120),
            DirectLinkUrl: IsHttps(Value(DirectLinkKey)) ? Value(DirectLinkKey) : "");
    }

    /// <summary>Luật khi admin sửa ads.* qua PUT /api/v1/admin/config.</summary>
    public static bool IsValid(string key, string value, out string? problem)
    {
        problem = null;
        switch (key)
        {
            case EnabledKey:
                if (value is "true" or "false") return true;
                problem = "ads.enabled must be true or false.";
                return false;
            case DailyLimitKey: return InRange(value, 1, 50, key, out problem);
            case WatchSecondsKey: return InRange(value, 5, 300, key, out problem);
            case TicketMinutesKey: return InRange(value, 1, 120, key, out problem);
            case DirectLinkKey:
                if (value.Length == 0 || (value.Length <= 500 && IsHttps(value))) return true;
                problem = "ads.directLinkUrl must be an https:// link, or empty.";
                return false;
            default:
                problem = $"Config key '{key}' is not a value admins can change here.";
                return false;
        }
    }

    private static bool InRange(string value, int min, int max, string key, out string? problem)
    {
        problem = null;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max)
            return true;
        problem = $"'{key}' needs a whole number from {min} to {max}.";
        return false;
    }

    private static bool IsHttps(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host);

    // ------------------------------------------------------------------ game xin vé

    private static async Task<IResult> Issue(
        AdTicketRequest? body, ClaimsPrincipal user, NpgsqlDataSource db, GameConfigService config, CancellationToken ct)
    {
        string purpose = (body?.Purpose ?? "").Trim();
        if (!Purposes.Contains(purpose, StringComparer.Ordinal))
            return ApiProblem.Create(400, ErrorCodes.AdPurposeInvalid, "Unknown ad purpose.");

        string? contextId = string.IsNullOrWhiteSpace(body?.ContextId) ? null : body!.ContextId!.Trim();
        if (contextId != null && contextId.Length > ContextIdMax)
            return ApiProblem.Create(400, ErrorCodes.BadRequest, $"contextId is at most {ContextIdMax} characters.");

        AdsSettings settings = await ReadSettingsAsync(config, ct);
        if (!settings.Enabled)
            return ApiProblem.Create(403, ErrorCodes.AdsDisabled, "Rewarded ads are turned off right now.");

        Guid playerId = user.PlayerId();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;

        // Khóa dòng người chơi: hai lần xin vé cùng lúc không vượt được giới hạn ngày
        await using (var lockCmd = new NpgsqlCommand("select 1 from players where id = @p and not player_locked(is_suspended,suspended_until) for update", conn, tx))
        {
            lockCmd.Parameters.AddWithValue("p", playerId);
            if (await lockCmd.ExecuteScalarAsync(ct) == null)
                return ApiProblem.Create(401, ErrorCodes.Unauthorized, "Log in again to continue.");
        }

        // Vé cũ chưa xem xong (bấm hủy, đóng trình duyệt) hết hiệu lực khi xin vé mới, để không giữ chỗ trong giới hạn ngày
        await using (var expire = new NpgsqlCommand(
            "update ad_tickets set status = 'Expired' where player_id = @p and (status in ('Issued', 'Started') or (status = 'Completed' and expires_at <= now()))",
            conn, tx))
        {
            expire.Parameters.AddWithValue("p", playerId);
            await expire.ExecuteNonQueryAsync(ct);
        }

        long used = await CountTodayAsync(conn, tx, playerId, ct);
        if (used >= settings.DailyLimit)
            return ApiProblem.Create(409, ErrorCodes.AdDailyLimit,
                $"You have used all {settings.DailyLimit} rewarded ads for today. Come back tomorrow.",
                new { dailyLimit = settings.DailyLimit, remainingToday = 0 });

        string ticket = NewTicket();
        Guid id = Guid.NewGuid();
        DateTimeOffset expiresAt;
        await using (var insert = new NpgsqlCommand(
            "insert into ad_tickets (id, player_id, ticket_hash, purpose, context_id, expires_at) " +
            "values (@id, @p, @h, @purpose, @ctx, now() + make_interval(mins => @m)) returning expires_at", conn, tx))
        {
            insert.Parameters.AddWithValue("id", id);
            insert.Parameters.AddWithValue("p", playerId);
            insert.Parameters.AddWithValue("h", Hash(ticket));
            insert.Parameters.AddWithValue("purpose", purpose);
            insert.Parameters.AddWithValue("ctx", (object?)contextId ?? DBNull.Value);
            insert.Parameters.AddWithValue("m", settings.TicketMinutes);
            // Npgsql trả timestamptz dạng DateTime (Kind = Utc)
            expiresAt = new DateTimeOffset((DateTime)(await insert.ExecuteScalarAsync(ct))!);
        }

        if (user.Channel()!=null)
        {
            await using var bind = new NpgsqlCommand("update ad_tickets set session_id=@sid where id=@id",conn,tx);
            bind.Parameters.AddWithValue("sid",user.Sid());
            bind.Parameters.AddWithValue("id",id);
            await bind.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);

        return Results.Ok(new
        {
            ticketId = id,
            watchUrl = WatchPath + ticket,
            expiresAt = expiresAt.ToString("o", CultureInfo.InvariantCulture),
            remainingToday = Math.Max(0, settings.DailyLimit - used - 1),
            watchSeconds = settings.WatchSeconds
        });
    }

    /// <summary>Lượt đã dùng hôm nay (giờ Việt Nam): vé đã nhận thưởng + vé còn hạn chưa nhận.</summary>
    private static async Task<long> CountTodayAsync(NpgsqlConnection conn, NpgsqlTransaction tx, Guid playerId, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "select count(*) from ad_tickets where player_id = @p " +
            "and (created_at at time zone 'Asia/Ho_Chi_Minh')::date = (now() at time zone 'Asia/Ho_Chi_Minh')::date " +
            "and (status = 'Claimed' or (status in ('Issued', 'Started', 'Completed') and expires_at > now()))", conn, tx);
        cmd.Parameters.AddWithValue("p", playerId);
        return (long)(await cmd.ExecuteScalarAsync(ct))!;
    }

    // ------------------------------------------------------------------ web: bắt đầu, xem xong

    private sealed record TicketRow(Guid Id, string Status, bool Expired, double? SecondsSinceStart);

    private static async Task<TicketRow?> FindByTicketAsync(NpgsqlConnection conn, string ticket, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "select id, status, expires_at <= now(), extract(epoch from now() - started_at)::float8 from ad_tickets where ticket_hash = @h", conn);
        cmd.Parameters.AddWithValue("h", Hash(ticket));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new TicketRow(reader.GetGuid(0), reader.GetString(1), reader.GetBoolean(2), reader.IsDBNull(3) ? null : reader.GetDouble(3));
    }

    private static async Task MarkExpiredAsync(NpgsqlConnection conn, Guid id, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "update ad_tickets set status = 'Expired' where id = @id and status in ('Issued', 'Started', 'Completed') and expires_at <= now()", conn);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Lỗi chung cho vé không dùng được ở web: không có, hết hạn, đã dùng.</summary>
    private static async Task<IResult?> TicketProblemAsync(NpgsqlConnection conn, TicketRow? row, CancellationToken ct)
    {
        if (row == null)
            return ApiProblem.Create(404, ErrorCodes.AdTicketNotFound, "This ad link is not valid. Open it again from the game.");
        if (row.Status == "Expired" || (row.Expired && row.Status != "Claimed"))
        {
            await MarkExpiredAsync(conn, row.Id, ct);
            return ApiProblem.Create(410, ErrorCodes.AdTicketExpired, "This ad link has expired. Open a new one from the game.");
        }
        if (row.Status == "Claimed")
            return ApiProblem.Create(409, ErrorCodes.AdTicketUsed, "This ad has already been used for a reward.");
        return null;
    }

    private static async Task<bool> CheckSourceAsync(NpgsqlTransaction tx,string ticket,CancellationToken ct)
    {
        await using var find = new NpgsqlCommand("select player_id from ad_tickets where ticket_hash=@h",tx.Connection,tx);
        find.Parameters.AddWithValue("h",Hash(ticket));
        if (await find.ExecuteScalarAsync(ct) is not Guid player) return true; // normal 404
        await SessionAccess.LockAsync(tx,player,ct);
        await using var check = new NpgsqlCommand("""
            select 1 from ad_tickets t join game_slots g on g.player_id=t.player_id and t.session_id=g.session_id
            join auth_sessions s on s.id=g.session_id and s.generation=g.generation
            join players p on p.id=s.player_id
            where t.ticket_hash=@h and t.player_id=@p and not player_locked(p.is_suspended,p.suspended_until) and p.token_version=s.token_version
            and s.revoked_at is null and s.expires_at>clock_timestamp()
            """,tx.Connection,tx);
        check.Parameters.AddWithValue("p",player);
        check.Parameters.AddWithValue("h",Hash(ticket));
        return await check.ExecuteScalarAsync(ct)!=null;
    }

    private static string? ReadTicket(AdTicketBody? body)
    {
        string ticket = (body?.Ticket ?? "").Trim();
        return ticket.Length is > 0 and <= TicketMaxLength ? ticket : null;
    }

    private static async Task<IResult> Start(AdTicketBody? body, SessionPolicy sessions, NpgsqlDataSource db, GameConfigService config, IConfiguration settingsSource, CancellationToken ct)
    {
        string? ticket = ReadTicket(body);
        if (ticket == null)
            return ApiProblem.Create(400, ErrorCodes.AdTicketNotFound, "This ad link is missing its ticket. Open it again from the game.");

        AdsSettings settings = await ReadSettingsAsync(config, ct);
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (sessions.Enabled && !await CheckSourceAsync(tx,ticket,ct)) return SessionAccess.Lost();
        TicketRow? row = await FindByTicketAsync(conn, ticket, ct);
        if (await TicketProblemAsync(conn, row, ct) is { } problem)
        {
            await tx.CommitAsync(ct);
            return problem;
        }
        if (!settings.Enabled)
            return ApiProblem.Create(403, ErrorCodes.AdsDisabled, "Rewarded ads are turned off right now.");

        // Lần đầu mới ghi started_at; tải lại trang thì đếm tiếp từ lúc bắt đầu cũ
        double elapsed;
        await using (var cmd = new NpgsqlCommand(
            "update ad_tickets set status = case when status = 'Issued' then 'Started' else status end, " +
            "started_at = coalesce(started_at, now()) where id = @id and status in ('Issued', 'Started', 'Completed') " +
            "returning extract(epoch from now() - started_at)::float8", conn))
        {
            cmd.Parameters.AddWithValue("id", row!.Id);
            elapsed = (double)(await cmd.ExecuteScalarAsync(ct) ?? 0d);
        }

        await tx.CommitAsync(ct);
        int remaining = row.Status == "Completed" ? 0 : (int)Math.Ceiling(Math.Max(0, settings.WatchSeconds - elapsed));
        return Results.Ok(new
        {
            status = row.Status == "Completed" ? "Completed" : "Started",
            watchSeconds = settings.WatchSeconds,
            remainingSeconds = remaining,
            adUrl = settingsSource.GetValue<bool>("Demo:PreviewAds") ? "" : settings.DirectLinkUrl
        });
    }

    private static async Task<IResult> Complete(AdTicketBody? body, SessionPolicy sessions, NpgsqlDataSource db, GameConfigService config, CancellationToken ct)
    {
        string? ticket = ReadTicket(body);
        if (ticket == null)
            return ApiProblem.Create(400, ErrorCodes.AdTicketNotFound, "This ad link is missing its ticket. Open it again from the game.");

        AdsSettings settings = await ReadSettingsAsync(config, ct);
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (sessions.Enabled && !await CheckSourceAsync(tx,ticket,ct)) return SessionAccess.Lost();
        TicketRow? row = await FindByTicketAsync(conn, ticket, ct);
        if (await TicketProblemAsync(conn, row, ct) is { } problem)
        {
            await tx.CommitAsync(ct);
            return problem;
        }

        if (row!.Status == "Completed")
            return Results.Ok(new { status = "Completed" });   // gọi lại: kết quả như lần đầu
        if (row.Status == "Issued" || row.SecondsSinceStart == null)
            return ApiProblem.Create(409, ErrorCodes.AdNotStarted, "Start the ad first.");

        // Điều kiện thời gian kiểm tra ngay trong câu UPDATE (giờ của database), không tin giờ của trình duyệt
        await using (var cmd = new NpgsqlCommand(
            "update ad_tickets set status = 'Completed', completed_at = now() " +
            "where id = @id and status = 'Started' and expires_at > now() and started_at <= now() - make_interval(secs => @w)", conn))
        {
            cmd.Parameters.AddWithValue("id", row.Id);
            cmd.Parameters.AddWithValue("w", (double)settings.WatchSeconds);
            if (await cmd.ExecuteNonQueryAsync(ct) == 1)
            {
                await tx.CommitAsync(ct);
                return Results.Ok(new { status = "Completed" });
            }
        }

        int remaining = (int)Math.Ceiling(Math.Max(1, settings.WatchSeconds - row.SecondsSinceStart.Value));
        return ApiProblem.Create(409, ErrorCodes.AdNotFinished,
            $"Keep watching for {remaining} more seconds.", new { remainingSeconds = remaining });
    }

    // ------------------------------------------------------------------ game: hỏi trạng thái, nhận thưởng

    private static async Task<IResult> Get(Guid id, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select case when status in ('Issued', 'Started', 'Completed') and expires_at <= now() then 'Expired' else status end, " +
            "expires_at from ad_tickets where id = @id and player_id = @p", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("p", user.PlayerId());
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return ApiProblem.Create(404, ErrorCodes.AdTicketNotFound, "This ad ticket does not exist.");

        return Results.Ok(new
        {
            ticketId = id,
            status = reader.GetString(0),
            expiresAt = reader.GetFieldValue<DateTimeOffset>(1).ToString("o", CultureInfo.InvariantCulture)
        });
    }

    private static async Task<IResult> Claim(Guid id, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        Guid playerId = user.PlayerId();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;

        if (user.Channel()!=null)
        {
            await using var source = new NpgsqlCommand("select 1 from ad_tickets where id=@id and session_id=@sid",conn,tx);
            source.Parameters.AddWithValue("id",id);
            source.Parameters.AddWithValue("sid",user.Sid());
            if (await source.ExecuteScalarAsync(ct)==null)
                return ApiProblem.Create(404,ErrorCodes.AdTicketNotFound,"This ad ticket does not exist.");
        }
        // UPDATE có điều kiện: hai lần nhận thưởng cùng lúc thì chỉ một lần đổi được trạng thái
        string? purpose = null, contextId = null;
        bool claimed = false;
        await using (var cmd = new NpgsqlCommand(
            "update ad_tickets set status = 'Claimed', claimed_at = now() " +
            "where id = @id and player_id = @p and status = 'Completed' and expires_at > now() returning purpose, context_id", conn, tx))
        {
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("p", playerId);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                claimed = true;
                purpose = reader.GetString(0);
                contextId = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
        }

        if (!claimed)
        {
            await tx.RollbackAsync(ct);
            return await ClaimProblemAsync(conn, id, playerId, ct);
        }

        await ActionLog.WriteAsync(conn, playerId, "ads.claimed", new { ticketId = id, purpose, contextId }, tx, ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { ticketId = id, status = "Claimed", purpose, contextId });
    }

    private static async Task<IResult> ClaimProblemAsync(NpgsqlConnection conn, Guid id, Guid playerId, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "select status, expires_at <= now() from ad_tickets where id = @id and player_id = @p", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("p", playerId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return ApiProblem.Create(404, ErrorCodes.AdTicketNotFound, "This ad ticket does not exist.");

        string status = reader.GetString(0);
        bool expired = reader.GetBoolean(1);
        return status switch
        {
            "Claimed" => ApiProblem.Create(409, ErrorCodes.AdTicketUsed, "This reward has already been claimed."),
            "Expired" => ApiProblem.Create(410, ErrorCodes.AdTicketExpired, "This ad ticket has expired."),
            _ when expired => ApiProblem.Create(410, ErrorCodes.AdTicketExpired, "This ad ticket has expired."),
            "Issued" => ApiProblem.Create(409, ErrorCodes.AdNotStarted, "The ad has not been started yet."),
            _ => ApiProblem.Create(409, ErrorCodes.AdNotFinished, "The ad has not been watched to the end yet.")
        };
    }

    // ------------------------------------------------------------------ vé

    /// <summary>32 byte ngẫu nhiên, base64url (43 ký tự, không có dấu =).</summary>
    private static string NewTicket() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Hash(string ticket) => SHA256.HashData(Encoding.UTF8.GetBytes(ticket));
}
