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
ctx.SetDefaultTimeout(12000);
var p=await ctx.NewPageAsync();
var password=Environment.GetEnvironmentVariable("TEST_PASSWORD");
var evidence=Environment.GetEnvironmentVariable("EVIDENCE");
var errors=new List<string>();p.PageError+=(_,error)=>{errors.Add(error);Console.WriteLine("Page error: "+error);};
p.Response+=(_,r)=>{if(r.Status>=400)Console.WriteLine("STATUS "+r.Status+" "+new Uri(r.Url).AbsolutePath);};

const string web="http://localhost:18130", admin="http://127.0.0.1:18131";
string Sql(string query) {
 using var conn=new Npgsql.NpgsqlConnection(new Npgsql.NpgsqlConnectionStringBuilder{
 Host="127.0.0.1",Port=55484,Username="lumi_qa",Password=Environment.GetEnvironmentVariable("PGPASSWORD"),Database=Environment.GetEnvironmentVariable("PGDATABASE")}.ConnectionString);
 conn.Open();
 using var command=new Npgsql.NpgsqlCommand(query,conn);
 return command.ExecuteScalar()?.ToString() ?? "";
}
if(Environment.GetEnvironmentVariable("PGPORT")!="55484"||Environment.GetEnvironmentVariable("PGHOST")!="127.0.0.1"||
 !Sql("select current_database()").StartsWith("a7_") || !Sql("show data_directory").Replace('\\','/').EndsWith("StageS1/pg"))
    throw new Exception("Wrong QA environment");
void Check(bool ok,string title){if(!ok) throw new Exception(title);Console.WriteLine("PASS "+title);}
async Task Login(IPage t,string name,string next="/tai-khoan/"){
 await t.GotoAsync(web+"/dang-nhap/?next="+Uri.EscapeDataString(next));
 await t.FillAsync("#authUsername",name);
 await t.FillAsync("#authPassword",password);
 await t.ClickAsync("#authSubmitBtn");
 await t.WaitForSelectorAsync("#userChip:not([hidden])");
 Check(t.Url.StartsWith(web) && (await t.InnerTextAsync("#userNameLabel")).Contains(name=="demoHidden"?"Người chơi LumiWorld":name),"Shared login "+name);
}
async Task Capture(string name) {await p.ScreenshotAsync(new(){Path=evidence+"/"+name+".png",FullPage=!await p.IsVisibleAsync("dialog[open]")});}


async Task EnterAs(IPage t,string name){
 await Login(t,name);
 await t.ClickAsync(".admin-desktop");
 await t.WaitForSelectorAsync("#app:not([hidden])");
 await t.WaitForSelectorAsync("#recent tbody tr");
 Check((await t.InnerTextAsync("#who-name")).Contains(name)&&t.Url.StartsWith(admin+"/admin/")&&!t.Url.Contains("code="),"Correct transfer "+name);
}
async Task CheckScreen(string name){
 await p.EvaluateAsync("()=>document.fonts.ready");
 await p.WaitForTimeoutAsync(150);
 Check(await p.EvaluateAsync<bool>("()=>[document.documentElement,...document.querySelectorAll('.workspace,.filters,dialog[open]')].every(x=>x.scrollWidth<=x.clientWidth+2)"),name+" fits");
 await Capture(name);
}

if(string.IsNullOrEmpty(password)||string.IsNullOrEmpty(evidence))throw new Exception("Missing QA environment");
switch(args.Single()){
case "flows":case "roles":case "duel":await People();break;
case "commerce":await Commerce();break;
case "settings":await Settings();break;
case "network":await Network();break;
case "topup":await Topup();break;
case "session":await Session();break;
case "demo":await Demo();break;
case "public":await PublicSite();break;
case "boundary":await Boundary();break;
default:throw new Exception("Unknown acceptance scenario");
}
Check(errors.Count==0,"No page exceptions");
Console.WriteLine("PASS COMPLETE "+args.Single());

async Task People(){
async Task Go(IPage t,string hash,string selector){
 await t.EvaluateAsync("h=>location.hash=h",hash);
 await t.WaitForSelectorAsync(selector);
}
async Task Open(IPage t,string name){
 await Go(t,"players?search="+name,"#records .person");
 await t.WaitForFunctionAsync("n=>document.querySelector('#records .person b')?.textContent===n && document.querySelectorAll('#records .person').length===1",name);
 await t.ClickAsync("#records .person");await t.WaitForSelectorAsync("#copy");
}
async Task Confirm(IPage t,string action,string why,string username=""){
 await t.ClickAsync(action);await t.FillAsync("#reason",why);
 if(username!="")await t.FillAsync("#confirm-user",username);
 await t.ClickAsync("#confirm-decision");
}
// Run one group per process to isolate browser state. All accounts are test fixtures.
switch (args.FirstOrDefault()) {
 case "flows": {
    var name="qaP"+Guid.NewGuid().ToString("N")[..8];
    using var http=new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri(web)};
    var reg=await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(http,"/api/v1/auth/register",new {username=name,password,confirmPassword=password,birthYear=2000,acceptTerms=true});
    reg.EnsureSuccessStatusCode();
    var pid=Sql($"select id from players where username='{name}'");
    var t=await browser.NewPageAsync();
    await Login(t,name);
    await EnterAs(p,"demoAdminA");
    await Go(p,"players","#records .person");
    Check(await p.Locator("#records tbody tr").CountAsync()==20,"Default page size 20");
    await CheckScreen("players");
    await Open(p,name);
    Check((await p.InnerTextAsync("#profile")).Contains(pid),"Profile with ID");
    await CheckScreen("profile");
    await p.ClickAsync("#sessions-open");
    await p.WaitForSelectorAsync("#session-rows button");
    await CheckScreen("sessions");
    await p.ClickAsync("#session-rows button");
    await p.FillAsync("#revoke-reason","Hỗ trợ người chơi đổi thiết bị");
    await p.FillAsync("#revoke-pass","wrong-test");
    await p.ClickAsync("#revoke-confirm");
    await p.WaitForFunctionAsync("()=>document.querySelector('#sessions-note').textContent.includes('không đúng')");
    Check(await p.InputValueAsync("#revoke-pass")=="" && (await p.InputValueAsync("#revoke-reason")).Length>0,"Wrong password cleared, reason retained");
    await p.FillAsync("#revoke-pass",password);
    await p.ClickAsync("#revoke-confirm");
    await p.WaitForSelectorAsync("#session-receipt a");
    Check(await p.Locator("#session-rows li").CountAsync()==1,"Single remote logout and receipt");
    await p.ClickAsync("#sessions-all");await p.FillAsync("#revoke-reason","Đóng các phiên còn lại");await p.FillAsync("#revoke-pass",password);
    await p.ClickAsync("#revoke-confirm");
    await p.WaitForFunctionAsync("()=>document.querySelector('#session-receipt a') && !document.querySelector('#session-rows li')");
    Check(await p.IsDisabledAsync("#sessions-all"),"All sessions revoked");
    await p.ClickAsync("#sessions-close");
    await t.CloseAsync();t=await browser.NewPageAsync();await Login(t,name);
    await p.ClickAsync("#close-detail");
    await Open(p,name);
    await Confirm(p,"#create-case","Kiểm tra thông tin do bộ phận hỗ trợ ghi nhận");
    await p.WaitForSelectorAsync("#feedback a");
    await p.ClickAsync("#profile a[href^='#cases']");
    await p.WaitForSelectorAsync("[data-state=review]");
    await Confirm(p,"[data-state=review]","Đối chiếu lịch sử hoạt động");
    await p.WaitForSelectorAsync("[data-state=resolved]");
    await CheckScreen("cases");
    await p.ClickAsync("[data-player]");await p.WaitForSelectorAsync("#copy");
    var other=await browser.NewPageAsync();
    await EnterAs(other,"demoAdminB");await Open(other,name);
    await p.ClickAsync("#lock");await p.SelectOptionAsync("#duration","60");
    await p.FillAsync("#reason","Tạm khóa một giờ để xác minh");
    await CheckScreen("suspend");
    await p.ClickAsync("#confirm-decision");
    await p.WaitForSelectorAsync("#feedback a");
    Check((await p.InnerTextAsync("#profile")).Contains("Mở khóa") && !await p.IsVisibleAsync("#role"),"Timed suspension, blocked promotion");
    Check(Sql($"select count(*) from auth_sessions where player_id='{pid}' and revoked_at is null")=="0","Existing sessions revoked");
    await Confirm(other,"#lock","Kiểm tra xung đột từ quản trị viên thứ hai");
    await other.WaitForSelectorAsync("#confirm-decision[hidden]",new(){State=WaitForSelectorState.Attached});
    Check((await other.InnerTextAsync("#decision-error")).Contains("thay đổi"),"Concurrent admin sees stale revision");
    await other.CloseAsync();
    var action=Sql($"select id from action_log where action='admin.suspend' and details->>'playerId'='{pid}'");
    await Confirm(p,"#lock","Hoàn tất kiểm tra, cho phép đăng nhập");
    await p.WaitForSelectorAsync("#feedback a");await t.CloseAsync();t=await browser.NewPageAsync();await Login(t,name);
    Check((await p.InnerTextAsync("#profile")).Contains("Khóa tài khoản"),"Unlock and login");
    await p.ClickAsync("#close-detail");
    await p.ClickAsync("[data-state=resolved]");await p.FillAsync("#action-id",action);
    await p.FillAsync("#reason","Đã kiểm tra và kết thúc thời gian tạm khóa");
    await p.ClickAsync("#confirm-decision");
    await p.WaitForSelectorAsync("#case-feedback a");
    Check((await p.InnerTextAsync(".case-row")).Contains("Thao tác #"+action),"Resolved case linked to action");
    break;
 }
 case "roles": {
    var name="qaP"+Guid.NewGuid().ToString("N")[..8];
    using var http=new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri(web)};
    var reg=await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(http,"/api/v1/auth/register",new {username=name,password,confirmPassword=password,birthYear=2000,acceptTerms=true});
    reg.EnsureSuccessStatusCode();
    var pid=Sql($"select id from players where username='{name}'");
    var t=await browser.NewPageAsync();
    await Login(t,name);
    await EnterAs(p,"demoAdminA");
    Sql($"insert into saves(player_id,revision,world,economy) values ('{pid}',1,'{{}}',jsonb_build_object('totalHarmony',322))");
    await Open(p,name);
    await Confirm(p,"#create-case","Xác minh phản ánh của người chơi");await p.WaitForSelectorAsync("#feedback a");
    await p.ClickAsync("#profile a[href^='#cases']");
    await Confirm(p,"[data-state=review]","Đã kiểm tra dữ liệu");
    await Confirm(p,"[data-state=dismissed]","Không có căn cứ xử lý");
    await p.WaitForFunctionAsync("()=>document.querySelector('.case-row')?.textContent.includes('Không có căn cứ')");
    Check(await p.Locator("[data-state]").CountAsync()==0,"Dismissed is terminal");
    await Go(p,"leaderboard","#board-rows button");
    var board="/api/v1/leaderboards/harmony/public";
    Check((await http.GetStringAsync(board)).Contains(name),"Public leaderboard initially visible");
    await Confirm(p,"#board-rows tr:has-text('"+name+"') button","Tạm ẩn để xác minh điểm");
    await p.WaitForSelectorAsync("#board-status a");
    Check(!(await http.GetStringAsync(board)).Contains(name),"Public cache invalidated on hide");
    await p.ClickAsync("[data-board=achievements]");
    await p.FillAsync("#hidden-search",name);
    await p.PressAsync("#hidden-search","Enter");
    await p.WaitForFunctionAsync("n=>document.querySelectorAll('#hidden-rows tr').length===1 && document.querySelector('#hidden-rows tr').textContent.includes(n)",name);
    await CheckScreen("leaderboard");
    await Confirm(p,"#hidden-rows button","Xác minh điểm hợp lệ");
    await p.WaitForSelectorAsync("#board-status a");
    Check((await http.GetStringAsync(board)).Contains(name),"Show on all boards, public cache updated");
    await Open(p,name);
    await p.ClickAsync("#role");await p.FillAsync("#reason","Cấp quản trị cho tài khoản kiểm thử");
    await p.FillAsync("#confirm-user","OtherUser");await p.ClickAsync("#confirm-decision");
    Check((await p.InnerTextAsync("#decision-error")).Contains("chưa khớp"),"Username confirmation");
    await p.FillAsync("#confirm-user",name);await CheckScreen("promote");
    await p.ClickAsync("#confirm-decision");await p.WaitForSelectorAsync("#feedback a");
    Check(Sql($"select count(*) from auth_sessions where player_id='{pid}' and revoked_at is null")=="0" && Sql($"select role from players where id='{pid}'")=="admin","Promotion does not elevate old sessions");

    var newly=await browser.NewPageAsync();await EnterAs(newly,name);
    await p.ClickAsync("#close-detail");await Open(p,name);
    Sql("update auth_sessions set verified_at=clock_timestamp()-interval '7 minutes' where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null");
    await Confirm(p,"#role","Kết thúc kiểm thử quyền",name);
    await p.WaitForSelectorAsync("#proof");
    Check((await p.InputValueAsync("#reason")).Length>0,"Expired proof requires re-verification without losing inputs");

    await p.FillAsync("#proof",password);
    await p.ClickAsync("#confirm-decision");
    await p.WaitForSelectorAsync("#feedback a");
    Check(Sql($"select count(*) from auth_sessions where player_id='{pid}' and channel='admin' and revoked_at is null")=="0" && Sql($"select role from players where id='{pid}'")=="player","Demotion immediately revokes admin");
    await p.ClickAsync("#feedback a");await p.WaitForSelectorAsync(".audit summary");
    await p.ClickAsync(".audit summary");await p.WaitForSelectorAsync(".audit dd");
    var info=await p.InnerTextAsync(".audit");
    Check(info.Contains("Kết thúc kiểm thử quyền") && info.Contains("Quản trị viên") && info.Contains("Người chơi") && info.Contains("Testing"),"Receipt shows safe snapshots / environment / reason");
    await CheckScreen("audit");
    await Go(p,"history?actor=demoAdminA&target="+name+"&kind=ok","#filter");
    await p.WaitForFunctionAsync("()=>document.querySelectorAll('.audit').length>=6");
    Check((await p.InnerTextAsync("#records")).Contains(name),"Actor and target filtering");
    await p.SetViewportSizeAsync(390,844);await CheckScreen("history-mobile");
    await Go(p,"players?search="+pid,"#records .person");
    await CheckScreen("players-mobile");await p.ClickAsync("#records .person");await p.WaitForSelectorAsync("#copy");
    await CheckScreen("profile-mobile");await p.ClickAsync("#lock");await CheckScreen("confirm-mobile");await p.ClickAsync("#cancel-decision");
    await p.ClickAsync("#profile a[href^='#cases']");await p.WaitForSelectorAsync(".case-row");await CheckScreen("cases-mobile");
    Check(errors.Count==0,"No browser exceptions");
    break;
 }
 case "duel": {
    async Task<int> Call(IPage page,string path,object body=null,bool csrf=true) =>
     await page.EvaluateAsync<int>("""
     async ([path,body,csrf])=>{
      const session=JSON.parse(sessionStorage.getItem('lumi.admin.context'));
      const headers={'X-Lumi-Tab':session.tab,'X-Lumi-Session':session.sessionId,'X-Lumi-Player':session.playerId,'X-Lumi-Web':'1'};
      if(csrf)headers['X-Lumi-CSRF']=session.csrf;
      if(body)headers['Content-Type']='application/json';
      headers['Content-Type']='application/json';
      const res=await fetch('/api/bridge',{headers,method:'POST',body:JSON.stringify({path:'/api/v1/admin/'+path,method:body?'POST':'GET',body})});
      return res.status;
     }
     """,new object[]{path,body,csrf});
    async Task<JsonNode> Target(IPage page,string name) => JsonNode.Parse(await page.EvaluateAsync<string>("""
     async name=>JSON.stringify((await (await import('/assets/js/api.js?v=15&scope=admin')).api('/api/v1/admin/players/?search='+name)).items[0])
     """,name));
    async Task<int> Role(IPage page,JsonNode target,string role="player") =>await Call(page,"players/"+target["playerId"]+"/role",new {role,confirmUsername=(string)target["username"],version=(string)target["version"],reason="A1 QA"});

    await EnterAs(p,"demoAdminA");
    using var http=new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri(web)};
    async Task<string> Setup(){
     string name="qaD"+Guid.NewGuid().ToString("N")[..9];
     var reg=await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(http,"/api/v1/auth/register",new {username=name,password,confirmPassword=password,birthYear=2000,acceptTerms=true});
     reg.EnsureSuccessStatusCode();
     var row=await Target(p,name);
     Check(await Call(p,"players/"+row["playerId"]+"/role",new {role="admin",confirmUsername="Wrong",version=(string)row["version"],reason="QA"})==400,"Invalid confirmation rejected by API");
     Check(await Role(p,row,"admin")==200,"Role granted for QA duel");

     return name;
    }
    var a=await Setup();var b=await Setup();
    var left=await browser.NewPageAsync();var right=await browser.NewPageAsync();
    await EnterAs(left,a);await EnterAs(right,b);
    var a0=await Target(right,a);var b0=await Target(left,b);
    var duel=await Task.WhenAll(Role(left,b0),Role(right,a0));
    Check(duel.Count(x=>x==200)==1 && duel.Any(x=>x==401||x==403) && Sql($"select count(*) from players where username in ('{a}','{b}') and role='admin'")=="1","Concurrent opposite demotions leave one authorized admin in the pair");
    foreach(var name in new[]{a,b}){
     var row=await Target(p,name);
     if((string)row["role"]=="admin")Check(await Role(p,row)==200,"Return last QA duel account to player");
    }
    Check(await Call(p,"players/"+a0["playerId"]+"/role",new {role="admin",confirmUsername=a,version="0",reason="test"},false)==403,"Access denial");
    await Go(p,"history?kind=failed","#records tbody tr");
    await p.WaitForFunctionAsync("()=>document.querySelector('#records')?.innerText.includes('Từ chối truy cập')");
    Check((await p.InnerTextAsync("#records")).Contains("Bị từ chối"),"Failed requests in audit");
    await Open(p,a);await p.ClickAsync("#lock");await p.SelectOptionAsync("#duration","custom");await p.FillAsync("#until","2020-12-15T05:00");
    await p.FillAsync("#reason","Kiểm tra ngày");await p.ClickAsync("#confirm-decision");
    Check((await p.InnerTextAsync("#decision-error")).Contains("tương lai"),"Reject past expiry");
    await p.SelectOptionAsync("#duration","forever");await p.ClickAsync("#confirm-decision");await p.WaitForSelectorAsync("#feedback a");
    Check((await p.InnerTextAsync("#profile")).Contains("Vô thời hạn"),"Indefinite suspension");
    await Confirm(p,"#lock","Hoàn tất kiểm tra");await p.WaitForSelectorAsync("#feedback a");
    await p.ClickAsync("#profile a[href^='#orders']");
    await p.WaitForSelectorAsync("#records .pager");
    Check((await p.InnerTextAsync("#records")).Contains("0 kết quả"),"Orders scoped to selected player");
    await Go(p,"players?role=admin","#records .person");
    Check(!(await p.InnerTextAsync("#records")).Contains(a),"Admin list excludes demoted player");
    await p.SetViewportSizeAsync(768,960);await CheckScreen("admins-tablet");
    await Go(p,"cases","#records .case-row");
    await CheckScreen("cases-tablet");
    Check(errors.Count==0,"No exceptions in concurrency run");
    break;
 }
 default: throw new Exception("Expected flows, roles or duel");
}
Check(errors.Count==0,"No unhandled page errors");


}
async Task Commerce(){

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
p.Request+=(_,r)=>{if(r.Url.EndsWith("/api/bridge")&&r.PostData?.Contains("/admin/commerce/")==true&&JsonNode.Parse(r.PostData)["method"].ToString()!="GET")writes.Add(r.Method);};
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
await p.RouteAsync("**/api/bridge",r=>r.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ClickAsync("#refresh");await p.WaitForSelectorAsync("#records .error");
await p.UnrouteAsync("**/api/bridge");await p.ClickAsync("#records .error button");await Ready();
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


}
async Task Settings(){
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
Check(Current()==old,"Step up blocks stale proof before change");

await p.FillAsync("#cfg-proof",password);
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
await p.RouteAsync("**/api/bridge",r=>r.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync("#setting-content .error");
Check((await p.InnerTextAsync("#service-state")).Contains("gián đoạn") && (await p.InnerTextAsync("#service-state")).Contains("gần nhất"),"API error retains last good timestamp");
await p.UnrouteAsync("**/api/bridge");
await p.ClickAsync("#setting-content .error button");await p.WaitForSelectorAsync(".config-row");
Check((await p.InnerTextAsync("#service-state")).Contains("đã kết nối"),"API recovered after refresh");
Check(errors.Count==0,"No browser errors");



}
async Task Network(){
var normal=await browser.NewPageAsync();
await Login(normal,"demoNew");
Check(!await normal.IsVisibleAsync(".admin-desktop"),"Player sees no admin entry");
await EnterAs(p,"demoAdminA");
Check(p.Url.StartsWith(admin+"/admin/")&& !p.Url.Contains("code="),"Transfer complete, URL clear");
await p.RouteAsync("**/api/bridge",r=>r.AbortAsync());
await p.ClickAsync("a[data-tab=config]");
await p.WaitForSelectorAsync("#setting-content .error");
Check(await p.IsVisibleAsync("#banner"),"Admin connection interrupted and writes locked");
await normal.ReloadAsync();
await normal.WaitForSelectorAsync("#userChip:not([hidden])");
Check(!await normal.IsVisibleAsync(".admin-desktop"),"Player web session remains active during admin failure");
await p.UnrouteAsync("**/api/bridge");
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync(".config-row");
Check(!await p.IsVisibleAsync("#banner"),"Admin reconnected");
await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(p.Url.StartsWith(web)&&await p.IsVisibleAsync("#userChip"),"Exit admin preserves shared web login");
await p.ClickAsync("#logoutBtn");
await p.WaitForSelectorAsync("#guestActions:not([hidden])");
await normal.GotoAsync(web+"/tai-khoan/");
await normal.ClickAsync("#logoutBtn");
await normal.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(errors.Count==0,"No browser errors");



}
async Task Topup(){
var phase="after";
var pageUrl="http://localhost:18130/topup/";

async Task Shots(string state){
 foreach(int width in new[]{1440,768,390}){
  await p.SetViewportSizeAsync(width,900);
  await p.EvaluateAsync("async()=>{await document.fonts.ready;await new Promise(requestAnimationFrame)}");
  var overflow=await p.EvaluateAsync<int>("()=>document.documentElement.scrollWidth-innerWidth");
  if (overflow>0) Console.WriteLine("overflow "+overflow);
  if(phase=="after" && overflow>0) throw new Exception(state+width);
  await p.ScreenshotAsync(new(){Path=$"{evidence}/{phase}-{state}-{width}.png",FullPage=true,Animations=ScreenshotAnimations.Disabled});
 }
 Console.WriteLine("Captured "+state);
}
async Task Login(string name){
 await p.FillAsync("#login-user",name);
 await p.FillAsync("#login-pass",password!);
 await p.ClickAsync("#login-button");
 await p.WaitForSelectorAsync("#orders tr");
}
await p.GotoAsync(pageUrl);
await p.WaitForSelectorAsync("#packages button");
await p.WaitForSelectorAsync("#login-user");
Check(await p.GetAttributeAsync("html","lang")=="vi" && (await p.InnerTextAsync(".sandbox")).Contains("không bị trừ tiền thật"),"Vietnamese and sandbox");
Check((await p.Locator("#packages button").CountAsync())==6 && (await p.InnerTextAsync("#packages")).Contains("1.000.000 ₫"),"All six packages and prices");
await Shots("guest");
await p.Locator("#packages button").Last.PressAsync("Space");
Check(await p.Locator("#providers button").CountAsync()==0 && (await p.InnerTextAsync("#checkout-status")).Contains("đăng nhập"),"Guest cannot pay");
await p.ReloadAsync(); await p.WaitForSelectorAsync("#login-user");
Check(!await p.IsVisibleAsync("#checkout"),"Selection not stored");
await Login("demoNew");
await Shots("history");
var pack=p.Locator("#packages button").Nth(1);
await pack.FocusAsync();await p.Keyboard.PressAsync("Enter");
await p.WaitForSelectorAsync("#providers button:disabled");
Check(await pack.EvaluateAsync<bool>("el=>el===document.activeElement && el.getAttribute('aria-pressed')==='true' && getComputedStyle(el).outlineStyle!=='none'"),"Keyboard focus");
Check((await p.InnerTextAsync("#chosen")).Contains("55 Gem · 50.000 ₫") && (await pack.InnerTextAsync()).Contains("Đã chọn"),"Selected and summary");
await Shots("selected");
await p.RouteAsync("**/api/v1/payments/orders",r=>r.Request.Method=="POST"? r.AbortAsync():r.ContinueAsync());
await p.ClickAsync("#providers button:enabled");
await p.WaitForSelectorAsync("#checkout-status.error");
Check((await p.InnerTextAsync("#checkout-status")).Contains("kết nối") && await p.IsEnabledAsync("#providers button:has-text('VNPay')"),"Connection error and retry");
await p.UnrouteAsync("**/api/v1/payments/orders");
await p.ScreenshotAsync(new(){Path=evidence+"/after-checkout-error-390.png",FullPage=true});
await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#login-user");
await Login("demoHidden");
Check((await p.InnerTextAsync("#orders")).Contains("chưa có đơn") && (await p.InnerTextAsync("#who")).Length>36 && !await p.IsVisibleAsync("#checkout"),"Long name, empty history, no previous selection");
await Shots("empty");
await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#login-user");
await p.RouteAsync("**/api/v1/gems/packages",route=>route.FulfillAsync(new(){Status=503,ContentType="application/json",Body="{}"}));
await p.ReloadAsync();await p.WaitForSelectorAsync("#login-user");
await Shots("error");
Check((await p.InnerTextAsync("#package-status")).Contains("Không tải được"),"503 packages");
await p.GotoAsync("http://localhost:18130/topup/pay");
Check((await p.InnerTextAsync("h1")).Contains("chưa đầy đủ") && await p.GetAttributeAsync("main a","href")=="/topup","Missing ticket");


}

async Task Session(){
string grant=null;
p.Request+=(_,req)=>{if(req.Url==admin+"/api/bridge"&&req.PostData?.Contains("/api/v1/admin/exchange")==true)grant=req.PostData;};
p.Response+=(_,r)=>{if(r.Url.Contains("bridge"))Console.WriteLine("Bridge "+r.Status);};
try{
await Login(p,"demoNew");
Check(!await p.IsVisibleAsync("[data-admin-entry]:visible"),"Player hidden");
Check(await p.EvaluateAsync<int>("async()=>{try{await (await import('/assets/js/api.js?v=18')).api('/api/v1/auth/admin-transfer',{method:'POST',body:{}});return 200}catch(e){return e.status}}")==403,"Player cannot transfer");
await p.ClickAsync("#logoutBtn");
await p.WaitForSelectorAsync("#userChip",new(){State=WaitForSelectorState.Hidden});
await Login(p,"demoAdminA");
await p.ClickAsync(".admin-desktop");
await p.WaitForSelectorAsync("#app:not([hidden])");
Check(p.Url.StartsWith(admin+"/admin/")&&!p.Url.Contains("code=")&&!await p.IsVisibleAsync("#otp")&&(await p.InnerTextAsync("#who-name")).Contains("demoAdminA"),"Admin by same login without OTP, URL clean");
await p.WaitForSelectorAsync("#recent tbody tr");
Check((await ctx.CookiesAsync(new[]{admin})).Any(c=>c.Name.StartsWith("__Host-Lumi-")&&c.HttpOnly&&c.Secure),"Protected admin cookie");
Check(grant!=null&&await p.EvaluateAsync<int>("async body=>(await fetch('/api/bridge',{method:'POST',headers:{'X-Lumi-Web':'1','Content-Type':'application/json'},body})).status",grant)==409,"Account transfer single use");
Check(await p.EvaluateAsync<int>("async()=>{const s=(await import('/assets/js/api.js?v=15&scope=admin')).getSession();return (await fetch('/api/bridge',{method:'POST',headers:{'X-Lumi-Web':'1','Content-Type':'application/json','X-Lumi-Player':s.playerId,'X-Lumi-Session':s.sessionId,'X-Lumi-Tab':s.tab},body:JSON.stringify({method:'POST',path:'/api/v1/admin/logout'})})).status}")==403,"Missing CSRF fails");
await p.ClickAsync("[data-tab=config]");
const string row=".config-row[data-key='world.maxTiles']";
await p.ClickAsync(row+" [data-edit]");
string Current()=>Sql("select value from game_config where key='world.maxTiles'");
var old=Current();
await p.FillAsync("#cfg-value",(int.Parse(old)+1).ToString());
await p.FillAsync("#cfg-reason","Kiểm tra yêu cầu xác minh trên dữ liệu QA");
Sql("update auth_sessions set verified_at=clock_timestamp()-interval '7 minutes' where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null");
await p.ClickAsync("#cfg-submit");
await p.WaitForSelectorAsync("#cfg-proof");
Check(Current()==old&&await p.GetAttributeAsync("#cfg-proof","type")=="password","Stale session requires password before write");
await p.ClickAsync("#cfg-cancel");
async Task<int> Verify(string value)=>await p.EvaluateAsync<int>("async proof=>{try{await (await import('/assets/js/api.js?v=15&scope=admin')).api('/api/v1/admin/verify',{method:'POST',body:{proof}});return 200}catch(e){return e.status}}",value);
Check(await Verify("invalid-qa-only")==403,"Invalid reauth rejected");
Check(await Verify(password)==200&&Current()==old,"Password verified, no config change");
await p.ClickAsync("#logout");
await p.WaitForSelectorAsync("#userChip:not([hidden])");
Check(p.Url.StartsWith(web)&&errors.Count==0,"Admin logout preserves web");
await p.ClickAsync(".admin-desktop");
await p.WaitForSelectorAsync("#app:not([hidden])");
Sql("update auth_sessions set revoked_at=clock_timestamp(),reason='logout' where id=(select source_id from auth_sessions where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null order by created_at desc limit 1)");
await p.ClickAsync("#refresh");
await p.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(p.Url.StartsWith(web),"Expired admin returns to website");
Check(Sql("select count(*) from auth_sessions where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null and source_id in (select id from auth_sessions where revoked_at is not null)")=="0","Revoking source web session ends admin");
}catch{Console.WriteLine("Failed page "+new Uri(p.Url).AbsolutePath);throw;}
}
async Task Boundary(){
 var requested=new List<string>();
 p.Request+=(_,r)=>requested.Add(r.Url);
 await Login(p,"demoNew");
 await p.SetViewportSizeAsync(390,844);
 await p.ClickAsync("#navToggle");
 Check(!await p.IsVisibleAsync("[data-admin-entry]:visible"),"Player on phone has no admin action");
 await CheckScreen("player-phone");
 await p.GotoAsync(admin+"/admin/");
 await p.WaitForSelectorAsync("#userChip:not([hidden])");
 Check(p.Url.StartsWith(web+"/tai-khoan/")&&!await p.IsVisibleAsync("#app")&&!(await p.InnerTextAsync("body")).Contains("demoAdminA"),"Direct admin navigation returns to player website");
 await p.SetViewportSizeAsync(1440,920);
 await p.ClickAsync("#logoutBtn");await p.WaitForSelectorAsync("#guestActions:not([hidden])");
 await Login(p,"demoAdminA");
 await p.ReloadAsync();await p.WaitForSelectorAsync(".admin-desktop");
 Check(p.Url.StartsWith(web),"Refresh retains website without auto-redirect");
 var denied=await p.EvaluateAsync<int>("""
 async()=>{const {api}=await import('/assets/js/api.js?v=18');
 try{await api('/api/v1/auth/admin-transfer',{method:'POST',body:{state:'s'.repeat(43),challenge:'a'.repeat(43),callback:location.origin+'/admin/'}});return 200}catch(e){return e.status}}
 """);
 Check(denied==403&&!await p.IsVisibleAsync(".admin-desktop"),"Unexpected callback refused, action hidden");
 await p.ReloadAsync();await p.WaitForSelectorAsync(".admin-desktop");
 await p.RouteAsync("**/api/bridge",async r=>{
   if(r.Request.PostData?.Contains("/admin/exchange")==true){
     Sql("update admin_transfers set expires_at=clock_timestamp()-interval '1 second' where source_id in (select id from auth_sessions where player_id=(select id from players where username='demoAdminA')) and consumed_at is null");
   }
   await r.ContinueAsync();
 });
 await p.ClickAsync(".admin-desktop");
 await p.WaitForSelectorAsync("#login-error:not(:empty)");
 Check(!await p.IsVisibleAsync("#app") && !p.Url.Contains("code="),"Expired transfer fails without URL residue");
 await p.UnrouteAsync("**/api/bridge");
 await p.ClickAsync("#cancel");
 await p.WaitForSelectorAsync(".admin-desktop");
 await p.SetViewportSizeAsync(390,844);await p.ClickAsync("#navToggle");
 await p.WaitForSelectorAsync(".admin-mobile");await CheckScreen("admin-phone");
 await p.PressAsync(".admin-mobile","Enter");
 await p.WaitForSelectorAsync("#recent tbody tr");await CheckScreen("dashboard-phone");
 await p.SetViewportSizeAsync(1440,920);
 await p.ReloadAsync();await p.WaitForSelectorAsync("#recent tbody tr");
 await CheckScreen("dashboard");
 await p.ClickAsync("#total a");await p.WaitForSelectorAsync("#records tbody tr");
 var rows=await p.Locator("#records tbody tr").CountAsync();
 Check(rows>0&&rows<=20,"Dashboard navigation and account page size");
 var tabs=await p.EvaluateAsync<bool>("""
 async()=>{
  const {api}=await import('/assets/js/api.js?v=15&scope=admin');
  const day=new Intl.DateTimeFormat("sv-SE",{timeZone:"Asia/Ho_Chi_Minh"}).format(new Date());
  const stats=await api('/api/v1/admin/dashboard/accounts?from='+day+'&to='+day);
  const first=await api('/api/v1/admin/players/?page=1&pageSize=20&role=player');
  const second=await api('/api/v1/admin/players/?page=2&pageSize=20&role=player');
  return stats.total===first.total && first.total===second.total&&second.items.length>0 &&
   !second.items.some(a=>first.items.some(b=>a.playerId===b.playerId));
 }
 """);
 Check(tabs,"Player totals match dashboard and pages do not overlap");
 Check(requested.All(url=>!url.Contains(password)&&!url.Contains("accessToken=")&&!url.Contains("proof=")&&!url.Contains("code=")&&!url.Contains("verifier=")),"No login secrets or transfer code in HTTP URLs");
 await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#userChip:not([hidden])");await p.ClickAsync("#logoutBtn");
 await p.WaitForSelectorAsync("#guestActions:not([hidden])");
 await Login(p,"demoAdminB");await p.ClickAsync(".admin-desktop");await p.WaitForSelectorAsync("#recent tbody tr");
 Check((await p.InnerTextAsync("#who-name")).Contains("demoAdminB")&&!(await p.InnerTextAsync("#who-name")).Contains("demoAdminA"),"Account switch in same tab isolates current user");
 await p.BringToFrontAsync();await p.WaitForSelectorAsync("#app:not([hidden])");
 await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#userChip:not([hidden])");
}
async Task PublicSite(){
 const string prod="https://lumiworld-tanh.vercel.app";
 var offline=new Uri(Path.Combine(Environment.GetEnvironmentVariable("UNITY_PROJECT"),"Assets/StreamingAssets/Tutorial/index.html")).AbsoluteUri;
 foreach(var url in new[]{offline,prod+"/huong-dan/"}){
  await p.GotoAsync(url,new(){WaitUntil=WaitUntilState.DOMContentLoaded});
  await p.WaitForFunctionAsync("()=>document.images.length>=3");
  var count=await p.EvaluateAsync<int>("""
    async()=>{const imgs=[...document.images].filter(x=>x.id!=='lightboxImg'&&x.getAttribute('src'));
      for(const img of imgs){img.loading="eager";await img.decode()}
      return imgs.filter(x=>x.naturalWidth>0).length}
    """);
  Check(count>=3,(url==offline?"Offline":"Online")+" tutorial images loaded "+count);
  if(url==offline){
   await p.WaitForFunctionAsync("()=>document.querySelector('video').readyState>=2");
   Check(await p.EvaluateAsync<bool>("()=>document.querySelector('video').videoWidth>0"),"Offline tutorial video decodes");
  }
 }
 await p.SetViewportSizeAsync(390,844);
 await p.GotoAsync(prod+"/topup/");
 await p.WaitForSelectorAsync("#login-user");
 await p.WaitForSelectorAsync("#packages button");
 Check((await p.Locator("#packages button").CountAsync())==6 && await p.GetAttributeAsync("html","lang")=="vi" && (await p.InnerTextAsync(".sandbox")).Contains("không bị trừ tiền thật"),"Deployed Vietnamese sandbox, six packages");
 await p.Locator("#packages button").Nth(1).PressAsync("Enter");
 Check(!await p.IsVisibleAsync("#providers button:enabled")&& (await p.InnerTextAsync("#checkout-status")).Contains("đăng nhập"),"Live guest cannot pay");
 await CheckScreen("live-guest");
 await p.Locator("header a.brand").ClickAsync();
 await p.WaitForURLAsync(prod+"/");
 Check(p.Url==prod+"/","Topup logo returns to homepage");
 await p.GotoAsync(prod+"/dang-nhap/");
 await p.WaitForSelectorAsync("#authUsername");
 Check(!await p.IsVisibleAsync("[data-admin-entry]:visible"),"No role before login on live website");
 await p.GotoAsync(prod+"/tai-game/");
 var steps=await p.Locator("section:has(h2:text-is('Cách cài launcher')) ol li").AllInnerTextsAsync();
 Check(steps.Count==3 && steps[0]=="Tải LumiWorldSetup.exe." && steps[2]=="Chọn Cài game.","Compact launcher instructions");
 var downloadText=await p.InnerTextAsync("main");
 Check(!downloadText.Contains("SHA-256") && !downloadText.Contains("PowerShell") && await p.Locator("#dlHashBox,#dlCopy").CountAsync()==0,"No manual hash verification UI");
 await p.WaitForFunctionAsync("()=>[...document.links].some(x=>x.href.includes('LumiWorldSetup.exe'))");
 Check(await p.EvaluateAsync<bool>("()=>[...document.links].some(x=>x.href.startsWith(location.origin+'/launcher/')&&x.href.endsWith('/LumiWorldSetup.exe'))"),"Existing launcher stays on website");
}
async Task Demo(){
 var clock=Stopwatch.StartNew();
 var name="qaP"+Guid.NewGuid().ToString("N")[..8];
 using var http=new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri(web)};
 var reg=await System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(http,"/api/v1/auth/register",new{username=name,password,confirmPassword=password,birthYear=2000,acceptTerms=true});
 reg.EnsureSuccessStatusCode();
 var player=await browser.NewPageAsync();
 await Login(player,name);await EnterAs(p,"demoAdminA");
 await p.EvaluateAsync("n=>location.hash='players?search='+n",name);
 await p.WaitForFunctionAsync("n=>document.querySelector('#records .person b')?.textContent===n && document.querySelectorAll('#records .person').length===1",name);
 await p.ClickAsync("#records .person");await p.WaitForSelectorAsync("#copy");
 await p.ClickAsync("#create-case");
 const string reason="Tiếp nhận yêu cầu kiểm tra từ bản demo";
 await p.FillAsync("#reason",reason);await p.ClickAsync("#confirm-decision");
 await p.WaitForSelectorAsync("#feedback a");await p.ClickAsync("#feedback a");
 await p.WaitForSelectorAsync(".audit summary");await p.ClickAsync(".audit summary");
 Check((await p.InnerTextAsync(".audit")).Contains(reason),"Case linked to exact reason in history");
 await CheckScreen("case-receipt");
 await p.EvaluateAsync("()=>location.hash='orders?search=QA-LIME-01'");
 await p.Locator("#records .inspect").Filter(new(){HasText="QA-LIME-01"}).First.ClickAsync();
 await p.WaitForSelectorAsync("#commerce-detail[open] .facts");
 Check((await p.InnerTextAsync("#commerce-content")).Contains("Return có chữ ký"),"Reviewed sandbox order");
 await p.ClickAsync("#commerce-close");
 await player.BringToFrontAsync();
 await player.ReloadAsync();await player.WaitForSelectorAsync("#userChip:not([hidden])");
 Check(!await player.IsVisibleAsync("[data-admin-entry]:visible"),"Player has no admin control");
 await player.GotoAsync(admin+"/admin/");
 await player.WaitForSelectorAsync("#userChip:not([hidden])");
 Check(player.Url.StartsWith(web+"/tai-khoan/")&&!await player.IsVisibleAsync("#app")&&clock.Elapsed.TotalSeconds<300,"Player direct access refused, demo under five minutes");
 await p.BringToFrontAsync();await p.ClickAsync("#logout");await p.WaitForSelectorAsync("#userChip:not([hidden])");
 Check((await p.InnerTextAsync("#userNameLabel")).Contains("demoAdminA"),"Web stays signed in after admin logout");
 Console.WriteLine("Demo duration "+(int)clock.Elapsed.TotalSeconds+" seconds");
}
