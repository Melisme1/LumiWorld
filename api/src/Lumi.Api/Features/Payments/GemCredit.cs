using System.Text.Json;
using Lumi.Api.Features.Inbox;
using Lumi.Api.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Lumi.Api.Features.Payments;

public enum CreditResult
{
    /// <summary>Đơn vừa chuyển sang Paid và Gem đã được cộng.</summary>
    Credited,
    /// <summary>Đơn đã Paid từ trước (callback gửi lại): không cộng thêm.</summary>
    AlreadyPaid,
    NotFound,
    /// <summary>Số tiền kênh báo khác số tiền của đơn: không cộng.</summary>
    AmountMismatch,
    /// <summary>Đơn đã Failed / Cancelled / Expired: không cộng (cần đối soát tay).</summary>
    NotPending
}

/// <summary>
/// Chỗ DUY NHẤT cộng Gem. Mọi kênh (IPN VNPay, IPN SePay, QueryDR, đối soát) đều gọi vào đây sau khi đã
/// xác thực chữ ký. Trong một transaction: khóa đơn, kiểm tra số tiền và trạng thái, đổi sang Paid,
/// cộng ví, ghi sổ cái, gửi hộp thư GemsPurchased, ghi action_log. Gọi lại với cùng đơn thì trả AlreadyPaid.
/// </summary>
public static class GemCredit
{
    public static async Task<CreditResult> CreditOrderAsync(
        NpgsqlDataSource db, string orderCode, long paidAmountVnd, string providerTxnId, object? callback,
        CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        Guid orderId, playerId;
        int gems, amount;
        string status;
        await using (var read = new NpgsqlCommand(
            "select id, player_id, gems, amount_vnd, status from payment_orders where order_code = @c for update", conn, tx))
        {
            read.Parameters.AddWithValue("c", orderCode);
            await using var reader = await read.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return CreditResult.NotFound;
            orderId = reader.GetGuid(0);
            playerId = reader.GetGuid(1);
            gems = reader.GetInt32(2);
            amount = reader.GetInt32(3);
            status = reader.GetString(4);
        }

        if (status == "Paid") return CreditResult.AlreadyPaid;
        if (paidAmountVnd != amount)
        {
            await SaveCallbackAsync(conn, tx, orderId, callback, ct);
            await ActionLog.WriteAsync(conn, playerId, "payment.amountMismatch",
                new { orderId, orderCode, expected = amount, paid = paidAmountVnd }, tx, ct);
            await tx.CommitAsync(ct);
            return CreditResult.AmountMismatch;
        }
        // Đơn đã hết hạn mà tiền vẫn về: vẫn cộng Gem (người chơi đã trả tiền thật), ghi lại để đối soát
        if (status != "Pending" && status != "Expired") return CreditResult.NotPending;

        await using (var paid = new NpgsqlCommand(
            "update payment_orders set status = 'Paid', paid_at = now(), closed_at = now(), provider_txn_id = @t, " +
            "last_callback = @cb where id = @id", conn, tx))
        {
            paid.Parameters.AddWithValue("t", providerTxnId);
            paid.Parameters.Add(new NpgsqlParameter("cb", NpgsqlDbType.Jsonb) { Value = Json(callback) });
            paid.Parameters.AddWithValue("id", orderId);
            await paid.ExecuteNonQueryAsync(ct);
        }

        long balance;
        await using (var wallet = new NpgsqlCommand(
            "insert into gem_wallets (player_id, balance) values (@p, @g) " +
            "on conflict (player_id) do update set balance = gem_wallets.balance + excluded.balance, updated_at = now() " +
            "returning balance", conn, tx))
        {
            wallet.Parameters.AddWithValue("p", playerId);
            wallet.Parameters.AddWithValue("g", (long)gems);
            balance = (long)(await wallet.ExecuteScalarAsync(ct))!;
        }

        await using (var ledger = new NpgsqlCommand(
            "insert into gem_ledger (player_id, delta, balance_after, reason, order_id) values (@p, @d, @b, 'topup', @o)", conn, tx))
        {
            ledger.Parameters.AddWithValue("p", playerId);
            ledger.Parameters.AddWithValue("d", (long)gems);
            ledger.Parameters.AddWithValue("b", balance);
            ledger.Parameters.AddWithValue("o", orderId);
            await ledger.ExecuteNonQueryAsync(ct);
        }

        await InboxEndpoints.InsertAsync(conn, tx, playerId, Guid.NewGuid(), "GemsPurchased",
            new { orderId, orderCode, gems, balance }, ct);
        await ActionLog.WriteAsync(conn, playerId, "payment.paid",
            new { orderId, orderCode, gems, amountVnd = amount, providerTxnId, wasExpired = status == "Expired" }, tx, ct);
        await tx.CommitAsync(ct);
        return CreditResult.Credited;
    }

    /// <summary>Kênh báo thất bại hoặc người chơi hủy: đóng đơn Pending (đơn Paid không bị đụng tới).</summary>
    public static async Task<bool> CloseOrderAsync(
        NpgsqlDataSource db, string orderCode, string status, object? callback, CancellationToken ct = default)
    {
        if (status is not ("Failed" or "Cancelled")) throw new ArgumentException("Only Failed or Cancelled.", nameof(status));

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "update payment_orders set status = @s, closed_at = now(), last_callback = @cb " +
            "where order_code = @c and status = 'Pending'", conn);
        cmd.Parameters.AddWithValue("s", status);
        cmd.Parameters.Add(new NpgsqlParameter("cb", NpgsqlDbType.Jsonb) { Value = Json(callback) });
        cmd.Parameters.AddWithValue("c", orderCode);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static async Task SaveCallbackAsync(NpgsqlConnection conn, NpgsqlTransaction tx, Guid orderId, object? callback, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("update payment_orders set last_callback = @cb where id = @id", conn, tx);
        cmd.Parameters.Add(new NpgsqlParameter("cb", NpgsqlDbType.Jsonb) { Value = Json(callback) });
        cmd.Parameters.AddWithValue("id", orderId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static string Json(object? value) => value == null ? "null" : JsonSerializer.Serialize(value);
}

/// <summary>Đơn Pending quá hạn chuyển sang Expired. Chạy định kỳ trong PaymentExpiryService; tách riêng để test gọi trực tiếp.</summary>
public static class PaymentExpiry
{
    public static async Task<int> RunOnceAsync(NpgsqlDataSource db, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "update payment_orders set status = 'Expired', closed_at = now() where status = 'Pending' and expires_at <= now()", conn);
        return await cmd.ExecuteNonQueryAsync(ct);
    }
}

public sealed class PaymentExpiryService(
    NpgsqlDataSource db, IConfiguration configuration, ILogger<PaymentExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int seconds = Math.Max(1, configuration.GetValue("Market:ExpiryJobSeconds", 60));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                int expired = await PaymentExpiry.RunOnceAsync(db, stoppingToken);
                if (expired > 0) logger.LogInformation("Đóng {Count} đơn nạp Gem quá hạn.", expired);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Job hết hạn đơn nạp lỗi, sẽ thử lại sau {Seconds} giây.", seconds);
            }
        }
    }
}
