using System.Security.Cryptography;
using System.Text;
using System.Buffers.Binary;
using System.Text.Json.Nodes;
using System.Diagnostics;
using Microsoft.Playwright;
using System.Text.Json;
bool preview=args.Contains("--preview"), checking=args.Contains("--check-preview");
using var pw=await Playwright.CreateAsync();
await using var browser=await pw.Chromium.LaunchAsync(new(){Channel="msedge",Headless=!preview,Args=new[]{"--host-resolver-rules=MAP localhost 127.0.0.1","--no-proxy-server","--disable-third-party-cookies"}});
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
async Task Capture(string name) {await p.ScreenshotAsync(new(){Path=evidence+"/"+name+".png",FullPage=true});}

await p.GotoAsync(web+"/");
await p.WaitForSelectorAsync("#guestActions:not([hidden])");
foreach(var width in new[]{1440,390}){
 await p.SetViewportSizeAsync(width,844);
 await p.Locator(".topbar").ScreenshotAsync(new(){Path=evidence+"/guest-"+width+".png"});
 Check(await p.Locator("[data-admin-entry]:not([hidden])").CountAsync()==0,"Guest no admin "+width);
}
await Login(p,"demoHidden");
foreach(var width in new[]{1440,390}){
 await p.SetViewportSizeAsync(width,844);
 await p.Locator(".topbar").ScreenshotAsync(new(){Path=evidence+"/player-"+width+".png"});
 Check(await p.Locator("[data-admin-entry]:not([hidden])").CountAsync()==0 && await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"Long player name fits "+width);
}
await p.ClickAsync("#logoutBtn");
await p.WaitForSelectorAsync("#guestActions:not([hidden])");
await p.SetViewportSizeAsync(1440,920);

await Login(p,"demoAdminA");
foreach(var width in new[]{390,1440}){
 await p.SetViewportSizeAsync(width,844);
 if(width==390)await p.ClickAsync("#navToggle");
 await p.Locator(".topbar").ScreenshotAsync(new(){Path=evidence+"/admin-"+width+".png"});
 Check(await p.IsVisibleAsync(width==390?".admin-mobile":".admin-desktop"),"Admin button "+width);
}
await Enter(p);await Capture("otp");await p.SetViewportSizeAsync(390,844);await Capture("otp-390");await p.SetViewportSizeAsync(1440,920);

while(Sql("select last_step from admin_factors f join players p on p.id=f.player_id where username='demoAdminA'")== (DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30).ToString())await Task.Delay(1000);
var timer=Stopwatch.StartNew();
await Verify(p,Otp("demoAdminA"),"demoAdminA");
await p.WaitForSelectorAsync("#recent tbody tr");
await p.WaitForSelectorAsync("#chart svg");
await p.WaitForSelectorAsync("#paid a");
await p.WaitForSelectorAsync("#total a");
Console.WriteLine("Main ms "+timer.ElapsedMilliseconds);Check(timer.ElapsedMilliseconds<3000,"Main overview < 3 seconds");

async Task Layout(string name) {
 await p.EvaluateAsync("()=>document.fonts.ready");
 await p.WaitForTimeoutAsync(120);
 var info=await p.EvaluateAsync<string>("""
 ()=>[...document.querySelectorAll('body,.workspace,.topbar,.metric,.head,.graph,.queue,.filters,#detail[open]')].filter(el=>el.offsetWidth&&el.scrollWidth>el.clientWidth+2).map(el=>el.className||el.tagName).join(',')
 """);
 Check(info=="",name+" fits "+info);
 await Capture(name);
}
async Task Overview(){
 await p.WaitForSelectorAsync("#chart svg");await p.WaitForSelectorAsync("#recent tbody tr");await p.WaitForSelectorAsync("#paid a");
}
async Task Nav(string tab){
 if(await p.IsVisibleAsync("#menu")&&!await p.IsVisibleAsync("#close-nav"))await p.ClickAsync("#menu");
 await p.ClickAsync($"[data-tab='{tab}']");
}
foreach(var env in new[]{"live","sandbox","unknown"}){
 var revenue=Sql($"select coalesce(sum(amount_vnd),0) from payment_orders where payment_environment='{env}' and status='Paid' and paid_at>=date_trunc('day',now(),'Asia/Ho_Chi_Minh')-interval '6 days' and paid_at<now()");
 var label=env=="live"?"Thật":env=="sandbox"?"Sandbox":"Chưa phân loại";
 Check((await p.InnerTextAsync("#paid")).Contains(label+" · "+long.Parse(revenue).ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))+" VND"),"Separate totals "+env);
}
Check(await p.Locator("#chart .active circle").CountAsync()==7,"7 days");
foreach(var width in new[]{1440,1280,768,390}){
 await p.SetViewportSizeAsync(width,width==390?844:920);
 await Layout("overview-"+width);
 Check(await p.IsVisibleAsync("#menu")==(width<1024),"Menu breakpoint at "+width);
 if(width==390){
   await p.FocusAsync("#menu");await p.Keyboard.PressAsync("Enter");await p.WaitForSelectorAsync("#sidebar.open");
   await p.Keyboard.PressAsync("Escape");Check(await p.EvaluateAsync<bool>("()=>document.activeElement.id==='menu'"),"Keyboard menu focus returns");
 }
}
await p.ClickAsync("#total a");await p.WaitForSelectorAsync("#records tbody tr");
Check((await p.InnerTextAsync(".pager")).Contains(Sql("select count(*) from players where role='player'")),"Player count matches list");
await p.ClickAsync("#next");await p.WaitForFunctionAsync("()=>document.querySelector('.pager')?.innerText.includes('2 / ')");
await p.ClickAsync("#prev");await p.WaitForSelectorAsync("#records tbody tr");
await p.FillAsync("#filter input","demoHidden");await p.PressAsync("#filter input","Enter");
await p.WaitForFunctionAsync("()=>document.querySelectorAll('#records tbody tr').length===1");
await p.ClickAsync(".person[data-id]");await p.WaitForSelectorAsync("#copy");
await Layout("detail-390");
await p.ClickAsync("#close-detail");
Check(await p.InputValueAsync("#filter input")=="demoHidden","Kept player filter");
await p.SetViewportSizeAsync(1440,920);await p.ClickAsync("#filter a");await p.WaitForSelectorAsync("#next:not([disabled])");
await Layout("players");
await p.ClickAsync(".person[data-id]");await p.WaitForSelectorAsync("#copy");
await Layout("detail-1440");
await p.PressAsync("#copy","Escape");await p.WaitForSelectorAsync("#detail",new(){State=WaitForSelectorState.Hidden});
var lat=new List<long>();
for(int i=0;i<30;i++){
 var q=i%2==0?"demoNew":"demoHidden";await p.FillAsync("#filter input",q);
 timer.Restart();await p.PressAsync("#filter input","Enter");
 await p.WaitForFunctionAsync("name=>document.querySelector('#records .person b')?.textContent===name && document.querySelectorAll('#records tbody tr').length===1",q);
 lat.Add(timer.ElapsedMilliseconds);
}
Console.WriteLine("Search p95 ms (30): "+lat.Order().ElementAt(28));
Check(lat.Order().ElementAt(28)<1000,"Search p95 < 1s");
await p.ClickAsync(".person[data-id]");await p.WaitForSelectorAsync("#copy");await p.ClickAsync("#sessions-open");
await p.WaitForSelectorAsync("#sessions[open]");await p.WaitForFunctionAsync("()=>document.querySelector('#sessions-note').textContent.includes('phiên đang hoạt động')");
await p.ClickAsync("#sessions-close");await p.ClickAsync("#close-detail");
await Nav("overview");await Overview();
await p.ClickAsync("#new a");await p.WaitForSelectorAsync("#records tbody tr");
Check((await p.InnerTextAsync(".pager")).StartsWith(Sql("select count(*) from players where created_at >= date_trunc('day',now(),'Asia/Ho_Chi_Minh')-interval '6 days' and created_at < now()")+" "),"New accounts range matches");
await Nav("overview");await Overview();await p.ClickAsync("#paid a");await p.WaitForSelectorAsync("#records tbody tr");
Check((await p.InnerTextAsync("#records")).Contains("50.000"),"Paid orders drill-down");await Layout("orders");
await Nav("overview");await Overview();await p.ClickAsync("#tasks a");await p.WaitForSelectorAsync("#records .pager");
Check((await p.InnerTextAsync("#records .pager")).StartsWith(Sql("select count(*) from admin_order_checks where 'missing'=any(issues)")+" "),"Queue matches missing ledger entries");
await Nav("overview");await Overview();await p.ClickAsync("#active a");await p.WaitForSelectorAsync("#report tbody tr");
Check(await p.Locator("#report tbody tr").CountAsync()==1,"Today report");
await Nav("overview");await Overview();
foreach(int days in new[]{30,90}){
 await p.SelectOptionAsync("#range",days.ToString());
 await p.WaitForFunctionAsync("n=>document.querySelectorAll('#chart .active circle').length===n",days);
 Check(await p.Locator("#chart .new circle").CountAsync()==days,"Days "+days);
}
await p.SelectOptionAsync("#range","custom");await p.FillAsync("#from","2026-01-01");
await p.ClickAsync("#custom button");
Check(await p.EvaluateAsync<bool>("()=>!document.querySelector('#to').validity.valid"),"Custom max 90 days");
await p.FillAsync("#from","2026-12-09");await p.FillAsync("#to","2026-12-11");await p.ClickAsync("#custom button");
await p.WaitForFunctionAsync("()=>document.querySelectorAll('#chart .active circle').length===3");
await p.ClickAsync(".graph a");await p.WaitForSelectorAsync("#report tbody tr");
Check(await p.Locator("#report tbody tr").CountAsync()==3,"Custom report accessible");await Layout("reports");
await Nav("history");await p.WaitForSelectorAsync("#records tbody tr");await Layout("history");
await Nav("leaderboard");await p.WaitForFunctionAsync("()=>document.querySelector('#board-status').textContent.includes('người chơi')");
await Layout("ranking");
await Nav("config");await p.WaitForSelectorAsync(".config-row");await Layout("settings");
await p.FillAsync("#config-filter","notFoundQA");await p.WaitForSelectorAsync("#no-settings");
await Nav("overview");await Overview();await p.SelectOptionAsync("#range","7");await Overview();
await p.RouteAsync("**/dashboard/payments?*",r=>r.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ClickAsync("#refresh");await p.WaitForSelectorAsync("#paid .error");await p.WaitForSelectorAsync("#chart svg");
Check(await p.IsVisibleAsync("#recent tbody tr"),"Payment error isolated");await Layout("partial");
await p.UnrouteAsync("**/dashboard/payments?*");
await p.ClickAsync("#paid button");await Overview();
await ctx.SetOfflineAsync(true);await p.WaitForSelectorAsync(".readonly");await Layout("offline");
await ctx.SetOfflineAsync(false);await p.ClickAsync("#refresh");await Overview();
Check(await p.IsHiddenAsync("#banner"),"Connection recovered");

await p.RouteAsync("**/dashboard/queue?*",async r=>{await Task.Delay(2350);await r.ContinueAsync();});
await p.ClickAsync("#refresh");
await p.WaitForFunctionAsync("()=>document.querySelector('#tasks')?.textContent.includes('Kết nối chậm')");
Check(await p.IsVisibleAsync("#chart svg")&&await p.IsDisabledAsync("#refresh"),"Slow block independent, refresh locked");
await p.WaitForSelectorAsync("#tasks .task");await p.UnrouteAsync("**/dashboard/queue?*");
await Nav("players");
await p.WaitForSelectorAsync("#records .person");
await p.FillAsync("#filter input","demoNew");await p.PressAsync("#filter input","Enter");
await p.WaitForFunctionAsync("()=>document.querySelectorAll('#records tbody tr').length===1");
await p.ClickAsync("#records .person");await p.WaitForSelectorAsync("#lock");
int attempts=0;
await p.RouteAsync("**/players/*/suspend",async r=>{attempts++;await Task.Delay(300);await r.FulfillAsync(new(){Status=409,ContentType="application/json",Body="{\"code\":\"ADMIN_CONFLICT\"}"});});
async Task SubmitLock(){
 await p.ClickAsync("#lock");await p.FillAsync("#reason","QA simulated conflict");await p.ClickAsync("#confirm-decision");
}
await SubmitLock();
Check(await p.IsDisabledAsync("#confirm-decision"),"Submitting blocks repeated actions");
await p.WaitForFunctionAsync("()=>document.querySelector('#decision-error')?.textContent.includes('thay đổi')");
Check(attempts==1&&Sql("select count(*) from players where username='demoNew' and not is_suspended")=="1","Stale version 409 simulated, refreshed and unchanged");
await p.UnrouteAsync("**/players/*/suspend");
await p.RouteAsync("**/players/*/suspend",async r=>{attempts++;await r.AbortAsync();});
await p.ClickAsync("#cancel-decision");await p.WaitForSelectorAsync("#records .person");await p.ClickAsync("#records .person");
await SubmitLock();
await p.WaitForFunctionAsync("()=>document.querySelector('#decision-error')?.textContent.includes('kiểm tra lại dữ liệu')");
Check(attempts==2,"Lost write response simulated without automatic resend");
await p.ClickAsync("#cancel-decision");
await p.UnrouteAsync("**/players/*/suspend");
await Nav("overview");await Overview();

await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(await p.IsVisibleAsync(".admin-desktop"),"Admin sign-out keeps web");
await p.ClickAsync("#logoutBtn");await p.WaitForSelectorAsync("#guestActions:not([hidden])");
await Login(p,"demoAdminB");await Enter(p);await Verify(p,Otp("demoAdminB"),"demoAdminB");await Overview();
await p.RouteAsync("**/dashboard/payments?*",r=>r.FulfillAsync(new(){Status=401,ContentType="application/json",Body="{\"code\":\"TOKEN_REVOKED\"}"}));
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(p.Url.StartsWith(web)&&await p.IsVisibleAsync(".admin-desktop"),"Expired admin response returns to valid web session");
await p.ClickAsync("#logoutBtn");await p.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(!errors.Any(),"No JS errors");
Console.WriteLine("DONE");
