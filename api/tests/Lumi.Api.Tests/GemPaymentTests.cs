using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lumi.Api.Features.Payments;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Gem (bước 1): gói, ví, đơn nạp và chỗ cộng Gem duy nhất. Chưa gọi VNPay / SePay thật.</summary>
[Collection("api")]
public sealed class GemPaymentTests(LumiApiFactory factory)
{
    private NpgsqlDataSource Db => factory.Services.GetRequiredService<NpgsqlDataSource>();

    private static async Task<HttpResponseMessage> CreateOrderAsync(HttpClient client, string packageId, string provider = "vnpay", string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/orders")
        {
            Content = JsonContent.Create(new { packageId, provider })
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString("N"));
        return await client.SendAsync(request);
    }

    private static async Task<long> BalanceAsync(HttpClient client) =>
        (await (await client.GetAsync("/api/v1/gems/me")).JsonAsync()).GetProperty("balance").GetInt64();

    [Fact]
    public async Task New_order_records_its_own_environment()
    {
        var player=await factory.CreateClient().RegisterAsync();
        var response=await CreateOrderAsync(factory.As(player),"gems_55");
        response.EnsureSuccessStatusCode();
        var order=await response.JsonAsync();
        await using var cmd=Db.CreateCommand("select payment_environment from payment_orders where id=@id");
        cmd.Parameters.AddWithValue("id",order.GetProperty("id").GetGuid());
        Assert.Equal("sandbox",await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Packages_are_public_and_priced_in_vnd()
    {
        var packages = await (await factory.CreateClient().GetAsync("/api/v1/gems/packages")).JsonAsync();
        Assert.Equal("VND", packages.GetProperty("currency").GetString());
        var items = packages.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(6, items.Count);
        var bag = items.Single(i => i.GetProperty("id").GetString() == "gems_115");
        Assert.Equal(100000, bag.GetProperty("priceVnd").GetInt32());
        Assert.Equal(115, bag.GetProperty("totalGems").GetInt32());
    }

    [Fact]
    public async Task Order_takes_price_from_the_server_and_is_idempotent()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        Assert.Equal(0, await BalanceAsync(client));

        string key = Guid.NewGuid().ToString("N");
        var first = await CreateOrderAsync(client, "gems_55", "sepay", key);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var order = await first.JsonAsync();
        Assert.Equal(50000, order.GetProperty("amountVnd").GetInt32());
        Assert.Equal(55, order.GetProperty("gems").GetInt32());
        Assert.Equal("Pending", order.GetProperty("status").GetString());
        Assert.StartsWith("LUMI", order.GetProperty("orderCode").GetString());
        string payUrl = order.GetProperty("payUrl").GetString()!;
        Assert.Contains("/topup/pay?order=" + order.GetProperty("id").GetString() + "&ticket=", payUrl);

        // Gửi lại cùng khóa (mất mạng): đúng đơn cũ
        var again = await (await CreateOrderAsync(client, "gems_55", "sepay", key)).JsonAsync();
        Assert.Equal(order.GetProperty("id").GetString(), again.GetProperty("id").GetString());

        Assert.Equal("PAYMENT_PROVIDER_UNKNOWN", await (await CreateOrderAsync(client, "gems_55", "paypal")).CodeAsync());
        Assert.Equal("GEM_PACKAGE_NOT_FOUND", await (await CreateOrderAsync(client, "gems_free")).CodeAsync());

        // Người khác không xem được đơn
        var other = factory.As(await factory.CreateClient().RegisterAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/v1/payments/orders/" + order.GetProperty("id").GetString())).StatusCode);
    }

    [Fact]
    public async Task Pending_orders_are_limited()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        for (int i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Created, (await CreateOrderAsync(client, "gems_20")).StatusCode);
        Assert.Equal("PAYMENT_PENDING_LIMIT", await (await CreateOrderAsync(client, "gems_20")).CodeAsync());
    }

    [Fact]
    public async Task Paid_order_credits_gems_exactly_once()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());
        var order = await (await CreateOrderAsync(client, "gems_115")).JsonAsync();
        string code = order.GetProperty("orderCode").GetString()!;

        // Sai số tiền: không cộng
        Assert.Equal(CreditResult.AmountMismatch, await GemCredit.CreditOrderAsync(Db, code, 1000, "TXN-BAD", new { test = true }));
        Assert.Equal(0, await BalanceAsync(client));

        string txn = "TXN-" + Guid.NewGuid().ToString("N");
        Assert.Equal(CreditResult.Credited, await GemCredit.CreditOrderAsync(Db, code, 100000, txn, new { test = true }));
        // Callback gửi lại: không cộng thêm
        Assert.Equal(CreditResult.AlreadyPaid, await GemCredit.CreditOrderAsync(Db, code, 100000, txn, new { test = true }));
        Assert.Equal(CreditResult.NotFound, await GemCredit.CreditOrderAsync(Db, "LUMI-NOPE", 100000, "X", null));

        var mine = await (await client.GetAsync("/api/v1/gems/me")).JsonAsync();
        Assert.Equal(115, mine.GetProperty("balance").GetInt64());
        var history = Assert.Single(mine.GetProperty("history").EnumerateArray());
        Assert.Equal(code, history.GetProperty("orderCode").GetString());

        var status = await (await client.GetAsync("/api/v1/payments/orders/" + order.GetProperty("id").GetString())).JsonAsync();
        Assert.Equal("Paid", status.GetProperty("status").GetString());

        var inbox = (await (await client.GetAsync("/api/v1/inbox")).JsonAsync()).GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("kind").GetString() == "GemsPurchased").ToList();
        var payload = JsonDocument.Parse(Assert.Single(inbox).GetProperty("payload").GetString()!).RootElement;
        Assert.Equal(115, payload.GetProperty("gems").GetInt32());
        Assert.Equal(115, payload.GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Cancelled_orders_never_credit_but_late_payment_of_expired_order_does()
    {
        var client = factory.As(await factory.CreateClient().RegisterAsync());

        string cancelled = (await (await CreateOrderAsync(client, "gems_20")).JsonAsync()).GetProperty("orderCode").GetString()!;
        Assert.True(await GemCredit.CloseOrderAsync(Db, cancelled, "Cancelled", new { code = "24" }));
        Assert.Equal(CreditResult.NotPending, await GemCredit.CreditOrderAsync(Db, cancelled, 20000, "TXN-C-" + Guid.NewGuid(), null));

        var expiring = await (await CreateOrderAsync(client, "gems_20")).JsonAsync();
        await using (var cmd = Db.CreateCommand("update payment_orders set expires_at = now() - interval '1 minute' where id = @id"))
        {
            cmd.Parameters.AddWithValue("id", Guid.Parse(expiring.GetProperty("id").GetString()!));
            await cmd.ExecuteNonQueryAsync();
        }
        await PaymentExpiry.RunOnceAsync(Db);
        var expired = await (await client.GetAsync("/api/v1/payments/orders/" + expiring.GetProperty("id").GetString())).JsonAsync();
        Assert.Equal("Expired", expired.GetProperty("status").GetString());

        // Người chơi đã trả tiền thật (IPN tới muộn): vẫn cộng Gem
        Assert.Equal(CreditResult.Credited, await GemCredit.CreditOrderAsync(Db,
            expiring.GetProperty("orderCode").GetString()!, 20000, "TXN-E-" + Guid.NewGuid(), null));
        Assert.Equal(20, await BalanceAsync(client));
    }
}
