using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lumi.Api.Features.Config;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Payments;

public sealed record CreateOrderRequest(string? PackageId, string? Provider);

public sealed record GemPackageView(string Id, string Name, int Gems, int BonusGems, int TotalGems, int PriceVnd);

public sealed record PaymentOrderView(
    Guid Id, string OrderCode, string PackageId, int Gems, int AmountVnd, string Provider, string Status,
    DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, DateTimeOffset? PaidAt);

/// <summary>
/// Gem và đơn nạp (sandbox). Số Gem chỉ đọc từ server; client chỉ gửi mã gói và kênh, server tự tính tiền.
/// Tạo đơn trả payUrl tới trang /topup/pay kèm vé dùng một lần (token đăng nhập không bao giờ nằm trên URL).
/// Chuyển sang VNPay / SePay và nhận IPN làm ở PaymentProviders (bước 2, 3); cộng Gem chỉ qua GemCredit.
/// </summary>
public static class PaymentEndpoints
{
    public static readonly string[] Providers = ["vnpay", "sepay"];
    public const int TicketMinutes = 5;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string OrderColumns =
        "id, order_code, package_id, gems, amount_vnd, provider, status, created_at, expires_at, paid_at";

    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/gems/packages", Packages);
        app.MapGet("/api/v1/payments/providers", ProvidersAvailable);
        app.MapGet("/api/v1/gems/me", Mine).RequireAuthorization();

        var orders = app.MapGroup("/api/v1/payments/orders").RequireAuthorization();
        orders.MapPost("/", CreateOrder);
        orders.MapGet("/", MyOrders);
        orders.MapGet("/{id:guid}", OneOrder);
    }

    /// <summary>Kênh thanh toán nào dùng được lúc này (VNPay cần khóa trong .env; SePay chưa nối). Web và game làm mờ kênh không dùng được.</summary>
    private static IResult ProvidersAvailable(IConfiguration configuration) => Results.Ok(new
    {
        items = new object[]
        {
            new { id = "vnpay", name = "VNPay", available = VnPayOptions.From(configuration).Configured },
            new { id = "sepay", name = "SePay", available = false }
        }
    });

    /// <summary>Các gói đang bán, giá VNĐ. Không cần đăng nhập (trang /topup hiện bảng giá trước khi đăng nhập).</summary>
    private static async Task<IResult> Packages(NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        return Results.Ok(new { currency = "VND", items = await ReadPackagesAsync(conn, null, ct) });
    }

    /// <summary>Số Gem hiện có và 10 lần thay đổi gần nhất.</summary>
    private static async Task<IResult> Mine(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        Guid playerId = user.PlayerId();
        await using var conn = await db.OpenConnectionAsync(ct);

        long balance = 0;
        await using (var cmd = new NpgsqlCommand("select balance from gem_wallets where player_id = @p", conn))
        {
            cmd.Parameters.AddWithValue("p", playerId);
            if (await cmd.ExecuteScalarAsync(ct) is long value) balance = value;
        }

        var history = new List<object>();
        await using (var cmd = new NpgsqlCommand(
            "select l.delta, l.balance_after, l.reason, l.at, o.order_code, o.amount_vnd, o.provider " +
            "from gem_ledger l left join payment_orders o on o.id = l.order_id " +
            "where l.player_id = @p order by l.at desc, l.id desc limit 10", conn))
        {
            cmd.Parameters.AddWithValue("p", playerId);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                history.Add(new
                {
                    delta = reader.GetInt64(0),
                    balanceAfter = reader.GetInt64(1),
                    reason = reader.GetString(2),
                    at = reader.GetFieldValue<DateTimeOffset>(3),
                    orderCode = reader.IsDBNull(4) ? null : reader.GetString(4),
                    amountVnd = reader.IsDBNull(5) ? (int?)null : reader.GetInt32(5),
                    provider = reader.IsDBNull(6) ? null : reader.GetString(6)
                });
        }

        return Results.Ok(new { balance, history });
    }

    /// <summary>
    /// Tạo đơn Pending cho một gói. Số tiền và số Gem lấy từ gem_packages, chốt vào đơn.
    /// Cần Idempotency-Key: game gửi lại cùng khóa (mất mạng) thì nhận lại đúng đơn cũ, không tạo đơn thứ hai.
    /// </summary>
    private static async Task<IResult> CreateOrder(
        ClaimsPrincipal user, HttpRequest http, CreateOrderRequest? body,
        NpgsqlDataSource db, GameConfigService config, IConfiguration configuration, CancellationToken ct)
    {
        string? opKey = OpKeys.ReadKey(http);
        if (opKey == null)
            return ApiProblem.Create(400, ErrorCodes.IdempotencyKeyMissing, "Send an Idempotency-Key header with this request.");

        string packageId = (body?.PackageId ?? string.Empty).Trim();
        string provider = (body?.Provider ?? string.Empty).Trim().ToLowerInvariant();
        if (!Providers.Contains(provider))
            return ApiProblem.Create(400, ErrorCodes.PaymentProviderUnknown, "provider must be \"vnpay\" or \"sepay\".");

        Guid playerId = user.PlayerId();
        GameConfig settings = await config.GetAsync(ct);

        try
        {
            await using var conn = await db.OpenConnectionAsync(ct);
            await using var tx = await conn.BeginTransactionAsync(ct);
            if (await SessionAccess.GuardAsync(tx, user, ct) is { } sessionError) return sessionError;

            var stored = await OpKeys.FindAsync(conn, tx, playerId, opKey, ct);
            if (stored != null)
                return Results.Content(stored.ResponseJson ?? "{}", "application/json", statusCode: stored.StatusCode);

            GemPackageView? package = (await ReadPackagesAsync(conn, tx, ct, packageId)).FirstOrDefault();
            if (package == null)
                return ApiProblem.Create(404, ErrorCodes.GemPackageNotFound, "This package is not on sale.");

            // Khóa dòng người chơi: hai lần bấm cùng lúc đếm lần lượt
            await using (var lockPlayer = new NpgsqlCommand("select 1 from players where id = @p for update", conn, tx))
            {
                lockPlayer.Parameters.AddWithValue("p", playerId);
                await lockPlayer.ExecuteNonQueryAsync(ct);
            }
            await using (var count = new NpgsqlCommand(
                "select count(*) from payment_orders where player_id = @p and status = 'Pending' and expires_at > now()", conn, tx))
            {
                count.Parameters.AddWithValue("p", playerId);
                if ((long)(await count.ExecuteScalarAsync(ct))! >= settings.PaymentMaxPendingOrders)
                    return ApiProblem.Create(409, ErrorCodes.PaymentPendingLimit,
                        $"You already have {settings.PaymentMaxPendingOrders} unpaid orders. Finish or wait for them to expire.");
            }

            Guid id = Guid.NewGuid();
            string orderCode = NewOrderCode();
            string ticket = NewTicket();
            await using (var insert = new NpgsqlCommand(
                "insert into payment_orders (id, order_code, player_id, package_id, gems, amount_vnd, provider, " +
                "payment_environment, pay_ticket_hash, ticket_expires_at, expires_at) values (@id, @code, @p, @pkg, @g, @a, @prov, @env, @t, " +
                "now() + make_interval(mins => @tm), now() + make_interval(mins => @om))", conn, tx))
            {
                insert.Parameters.AddWithValue("id", id);
                insert.Parameters.AddWithValue("code", orderCode);
                insert.Parameters.AddWithValue("p", playerId);
                insert.Parameters.AddWithValue("pkg", package.Id);
                insert.Parameters.AddWithValue("g", package.TotalGems);
                insert.Parameters.AddWithValue("a", package.PriceVnd);
                insert.Parameters.AddWithValue("prov", provider);
                insert.Parameters.AddWithValue("env", PaymentEnvironment(provider,configuration,http.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>()));
                insert.Parameters.AddWithValue("t", HashTicket(ticket));
                insert.Parameters.AddWithValue("tm", TicketMinutes);
                insert.Parameters.AddWithValue("om", settings.PaymentOrderMinutes);
                await insert.ExecuteNonQueryAsync(ct);
            }

            PaymentOrderView order = (await ReadOrderAsync(conn, tx, id, null, ct))!;
            string payUrl = PublicBaseUrl(http, configuration) + "/topup/pay?order=" + id + "&ticket=" + ticket;
            string json = JsonSerializer.Serialize(new
            {
                order.Id, order.OrderCode, order.PackageId, order.Gems, order.AmountVnd, order.Provider, order.Status,
                order.CreatedAt, order.ExpiresAt, payUrl
            }, Json);

            await OpKeys.SaveAsync(conn, tx, playerId, opKey, 201, json, ct);
            await ActionLog.WriteAsync(conn, playerId, "payment.order",
                new { orderId = id, orderCode, packageId = package.Id, gems = package.TotalGems, amountVnd = package.PriceVnd, provider }, tx, ct);
            await tx.CommitAsync(ct);
            return Results.Content(json, "application/json", statusCode: 201);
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

    private static async Task<IResult> MyOrders(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select " + OrderColumns + " from payment_orders where player_id = @p order by created_at desc limit 20", conn);
        cmd.Parameters.AddWithValue("p", user.PlayerId());
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var items = new List<PaymentOrderView>();
        while (await reader.ReadAsync(ct)) items.Add(ReadOrder(reader));
        return Results.Ok(new { items });
    }

    /// <summary>Trạng thái một đơn của chính mình (game và trang /topup/result hỏi định kỳ tới khi Paid).</summary>
    private static async Task<IResult> OneOrder(Guid id, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        PaymentOrderView? order = await ReadOrderAsync(conn, null, id, user.PlayerId(), ct);
        return order == null
            ? ApiProblem.Create(404, ErrorCodes.PaymentOrderNotFound, "This order does not exist.")
            : Results.Ok(order);
    }

    // ---------------------------------------------------------------- Hỗ trợ

    internal static async Task<List<GemPackageView>> ReadPackagesAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, CancellationToken ct, string? onlyId = null)
    {
        await using var cmd = new NpgsqlCommand(
            "select id, name, gems, bonus_gems, price_vnd from gem_packages where active" +
            (onlyId != null ? " and id = @id" : "") + " order by sort_order, price_vnd", conn, tx);
        if (onlyId != null) cmd.Parameters.AddWithValue("id", onlyId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var result = new List<GemPackageView>();
        while (await reader.ReadAsync(ct))
        {
            int gems = reader.GetInt32(2), bonus = reader.GetInt32(3);
            result.Add(new GemPackageView(reader.GetString(0), reader.GetString(1), gems, bonus, gems + bonus, reader.GetInt32(4)));
        }
        return result;
    }

    private static async Task<PaymentOrderView?> ReadOrderAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, Guid id, Guid? ownerId, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "select " + OrderColumns + " from payment_orders where id = @id" + (ownerId != null ? " and player_id = @p" : ""), conn, tx);
        cmd.Parameters.AddWithValue("id", id);
        if (ownerId != null) cmd.Parameters.AddWithValue("p", ownerId.Value);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadOrder(reader) : null;
    }

    private static PaymentOrderView ReadOrder(NpgsqlDataReader r) => new(
        r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), r.GetString(5), r.GetString(6),
        r.GetFieldValue<DateTimeOffset>(7), r.GetFieldValue<DateTimeOffset>(8),
        r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9));

    /// <summary>Địa chỉ công khai cho payUrl, Return URL, IPN: Payments:PublicBaseUrl, không có thì lấy từ request.</summary>
    public static string PublicBaseUrl(HttpRequest http, IConfiguration configuration)
    {
        string? configured = configuration["Payments:PublicBaseUrl"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/');
        return $"{http.Scheme}://{http.Host}";
    }

    // Mã đơn: LUMI + 10 ký tự chữ hoa / số (không có 0, O, 1, I dễ nhầm). Dùng làm vnp_TxnRef và nội dung chuyển khoản.
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static string NewOrderCode()
    {
        Span<byte> bytes = stackalloc byte[10];
        RandomNumberGenerator.Fill(bytes);
        var code = new StringBuilder("LUMI", 14);
        foreach (byte b in bytes) code.Append(CodeAlphabet[b % CodeAlphabet.Length]);
        return code.ToString();
    }

    private static string NewTicket() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

    internal static string HashTicket(string ticket) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ticket)));
    // Snapshot at order creation. Never infer real money from the API host or from Paid.
    private static string PaymentEnvironment(string provider, IConfiguration config, IHostEnvironment host)
    {
        if (host.IsEnvironment("Testing")) return "sandbox";
        if (provider != "vnpay") return "unknown";
        var options = VnPayOptions.From(config);
        if (!Uri.TryCreate(options.PaymentUrl, UriKind.Absolute, out var gateway)) return "unknown";
        if (gateway.Host == "sandbox.vnpayment.vn") return "sandbox";
        if (gateway.IsLoopback || gateway.Scheme != Uri.UriSchemeHttps) return "unknown";
        return config["Payments:VnPay:Environment"] switch
        {
            "sandbox" => "sandbox",
            "live" when host.IsProduction() && options.Configured => "live",
            _ => "unknown"
        };
    }
}
