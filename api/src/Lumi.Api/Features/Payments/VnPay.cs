using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Lumi.Api.Features.Payments;

/// <summary>
/// Cấu hình VNPay (sandbox). Đọc Payments:VnPay:* (share-server.ps1 chép từ .env VNPAY_*),
/// không có thì đọc thẳng biến môi trường VNPAY_* (chạy dotnet run sau khi nạp .env).
/// </summary>
public sealed record VnPayOptions(string TmnCode, string HashSecret, string PaymentUrl, string ApiUrl)
{
    public const string SandboxPaymentUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    public const string SandboxApiUrl = "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction";

    public bool Configured => TmnCode.Length > 0 && HashSecret.Length > 0;

    public static VnPayOptions From(IConfiguration c)
    {
        string Read(string key, string env, string fallback = "") =>
            (c[key] is { Length: > 0 } value ? value : c[env] is { Length: > 0 } fromEnv ? fromEnv : fallback).Trim();

        return new VnPayOptions(
            Read("Payments:VnPay:TmnCode", "VNPAY_TMN_CODE"),
            Read("Payments:VnPay:HashSecret", "VNPAY_HASH_SECRET"),
            Read("Payments:VnPay:PaymentUrl", "VNPAY_PAYMENT_URL", SandboxPaymentUrl),
            Read("Payments:VnPay:ApiUrl", "VNPAY_API_URL", SandboxApiUrl));
    }
}

/// <summary>
/// Ký và kiểm tra dữ liệu VNPay theo tài liệu sandbox "Thanh toán PAY" (vnp_Version 2.1.0):
/// tham số vnp_* sắp theo tên (thứ tự ordinal), nối key=URLEncode(value) bằng &amp;, HMAC-SHA512 với vnp_HashSecret, hex thường.
/// </summary>
public static class VnPaySigner
{
    public const string Version = "2.1.0";
    private static readonly TimeSpan Gmt7 = TimeSpan.FromHours(7);

    /// <summary>Thời gian dạng yyyyMMddHHmmss theo GMT+7 (vnp_CreateDate, vnp_ExpireDate, vnp_TransactionDate).</summary>
    public static string Format(DateTimeOffset time) => time.ToOffset(Gmt7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    public static string Hmac(string secret, string data) =>
        Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();

    /// <summary>Chuỗi ký (và cũng là query string) từ các tham số vnp_*, bỏ chính vnp_SecureHash và (mặc định) giá trị rỗng.</summary>
    public static string Canonical(IEnumerable<KeyValuePair<string, string>> parameters, bool keepEmpty = false) =>
        string.Join("&", parameters
            .Where(p => p.Key.StartsWith("vnp_", StringComparison.Ordinal)
                        && p.Key != "vnp_SecureHash" && p.Key != "vnp_SecureHashType"
                        && (keepEmpty || !string.IsNullOrEmpty(p.Value)))
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => p.Key + "=" + WebUtility.UrlEncode(p.Value)));

    public static string BuildPaymentUrl(VnPayOptions options, IDictionary<string, string> parameters)
    {
        string query = Canonical(parameters);
        return options.PaymentUrl + "?" + query + "&vnp_SecureHash=" + Hmac(options.HashSecret, query);
    }

    /// <summary>Kiểm tra vnp_SecureHash của dữ liệu VNPay gửi về (IPN, Return URL).</summary>
    public static bool Verify(VnPayOptions options, IQueryCollection query)
    {
        string? received = query["vnp_SecureHash"];
        if (string.IsNullOrEmpty(received) || !options.Configured) return false;
        var pairs = query.Select(q => new KeyValuePair<string, string>(q.Key, q.Value.ToString())).ToList();
        byte[] got = Encoding.ASCII.GetBytes(received.ToLowerInvariant());

        // Mẫu Java của VNPay bỏ tham số rỗng, mẫu PHP giữ: chấp nhận khi khớp một trong hai cách
        foreach (bool keepEmpty in new[] { false, true })
        {
            byte[] expected = Encoding.ASCII.GetBytes(Hmac(options.HashSecret, Canonical(pairs, keepEmpty)));
            if (CryptographicOperations.FixedTimeEquals(expected, got)) return true;
        }
        return false;
    }
}

/// <summary>
/// QueryDR (vnp_Command=querydr): hỏi VNPay trạng thái thật của một đơn, server tới server.
/// Dùng khi người chơi quay về Return URL (IPN có thể chưa tới vì link tunnel đổi) và trong job đối soát.
/// </summary>
public sealed class VnPayClient(HttpClient http, IConfiguration configuration, ILogger<VnPayClient> logger)
{
    public sealed record QueryResult(bool Ok, string ResponseCode, string TransactionStatus, long AmountVnd, string TransactionNo, string Raw);

    public async Task<QueryResult?> QueryAsync(string orderCode, DateTimeOffset orderCreatedAt, CancellationToken ct)
    {
        var options = VnPayOptions.From(configuration);
        if (!options.Configured) return null;

        string requestId = Guid.NewGuid().ToString("N")[..32];
        string createDate = VnPaySigner.Format(DateTimeOffset.UtcNow);
        string transactionDate = VnPaySigner.Format(orderCreatedAt);
        string orderInfo = "Truy van don " + orderCode;
        const string ip = "127.0.0.1";
        string data = string.Join("|", requestId, VnPaySigner.Version, "querydr", options.TmnCode, orderCode,
            transactionDate, createDate, ip, orderInfo);

        var body = new Dictionary<string, string>
        {
            ["vnp_RequestId"] = requestId,
            ["vnp_Version"] = VnPaySigner.Version,
            ["vnp_Command"] = "querydr",
            ["vnp_TmnCode"] = options.TmnCode,
            ["vnp_TxnRef"] = orderCode,
            ["vnp_OrderInfo"] = orderInfo,
            ["vnp_TransactionDate"] = transactionDate,
            ["vnp_CreateDate"] = createDate,
            ["vnp_IpAddr"] = ip,
            ["vnp_SecureHash"] = VnPaySigner.Hmac(options.HashSecret, data)
        };

        try
        {
            // Gửi JSON có Content-Length (PostAsJsonAsync gửi chunked, VNPay trả trang HTML lỗi)
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await http.PostAsync(options.ApiUrl, content, ct);
            string raw = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            string Get(string name) => root.TryGetProperty(name, out var v) ? v.ToString() : string.Empty;

            // Kiểm tra chữ ký phản hồi theo thứ tự trường trong tài liệu QueryDR
            string signed = string.Join("|", Get("vnp_ResponseId"), Get("vnp_Command"), Get("vnp_ResponseCode"),
                Get("vnp_Message"), Get("vnp_TmnCode"), Get("vnp_TxnRef"), Get("vnp_Amount"), Get("vnp_BankCode"),
                Get("vnp_PayDate"), Get("vnp_TransactionNo"), Get("vnp_TransactionType"), Get("vnp_TransactionStatus"),
                Get("vnp_OrderInfo"), Get("vnp_PromotionCode"), Get("vnp_PromotionAmount"));
            bool validHash = string.Equals(VnPaySigner.Hmac(options.HashSecret, signed), Get("vnp_SecureHash"), StringComparison.OrdinalIgnoreCase);
            if (!validHash)
            {
                logger.LogWarning("QueryDR {OrderCode}: chữ ký phản hồi không khớp (mã {Code}).", orderCode, Get("vnp_ResponseCode"));
                return new QueryResult(false, Get("vnp_ResponseCode"), string.Empty, 0, string.Empty, raw);
            }

            long.TryParse(Get("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out long amountTimes100);
            return new QueryResult(true, Get("vnp_ResponseCode"), Get("vnp_TransactionStatus"), amountTimes100 / 100,
                Get("vnp_TransactionNo"), raw);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(ex, "QueryDR {OrderCode} lỗi kết nối hoặc dữ liệu.", orderCode);
            return null;
        }
    }
}
