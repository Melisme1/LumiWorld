using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

const string origin = "http://localhost:18085";
const string api = "/api/v1/";
using var http = new HttpClient(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false, UseCookies=false }) {BaseAddress=new Uri(origin)};
void Check(bool pass,string msg) { if(!pass) throw new Exception(msg); }
void Pass(string msg) => Console.WriteLine("PASS "+msg);
Check((await http.GetStringAsync("/session-lab.txt")).Trim()=="local-s3","Wrong QA site");
Check((await http.GetStringAsync("http://127.0.0.1:18084/health")).Contains("stage-s3-18084"),"Wrong QA API");
var seed=Guid.NewGuid().ToString("N")[..11];
string A="qaA"+seed, B="qaB"+seed, password="Q!9"+Guid.NewGuid().ToString("N");
async Task<JsonNode> Call(string path, object data=null, string token=null, int expected=0, bool demo=false) {
    using var req = new HttpRequestMessage(data==null?HttpMethod.Get:HttpMethod.Post,(demo?"http://127.0.0.1:18084":origin)+api+path);
    if(data!=null) req.Content=JsonContent.Create(data);
    if(token!=null) req.Headers.Authorization=new("Bearer",token);
    if(path=="payments/orders") req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
    using var res=await http.SendAsync(req);
    Check(expected==0?res.IsSuccessStatusCode:(int)res.StatusCode==expected,path+" got "+res.StatusCode);
    return JsonNode.Parse(await res.Content.ReadAsStringAsync());
}
async Task<string> Register(string username) => (string)(await Call("auth/register",new {username,password,confirmPassword=password,birthYear=1999,acceptTerms=true}))["accessToken"];
async Task<string> Login(string channel,string deviceLabel) => (string)(await Call("auth/"+channel+"/login",new {username=A,password,deviceLabel}))["accessToken"];
var ta=await Register(A);
var tb=await Register(B);
var pack=new {packageId="gems_55",provider="vnpay"};
var order=await Call("payments/orders",pack,ta);
string ca=(string)order["orderCode"], cb=(string)(await Call("payments/orders",pack,tb))["orderCode"];
var game1=(string)(await Call("auth/game/start",new{},await Login("game","QA PC1")))["accessToken"];
var other=await Login("game","QA PC2");
var challenge=await Call("auth/game/start",new{},other,409);
var game=(string)(await Call("auth/game/confirm",new {challengeId=(string)challenge["challengeId"]},other))["accessToken"];
var launcher=await Login("launcher","QA Launcher");
var fields=new SortedDictionary<string,string>(StringComparer.Ordinal){
    ["vnp_Amount"]=((int)order["amountVnd"]*100).ToString(),["vnp_BankCode"]="NCB",["vnp_BankTranNo"]="VNP"+Random.Shared.Next(100000,999999),
    ["vnp_CardType"]="ATM",["vnp_OrderInfo"]="Nap Gem LumiWorld don "+ca,["vnp_PayDate"]=DateTime.UtcNow.AddHours(7).ToString("yyyyMMddHHmmss"),
    ["vnp_ResponseCode"]="00",["vnp_TmnCode"]="TESTTMN1",["vnp_TransactionNo"]=Random.Shared.Next(10000000,99999999).ToString(),
    ["vnp_TransactionStatus"]="00",["vnp_TxnRef"]=ca};
var query=string.Join("&",fields.Select(x=>x.Key+"="+WebUtility.UrlEncode(x.Value)));
query+="&vnp_SecureHash="+Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes("TESTSECRETTESTSECRETTESTSECRET12"),Encoding.UTF8.GetBytes(query)));
foreach(var code in new[]{"00","02"}) {
    var ipn=JsonNode.Parse(await http.GetStringAsync("/payments/vnpay/ipn?"+query));
    Check((string)ipn["RspCode"]==code,"IPN response "+(string)ipn["RspCode"]);
}
Pass("QA transfer + signed local IPN replay");
using var pw=await Playwright.CreateAsync();
await using var browser=await pw.Chromium.LaunchAsync(new(){Channel="msedge", Headless=true,Args=new[]{"--host-resolver-rules=MAP localhost 127.0.0.1","--no-proxy-server"}});
int errors=0;
// The player website keeps one session per browser (shared by its tabs), so each player is its own browser context.
async Task<IBrowserContext> NewBrowser() {
    var c=await browser.NewContextAsync(new(){ViewportSize=new(){Width=1366,Height=900}});
    c.SetDefaultTimeout(6500);
    await c.RouteAsync("**/*",r=>r.Request.Url.StartsWith(origin+"/")?r.ContinueAsync():r.AbortAsync());
    c.Page+=(_,page)=>{page.PageError+=(_,msg)=>{Interlocked.Increment(ref errors);Console.WriteLine("JS error "+msg.Split('\n')[0].Split('?')[0]);};
    page.Response+=(_,r)=>{if(r.Status>=400)Console.WriteLine(r.Status+" "+new Uri(r.Url).AbsolutePath);};};
    return c;
}
var ctx=await NewBrowser();
var ctxB=await NewBrowser();
const string bootstrap="async()=>JSON.stringify(await (await fetch('/api/v1/auth/web/session',{headers:{'X-Lumi-Web':'1','X-Lumi-Tab':'web'}})).json())";
async Task SignIn(IPage p,string username,string root=origin) {
    await p.GotoAsync(root+"/dang-nhap/?next=/tai-khoan/");
    await p.FillAsync("#authUsername",username);
    await p.FillAsync("#authPassword",password);
    var r=await p.RunAndWaitForResponseAsync(()=>p.ClickAsync("#authSubmitBtn"), resp=>resp.Url.EndsWith("/auth/web/login"));
    Check(r.Ok && !(await r.TextAsync()).Contains("accessToken"),"Web login credentials");
    await Expect(p.Locator("#profileUsername")).ToHaveTextAsync(username);
    await Expect(p.Locator(".device-badge")).ToHaveCountAsync(1);
}
async Task CheckAccount(IPage p,string user,string balance,string own,string hidden,bool top=false) {
    await Expect(p.Locator(top?"#who":"#profileUsername")).ToContainTextAsync(user);
    await Expect(p.Locator(top?"#balance":"#gemBalance")).ToContainTextAsync(balance);
    await Expect(p.Locator("#orders")).ToContainTextAsync(own);
    await Expect(p.Locator("#orders")).Not.ToContainTextAsync(hidden);
}
var a=await ctx.NewPageAsync();var b=await ctxB.NewPageAsync();
await Task.WhenAll(SignIn(a,A),SignIn(b,B));
await CheckAccount(a,A,"55",ca,cb);
await CheckAccount(b,B,"0",cb,ca);
foreach(var c in new[]{ctx,ctxB}) {
    var cookies=(await c.CookiesAsync()).Where(x=>x.Name.StartsWith("__Host-Lumi-")).ToArray();
    Check(cookies.Length==1 && cookies[0].Name=="__Host-Lumi-Web" && cookies[0].Secure && cookies[0].HttpOnly && cookies[0].Domain=="localhost" && cookies[0].SameSite==SameSiteAttribute.Lax,"cookies");
}
foreach(var p in new[]{a,b}) Check(await p.EvaluateAsync<bool>("()=>!document.cookie.includes('Lumi-') && !JSON.stringify([localStorage,sessionStorage]).includes('eyJ') && !sessionStorage['lumi.web.context']"),"storage");
Pass("two concurrent Edge browsers + separate wallets, orders & one HttpOnly cookie each");
var contextA=await a.EvaluateAsync<string>(bootstrap);
var contextB=await b.EvaluateAsync<string>(bootstrap);
Check(contextA!=contextB && (string)JsonNode.Parse(contextA)["tab"]=="web","shared session");
var status=await a.EvaluateAsync<int>("""
async raw=>{
 const a=await (await fetch('/api/v1/auth/web/session',{headers:{'X-Lumi-Web':'1','X-Lumi-Tab':'web'}})).json(),b=JSON.parse(raw);
 return (await fetch('/api/v1/auth/me',{headers:{'X-Lumi-Web':'1','X-Lumi-Tab':a.tab,'X-Lumi-Session':b.sessionId,'X-Lumi-Player':b.playerId}})).status;
}
""",contextB);
Check(status==401,"mixed context");
using(var req=new HttpRequestMessage(HttpMethod.Get,api+"auth/me")) {
    var data=JsonNode.Parse(contextA);
    req.Headers.Add("X-Lumi-Web","1");
    foreach(var key in new[]{"Tab","Session","Player"})req.Headers.Add("X-Lumi-"+key,(string)data[key=="Tab"?"tab":key.ToLowerInvariant()+"Id"]);
    using var res=await http.SendAsync(req);
    Check((int)res.StatusCode==401,"selector alone");
}
await a.ReloadAsync();
await CheckAccount(a,A,"55",ca,cb);
await b.ReloadAsync();
await CheckAccount(b,B,"0",cb,ca);
Pass("mixed headers and missing cookie denied; both original sessions survive refresh");
var tab2=await ctx.RunAndWaitForPageAsync(()=>a.EvaluateAsync("()=>{window.open('/tai-khoan/','_blank')}"));
await CheckAccount(tab2,A,"55",ca,cb);
Check(await tab2.EvaluateAsync<string>(bootstrap)==contextA,"second tab shares the session");
await tab2.CloseAsync();
// A second browser of player A (its own web session) for the remote-logout checks below
var dup=await (await NewBrowser()).NewPageAsync();
await dup.GotoAsync(origin+"/tai-khoan/");
await Expect(dup.Locator("#authUsername")).ToBeVisibleAsync();
await a.GotoAsync(origin+"/topup/");
await CheckAccount(a,A,"55",ca,cb,true);
await a.GoBackAsync();
await CheckAccount(a,A,"55",ca,cb);
await b.GotoAsync(origin+"/topup/");
await CheckAccount(b,B,"0",cb,ca,true);
Pass("new tab shares the session, same-tab topup + Back");
var callback=origin+"/payments/vnpay/return?"+query;
await b.GotoAsync(callback);
await Expect(b.Locator("h1")).ToHaveTextAsync("Thanh toán thành công");
await Expect(b.Locator("#order-details")).ToBeHiddenAsync();
await Expect(b.Locator("body")).Not.ToContainTextAsync("đăng nhập");
await Expect(b.Locator("body")).Not.ToContainTextAsync(ca);
await a.GotoAsync(callback);
await Expect(a.Locator("#order-details")).ToContainTextAsync(ca);
await Expect(a.Locator("h1")).ToContainTextAsync("Thanh toán thành công");
await a.GotoAsync(callback+"0");
await Expect(a.Locator("h1")).ToContainTextAsync("Không thể xác minh");
await a.GotoAsync(origin+"/tai-khoan/");
await CheckAccount(a,A,"55",ca,cb);
await b.GotoAsync(origin+"/tai-khoan/");
await CheckAccount(b,B,"0",cb,ca);
Pass("signed outcome visible, private details visible to owner only + tampered signature rejected + no double credit");
await SignIn(dup,A);
await a.ClickAsync("#deviceRefresh");
var rows=a.Locator("#deviceRows li");
var pc=rows.Filter(new(){HasText="QA PC2"});
await Expect(pc).ToContainTextAsync("Đang chơi");
await Expect(rows.Filter(new(){HasText="QA Launcher"})).ToHaveCountAsync(1);
await Expect(a.Locator(".device-badge")).ToHaveCountAsync(1);
await a.SetViewportSizeAsync(390,844);
await a.Locator("#deviceRows").ScrollIntoViewIfNeededAsync();
await a.ScreenshotAsync(new(){Path="../devices.png"});
Check(await a.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"),"mobile overflow");
await pc.Locator("button").ClickAsync();
await Expect(a.Locator("#deviceDialog")).ToBeVisibleAsync();
await a.ClickAsync("#deviceCancel");
await Call("auth/game/heartbeat",new{},game);
await pc.Locator("button").ClickAsync();
async Task Confirm(IPage p,string proof) {
    await p.FillAsync("#devicePassword",proof);
    await p.ClickAsync("#deviceConfirm");
}
await Confirm(a,"not-the-password");
await Expect(a.Locator("#deviceError")).ToContainTextAsync("Mật khẩu");
await Call("auth/game/heartbeat",new{},game);
await Confirm(a,password);
await Expect(pc).ToHaveCountAsync(0);
await Call("auth/game/heartbeat",new{},game,401);
await Call("auth/me",null,launcher);
await CheckAccount(dup,A,"55",ca,cb);
Pass("device list + mobile + cancel + wrong password + remote logout of game alone");
await a.SetViewportSizeAsync(1366,900);
var secondary=rows.Filter(new(){HasText="Edge",HasNot=a.Locator(".device-badge")});
await Expect(secondary).ToHaveCountAsync(1);
string shortLabel="#"+((string)JsonNode.Parse(await dup.EvaluateAsync<string>(bootstrap))["sessionId"])[..6].ToUpperInvariant();
await Expect(secondary).ToContainTextAsync(shortLabel);
await secondary.Locator("button").ClickAsync();
await Expect(a.Locator("#deviceTarget")).ToContainTextAsync(shortLabel);
await Confirm(a,password);
// dup is another browser: it learns of the remote logout at its next check (focus here)
await dup.EvaluateAsync("()=>window.dispatchEvent(new Event('focus'))");
await Expect(dup.Locator("#authUsername")).ToBeVisibleAsync();
await Expect(secondary).ToHaveCountAsync(0);
await b.ReloadAsync();
await CheckAccount(b,B,"0",cb,ca);
Pass("remote logout of selected web session; other account unchanged");
await dup.GotoAsync(origin+"/topup/");
async Task TopLogin(string username) {
    await dup.FillAsync("#login-user",username);
    await dup.FillAsync("#login-pass",password);
    await dup.ClickAsync("#login-button");
}
await TopLogin(A);
await CheckAccount(dup,A,"55",ca,cb,true);
// Hold a real wallet response and a simulated expired session until another user is signed in.
await dup.EvaluateAsync("""
()=>{
 const orig=window.fetch, held=[];
 window.releaseResponses=()=>{window.fetch=orig;held.forEach(release=>release())};
 window.fetch=async (...args)=>{
   const res=await orig(...args);
   if(!['/api/v1/payments/orders','/api/v1/gems/me'].includes(args[0]) || held.length>=2) return res;
   await new Promise(resolve=>held.push(resolve));
   return args[0].endsWith('orders')?new Response('{"code":"TOKEN_REVOKED"}',{status:401}):res;
 };
 window.held=held;
 document.dispatchEvent(new Event('visibilitychange'));
}
""");
await dup.WaitForFunctionAsync("()=>window.held.length===2");
await dup.ClickAsync("#logout");
await Expect(dup.Locator("#login-user")).ToBeVisibleAsync();
await Expect(dup.Locator("#orders")).ToBeEmptyAsync();
await Expect(dup.Locator("#login-user")).ToHaveValueAsync("");
await TopLogin(B);
await CheckAccount(dup,B,"0",cb,ca,true);
await dup.EvaluateAsync("()=>window.releaseResponses()");
await dup.EvaluateAsync("()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))");
await CheckAccount(dup,B,"0",cb,ca,true);
await dup.ReloadAsync();
await CheckAccount(dup,B,"0",cb,ca,true);
Pass("same-page A -> B, delayed wallet and expired order responses fenced");
await dup.Locator("#packages button").First.ClickAsync();
var buy=dup.Locator("#providers button:enabled").First;
await dup.RouteAsync(origin+"/mock-checkout**",r=>r.FulfillAsync(new(){ContentType="text/html",Body="<p>QA checkout</p>"}));
var orderRes=await dup.RunAndWaitForResponseAsync(()=>buy.ClickAsync(),res=>res.Request.Method=="POST" && res.Url.EndsWith("/payments/orders"));
Check(orderRes.Ok,"UI order");
var extra=(string)JsonNode.Parse(await orderRes.TextAsync())["orderCode"];
await dup.WaitForURLAsync(origin+"/mock-checkout**");
await b.ReloadAsync();
await Expect(b.Locator("#orders")).ToContainTextAsync(extra);
await a.ReloadAsync();
await CheckAccount(a,A,"55",ca,cb);
await Expect(a.Locator("#orders")).Not.ToContainTextAsync(extra);
Pass("topup UI order and checkout using local mock only");
await dup.GotoAsync(origin+"/tai-khoan/");
await CheckAccount(dup,B,"0",cb,ca);
await dup.GotoAsync(origin+"/tai-khoan/?qa=logout");
await CheckAccount(dup,B,"0",cb,ca);
await dup.ClickAsync("#accountLogout");
await Expect(dup.Locator("#devicePassword")).Not.ToBeVisibleAsync();
await dup.ClickAsync("#deviceConfirm");
await dup.WaitForURLAsync(origin+"/");
await dup.GoBackAsync();
await Expect(dup.Locator("#authUsername")).ToBeVisibleAsync();
await b.ReloadAsync();
await CheckAccount(b,B,"0",cb,ca);
Pass("logout this tab + Back cannot restore user");
var launcherRow=rows.Filter(new(){HasText="QA Launcher"});
await launcherRow.Locator("button").ClickAsync();
await Confirm(a,password);
await Expect(launcherRow).ToHaveCountAsync(0);
await Call("auth/me",null,launcher,401);
Pass("targeted launcher sign-out");
await SignIn(dup,A);
await a.ClickAsync("#deviceRefresh");
await Expect(secondary).ToHaveCountAsync(1);
await a.ClickAsync("#deviceAll");
await Confirm(a,"invalid");
await Expect(a.Locator("#deviceError")).ToContainTextAsync("Mật khẩu");
await Call("auth/me",null,ta);
await Confirm(a,password);
await a.WaitForURLAsync(origin+"/");
await Expect(dup.Locator("#authUsername")).ToBeVisibleAsync();
await Call("auth/me",null,ta,401);
await b.ReloadAsync();
await CheckAccount(b,B,"0",cb,ca);
await Call("auth/me",null,tb);
Pass("logout-all A + B unaffected");
var C="qaC"+seed;
await dup.GotoAsync(origin+"/dang-nhap/?tab=dang-ky&next=/tai-khoan/");
await dup.FillAsync("#authUsername",C);
await dup.FillAsync("#authPassword",password);
await dup.FillAsync("#authConfirm",password);
await dup.SelectOptionAsync("#authBirthYear","1999");
await dup.CheckAsync("#authTerms");
var webReg=await dup.RunAndWaitForResponseAsync(()=>dup.ClickAsync("#authSubmitBtn"),resp=>resp.Url.EndsWith("/auth/web/register"));
Check(webReg.Ok && !(await webReg.TextAsync()).Contains("accessToken"),"web register");
await Expect(dup.Locator("#profileUsername")).ToHaveTextAsync(C);
var idC=(string)JsonNode.Parse(await dup.EvaluateAsync<string>(bootstrap))["sessionId"];
await Call("auth/sessions/"+idC+"/revoke",new {password},tb,404);
await dup.RouteAsync("**/auth/logout-current",r=>r.AbortAsync());
await dup.ClickAsync("#accountLogout");
await dup.ClickAsync("#deviceConfirm");
await Expect(dup.Locator("#deviceError")).ToContainTextAsync("Không kết nối");
await dup.ClickAsync("#deviceCancel");
await dup.UnrouteAsync("**/auth/logout-current");
await dup.ReloadAsync();
await Expect(dup.Locator("#profileUsername")).ToHaveTextAsync(C);
Pass("registration, cross-account revoke rejected, offline logout stays signed in");
await using var remote=await browser.NewContextAsync();
remote.SetDefaultTimeout(8000);
const string demoOrigin="http://localhost:18084";
string portal=Path.GetFullPath("../portal/public/");
await remote.RouteAsync("**/*",r=>{
    if(!r.Request.Url.StartsWith(demoOrigin+"/"))return r.AbortAsync();
    var path=new Uri(r.Request.Url).AbsolutePath;
    if(path.StartsWith(api) || path=="/health") return r.ContinueAsync();
    if(path.EndsWith("/"))path+="index.html";
    string file=Path.GetFullPath(Path.Combine(portal,path[1..]));
    if(!file.StartsWith(portal) || !File.Exists(file))return r.AbortAsync();
    return r.FulfillAsync(new(){Path=file});
});
var otherBrowser=await remote.NewPageAsync();
await SignIn(otherBrowser,C,demoOrigin);
await dup.ClickAsync("#deviceRefresh");
var remoteRow=dup.Locator("#deviceRows li").Filter(new(){HasText="Edge",HasNot=dup.Locator(".device-badge")});
await Expect(remoteRow).ToHaveCountAsync(1);
await remoteRow.Locator("button").ClickAsync();
await Confirm(dup,password);
await Expect(remoteRow).ToHaveCountAsync(0);
await Expect(otherBrowser.Locator("#authUsername")).ToBeVisibleAsync(new(){Timeout=23000});
await dup.ReloadAsync();
await Expect(dup.Locator("#profileUsername")).ToHaveTextAsync(C);
Pass("isolated browser profile against second API: remote revocation detected without BroadcastChannel");
Check(errors==0,"JS errors "+errors);
Pass("no uncaught JS errors");
