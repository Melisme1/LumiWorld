using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lumi.Api.Tests;

/// <summary>Trang nạp Gem /topup (bước 4): file tĩnh có header bảo vệ, và API cho biết kênh nào dùng được.</summary>
[Collection("api")]
public sealed class TopupPageTests(LumiApiFactory factory)
{
    [Fact]
    public async Task Topup_page_is_served_with_safe_headers()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var bare = await client.GetAsync("/topup");
        Assert.Equal(HttpStatusCode.Redirect, bare.StatusCode);
        Assert.Equal("/topup/", bare.Headers.Location?.OriginalString);

        var page = await client.GetAsync("/topup/");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Nạp Gem · LumiWorld", html);
        Assert.Contains("lang=\"vi\"", html);
        Assert.Contains("VNPay Sandbox", html);
        Assert.Contains("frame-ancestors 'none'", page.Headers.GetValues("Content-Security-Policy").Single());

        foreach (string asset in new[] { "/topup/topup.js", "/topup/topup.css", "/topup/labels.js", "/topup/return.js", "/topup/crystals.svg" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(asset)).StatusCode);

        // /topup/pay vẫn là endpoint (không bị file tĩnh che): thiếu vé thì báo rõ
        var pay = await client.GetAsync("/topup/pay");
        Assert.Contains("Liên kết thanh toán chưa đầy đủ", System.Net.WebUtility.HtmlDecode(await pay.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Providers_list_shows_what_can_be_used()
    {
        var providers = await (await factory.CreateClient().GetAsync("/api/v1/payments/providers")).JsonAsync();
        var items = providers.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { "vnpay", "sepay" }, items.Select(i => i.GetProperty("id").GetString()).ToArray());
        // SePay chưa nối (bước 3 bỏ qua)
        Assert.False(items[1].GetProperty("available").GetBoolean());
    }
}
