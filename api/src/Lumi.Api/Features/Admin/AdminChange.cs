using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

// One operation on the internal admin console. Never serialize the request body or credentials.
internal sealed class AdminChange(HttpContext http, NpgsqlTransaction tx, string action,
    Guid? playerId, string? reason, string? key = null)
{
    private ClaimsPrincipal User => http.User;
    private bool Enforced => User.Channel() != null;
    internal Guid Actor => User.PlayerId();
    internal string Reason => (reason ?? "").Trim();

    internal async Task<IResult?> Guard(CancellationToken ct, bool write = true)
    {
        // Opposite demotions must acquire the same locks in the same order. Lock all slots
        // before any player rows, matching the game and self-service logout paths.
        Guid[] ids = playerId is Guid target && target != Actor ? [Actor, target] : [Actor];
        Array.Sort(ids);
        if (Enforced)
            foreach (var id in ids) await SessionAccess.LockAsync(tx, id, ct);
        await using var locked = new NpgsqlCommand(
            "select id from players where id=any(@ids) order by id for update",tx.Connection,tx);
        locked.Parameters.AddWithValue("ids",ids);
        await locked.ExecuteNonQueryAsync(ct);
        if (await SessionAccess.GuardAsync(tx,User,ct) is { } denied) return denied;
        await using var check = new NpgsqlCommand(
            "select 1 from players where id=@p and role='admin' and not player_locked(is_suspended,suspended_until) and admin_token_version=@v",
            tx.Connection, tx);
        check.Parameters.AddWithValue("p", Actor);
        check.Parameters.AddWithValue("v", int.Parse(User.FindFirstValue("tv")!, System.Globalization.CultureInfo.InvariantCulture));
        if (!User.IsAdminToken() || await check.ExecuteScalarAsync(ct) == null) return SessionAccess.Revoked();
        if (write && action is ("admin.role" or "admin.config.update" or "admin.config.restore") && http.RequestServices.GetService<AdminPortal>() != null)
        {
            await using var recent = new NpgsqlCommand(
                "select 1 from auth_sessions where id=@sid and verified_at>clock_timestamp()-interval '5 minutes'",tx.Connection,tx);
            recent.Parameters.AddWithValue("sid",User.Sid());
            if (await recent.ExecuteScalarAsync(ct)==null)
                return ApiProblem.Create(403,"STEP_UP","Xác minh lại để thực hiện thao tác này.");
        }
        if (write && (Reason.Length > 200 || Enforced && Reason.Length == 0))
            return ApiProblem.Create(400, "REASON_REQUIRED", "Enter a reason of 1 to 200 characters.");
        return null;
    }

    internal IResult? CheckVersion(string? expected, string actual)
    {
        if (!Enforced && expected == null) return null;
        if (string.IsNullOrWhiteSpace(expected))
            return ApiProblem.Create(428, "VERSION_REQUIRED", "Reload before making changes.");
        return actual == expected ? null : Conflict();
    }

    internal static IResult Conflict() => ApiProblem.Create(409, "ADMIN_CONFLICT",
        "Data changed. Review the latest state and confirm again.");

    internal async Task Complete(object? before, object? after, CancellationToken ct)
    {
        await ActionLog.WriteAsync(tx.Connection!, Actor, action, new {
            requestId = http.TraceIdentifier, environment = http.RequestServices.GetRequiredService<IHostEnvironment>().EnvironmentName,
            playerId, key, reason = Reason, before, after, result = "ok"
        }, tx, ct);
        await tx.CommitAsync(ct);
    }
}
