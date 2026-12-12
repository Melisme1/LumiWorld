using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Payments;

/// <summary>
/// Luồng thanh toán VNPay (sandbox):
/// - GET /topup/pay?order=&amp;ticket=: game mở trang này bằng vé dùng một lần, server chuyển thẳng sang VNPay.
/// - GET /api/v1/payments/orders/{id}/checkout: website /topup (đã đăng nhập) lấy link thanh toán.
/// - GET /payments/vnpay/ipn: VNPay báo kết quả (server tới server), cộng Gem qua GemCredit.
/// - GET /payments/vnpay/return: trình duyệt quay về; hỏi lại VNPay bằng QueryDR rồi hiện trang kết quả,
///   nên vẫn cộng Gem khi IPN không tới được (link tunnel đổi mỗi lần chạy, chưa khai báo IPN cố định).
/// </summary>
public static class VnPayEndpoints
{
    public static void MapVnPayEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/topup/pay", PayWithTicket);
        app.MapGet("/api/v1/payments/orders/{id:guid}/checkout", Checkout).RequireAuthorization();
        app.MapGet("/payments/vnpay/ipn", Ipn);
        app.MapGet("/payments/vnpay/return", Return);
    }

    internal sealed record OrderRow(Guid Id, string Code, Guid PlayerId, int Gems, int AmountVnd, string Provider,
        string Status, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

    // ---------------------------------------------------------------- Mở trang thanh toán

    /// <summary>Đổi vé dùng một lần (từ game) lấy chuyển hướng sang kênh thanh toán. Dùng xong vé bị xóa.</summary>
    private static async Task<IResult> PayWithTicket(
        Guid? order, string? ticket, HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, CancellationToken ct)
    {
        if (order is not Guid id || string.IsNullOrEmpty(ticket))
            return Page("Liên kết thanh toán chưa đầy đủ", "Hãy quay lại game và chọn lại gói Gem.", false);

        OrderRow? row;
        await using (var conn = await db.OpenConnectionAsync(ct))
        await using (var cmd = new NpgsqlCommand(
            "update payment_orders set pay_ticket_hash = null where id = @id and pay_ticket_hash = @h " +
            "and ticket_expires_at > now() and status = 'Pending' and expires_at > now() " +
            "returning id, order_code, player_id, gems, amount_vnd, provider, status, created_at, expires_at", conn))
        {
            cmd.Parameters.AddWithValue("id", id);
            cmd.Parameters.AddWithValue("h", PaymentEndpoints.HashTicket(ticket));
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            row = await reader.ReadAsync(ct) ? Read(reader) : null;
        }

        if (row == null)
            return Page("Liên kết thanh toán đã hết hạn hoặc đã được sử dụng",
                "Bạn chưa bị trừ tiền. Hãy quay lại game và chọn lại gói Gem.", false);

        return RedirectFor(row, http, configuration);
    }

    /// <summary>Website /topup: người chơi đã đăng nhập lấy link thanh toán cho đơn Pending của mình.</summary>
    private static async Task<IResult> Checkout(
        Guid id, ClaimsPrincipal user, HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, CancellationToken ct)
    {
        OrderRow? row = await FindAsync(db, "id = @k", id, ct);
        if (row == null || row.PlayerId != user.PlayerId())
            return ApiProblem.Create(404, ErrorCodes.PaymentOrderNotFound, "This order does not exist.");
        if (row.Status != "Pending" || row.ExpiresAt <= DateTimeOffset.UtcNow)
            return ApiProblem.Create(409, ErrorCodes.PaymentOrderClosed, "This order is no longer waiting for payment.");

        string? url = ProviderUrl(row, http, configuration, out string? problem);
        return url == null
            ? ApiProblem.Create(503, ErrorCodes.PaymentProviderUnavailable, problem!)
            : Results.Ok(new { redirectUrl = url });
    }

    private static IResult RedirectFor(OrderRow row, HttpRequest http, IConfiguration configuration)
    {
        string? url = ProviderUrl(row, http, configuration, out _);
        return url == null
            ? Page("Tạm thời chưa thể thanh toán",
                row.Provider == "sepay" ? "SePay chưa khả dụng. Hãy chọn VNPay." : "Máy chủ chưa cấu hình khóa VNPay.", false)
            : Results.Redirect(url);
    }

    private static string? ProviderUrl(OrderRow row, HttpRequest http, IConfiguration configuration, out string? problem)
    {
        problem = null;
        if (row.Provider == "sepay")
        {
            problem = "SePay is not connected yet. Choose VNPay for now.";
            return null;
        }

        var options = VnPayOptions.From(configuration);
        if (!options.Configured)
        {
            problem = "VNPay keys are missing on the server (VNPAY_TMN_CODE, VNPAY_HASH_SECRET).";
            return null;
        }

        var parameters = new Dictionary<string, string>
        {
            ["vnp_Version"] = VnPaySigner.Version,
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = options.TmnCode,
            ["vnp_Amount"] = ((long)row.AmountVnd * 100).ToString(CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = row.Code,
            ["vnp_OrderInfo"] = $"Nap {row.Gems} Gem LumiWorld don {row.Code}",
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = PaymentEndpoints.PublicBaseUrl(http, configuration) + "/payments/vnpay/return",
            ["vnp_IpAddr"] = ClientIp(http),
            // QueryDR cần đúng vnp_CreateDate này (vnp_TransactionDate), nên lấy từ created_at của đơn
            ["vnp_CreateDate"] = VnPaySigner.Format(row.CreatedAt),
            ["vnp_ExpireDate"] = VnPaySigner.Format(row.ExpiresAt)
        };
        return VnPaySigner.BuildPaymentUrl(options, parameters);
    }

    // ---------------------------------------------------------------- IPN

    /// <summary>
    /// VNPay gọi sau khi thanh toán. Trả {"RspCode","Message"}: 00 hoặc 02 thì VNPay ngừng gửi; 01, 04, 97, 99 thì gửi lại
    /// (tối đa 10 lần, cách 5 phút). Thành công chỉ khi vnp_ResponseCode và vnp_TransactionStatus đều là 00.
    /// </summary>
    private static async Task<IResult> Ipn(HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, CancellationToken ct)
    {
        var options = VnPayOptions.From(configuration);
        if (!VnPaySigner.Verify(options, http.Query)) return Rsp("97", "Invalid signature");

        string code = http.Query["vnp_TxnRef"].ToString();
        if (!long.TryParse(http.Query["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out long amountTimes100))
            return Rsp("99", "Input data required");
        long amount = amountTimes100 / 100;
        var callback = Callback(http.Query, "ipn");

        if (http.Query["vnp_ResponseCode"] == "00" && http.Query["vnp_TransactionStatus"] == "00")
        {
            CreditResult result = await GemCredit.CreditOrderAsync(db, code, amount, "vnpay:" + http.Query["vnp_TransactionNo"], callback, ct);
            return result switch
            {
                CreditResult.Credited => Rsp("00", "Confirm Success"),
                CreditResult.NotFound => Rsp("01", "Order not found"),
                CreditResult.AmountMismatch => Rsp("04", "invalid amount"),
                _ => Rsp("02", "Order already confirmed")
            };
        }

        OrderRow? row = await FindAsync(db, "order_code = @k", code, ct);
        if (row == null) return Rsp("01", "Order not found");
        if (row.AmountVnd != amount) return Rsp("04", "invalid amount");
        if (row.Status != "Pending") return Rsp("02", "Order already confirmed");

        // 24: người chơi hủy ở trang VNPay; mã khác: thanh toán không thành công
        await GemCredit.CloseOrderAsync(db, code, http.Query["vnp_ResponseCode"] == "24" ? "Cancelled" : "Failed", callback, ct);
        return Rsp("00", "Confirm Success");
    }

    // ---------------------------------------------------------------- Return URL

    private static async Task<IResult> Return(
        HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, VnPayClient vnPay, SessionPolicy sessions, CancellationToken ct)
    {
        http.HttpContext.Response.Headers.CacheControl = "private, no-store";
        http.HttpContext.Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!VnPaySigner.Verify(VnPayOptions.From(configuration), http.Query))
            return Page("Không thể xác minh giao dịch", "Chữ ký từ VNPay không hợp lệ. Chưa có Gem nào được cộng.", false);
        var result = await ProcessReturn(http, db, configuration, vnPay, ct);
        // A signed provider redirect proves the callback, not the identity of the current tab.
        // Fetch visible details separately from the authenticated player's own order history.
        if (!sessions.Enabled) return result;
        return Page("Trạng thái thanh toán", "Hãy đăng nhập bằng tài khoản đã tạo đơn để kiểm tra trạng thái.", true, true);
    }

    private static async Task<IResult> ProcessReturn(
        HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, VnPayClient vnPay, CancellationToken ct)
    {
        string code = http.Query["vnp_TxnRef"].ToString();
        OrderRow? row = await FindAsync(db, "order_code = @k", code, ct);
        if (row == null) return Page("Không tìm thấy đơn nạp", $"Đơn {code} không tồn tại.", false);

        string responseCode = http.Query["vnp_ResponseCode"].ToString();
        if (row.Status == "Paid") return Paid(row);

        if (responseCode != "00")
        {
            if (row.Status == "Pending")
                await GemCredit.CloseOrderAsync(db, code, responseCode == "24" ? "Cancelled" : "Failed", Callback(http.Query, "return"), ct);
            return Page(responseCode == "24" ? "Đã hủy thanh toán" : "Thanh toán chưa hoàn tất",
                $"Đơn {code} chưa trừ tiền và chưa cộng Gem (mã VNPay {responseCode}).", false);
        }

        // Thành công theo trình duyệt: hỏi lại VNPay (QueryDR) trước khi cộng Gem
        CreditResult? result = await ConfirmWithQueryAsync(db, vnPay, row, ct);

        // QueryDR không trả lời được (sandbox VNPay luôn trả 99 "Unexpected error"): dữ liệu Return URL đã có chữ ký
        // HMAC-SHA512 của VNPay bằng secret của mình nên không giả được; cộng theo đó khi cả hai mã đều 00 và đúng số tiền.
        // Tắt bằng Payments:VnPay:TrustSignedReturn=false khi đã có IPN cố định (production).
        if (result == null && configuration.GetValue("Payments:VnPay:TrustSignedReturn", true)
            && http.Query["vnp_TransactionStatus"] == "00"
            && long.TryParse(http.Query["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out long amountTimes100))
        {
            result = await GemCredit.CreditOrderAsync(db, code, amountTimes100 / 100, "vnpay:" + http.Query["vnp_TransactionNo"],
                Callback(http.Query, "return-signed"), ct);
            if (result == CreditResult.AmountMismatch)
                return Page("Số tiền thanh toán không khớp", $"Đơn {code} chưa được cộng Gem. Hãy liên hệ bộ phận hỗ trợ.", false);
        }

        if (result is CreditResult.Credited or CreditResult.AlreadyPaid) return Paid(row);
        return Page("Đang xác nhận thanh toán",
            $"VNPay đang xác nhận đơn {code}. Bạn có thể quay lại game trong khi chờ nhận {row.Gems} Gem.", true);
    }

    /// <summary>QueryDR rồi cộng Gem nếu VNPay xác nhận thành công. Null khi không hỏi được VNPay.</summary>
    internal static async Task<CreditResult?> ConfirmWithQueryAsync(NpgsqlDataSource db, VnPayClient vnPay, OrderRow row, CancellationToken ct)
    {
        var query = await vnPay.QueryAsync(row.Code, row.CreatedAt, ct);
        if (query == null || !query.Ok || query.ResponseCode != "00") return null;

        if (query.TransactionStatus == "00")
            return await GemCredit.CreditOrderAsync(db, row.Code, query.AmountVnd, "vnpay:" + query.TransactionNo,
                new { source = "querydr", raw = query.Raw }, ct);

        // 02: giao dịch thất bại hẳn -> đóng đơn; 01: chưa xong -> để nguyên
        if (query.TransactionStatus == "02" && row.Status == "Pending")
            await GemCredit.CloseOrderAsync(db, row.Code, "Failed", new { source = "querydr", raw = query.Raw }, ct);
        return null;
    }

    // ---------------------------------------------------------------- Hỗ trợ

    internal static async Task<OrderRow?> FindAsync(NpgsqlDataSource db, string where, object key, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select id, order_code, player_id, gems, amount_vnd, provider, status, created_at, expires_at from payment_orders where " + where, conn);
        cmd.Parameters.AddWithValue("k", key);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    internal static OrderRow Read(NpgsqlDataReader r) => new(
        r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetInt32(3), r.GetInt32(4), r.GetString(5), r.GetString(6),
        r.GetFieldValue<DateTimeOffset>(7), r.GetFieldValue<DateTimeOffset>(8));

    private static Dictionary<string, string> Callback(IQueryCollection query, string source)
    {
        var data = query.Where(q => q.Key != "vnp_SecureHash").ToDictionary(q => q.Key, q => q.Value.ToString());
        data["source"] = source;
        return data;
    }

    private static string ClientIp(HttpRequest http)
    {
        IPAddress? ip = http.HttpContext.Connection.RemoteIpAddress;
        if (ip != null && ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip != null && ip.AddressFamily == AddressFamily.InterNetwork ? ip.ToString() : "127.0.0.1";
    }

    // VNPay đọc đúng tên RspCode / Message (không đổi sang camelCase như mặc định của API)
    private static readonly System.Text.Json.JsonSerializerOptions VnPayJson = new() { PropertyNamingPolicy = null };

    private static IResult Rsp(string code, string message) => Results.Json(new { RspCode = code, Message = message }, VnPayJson);

    private static IResult Paid(OrderRow row) =>
        Page("Thanh toán thành công", $"Đã cộng {row.Gems} Gem vào tài khoản của bạn (đơn {row.Code}). Bạn có thể đóng thẻ này và quay lại game.", true);

    /// <summary>Trang kết quả ngắn gọn (tiếng Anh), không cần đăng nhập, không chứa dữ liệu riêng ngoài mã đơn.</summary>
    internal static IResult Page(string title, string message, bool ok, bool checkOwner = false)
    {
        string t = WebUtility.HtmlEncode(title), m = WebUtility.HtmlEncode(message);
        string headingClass = ok ? "" : "warning";
        string script = checkOwner ? "<script type=\"module\" src=\"/topup/return.js?v=10\"></script>" : "";
        string html = $$"""
            <!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex"><title>{{t}} · LumiWorld</title>
            <link rel="stylesheet" href="/assets/css/site.css?v=11">
            <link rel="stylesheet" href="/topup/topup.css?v=4">{{script}}</head>
            <body class="result"><main class="panel">
            <h1 class="{{headingClass}}">{{t}}</h1><p>{{m}}</p>
            <a href="/topup" class="btn btn-primary">Về trang nạp Gem</a></main></body></html>
            """;
        return Results.Content(html, "text/html; charset=utf-8");
    }
}

/// <summary>
/// Đối soát VNPay mỗi phút: đơn VNPay còn Pending quá 2 phút (hoặc vừa Expired trong 30 phút) thì QueryDR,
/// thành công thì cộng Gem. Lưới an toàn khi IPN không tới (link tunnel đổi, chưa khai báo IPN).
/// </summary>
public sealed class VnPayReconcileService(
    NpgsqlDataSource db, VnPayClient vnPay, IConfiguration configuration, ILogger<VnPayReconcileService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(10, configuration.GetValue("Payments:ReconcileSeconds", 60))));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!VnPayOptions.From(configuration).Configured) continue;
            try
            {
                var rows = new List<VnPayEndpoints.OrderRow>();
                await using (var conn = await db.OpenConnectionAsync(stoppingToken))
                await using (var cmd = new NpgsqlCommand(
                    "select id, order_code, player_id, gems, amount_vnd, provider, status, created_at, expires_at from payment_orders " +
                    "where provider = 'vnpay' and ((status = 'Pending' and created_at < now() - interval '2 minutes') " +
                    "or (status = 'Expired' and expires_at > now() - interval '30 minutes')) order by created_at limit 20", conn))
                await using (var reader = await cmd.ExecuteReaderAsync(stoppingToken))
                    while (await reader.ReadAsync(stoppingToken)) rows.Add(VnPayEndpoints.Read(reader));

                foreach (var row in rows)
                {
                    var result = await VnPayEndpoints.ConfirmWithQueryAsync(db, vnPay, row, stoppingToken);
                    if (result == CreditResult.Credited)
                        logger.LogInformation("Đối soát VNPay: cộng {Gems} Gem cho đơn {Code}.", row.Gems, row.Code);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Đối soát VNPay lỗi, sẽ thử lại lượt sau.");
            }
        }
    }
}
