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
async Task Capture(string name) {await p.ScreenshotAsync(new(){Path=evidence+"/"+name+".png",FullPage=false});}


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

await EnterAs(p,"demoAdminA");
await p.ClickAsync("a[data-tab=config]");
await p.WaitForSelectorAsync(".config-row");
await CheckScreen("settings");
Check(await p.Locator("[data-group]").CountAsync()==4 && !(await p.InnerTextAsync("#setting-content")).Contains("site.download"),"Four groups and no legacy editor");
Check((await p.InnerTextAsync("#service-state")).Contains("API đã kết nối"),"Service health and last result");
await p.ClickAsync("[data-panel=releases]");
await p.WaitForSelectorAsync(".release-grid",new(){Timeout=13000});
var summary=await p.InnerTextAsync(".release-grid");
Check(summary.Contains("Chữ ký hợp lệ")&&summary.Contains("Trùng khớp")&&summary.Contains("Sắp ra mắt")&&summary.Contains("Chữ ký thử"),"Launcher signature, web comparison and local vs unreleased public game");
Check(await p.Locator(".release-grid :is(input,button)").CountAsync()==0&&!summary.Contains("http")&&!summary.Contains("publicKey"),"Read-only release panel, no origin or key");
await p.SetViewportSizeAsync(1440,1280);
await CheckScreen("releases");

await p.SetViewportSizeAsync(1440,920);
await p.ClickAsync("[data-panel=rules]");
await p.WaitForSelectorAsync(".config-row");
await ctx.SetOfflineAsync(true);
await p.WaitForSelectorAsync("body.readonly");
Check((await p.InnerTextAsync("#service-state")).Contains("Ngoại tuyến"),"Offline status with writes paused");
await ctx.SetOfflineAsync(false);
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync(".config-row");
var other=await browser.NewPageAsync();
other.SetDefaultTimeout(8000);
await EnterAs(other,"demoAdminB");
await other.ClickAsync("[data-tab=config]");
const string row=".config-row[data-key='world.maxTiles']";
string Current()=>Sql("select value from game_config where key='world.maxTiles'");
string old=Current(),next=(int.Parse(old)+1).ToString();
async Task Edit(IPage t,string value){
 await t.ClickAsync(row+" [data-edit]");
 await t.FillAsync("#cfg-value",value);
 Check(await t.IsDisabledAsync("#cfg-submit"),"Requires reason");
 await t.FillAsync("#cfg-reason","Kiểm tra giới hạn đảo trong môi trường thử nghiệm");
}
await Edit(other,(int.Parse(next)+1).ToString());
await Edit(p,next);
await CheckScreen("compare");
Sql("update auth_sessions set verified_at=clock_timestamp()-interval '7 minutes' where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null");
await p.ClickAsync("#cfg-submit");
await p.WaitForSelectorAsync("#cfg-proof");
Check(Current()==old,"Step up blocks stale MFA before change");
while(Sql("select last_step from admin_factors f join players p on p.id=f.player_id where username='demoAdminA'")== (DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30).ToString())await Task.Delay(1000);
await p.FillAsync("#cfg-proof",Otp("demoAdminA"));
await p.ClickAsync("#cfg-submit");
await p.WaitForSelectorAsync("#config-status:has-text('Đã lưu')");
Check(Current()==next,"Verified update persisted");
await other.ClickAsync("#cfg-submit");
await other.WaitForSelectorAsync("#cfg-error:has-text('Hiện tại')");
Check(Current()==next&&(await other.InnerTextAsync("#cfg-error")).Contains(next),"Second admin cannot overwrite stale version, comparison shown");
await p.ClickAsync(row+" [data-history]");
await p.ClickAsync("#cfg-history article:first-child button");
Check(await p.IsDisabledAsync("#cfg-value")&&await p.InputValueAsync("#cfg-value")==old,"Server history supplies immutable restore target");
await p.FillAsync("#cfg-reason","Trả lại giới hạn đảo sau khi kiểm tra");
await p.ClickAsync("#cfg-submit");
await p.WaitForSelectorAsync("#config-status:has-text('Đã khôi phục')");
Check(Current()==old,"Restored original setting");
await p.ClickAsync(row+" [data-history]");
await p.WaitForSelectorAsync("#cfg-history article");
await CheckScreen("history");
Check(Sql("""
select count(*) from admin_config_changes c join admin_config_changes s on c.restored_from=s.id
join players p on p.id=c.actor join action_log l on l.details->'after'->>'changeId'=c.id::text and l.player_id=c.actor
where c.key='world.maxTiles' and c.new_value=s.prior_value and c.new_version<>s.new_version
and l.action='admin.config.restore' and p.username='demoAdminA'
""")!="0","New revision linked to original, operator and audit");
await p.ClickAsync("#cfg-close");
await p.ClickAsync("[data-panel=notices]");
await p.ClickAsync("#draft-add");
await p.FillAsync("#draft-title","Bảo trì định kỳ • Kiểm tra nội bộ");
await p.FillAsync("#draft-body","Dự kiến bảo trì hệ thống trong 30 phút.\nVui lòng lưu tiến trình trước giờ bảo trì.");
await p.SelectOptionAsync("#draft-channel","launcher");
await p.FillAsync("#draft-reason","Rà soát trước buổi demo nội bộ");
await p.FillAsync("#draft-start","2026-12-15T10:00");
await p.FillAsync("#draft-end","2026-12-15T09:30");
await p.ClickAsync("#draft-save");
Check((await p.InnerTextAsync("#draft-error")).Contains("phải sau"),"Invalid interval blocked");
await p.FillAsync("#draft-end","2026-12-15T10:30");
Check((await p.InnerTextAsync("#draft-error"))=="","Corrected schedule clears validation warning");
await CheckScreen("preview");
await p.ClickAsync("#draft-save");
await p.WaitForSelectorAsync("[data-draft]");
await p.Locator("[data-draft]").First.ClickAsync();
Check(await p.InputValueAsync("#draft-channel")=="launcher"&&await p.InputValueAsync("#draft-end")=="2026-12-15T10:30","Draft reopens in Vietnam time, intended channel retained");
await p.FillAsync("#draft-body","<b>Văn bản</b>");
Check(await p.Locator("#draft-preview b").CountAsync()==0 && (await p.InnerTextAsync("#draft-preview")).Contains("<b>"),"Text-only preview");
await p.FillAsync("#draft-body","Máy chủ dự kiến bảo trì trong 30 phút. Vui lòng lưu tiến trình trước 10 giờ.");
await p.FillAsync("#draft-reason","Cập nhật nội dung bản thử");
await p.ClickAsync("#draft-save");
await p.WaitForSelectorAsync("#setting-editor:not([open])",new(){State=WaitForSelectorState.Attached});
await p.WaitForSelectorAsync("[data-draft]");
Check((await p.InnerTextAsync(".draft-list")).Contains("Bản nháp")&&await p.Locator("button:has-text('Xuất bản')").CountAsync()==0,"Draft edit without publication controls");
await p.SetViewportSizeAsync(390,844);
await CheckScreen("notices-mobile");
await p.ClickAsync("[data-panel=rules]");
await p.WaitForSelectorAsync(".config-row");await CheckScreen("settings-mobile");
await p.ClickAsync("[data-group=media]");
await p.ClickAsync("[data-edit]");await CheckScreen("media-mobile");
await p.ClickAsync("#cfg-cancel");
await p.ClickAsync("[data-panel=releases]");
await p.WaitForSelectorAsync(".release-grid",new(){Timeout=13000});
await CheckScreen("releases-mobile");
await p.ClickAsync("[data-panel=rules]");
await p.WaitForSelectorAsync(".config-row");
await p.RouteAsync("**/api/v1/admin/config",r=>r.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync("#setting-content .error");
Check((await p.InnerTextAsync("#service-state")).Contains("gián đoạn") && (await p.InnerTextAsync("#service-state")).Contains("gần nhất"),"API error retains last good timestamp");
await p.UnrouteAsync("**/api/v1/admin/config");
await p.ClickAsync("#setting-content .error button");await p.WaitForSelectorAsync(".config-row");
Check((await p.InnerTextAsync("#service-state")).Contains("đã kết nối"),"API recovered after refresh");
Check(errors.Count==0,"No browser errors");

