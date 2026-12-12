using System.Security.Claims;
using System.Text.Json;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Payments;

public sealed record GemSpendRequest(long? Amount, string? Reason);

/// <summary>
/// Tiêu Gem do server trừ (trước đây client tự trừ trong bộ nhớ nên đọc lại là số Gem quay về như cũ).
/// POST /api/v1/gems/spend { amount, reason } kèm Idempotency-Key: gửi lại cùng khóa thì không trừ lần hai.
/// Không giới hạn lý do hay số Gem mỗi lần (migration 017 bỏ gem_spend_reasons): chỉ cần đủ số dư, không bao giờ âm.
/// </summary>
public static class GemSpendEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapGemSpendEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/gems/spend", Spend).RequireAuthorization();
    }

    private static async Task<IResult> Spend(
        ClaimsPrincipal user, HttpRequest http, GemSpendRequest? body, NpgsqlDataSource db, CancellationToken ct)
    {
        string? opKey = OpKeys.ReadKey(http);
        if (opKey == null)
            return ApiProblem.Create(400, ErrorCodes.IdempotencyKeyMissing, "Send an Idempotency-Key header with this request.");

        long amount = body?.Amount ?? 0;
        string reason = (body?.Reason ?? string.Empty).Trim();
        if (reason.Length == 0) reason = "other";
        if (reason.Length > 64) reason = reason[..64];
        if (amount <= 0)
            return ApiProblem.Create(400, ErrorCodes.InvalidAmount, "amount must be more than 0.");

        Guid playerId = user.PlayerId();
        try
        {
            await using var conn = await db.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);
            if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;

            var stored = await OpKeys.FindAsync(conn, tx, playerId, opKey, ct);
            if (stored != null)
                return Results.Content(stored.ResponseJson ?? "{}", "application/json", statusCode: stored.StatusCode);

            // Khóa ví rồi trừ; không đủ thì từ chối (không bao giờ âm)
            long balance;
            await using (var wallet = new NpgsqlCommand("select balance from gem_wallets where player_id = @p for update", conn, tx))
            {
                wallet.Parameters.AddWithValue("p", playerId);
                balance = await wallet.ExecuteScalarAsync(ct) is long value ? value : 0;
            }
            if (balance < amount)
                return ApiProblem.Create(409, ErrorCodes.GemsNotEnough, $"Not enough Gems: you have {balance}, need {amount}.",
                    new { balance });

            balance -= amount;
            await using (var update = new NpgsqlCommand("update gem_wallets set balance = @b, updated_at = now() where player_id = @p", conn, tx))
            {
                update.Parameters.AddWithValue("b", balance);
                update.Parameters.AddWithValue("p", playerId);
                await update.ExecuteNonQueryAsync(ct);
            }
            await using (var ledger = new NpgsqlCommand(
                "insert into gem_ledger (player_id, delta, balance_after, reason, source_key) values (@p, @d, @b, 'spend', @k)", conn, tx))
            {
                ledger.Parameters.AddWithValue("p", playerId);
                ledger.Parameters.AddWithValue("d", -amount);
                ledger.Parameters.AddWithValue("b", balance);
                ledger.Parameters.AddWithValue("k", "spend:" + reason + ":" + opKey);
                await ledger.ExecuteNonQueryAsync(ct);
            }

            string json = JsonSerializer.Serialize(new { spent = amount, reason, balance }, Json);
            await OpKeys.SaveAsync(conn, tx, playerId, opKey, 200, json, ct);
            await ActionLog.WriteAsync(conn, playerId, "gems.spend", new { amount, reason, balance }, tx, ct);
            await tx.CommitAsync(ct);
            return Results.Content(json, "application/json", statusCode: 200);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await using var conn = await db.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);
            if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;
            var stored = await OpKeys.FindAsync(conn, tx, playerId, opKey, ct);
            return stored != null
                ? Results.Content(stored.ResponseJson ?? "{}", "application/json", statusCode: stored.StatusCode)
                : ApiProblem.Create(409, ErrorCodes.OperationInProgress, "The same request is still being processed. Try again.");
        }
    }
}
