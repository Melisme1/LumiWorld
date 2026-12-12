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
ctx.SetDefaultTimeout(20000);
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
 !Sql("select current_database()").StartsWith("a01_") || !Sql("show data_directory").Replace('\\','/').EndsWith("StageS1/pg"))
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
await p.WaitForURLAsync(web+"/**");
Check(Sql("select count(*) from auth_sessions where channel='admin' and player_id=(select id from players where username='demoAdminA') and revoked_at is null and source_id in (select id from auth_sessions where revoked_at is not null)")=="0","Revoking source web session ends admin");
}catch{Console.WriteLine("At "+new Uri(p.Url).AbsolutePath);Console.WriteLine((await p.InnerTextAsync("body")).Take(240).ToArray());throw;}
