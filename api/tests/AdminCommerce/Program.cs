using System.Security.Cryptography;
using System.Text;
using System.Buffers.Binary;
using System.Text.Json.Nodes;
using System.Diagnostics;
using Microsoft.Playwright;
using System.Text.Json;
using var pw=await Playwright.CreateAsync();
await using var browser=await pw.Chromium.LaunchAsync(new(){Channel="msedge",Headless=true,Args=new[]{"--host-resolver-rules=MAP localhost 127.0.0.1","--no-proxy-server","--disable-third-party-cookies"}});
var ctx=await browser.NewContextAsync(new(){ViewportSize=new(){Width=1440, Height=920}});
ctx.SetDefaultTimeout(6000);
var p=await ctx.NewPageAsync();
var password=Environment.GetEnvironmentVariable("TEST_PASSWORD");
var evidence=Environment.GetEnvironmentVariable("EVIDENCE");
var errors=new List<string>();p.PageError+=(_,error)=>{errors.Add(error);Console.WriteLine("Page error: "+error);};
p.Response+=(_,r)=>{if(r.Status>=400)Console.WriteLine("STATUS "+r.Status+" "+new Uri(r.Url).AbsolutePath);};

const string web="http://localhost:18120", admin="http://127.0.0.1:18121";
string Sql(string query) {
 using var conn=new Npgsql.NpgsqlConnection(new Npgsql.NpgsqlConnectionStringBuilder{
 Host="127.0.0.1",Port=55484,Username="lumi_qa",Password=Environment.GetEnvironmentVariable("PGPASSWORD"),Database=Environment.GetEnvironmentVariable("PGDATABASE")}.ConnectionString);
 conn.Open();
 using var command=new Npgsql.NpgsqlCommand(query,conn);
 return command.ExecuteScalar()?.ToString() ?? "";
}
if(Environment.GetEnvironmentVariable("PGPORT")!="55484"||Environment.GetEnvironmentVariable("PGHOST")!="127.0.0.1"||
 !Sql("select current_database()").StartsWith("a01_") || !Sql("show data_directory").Replace('\\','/').EndsWith("StageS1/pg"))
    throw new Exception("Wrong QA environment");
void Check(bool ok,string title){if(!ok) throw new Exception(title);Console.WriteLine("PASS "+title);}
string Otp(string user) {
 byte[] secret=HMACSHA256.HashData(Convert.FromBase64String(Environment.GetEnvironmentVariable("TEST_FACTOR")),Convert.FromHexString(Sql($"select encode(salt,'hex') from admin_factors f join players p on p.id=f.player_id where username='{user}'")))[..20];
 byte[] data=BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30);Array.Reverse(data);
 var hash=HMACSHA1.HashData(secret,data);
 return ((BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(hash[^1]&15))&0x7fffffff)%1000000).ToString("D6");
}
async Task Login(IPage t,string name,string next="/tai-khoan/"){
 await t.GotoAsync(web+"/dang-nhap/?next="+Uri.EscapeDataString(next));
 await t.FillAsync("#authUsername",name);
 await t.FillAsync("#authPassword",password);
 await t.ClickAsync("#authSubmitBtn");
 await t.WaitForSelectorAsync("#userChip:not([hidden])");
 Check(t.Url.StartsWith(web) && (await t.InnerTextAsync("#userNameLabel")).Contains(name=="demoHidden"?"Người chơi LumiWorld":name),"Shared login "+name);
}
async Task Enter(IPage t) {
 await t.ClickAsync(".admin-desktop");
 await t.WaitForSelectorAsync("#otp");
 Check(t.Url==admin+"/admin/" && !await t.IsVisibleAsync("input[type=password]"),"Clean callback, second factor only");
}
async Task Verify(IPage t,string code,string name) {
 await t.FillAsync("#otp",code);
 await t.ClickAsync("#login-button");
 await t.WaitForSelectorAsync("#app:not([hidden])");
 Check((await t.InnerTextAsync("#who-name")).Contains(name),"Correct admin "+name);
}
async Task Capture(string name) {await p.ScreenshotAsync(new(){Path=evidence+"/"+name+".png",FullPage=!await p.IsVisibleAsync("#commerce-detail")});}


async Task EnterAs(IPage t,string name){
 await Login(t,name);await Enter(t);
 while(Sql($"select last_step from admin_factors f join players p on p.id=f.player_id where username='{name}'")== (DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30).ToString())await Task.Delay(1000);
 await Verify(t,Otp(name),name);
 await t.WaitForSelectorAsync("#recent tbody tr");
}
async Task CheckScreen(string name){
 await p.EvaluateAsync("()=>document.fonts.ready");
 await p.WaitForTimeoutAsync(150);
 Check(await p.EvaluateAsync<bool>("()=>[document.documentElement,...document.querySelectorAll('.workspace,.filters,dialog[open]')].every(x=>x.scrollWidth<=x.clientWidth+2)"),name+" fits");
 await Capture(name);
}

if(Sql("select count(*) from payment_orders where order_code like 'QA-%'")!="3")throw new Exception("Seed local QA first");
string Digest()=>Sql("""
  select md5(string_agg(x,',' order by x)) from (
    select md5(t::text) x from payment_orders t where order_code like 'QA-%'
    union all select md5(t::text) from gem_ledger t
    union all select md5(t::text) from gem_wallets t
    union all select md5(t::text) from listings t
    union all select md5(t::text) from card_trades t
    union all select md5(t::text) from saves t
  ) r
  """);
var before=Digest();
var writes=new List<string>();
p.Request+=(_,r)=>{if(r.Url.Contains("/admin/commerce/")&&r.Method!="GET")writes.Add(r.Method);};
async Task Ready()=>await p.WaitForSelectorAsync("#records .pager");
async Task Go(string hash) {
 await p.EvaluateAsync("h=>location.hash=h",hash);
 await p.WaitForFunctionAsync("s=>document.querySelector('.commerce-nav [aria-current]')?.hash==='#'+s",hash.Split('?')[0]);
 await Ready();
}
async Task Detail(string text){
 await p.Locator("#records .inspect").Filter(new(){HasText=text}).First.ClickAsync();
 await p.WaitForSelectorAsync("#commerce-detail[open] .facts");
}
async Task Close()=>await p.ClickAsync("#commerce-close");
await EnterAs(p,"demoAdminA");
await p.ClickAsync("#paid a");await Ready();
Check(await p.InputValueAsync("[name=dateField]")=="paid" && await p.InputValueAsync("[name=status]")=="Paid","Dashboard drill-down by payment date");
await p.ClickAsync("#filter a");await Ready();
await p.WaitForFunctionAsync("()=>document.querySelector('[name=status]').value===''");
await Ready();
await CheckScreen("orders");
await p.FillAsync("#filter [name=from]","2025-01-01");
await p.ClickAsync("#filter button");Check((await p.InnerTextAsync("#filter-error")).Contains("đủ hai ngày"),"Incomplete date range rejected");
await p.FillAsync("#filter [name=from]","");
await p.FillAsync("#filter [name=search]","QA-");await p.SelectOptionAsync("[name=environment]","sandbox");
await p.SelectOptionAsync("[name=provider]","vnpay");await p.SelectOptionAsync("[name=status]","Paid");
await p.ClickAsync("#filter button");await p.WaitForFunctionAsync("()=>document.querySelectorAll('.inspect').length===3");
Check((await p.InnerTextAsync(".commerce-totals")).Contains("170.000") && (await p.InnerTextAsync(".commerce-totals")).Contains("Cần kiểm tra"),"Three filtered sandbox orders total 170000 VND");
await Detail("QA-LIME-01");
var content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("Return có chữ ký")&&content.Contains("IPN · Chưa rõ")&&content.Contains("••••3321")&&!content.Contains("NOT_PUBLIC")&&!content.Contains("DO-NOT-DISPLAY"),"Return is distinct from IPN, masked reference");
await CheckScreen("payment");
await p.Locator("#commerce-content h3").Last.ScrollIntoViewIfNeededAsync();
await p.EvaluateAsync("()=>document.querySelector('#commerce-detail').scrollTop=9999");
await CheckScreen("vnpay");await Close();
await Detail("QA-MINT-02");
content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("Thiếu bút toán") && content.Contains("QueryDR · Có ghi nhận") && !content.Contains("NOT_PUBLIC"),"QueryDR and missing credit");
await CheckScreen("missing");await Close();
await Detail("QA-MINT-03");
content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("Sai số Gem")&&content.Contains("IPN · Có ghi nhận"),"IPN evidence and wrong amount");await Close();
await p.ClickAsync("[data-tab=overview]");await p.WaitForSelectorAsync("#tasks a");
await p.ClickAsync("#tasks a");await Ready();
Check((await p.InnerTextAsync("#records")).Contains("QA-MINT-02")&&await p.InputValueAsync("[name=issue]")=="missing","Queue link for missing entries");
await Go("wallets");await CheckScreen("wallets");
Check((await p.InnerTextAsync("#records")).Contains("Chưa đủ dữ liệu"),"Unproven wallet opening reported");
await Detail("qaGemLime");content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("100") && content.Contains("154") && content.Contains("Tiêu Gem") && content.Contains("Thưởng"),"Opening 100 + 55 + 4 - 5 = 154");
await CheckScreen("wallet");await Close();
await Detail("qaGemMint");Check((await p.InnerTextAsync("#commerce-content")).Contains("Lệch số dư"),"Wallet mismatch");await Close();
await Go("market");await CheckScreen("market");
await Detail("capybara");content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("6 Coins") && content.Contains("114 Coins") && content.Contains("Đăng bán") && content.Contains("Mua lô hàng"),"Sold lot, fee, proceeds and event history");
await CheckScreen("listing");await Close();
await p.ClickAsync(".commerce-nav a[href='#trades']");await p.WaitForSelectorAsync(".inspect:has-text('qaGemMint')");
await Detail("qaGemMint");content=await p.InnerTextAsync("#commerce-content");
Check(content.Contains("card.creature_otter") && content.Contains("Không tính phí") && content.Contains("Chấp nhận"),"Card exchange, quantities and history");
await CheckScreen("trade");await Close();
foreach(int w in new[]{768,390}){
 await p.SetViewportSizeAsync(w,900);
 await Go("orders");await CheckScreen("orders-"+w);
 if(w==390)Check(await p.EvaluateAsync<bool>("()=>document.querySelector('#records table').scrollWidth<=document.querySelector('#records').clientWidth"),"Order cards on phone without horizontal scrolling");await Detail("QA-LIME-01");await CheckScreen("order-"+w);await Close();
 await Go("wallets");await CheckScreen("wallets-"+w);await Detail("qaGemMint");await CheckScreen("wallet-"+w);await Close();
 await Go("market");await CheckScreen("market-"+w);await Go("trades");await CheckScreen("trades-"+w);
}
await p.SetViewportSizeAsync(1440,920);
await Go("orders");await p.FillAsync("#filter [name=search]","NO_RESULTS_QA");await p.ClickAsync("#filter button");
await p.WaitForSelectorAsync("#records .empty:not([role])");Check(await p.Locator(".inspect").CountAsync()==0,"Empty search has no stale orders");
await p.RouteAsync("**/commerce/orders?*",r=>r.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ClickAsync("#refresh");await p.WaitForSelectorAsync("#records .error");
await p.UnrouteAsync("**/commerce/orders?*");await p.ClickAsync("#records .error button");await Ready();
Check(await p.IsHiddenAsync("#records .error"),"503 then retry");
await p.ClickAsync("#filter a");await p.WaitForSelectorAsync("#records .inspect");
await p.Locator(".inspect").First.FocusAsync();await p.Keyboard.PressAsync("Enter");
await p.WaitForSelectorAsync("#commerce-detail .facts");await p.Keyboard.PressAsync("Escape");
Check(!await p.IsVisibleAsync("#commerce-detail"),"Keyboard drilldown and close");
var b=await browser.NewPageAsync();await EnterAs(b,"demoAdminB");
await Task.WhenAll(new[]{p,b}.Select(tab=>tab.EvaluateAsync("""
 async ()=>{const {api}=await import('/assets/js/api.js?v=15&scope=admin');
 const path='/api/v1/admin/commerce/orders';
 const orders=await api(path+'?search=QA-LIME-01');
 await Promise.all(Array.from({length:4},()=>api(path+'/'+orders.items[0].id)))}
 """)));
Check(before==Digest() && writes.Count==0,"Two admin sessions, repeated reads and retries leave financial and game data unchanged");
Check(!errors.Any(),"No JavaScript exceptions");
