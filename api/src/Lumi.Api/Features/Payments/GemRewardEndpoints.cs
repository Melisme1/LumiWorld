using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Payments;

/// <summary>
/// Gem thưởng (không qua nạp tiền): hiện chỉ có thưởng thành tựu, mặc định 1 Gem mỗi thành tựu (migration 014).
/// POST /api/v1/gems/rewards/achievements/{achievementId}: cộng Gem lần đầu, gọi lại thì trả alreadyClaimed (không cộng thêm),
/// nên client gửi lại thoải mái khi mất mạng. Thành tựu do client chấm (như Coins); server chỉ giới hạn mỗi nguồn một lần.
/// </summary>
public static class GemRewardEndpoints
{
    public static void MapGemRewardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/gems/rewards/achievements/{achievementId}", ClaimAchievement).RequireAuthorization();
    }

    private static async Task<IResult> ClaimAchievement(string achievementId, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        string id = (achievementId ?? string.Empty).Trim();
        if (id.Length == 0 || id.Length > 64)
            return ApiProblem.Create(400, ErrorCodes.BadRequest, "achievementId is required (at most 64 characters).");

        Guid playerId = user.PlayerId();
        string sourceKey = "achievement:" + id;

        try
        {
            await using var conn = await db.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);
            if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;

            int gems;
            await using (var source = new NpgsqlCommand(
                "select gems from gem_reward_sources where source_key = @k and active", conn, tx))
            {
                source.Parameters.AddWithValue("k", sourceKey);
                if (await source.ExecuteScalarAsync(ct) is not int value)
                    return ApiProblem.Create(404, ErrorCodes.GemRewardUnknown, "This achievement gives no Gems.");
                gems = value;
            }

            // Tạo ví nếu chưa có; "do update" khóa dòng ví tới hết transaction nên hai lần gọi cùng lúc xử lý lần lượt
            long balance;
            await using (var wallet = new NpgsqlCommand(
                "insert into gem_wallets (player_id, balance) values (@p, 0) on conflict (player_id) do update set player_id = excluded.player_id " +
                "returning balance", conn, tx))
            {
                wallet.Parameters.AddWithValue("p", playerId);
                balance = (long)(await wallet.ExecuteScalarAsync(ct))!;
            }

            await using (var exists = new NpgsqlCommand(
                "select 1 from gem_ledger where player_id = @p and source_key = @k", conn, tx))
            {
                exists.Parameters.AddWithValue("p", playerId);
                exists.Parameters.AddWithValue("k", sourceKey);
                if (await exists.ExecuteScalarAsync(ct) != null)
                {
                    await tx.CommitAsync(ct);
                    return Results.Ok(new { achievementId = id, gems, granted = false, alreadyClaimed = true, balance });
                }
            }

            balance += gems;
            await using (var update = new NpgsqlCommand(
                "update gem_wallets set balance = @b, updated_at = now() where player_id = @p", conn, tx))
            {
                update.Parameters.AddWithValue("b", balance);
                update.Parameters.AddWithValue("p", playerId);
                await update.ExecuteNonQueryAsync(ct);
            }
            await using (var ledger = new NpgsqlCommand(
                "insert into gem_ledger (player_id, delta, balance_after, reason, source_key) values (@p, @d, @b, 'achievement', @k)", conn, tx))
            {
                ledger.Parameters.AddWithValue("p", playerId);
                ledger.Parameters.AddWithValue("d", (long)gems);
                ledger.Parameters.AddWithValue("b", balance);
                ledger.Parameters.AddWithValue("k", sourceKey);
                await ledger.ExecuteNonQueryAsync(ct);
            }

            await ActionLog.WriteAsync(conn, playerId, "gems.achievement", new { achievementId = id, gems, balance }, tx, ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { achievementId = id, gems, granted = true, alreadyClaimed = false, balance });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // Hai lần gọi trùng chạy song song: lần sau thấy đã nhận
            return Results.Ok(new { achievementId = id, granted = false, alreadyClaimed = true });
        }
    }
}
