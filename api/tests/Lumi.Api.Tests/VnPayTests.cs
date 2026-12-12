using System.Net;
using System.Net.Http.Json;
using Lumi.Api.Features.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace Lumi.Api.Tests;

/// <summary>
/// VNPay sandbox (bước 2) với khóa giả: vé /topup/pay chuyển sang VNPay có chữ ký đúng, IPN cộng Gem một lần,
/// Return URL hiện trang kết quả. QueryDR trỏ vào cổng đóng nên test không gọi mạng thật.
/// </summary>
[Collection("api")]
public sealed class VnPayTests(LumiApiFactory factory)
{
    private const string TmnCode = "TESTTMN1";
    private const string Secret = "TESTSECRETTESTSECRETTESTSECRET12";
    private static readonly VnPayOptions Options = new(TmnCode, Secret, VnPayOptions.SandboxPaymentUrl, "http://127.0.0.1:9/");

    private WebApplicationFactory<Program> Configured() => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Payments:VnPay:TmnCode", TmnCode);
        builder.UseSetting("Payments:VnPay:HashSecret", Secret);
        builder.UseSetting("Payments:VnPay:ApiUrl", "http://127.0.0.1:9/");
        builder.UseSetting("Payments:ReconcileSeconds", "3600");
    });

    private static HttpClient As(WebApplicationFactory<Program> app, ApiHelpers.Auth auth)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);
        return client;
    }

    private static async Task<(string Id, string Code, int Amount, string PayUrl)> OrderAsync(HttpClient client, string packageId = "gems_55")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/orders")
        {
            Content = JsonContent.Create(new { packageId, provider = "vnpay" })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var order = await (await client.SendAsync(request)).JsonAsync();
        return (order.GetProperty("id").GetString()!, order.GetProperty("orderCode").GetString()!,
            order.GetProperty("amountVnd").GetInt32(), order.GetProperty("payUrl").GetString()!);
    }

    /// <summary>Dữ liệu VNPay gửi về (IPN / Return), ký bằng secret giả như VNPay ký.</summary>
    private static string Callback(string code, long amount, string responseCode, string status, string? secret = null)
    {
        var data = new Dictionary<string, string>
        {
            ["vnp_Amount"] = (amount * 100).ToString(),
            ["vnp_BankCode"] = "NCB",
            ["vnp_BankTranNo"] = "VNP" + Random.Shared.Next(100000, 999999),
            ["vnp_CardType"] = "ATM",
            ["vnp_OrderInfo"] = "Nap Gem LumiWorld don " + code,
            ["vnp_PayDate"] = VnPaySigner.Format(DateTimeOffset.UtcNow),
            ["vnp_ResponseCode"] = responseCode,
            ["vnp_TmnCode"] = TmnCode,
            ["vnp_TransactionNo"] = Random.Shared.Next(10000000, 99999999).ToString(),
            ["vnp_TransactionStatus"] = status,
            ["vnp_TxnRef"] = code
        };
        string query = VnPaySigner.Canonical(data);
        return query + "&vnp_SecureHash=" + VnPaySigner.Hmac(secret ?? Secret, query);
    }

    private static async Task<string> RspAsync(HttpClient client, string query) =>
        (await (await client.GetAsync("/payments/vnpay/ipn?" + query)).JsonAsync()).GetProperty("RspCode").GetString()!;

    [Fact]
    public async Task Ticket_redirects_to_vnpay_with_a_valid_signature_once()
    {
        var app = Configured();
        var client = As(app, await app.CreateClient().RegisterAsync());
        var order = await OrderAsync(client);

        string path = new Uri(order.PayUrl).PathAndQuery;
        var redirect = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Uri target = redirect.Headers.Location!;
        Assert.StartsWith(VnPayOptions.SandboxPaymentUrl, target.ToString());

        var query = QueryHelpers.ParseQuery(target.Query);
        Assert.Equal(order.Code, query["vnp_TxnRef"]);
        Assert.Equal((order.Amount * 100L).ToString(), query["vnp_Amount"]);
        Assert.Equal("pay", query["vnp_Command"]);
        Assert.EndsWith("/payments/vnpay/return", query["vnp_ReturnUrl"].ToString());
        string signed = VnPaySigner.Canonical(query.Select(q => new KeyValuePair<string, string>(q.Key, q.Value.ToString())));
        Assert.Equal(VnPaySigner.Hmac(Secret, signed), query["vnp_SecureHash"].ToString());

        // Vé dùng một lần
        var reused = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.Contains("đã hết hạn hoặc đã được sử dụng", System.Net.WebUtility.HtmlDecode(await reused.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Ipn_credits_once_and_rejects_bad_data()
    {
        var app = Configured();
        var player = await app.CreateClient().RegisterAsync();
        var client = As(app, player);
        var order = await OrderAsync(client, "gems_115");

        Assert.Equal("97", await RspAsync(client, Callback(order.Code, order.Amount, "00", "00", secret: "WRONG")));
        Assert.Equal("01", await RspAsync(client, Callback("LUMINOTEXIST", order.Amount, "00", "00")));
        Assert.Equal("04", await RspAsync(client, Callback(order.Code, order.Amount + 1000, "00", "00")));

        string ok = Callback(order.Code, order.Amount, "00", "00");
        Assert.Equal("00", await RspAsync(client, ok));
        Assert.Equal("02", await RspAsync(client, ok));

        var gems = await (await client.GetAsync("/api/v1/gems/me")).JsonAsync();
        Assert.Equal(115, gems.GetProperty("balance").GetInt64());

        // Trình duyệt quay về sau khi đã cộng: trang thành công
        var page = await (await client.GetAsync("/payments/vnpay/return?" + ok)).Content.ReadAsStringAsync();
        Assert.Contains("Thanh toán thành công", System.Net.WebUtility.HtmlDecode(page));
    }

    [Fact]
    public async Task Cancelled_payment_closes_the_order_without_gems()
    {
        var app = Configured();
        var client = As(app, await app.CreateClient().RegisterAsync());

        var viaIpn = await OrderAsync(client);
        Assert.Equal("00", await RspAsync(client, Callback(viaIpn.Code, viaIpn.Amount, "24", "02")));
        var status = await (await client.GetAsync("/api/v1/payments/orders/" + viaIpn.Id)).JsonAsync();
        Assert.Equal("Cancelled", status.GetProperty("status").GetString());

        var viaReturn = await OrderAsync(client);
        var page = await (await client.GetAsync("/payments/vnpay/return?" + Callback(viaReturn.Code, viaReturn.Amount, "24", "02"))).Content.ReadAsStringAsync();
        Assert.Contains("Đã hủy thanh toán", System.Net.WebUtility.HtmlDecode(page));

        Assert.Equal(0, (await (await client.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Signed_return_credits_when_querydr_is_unavailable()
    {
        // QueryDR trỏ vào cổng đóng (như sandbox VNPay luôn trả 99): cộng theo dữ liệu Return đã ký, đúng một lần
        var app = Configured();
        var client = As(app, await app.CreateClient().RegisterAsync());
        var order = await OrderAsync(client);
        string signed = Callback(order.Code, order.Amount, "00", "00");

        var page = await (await client.GetAsync("/payments/vnpay/return?" + signed)).Content.ReadAsStringAsync();
        Assert.Contains("Thanh toán thành công", System.Net.WebUtility.HtmlDecode(page));
        // Tải lại trang (F5): không cộng thêm
        await client.GetAsync("/payments/vnpay/return?" + signed);
        Assert.Equal(55, (await (await client.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());

        // Sửa số tiền trong URL làm hỏng chữ ký: không cộng
        var tampered = await OrderAsync(client);
        string bad = Callback(tampered.Code, tampered.Amount, "00", "00").Replace("vnp_Amount=" + tampered.Amount * 100, "vnp_Amount=" + tampered.Amount * 1000);
        Assert.Contains("Không thể xác minh", System.Net.WebUtility.HtmlDecode(await (await client.GetAsync("/payments/vnpay/return?" + bad)).Content.ReadAsStringAsync()));

        // Tắt TrustSignedReturn (production có IPN): chỉ báo đang xác nhận, chưa cộng
        var strict = Configured().WithWebHostBuilder(b => b.UseSetting("Payments:VnPay:TrustSignedReturn", "false"));
        var strictClient = As(strict, await strict.CreateClient().RegisterAsync());
        var pending = await OrderAsync(strictClient);
        var confirming = await (await strictClient.GetAsync("/payments/vnpay/return?" + Callback(pending.Code, pending.Amount, "00", "00"))).Content.ReadAsStringAsync();
        Assert.Contains("Đang xác nhận thanh toán", System.Net.WebUtility.HtmlDecode(confirming));
        Assert.Equal(0, (await (await strictClient.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Game_ticket_opens_provider_without_web_login_and_returns_no_private_data()
    {
        using var app = Configured();
        var owner = As(app, await app.CreateClient().RegisterAsync());
        var other = As(app, await app.CreateClient().RegisterAsync());
        using var guest = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var order = await OrderAsync(owner);
        var ticket = new Uri(order.PayUrl);
        var redirect = await guest.GetAsync(ticket.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal(new Uri(VnPayOptions.SandboxPaymentUrl).Host, redirect.Headers.Location!.Host);
        Assert.True(redirect.Headers.CacheControl!.NoStore);
        Assert.Equal("no-referrer", redirect.Headers.GetValues("Referrer-Policy").Single());
        Assert.DoesNotContain("ticket=", redirect.Headers.Location.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync(ticket.PathAndQuery)).StatusCode);

        var path = "/payments/vnpay/return?" + Callback(order.Code, order.Amount, "00", "00");
        foreach (var browser in new[] { guest, other, guest })
        {
            var response = await browser.GetAsync(path);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Contains("Thanh toán thành công", html);
            Assert.DoesNotContain("đăng nhập", html);
            Assert.DoesNotContain(order.Code, html);
            Assert.DoesNotContain(order.Id, html);
            Assert.DoesNotContain("55 Gem", html);
        }
        Assert.Equal(55, (await (await owner.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
        Assert.Equal(0, (await (await other.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/v1/payments/orders/" + order.Id + "/checkout")).StatusCode);
    }

    [Theory]
    [InlineData("24", "Cancelled", "Đã hủy thanh toán")]
    [InlineData("51", "Failed", "Thanh toán không thành công")]
    public async Task Return_respects_closed_order_and_rejects_wrong_amount(string response, string status, string title)
    {
        using var app = Configured();
        var player = As(app, await app.CreateClient().RegisterAsync());
        var order = await OrderAsync(player);
        using var browser = app.CreateClient();
        async Task<string> Visit(string query) => WebUtility.HtmlDecode(
            await browser.GetStringAsync("/payments/vnpay/return?" + query));
        Assert.Contains("không khớp", await Visit(Callback(order.Code, order.Amount + 1, response, "02")));
        Assert.Equal("Pending", (await (await player.GetAsync("/api/v1/payments/orders/" + order.Id)).JsonAsync()).GetProperty("status").GetString());
        Assert.Contains(title, await Visit(Callback(order.Code, order.Amount, response, "02")));
        Assert.Contains(title, await Visit(Callback(order.Code, order.Amount, "00", "00")));
        Assert.Equal(status, (await (await player.GetAsync("/api/v1/payments/orders/" + order.Id)).JsonAsync()).GetProperty("status").GetString());
        Assert.Equal(0, (await (await player.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Expired_link_and_late_confirmation_are_distinct()
    {
        using var app = Configured();
        var player = As(app, await app.CreateClient().RegisterAsync());
        var order = await OrderAsync(player);
        using var guest = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await using var db = Npgsql.NpgsqlDataSource.Create(LumiApiFactory.ConnectionString);
        await using var cmd = db.CreateCommand("update payment_orders set expires_at = now() - interval '1 minute' where id = @id");
        cmd.Parameters.AddWithValue("id", Guid.Parse(order.Id));
        await cmd.ExecuteNonQueryAsync();
        await PaymentExpiry.RunOnceAsync(db);
        var link = await guest.GetStringAsync(new Uri(order.PayUrl).PathAndQuery);
        Assert.Contains("đã hết hạn", WebUtility.HtmlDecode(link));
        var path = "/payments/vnpay/return?";
        var expired = await guest.GetStringAsync(path + Callback(order.Code, order.Amount, "24", "02"));
        Assert.Contains("Đơn nạp đã hết hạn", WebUtility.HtmlDecode(expired));
        var confirmed = await guest.GetStringAsync(path + Callback(order.Code, order.Amount, "00", "00"));
        Assert.Contains("Thanh toán thành công", WebUtility.HtmlDecode(confirmed));
        Assert.Equal(55, (await (await player.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Missing_keys_show_a_clear_message()
    {
        // Factory gốc không có khóa VNPay
        var player = await factory.CreateClient().RegisterAsync();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new("Bearer", player.AccessToken);
        var order = await OrderAsync(client);
        var page = await (await client.GetAsync(new Uri(order.PayUrl).PathAndQuery)).Content.ReadAsStringAsync();
        Assert.Contains("Máy chủ chưa cấu hình khóa VNPay", System.Net.WebUtility.HtmlDecode(page));
    }
}
