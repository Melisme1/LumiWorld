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
async Task Capture(string name) {await p.ScreenshotAsync(new(){Path=evidence+"/"+name+".png",FullPage=true});}


async Task EnterAs(IPage t,string name){
 await Login(t,name);await Enter(t);
 while(Sql($"select last_step from admin_factors f join players p on p.id=f.player_id where username='{name}'")== (DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30).ToString())await Task.Delay(1000);
 await Verify(t,Otp(name),name);
 await t.WaitForSelectorAsync("#recent tbody tr");
}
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
async Task CheckScreen(string name){
 await p.EvaluateAsync("()=>document.fonts.ready");
 await p.WaitForTimeoutAsync(150);
 Check(await p.EvaluateAsync<bool>("()=>[document.documentElement,...document.querySelectorAll('.workspace,.filters,dialog[open]')].every(x=>x.scrollWidth<=x.clientWidth+2)"),name+" fits");
 await Capture(name);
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
    Sql($"insert into admin_factors(player_id,salt) values('{pid}',uuid_send(gen_random_uuid())||uuid_send(gen_random_uuid()))");
    var newly=await browser.NewPageAsync();await EnterAs(newly,name);
    await p.ClickAsync("#close-detail");await Open(p,name);
    Sql("update auth_sessions set verified_at=clock_timestamp()-interval '7 minutes' where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null");
    await Confirm(p,"#role","Kết thúc kiểm thử quyền",name);
    await p.WaitForSelectorAsync("#proof");
    Check((await p.InputValueAsync("#reason")).Length>0,"Expired proof requires re-verification without losing inputs");
    while(Sql("select last_step from admin_factors f join players p on p.id=f.player_id where username='demoAdminA'")== (DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30).ToString())await Task.Delay(1000);
    await p.FillAsync("#proof",Otp("demoAdminA"));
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
      const res=await fetch('/api/v1/admin/'+path,{headers,method:body?'POST':'GET',body:body?JSON.stringify(body):undefined});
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
     Sql($"insert into admin_factors(player_id,salt) select id,uuid_send(gen_random_uuid())||uuid_send(gen_random_uuid()) from players where username='{name}'");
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
