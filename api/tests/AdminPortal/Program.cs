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
ctx.SetDefaultTimeout(8000);
var p=await ctx.NewPageAsync();
var password=Environment.GetEnvironmentVariable("TEST_PASSWORD");
var evidence=Environment.GetEnvironmentVariable("EVIDENCE");
p.PageError+=(_,error)=>Console.WriteLine("Page error: "+error);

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
 Check(t.Url.StartsWith(web) && (await t.InnerTextAsync("#userNameLabel")).Contains(name),"Shared login "+name);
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
async Task Shot(IPage t,string name){
 await t.WaitForLoadStateAsync(LoadState.NetworkIdle);
 await t.ScreenshotAsync(new(){Path=evidence+"/"+name+".png"});
}
if (preview || checking)
{
    Console.WriteLine("Local test - demoAdminA. Click Vao trang quan tri. The test runner will fill the six-digit test code.");
    await Login(p,"demoAdminA");
    if(checking) await Enter(p);
    while(!p.IsClosed)
    {
        try
        {
            if(p.Url==admin+"/admin/" && await p.IsVisibleAsync("#otp") &&
                string.IsNullOrWhiteSpace(await p.InputValueAsync("#otp")))
            {
                await p.FillAsync("#otp",Otp("demoAdminA"));
                if(checking)
                {
                    await p.ClickAsync("#login-button");
                    await p.WaitForSelectorAsync("#app:not([hidden])");
                    await p.ClickAsync("#logout");
                    await p.WaitForSelectorAsync("#accountContent:not([hidden])");
                    await p.ClickAsync("#logoutBtn");
                    await p.WaitForSelectorAsync("#guestActions:not([hidden])");
                    Console.WriteLine("Preview verified");
                    return;
                }
            }
            await Task.Delay(600);
        }
        catch(PlaywrightException) when(!checking && (p.IsClosed || p.Url!=admin+"/admin/")) { }
    }
    return;
}
string attempt=null;
p.Request+=(_,req)=>{if(req.Url.EndsWith("/admin/exchange"))attempt=req.PostData;};

await p.GotoAsync(admin+"/admin/");
await p.WaitForSelectorAsync("#authUsername");
Check(p.Url.StartsWith(web+"/dang-nhap/"),"No admin password page");
await p.FillAsync("#authUsername","demoNew");
await p.FillAsync("#authPassword","invalid-qa-only");
var wrong=await p.RunAndWaitForResponseAsync(()=>p.ClickAsync("#authSubmitBtn"),r=>r.Url.EndsWith("/auth/web/login"));
Check(wrong.Status==401,"Incorrect password rejected");
await Login(p,"demoNew","https://example.invalid/");
Check(new Uri(p.Url).AbsolutePath=="/"&& !await p.IsVisibleAsync("[data-admin-entry]"),"Player safe return, no admin");
await p.GotoAsync(admin+"/admin/");
await p.WaitForSelectorAsync("#adminNotice:not([hidden])");
Check(p.Url.StartsWith(web+"/tai-khoan/"),"Player returns without redirect loop");
await p.ClickAsync("#logoutBtn");
await p.WaitForSelectorAsync("#guestActions:not([hidden])");
await Login(p,"demoAdminA");
await Shot(p,"account-admin");
Check(await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"Desktop account fits");
await p.SetViewportSizeAsync(1280,900);
Check(await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"1280 account fits");
await p.SetViewportSizeAsync(390,844);
await p.ClickAsync("#navToggle");
await p.WaitForSelectorAsync(".admin-mobile");
await Shot(p,"account-mobile");
Check(await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"390 account fits");
await p.SetViewportSizeAsync(768,920);
Check(await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"768 account fits");
await p.SetViewportSizeAsync(1440,920);
await Enter(p);
await Shot(p,"mfa");
await p.FillAsync("#otp","abcdef");
await p.ClickAsync("#login-button");await p.WaitForSelectorAsync("#login-error:not(:empty)");
Check(await p.IsVisibleAsync("#otp"),"Incorrect OTP refused");
await Verify(p,Otp("demoAdminA"),"demoAdminA");
await p.WaitForFunctionAsync("()=>document.querySelector('#total a b')?.textContent==='25'");await Shot(p,"overview");

Check((await ctx.CookiesAsync()).Any(c=>c.Domain=="127.0.0.1" && c.HttpOnly && c.Secure && c.SameSite==SameSiteAttribute.Strict),"Host-specific HttpOnly Secure Strict cookie");
Check(!await p.EvaluateAsync<bool>("()=>JSON.stringify(sessionStorage).includes('eyJ')"),"No JWT stored by JS");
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
string NewRecovery(string who){
 var plain=Guid.NewGuid().ToString("N");
 var digest=Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(plain)));
 Sql($"insert into admin_recovery(player_id,digest) select id,decode('{digest}','hex') from players where username='{who}'");
 return plain;
}

// Reproduce only controlled test grants, never print request bodies or credentials.
async Task<int> SendGrant(IPage page,object body) =>
 await page.EvaluateAsync<int>("""
 async body => (await fetch("/api/v1/admin/exchange",{method:"POST",headers:{"Content-Type":"application/json","X-Lumi-Web":"1"},body})).status
 """,body.ToString());
Check(attempt!=null,"Transfer issued in test tab");
var grantData=JsonNode.Parse(attempt);
grantData["proof"]="";
Check(await SendGrant(p,grantData)==409,"Single use transfer");
Check(await p.EvaluateAsync<int>("()=>fetch('/api/v1/gems/me').then(r=>r.status)")==404,"No gameplay on admin origin");
var tester=await ctx.NewPageAsync();
await tester.SetViewportSizeAsync(390,844);
await Login(tester,"demoNew");
await tester.ReloadAsync();await tester.WaitForSelectorAsync("#userChip:not([hidden])");
Check(await tester.Locator("[data-admin-entry]:not([hidden])").CountAsync()==0,"Player on mobile after refresh");
Check(await tester.EvaluateAsync<int>("()=>fetch('/api/v1/admin/me').then(r=>r.status)")==404,"Admin API closed on player host");
async Task<int> Authorize(IPage page,string callback) =>await page.EvaluateAsync<int>("""
 async callback=>{ const api=await import('/assets/js/api.js?v=12');
 try{await api.api("/api/v1/auth/admin-transfer",{method:"POST",body:{state:"a".repeat(43),challenge:"b".repeat(43),callback}});return 200;}catch(e){return e.status;}}
 """,callback);
Check(await Authorize(tester,admin+"/admin/")==403,"Player cannot obtain grant");
await tester.ClickAsync("#logoutBtn");
await tester.WaitForSelectorAsync("#guestActions:not([hidden])");
await Login(tester,"demoAdminB");
await tester.ReloadAsync();
await tester.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(await Authorize(tester,admin+"/admin/?redirect=other")==403,"Unregistered callback refused");
Check(await Authorize(tester,admin+"/admin/")==200,"Only registered callback accepted");
var pendingSid=await tester.EvaluateAsync<string>("async()=>(await (await fetch('/api/v1/auth/web/session',{headers:{'X-Lumi-Web':'1','X-Lumi-Tab':'web'}})).json()).sessionId");
await tester.ClickAsync("#logoutBtn");
await tester.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(Sql($"select count(*) from admin_transfers where source_id='{pendingSid}' and consumed_at is not null")=="1","Web signout cancels pending grant");
await tester.CloseAsync();
string expiryAttempt=null;
var extra=await ctx.NewPageAsync();
extra.Request+=(_,req)=>{ if(req.Url.EndsWith("/admin/exchange")) expiryAttempt=req.PostData; };
await Login(extra,"demoAdminB");
var extraSid=await extra.EvaluateAsync<string>("async()=>(await (await fetch('/api/v1/auth/web/session',{headers:{'X-Lumi-Web':'1','X-Lumi-Tab':'web'}})).json()).sessionId");
await Enter(extra);
var altered=JsonNode.Parse(expiryAttempt);
altered["verifier"]=new string('a',43);
Check(await SendGrant(extra,altered)==409,"Invalid PKCE verifier rejected");
altered=JsonNode.Parse(expiryAttempt);
altered["state"]=new string('b',43);
Check(await SendGrant(extra,altered)==409,"Invalid state rejected");
Sql($"update admin_transfers set expires_at=clock_timestamp()-interval '1 second' where source_id='{extraSid}'");
Check(await SendGrant(extra,JsonNode.Parse(expiryAttempt))==409,"Expired code rejected");
await extra.ClickAsync("#cancel");
await extra.WaitForSelectorAsync("#accountContent:not([hidden])");
await extra.ClickAsync("#logoutBtn");
await extra.WaitForSelectorAsync("#guestActions:not([hidden])");
await extra.CloseAsync();
Check(await Call(p,"logout",new{},false)==403,"Missing CSRF refused");
Check(await Call(p,"login",new{})==404 && await Call(p,"web/login",new{})==404,"Legacy login disabled");
var self=await Target(p,"demoAdminA");
var other=await Target(p,"demoAdminB");
var locked=await Target(p,"demoLocked");
Check(await Role(p,self)==400 && await Call(p,"players/"+self["playerId"]+"/suspend",new {reason="QA",version=(string)self["version"]})==400,"No self demotion or suspension");
Check(await Call(p,"players/"+other["playerId"]+"/suspend",new {reason="QA",version=(string)other["version"]})==409 && await Role(p,locked,"admin")==409,"No admin suspension or locked promotion");
var sid=await p.EvaluateAsync<string>("()=>JSON.parse(sessionStorage.getItem('lumi.admin.context')).sessionId");
await p.ClickAsync("#back");
await p.WaitForSelectorAsync("#accountContent:not([hidden])");
await p.ClickAsync(".admin-desktop");
await p.WaitForSelectorAsync("#app:not([hidden])");
Check(await p.EvaluateAsync<string>("()=>JSON.parse(sessionStorage.getItem('lumi.admin.context')).sessionId")==sid,"Return without password or OTP on same web session");
await p.ClickAsync("#logout");
await p.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(Sql($"select count(*) from auth_sessions a join auth_sessions w on a.source_id=w.id where a.id='{sid}' and a.revoked_at is not null and w.revoked_at is null")=="1","Exit admin preserves web session");
await Enter(p);
await p.ClickAsync("#cancel");
await p.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(await p.IsVisibleAsync(".admin-desktop"),"Cancel MFA keeps web login");
await Enter(p);
var recovery=NewRecovery("demoAdminA");
await Verify(p,recovery,"demoAdminA");
var t2=await ctx.NewPageAsync();
await Login(t2,"demoAdminB");
await Enter(t2);
await Verify(t2,Otp("demoAdminB"),"demoAdminB");
Check(await Call(p,"me")==200 && await Call(t2,"me")==200 && await p.IsVisibleAsync("#app"),"Two admins in separate tabs");
Sql("update auth_sessions set verified_at=clock_timestamp()-interval '6 minutes' where player_id=(select id from players where username='demoAdminA') and channel='admin' and source_id is not null and revoked_at is null");
Check(await Role(p,other)==403,"Sensitive changes require recent MFA");
Check(await Call(p,"verify",new {proof=recovery})==403,"One-use recovery code");
Check(await Call(p,"verify",new {proof=NewRecovery("demoAdminA")})==204,"Fresh proof accepted");
var player=await Target(p,"demoNew");
var suspend=new {version=(string)player["version"],reason="QA"};
string path="players/"+player["playerId"]+"/suspend";
// Simulate an audit sink failure on the disposable QA database only.
Sql("""
create or replace function a01_reject_test() returns trigger language plpgsql as $q$
begin
 if new.action='admin.suspend' and new.details->>'reason'='A01_AUDIT_TEST' then raise exception 'Simulated QA audit error';end if;
 return new;
end $q$;
create or replace trigger a01_audit_test before insert on action_log for each row execute function a01_reject_test()
""");
try {
 Check(await Call(p,path,new {version=(string)player["version"],reason="A01_AUDIT_TEST"})==500 &&
  Sql("select count(*) from players where username='demoNew' and not is_suspended")=="1","Audit error rolls back change");
} finally { Sql("drop trigger a01_audit_test on action_log; drop function a01_reject_test()"); }
var race=await Task.WhenAll(Call(p,path,suspend),Call(t2,path,suspend));
Check(race.Order().SequenceEqual(new[]{200,409}),"Repeated change 200/409");
player=await Target(p,"demoNew");
Check(await Call(p,"players/"+player["playerId"]+"/unsuspend",new {version=(string)player["version"],reason="QA"})==200,"Undo QA suspension");
var promoted=await Target(p,"demoNew");
Check(await Role(p,promoted,"admin")==200 && await Role(p,await Target(p,"demoNew"))==200,"Promote and demote QA player");
var duel=await Task.WhenAll(Role(p,await Target(p,"demoAdminB")),Role(t2,await Target(t2,"demoAdminA")));
Check(duel.Count(x=>x==200)==1 && duel.Any(x=>x==401||x==403) && Sql("select count(*) from players where username in ('demoAdminA','demoAdminB') and role='admin' and not is_suspended")=="1","Concurrent demotions keep one active admin in pair");
var winner=duel[0]==200?p:t2;
var loser=duel[0]==200?t2:p;
Check(await Call(loser,"me")==401,"Demoted admin loses access immediately");
var winnerId=await winner.EvaluateAsync<string>("()=>JSON.parse(sessionStorage.getItem('lumi.admin.context')).sessionId");
await winner.ClickAsync("#back");
await winner.WaitForSelectorAsync("#accountContent:not([hidden])");
await winner.ClickAsync("#logoutBtn");
await winner.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(Sql($"select count(*) from auth_sessions where id='{winnerId}' and revoked_at is not null")=="1","Web logout closes linked admin");
await Login(winner,"demoNew");
await winner.GotoAsync(admin+"/admin/");
await winner.WaitForSelectorAsync("#adminNotice:not([hidden])");
Check(winner.Url.StartsWith(web)&& !await winner.IsVisibleAsync("[data-admin-entry]"),"Account switch cannot resume prior admin");

var survived=duel[0]==200?"demoAdminA":"demoAdminB";
var endTab=await ctx.NewPageAsync();
await Login(endTab,survived);
await Enter(endTab);
await Verify(endTab,NewRecovery(survived),survived);
var expires=await endTab.EvaluateAsync<string>("()=>JSON.parse(sessionStorage.getItem('lumi.admin.context')).sessionId");
Sql($"update auth_sessions set expires_at=clock_timestamp()-interval '1 second' where id='{expires}'");
Check(await Call(endTab,"me")==401,"Expired admin session");
await endTab.ReloadAsync();
await endTab.WaitForSelectorAsync("#accountContent:not([hidden])");
Check(await endTab.IsVisibleAsync(".admin-desktop"),"Expired admin preserves original web tab");
await Enter(endTab);
for(int i=0;i<6;i++){
 await endTab.FillAsync("#otp","xxxxxx");
 var denied=await endTab.RunAndWaitForResponseAsync(()=>endTab.ClickAsync("#login-button"),r=>r.Url.EndsWith("/admin/exchange"));
 if(denied.Status==429){Check(i>0,"Per-account OTP limit enforced");break;}
 if(i==5 || denied.Status!=403) throw new Exception("OTP limit");
}
await endTab.ClickAsync("#cancel");await endTab.WaitForSelectorAsync("#accountContent:not([hidden])");
await endTab.ClickAsync("#logoutBtn");
await endTab.WaitForSelectorAsync("#guestActions:not([hidden])");
Check(Sql("select count(*) from auth_sessions where channel='admin' and revoked_at is null and expires_at>now()")=="0","No leftover active admin sessions");
Console.WriteLine("DONE");
