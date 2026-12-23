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
        // The browser only exchanges this single-use ticket for a redirect, never a web session.
        http.HttpContext.Response.Headers.CacheControl = "private, no-store";
        http.HttpContext.Response.Headers["Referrer-Policy"] = "no-referrer";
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
                "Quay lại game để kiểm tra đơn hiện tại trước khi tạo đơn mới.", false);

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
        HttpRequest http, NpgsqlDataSource db, IConfiguration configuration, VnPayClient vnPay, CancellationToken ct)
    {
        http.HttpContext.Response.Headers.CacheControl = "private, no-store";
        http.HttpContext.Response.Headers["Referrer-Policy"] = "no-referrer";
        var options = VnPayOptions.From(configuration);
        var query = http.Query;
        if (!VnPaySigner.Verify(options, query) || query["vnp_TmnCode"] != options.TmnCode ||
            string.IsNullOrWhiteSpace(query["vnp_TxnRef"]) || string.IsNullOrWhiteSpace(query["vnp_ResponseCode"]))
            return Page("Không thể xác minh giao dịch", "Hãy kiểm tra trạng thái đơn trong game trước khi thanh toán lại.", false);

        // The signed return identifies an order, not the user of the current browser.
        // Show only its public outcome. The website loads private details from the owner's API.
        string code = query["vnp_TxnRef"].ToString();
        OrderRow? row = await FindAsync(db, "order_code = @k", code, ct);
        if (row == null || row.Provider != "vnpay")
            return Page("Không tìm thấy đơn nạp", "Hãy kiểm tra lại đơn trong game hoặc liên hệ hỗ trợ.", false);
        if (!long.TryParse(query["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var amountTimes100)
            || amountTimes100 != (long)row.AmountVnd * 100)
            return AmountMismatch();

        if (row.Status is "Paid" or "Cancelled" or "Failed") return Outcome(row.Status);

        string responseCode = query["vnp_ResponseCode"].ToString();
        if (responseCode != "00")
        {
            if (row.Status == "Pending")
                await GemCredit.CloseOrderAsync(db, code, responseCode == "24" ? "Cancelled" : "Failed", Callback(query, "return"), ct);
        }
        else
        {
            var result = await ConfirmWithQueryAsync(db, vnPay, row, ct);
            // Preserve the configured sandbox fallback when QueryDR has no result.
            if (result == null && configuration.GetValue("Payments:VnPay:TrustSignedReturn", true)
                && query["vnp_TransactionStatus"] == "00" && !string.IsNullOrWhiteSpace(query["vnp_TransactionNo"]))
            {
                result = await GemCredit.CreditOrderAsync(db, code, row.AmountVnd, "vnpay:" + query["vnp_TransactionNo"],
                    Callback(query, "return-signed"), ct);
            }
            if (result == CreditResult.AmountMismatch) return AmountMismatch();
        }

        // A concurrent confirmation or expiry may have won. Display the committed state.
        var current = await FindAsync(db, "id = @k", row.Id, ct);
        return Outcome(current?.Status);
    }

    private static IResult AmountMismatch() =>
        Page("Số tiền thanh toán không khớp", "Vui lòng liên hệ hỗ trợ để kiểm tra giao dịch trước khi thử lại.", false);

    private static IResult Outcome(string? status) => status switch
    {
        "Paid" => Page("Thanh toán thành công", "Gem đã được cộng vào tài khoản tạo đơn. Bạn có thể đóng thẻ này và quay lại game.", true, status),
        "Cancelled" => Page("Đã hủy thanh toán", "Đơn nạp đã được hủy. Bạn có thể quay lại game để chọn gói Gem khác.", false, status),
        "Failed" => Page("Thanh toán không thành công", "Đơn nạp chưa được cộng Gem. Nếu đã bị trừ tiền, hãy liên hệ hỗ trợ trước khi thử lại.", false, status),
        "Expired" => Page("Đơn nạp đã hết hạn", "Nếu bạn đã thanh toán, hãy chờ đối soát và kiểm tra trong game trước khi nạp lại.", false, status),
        _ => Page("Đang xác nhận thanh toán", "LumiWorld đang kiểm tra giao dịch. Hãy quay lại game để theo dõi và đừng thanh toán lại trong lúc chờ.", true, "Pending")
    };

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

    private static IResult Page(string title, string message, bool ok, string? status = null)
    {
        string t = WebUtility.HtmlEncode(title), m = WebUtility.HtmlEncode(message);
        string tone = status is "Pending" or "Expired" ? "waiting" : ok ? "paid" : "warning";
        string symbol = status switch
        {
            "Paid" => "M5 12l4 4L19 6",
            "Pending" or "Expired" => "M12 6v6l4 2",
            "Cancelled" => "M7 7l10 10M7 17L17 7",
            _ => "M12 6v7M12 17v.2"
        };
        string script = status == null ? "" : """<script type="module" src="/topup/return.js?v=22"></script>""";
        string html = $$"""
            <!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex,nofollow"><meta name="referrer" content="no-referrer">
            <title>{{t}} · LumiWorld</title>
            <link rel="icon" href="/assets/img/favicon.svg" type="image/svg+xml">
            <link rel="stylesheet" href="/assets/css/site.css?v=18">
            <link rel="stylesheet" href="/topup/topup.css?v=21">{{script}}</head>
            <body class="receipt">
              <div class="aurora" aria-hidden="true"></div>
              <header class="topbar"><div class="topbar-inner">
                <a class="brand" href="/" aria-label="LumiWorld · Về trang chủ"><span class="brand-hex" aria-hidden="true">⬡</span>LumiWorld</a>
              </div></header>
              <main class="page"><section class="panel {{tone}}" aria-labelledby="result-title">
                <svg class="outcome" width="76" height="76" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                  <circle cx="12" cy="12" r="10" stroke-width="1.2"/><path d="{{symbol}}" stroke-width="2"/>
                </svg>
                <div class="provider">Nạp Gem · VNPay</div>
                <h1 id="result-title">{{t}}</h1>
                <p>{{m}}</p>
                <div id="order-details" aria-live="polite" hidden></div>
                <a href="/" class="btn btn-primary">Về trang chủ</a>
                <a class="help" href="/ho-tro/">Liên hệ hỗ trợ</a>
              </section></main>
            </body></html>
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
