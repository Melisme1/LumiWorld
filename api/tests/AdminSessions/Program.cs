using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;
using Npgsql;

const string root="http://localhost:18085";
const string host="http://127.0.0.1:18084";
void Check(bool result,string label){if(!result)throw new Exception(label);}
void Pass(string label)=>Console.WriteLine("PASS "+label);
using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false}){BaseAddress=new Uri(root+"/api/v1/")};
Check((await http.GetStringAsync(root+"/session-lab.txt")).Trim()=="local-s4" && (await http.GetStringAsync(host+"/health")).Contains("stage-s4-18084"),"QA server");
var database=File.ReadAllText("../qa-db.txt").Trim();
Check(System.Text.RegularExpressions.Regex.IsMatch(database,"^s4_[0-9a-f]{32}$"),"QA database");
await using var conn=new NpgsqlConnection(new NpgsqlConnectionStringBuilder{Host="127.0.0.1",Port=55484,Username="lumi_qa",Database=database,Password=Environment.GetEnvironmentVariable("PGPASSWORD"),Pooling=false}.ConnectionString);
await conn.OpenAsync();
async Task<object> Sql(string sql,params object[] args){
    await using var c=new NpgsqlCommand(sql,conn);
    foreach(var arg in args)c.Parameters.AddWithValue(arg);
    return await c.ExecuteScalarAsync();
}
Check(((string)await Sql("show data_directory")).Replace('\\','/')=="D:/LumiDeploy/StageS1/pg","QA cluster");
string run=Guid.NewGuid().ToString("N")[..9];
string A="s4a"+run,B="s4b"+run,P="s4p"+run,Q="s4q"+run;
string password=Guid.NewGuid().ToString("N")+"!Q4";
string reason="Support "+run;
async Task<(int status,JsonNode json)> Send(string path,string token=null,object data=null){
    using var req=new HttpRequestMessage(data==null?HttpMethod.Get:path=="admin/config"?HttpMethod.Put:HttpMethod.Post,path);
    if(token!=null)req.Headers.Authorization=new("Bearer",token);
    if(data!=null)req.Content=JsonContent.Create(data);
    using var res=await http.SendAsync(req);
    var raw=await res.Content.ReadAsStringAsync();
    return ((int)res.StatusCode,raw.StartsWith("{")?JsonNode.Parse(raw):new JsonObject());
}
async Task<JsonNode> Call(string path,string token=null,object data=null,int status=200){
    var res=await Send(path,token,data);
    Check(res.status==status,$"{path} expected {status} got {res.status} {res.json["code"]}");
    return res.json;
}
async Task<JsonNode> Register(string username)=>await Call("auth/register",null,new{username,password,confirmPassword=password,birthYear=1998,acceptTerms=true});
async Task<string> Login(string path,string username,string deviceLabel="QA")=>(string)(await Call(path+"/login",null,new{username,password,deviceLabel}))["accessToken"];
var aa=await Register(A);var bb=await Register(B);var pp=await Register(P);var qq=await Register(Q);
string aid=(string)aa["playerId"],bid=(string)bb["playerId"],pid=(string)pp["playerId"],qid=(string)qq["playerId"];
Check((long)await Sql("with changed as (update players set role='admin' where id in ($1,$2) and username in ($3,$4) returning id) select count(*) from changed",Guid.Parse(aid),Guid.Parse(bid),A,B)==2,"QA fixtures");
string ta=await Login("admin",A),tb=await Login("admin",B),tp=(string)pp["accessToken"];
string pathP="admin/players/"+pid,pathQ="admin/players/"+qid;
string game=(string)(await Call("auth/game/start",await Login("auth/game",P,"QA Desktop"),new{}))["accessToken"];
string launcher=await Login("auth/launcher",P,"QA Laptop");
string gameA=(string)(await Call("auth/game/start",await Login("auth/game",A,"QA Admin"),new{}))["accessToken"];
await Call(pathP+"/sessions",null,null,401);
await Call(pathP+"/sessions",tp,null,403);
await Call(pathP+"/sessions",(string)aa["accessToken"],null,403);
await Call("admin/players/"+bid+"/sessions",ta,null,404);
await Call("admin/players/"+bid+"/sessions/revoke",ta,new{scope="all",password,reason,version="x"},404);
await Call("admin/players/"+aid+"/sessions/revoke",ta,new{scope="all",password,reason,version="x"},404);
await Call(host+"/api/v1/"+pathP+"/sessions",ta,null,404);
await Call(host+"/admin/",null,null,404);
await Call(host+"/api/v1/admin/web/login",null,new{username=A,password},404);
var snapshot=await Call(pathP+"/sessions",ta);
Check(snapshot["items"].AsArray().Count==3 && !snapshot.ToString().Contains("Token",StringComparison.OrdinalIgnoreCase),"player sessions");
await Call(pathP+"/sessions/revoke",ta,new{scope="all",password,reason="",version=(string)snapshot["version"]},400);
await Call(pathP+"/sessions/revoke",ta,new{scope="all",sessionId=Guid.NewGuid(),password,reason,version=(string)snapshot["version"]},400);
Pass("internal route, player and admin boundaries, scope and reason");
using var pw=await Playwright.CreateAsync();
await using var browser=await pw.Chromium.LaunchAsync(new(){Channel="msedge",Headless=true,Args=new[]{"--host-resolver-rules=MAP localhost 127.0.0.1","--no-proxy-server"}});
var ctx=await browser.NewContextAsync(new(){ViewportSize=new(){Width=1440,Height=930}});
ctx.SetDefaultTimeout(6000);
await ctx.RouteAsync("**/*",r=>r.Request.Url.StartsWith(root+"/")?r.ContinueAsync():r.AbortAsync());
int errors=0;
ctx.Page+=(_,p)=>{
    p.PageError+=(_,e)=>{Interlocked.Increment(ref errors);Console.WriteLine("JS "+e.Split('\n')[0].Split('?')[0]);};
    p.Response+=(_,r)=>{if(r.Status>=400)Console.WriteLine("HTTP "+r.Status+" "+new Uri(r.Url).AbsolutePath.Split('/').Last());};
    p.Dialog+=async (_,d)=>await d.AcceptAsync(reason);
};
var a=await ctx.NewPageAsync();var b=await ctx.NewPageAsync();
ILocator Row(IPage p,string username)=>p.Locator("#player-rows tr").Filter(new(){HasText=username});
async Task SignIn(IPage p,string username){
    await p.GotoAsync(root+"/admin/#players");
    await p.FillAsync("#login-user",username);
    await p.FillAsync("#login-pass",password);
    var resp=await p.RunAndWaitForResponseAsync(()=>p.ClickAsync("#login-button"),r=>r.Url.EndsWith("/admin/web/login"));
    Check(resp.Ok && !(await resp.TextAsync()).Contains("accessToken"),"admin login");
    await Expect(p.Locator("#who-name")).ToContainTextAsync(username);
    await Expect(Row(p,P)).ToBeVisibleAsync();
    Check(await p.EvaluateAsync<bool>("()=>!!sessionStorage['lumi.admin.context']&&!JSON.stringify(sessionStorage).includes('eyJ')"),"no JS bearer");
}
await Task.WhenAll(SignIn(a,A),SignIn(b,B));
await Expect(Row(a,B).GetByText("Sessions")).ToHaveCountAsync(0);
var copy=await ctx.RunAndWaitForPageAsync(()=>a.EvaluateAsync("()=>{window.open('/admin/#players','_blank')}"));
await Expect(copy.Locator("#login-user")).ToBeVisibleAsync();
await copy.CloseAsync();
await a.ReloadAsync();
await Expect(a.Locator("#who-name")).ToContainTextAsync(A);
await Expect(b.Locator("#who-name")).ToContainTextAsync(B);
Pass("two admin tabs in one Edge profile + copied tab denied + refresh");

async Task Open(IPage page) {
    await Row(page,P).GetByText("Sessions").ClickAsync();
    await Expect(page.Locator("#session-rows li")).ToHaveCountAsync(3);
}
async Task Choose(IPage page) {
    await page.Locator("#session-rows li").Filter(new(){HasText="QA Desktop"}).Locator("button").ClickAsync();
    await Expect(page.Locator("#revoke-target")).ToContainTextAsync(P);
    await page.FillAsync("#revoke-reason",reason);
    await page.FillAsync("#revoke-pass",password);
}
await Task.WhenAll(Open(a),Open(b));
await a.ScreenshotAsync(new(){Path="../sessions.png"});
await Choose(a);
await a.ClickAsync("#revoke-cancel");
await Expect(a.Locator("#session-rows li")).ToHaveCountAsync(3);
await Choose(a);
await a.FillAsync("#revoke-pass","wrong");
await a.ClickAsync("#revoke-confirm");
await Expect(a.Locator("#sessions-note")).ToContainTextAsync("password");
await Call("auth/game/heartbeat",game,new{});
await a.FillAsync("#revoke-pass",password);
await Choose(b);
async Task<(IPage winner,IPage loser)> Race(string url,string method,string selector) {
    var barrier=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    int requests=0;
    string full=root+"/api/v1/"+url;
    await ctx.RouteAsync(full,async r=>{
        if(r.Request.Method==method){
            if(Interlocked.Increment(ref requests)==2)barrier.TrySetResult();
            await barrier.Task.WaitAsync(TimeSpan.FromSeconds(7));
        }
        await r.ContinueAsync();
    });
    var responses=await Task.WhenAll(new[]{a,b}.Select(page=>page.RunAndWaitForResponseAsync(
        ()=>page.ClickAsync(selector),r=>r.Request.Method==method && r.Url==full)));
    await ctx.UnrouteAsync(full);
    Check(requests==2 && responses.Select(x=>x.Status).Order().SequenceEqual(new[]{200,409}),"race "+url+" "+string.Join(",",responses.Select(x=>x.Status)));
    return responses[0].Ok?(a,b):(b,a);
}
var (win,lose)=await Race(pathP+"/sessions/revoke","POST","#revoke-confirm");
await Expect(lose.Locator("#sessions-note")).ToContainTextAsync("Data changed");
await Expect(lose.Locator("#session-rows li")).ToHaveCountAsync(2);
await Expect(win.Locator("#sessions-note")).ToContainTextAsync("Signed out 1");
await Call("auth/game/heartbeat",game,new{},401);
await Call("auth/me",launcher);
await Call("auth/me",tp);
Pass("cancel + wrong password + simultaneous targeted revoke, 200/409 + fresh list, only game stopped");
await win.ClickAsync("#sessions-all");
await win.FillAsync("#revoke-reason",reason);
await win.FillAsync("#revoke-pass",password);
string added=await Login("auth/launcher",P,"New device");
await win.ClickAsync("#revoke-confirm");
await Expect(win.Locator("#sessions-note")).ToContainTextAsync("Data changed");
await Expect(win.Locator("#session-rows li")).ToHaveCountAsync(3);
await Call("auth/me",added);
await win.ClickAsync("#sessions-all");
await win.FillAsync("#revoke-reason",reason);
await win.FillAsync("#revoke-pass",password);
await win.ClickAsync("#revoke-confirm");
await Expect(win.Locator("#sessions-note")).ToContainTextAsync("Signed out 3");
foreach(var token in new[]{tp,launcher,added}) await Call("auth/me",token,null,401);
await Call("auth/me",(string)qq["accessToken"]);
await Call("auth/game/heartbeat",gameA,new{});
await a.ClickAsync("#sessions-close");
await b.ClickAsync("#sessions-close");
Pass("revoke-all detects new device; fresh confirmation ends only P");
await a.ClickAsync("#logout");
await Expect(a.Locator("#login-user")).ToBeVisibleAsync();
await b.ReloadAsync();
await Expect(b.Locator("#who-name")).ToContainTextAsync(B);
await Call("auth/game/heartbeat",gameA,new{});
await SignIn(a,A);
Pass("admin A logout keeps B and A's game alive");

async Task<string> Version(string name) => (string)(await Call("admin/players?search="+name,ta))["items"][0]["version"];
async Task Concurrent(string url, object x, object y, string label) {
    var pair=await Task.WhenAll(Send(url,ta,x),Send(url,tb,y));
    Check(pair.Select(r=>r.status).Order().SequenceEqual(new[]{200,409}) && pair.Single(r=>r.status==409).json["code"].ToString()=="ADMIN_CONFLICT",label+" "+string.Join(",",pair.Select(x=>x.status)));
    Pass(label+" 200/409");
}
string v=await Version(Q);
await Call(pathQ+"/suspend",ta,new {reason},428);
await Call("admin/players/"+aid+"/suspend",ta,new {version=await Version(A),reason},400);
await Call("admin/players/"+aid+"/role",ta,new {version=await Version(A),reason,role="player"},400);
await Call("admin/players/"+bid+"/suspend",ta,new {version=await Version(B),reason},409);
await Call(pathQ+"/role",ta,new {version=v,reason,role="other"},400);
Pass("missing version, self suspension, self demotion, suspending admin and unknown role blocked");
await Task.WhenAll(a.ReloadAsync(),b.ReloadAsync());
await Expect(Row(a,Q)).ToBeVisibleAsync();await Expect(Row(b,Q)).ToBeVisibleAsync();
var (suspender,stale)=await Race(pathQ+"/suspend","POST","#player-rows tr:has-text('"+Q+"') button:text-is('Suspend')");
await Expect(stale.Locator("#players-status")).ToContainTextAsync("Data changed");
await Expect(Row(stale,Q)).ToContainTextAsync("Suspended");
await Expect(Row(suspender,Q)).ToContainTextAsync("Suspended");
await Call(pathQ+"/unsuspend",tb,new {version=await Version(Q),reason});
await Call("auth/me",(string)qq["accessToken"],null,401);
Pass("simultaneous suspension 200/409; UI refresh and no resurrection");
var hide=new {version=await Version(Q),hidden=true,reason};
await Concurrent(pathQ+"/leaderboard",hide,hide,"leaderboard visibility");
var board=await Call("admin/leaderboards/harmony",ta);
Check(board["hidden"].AsArray().Any(x=>(string)x["playerId"]==qid && x["version"]!=null),"hidden entry");
await Call(pathQ+"/leaderboard",ta,new {version=await Version(Q),hidden=false,reason});
var promote=new {version=await Version(Q),role="admin",reason};
await Concurrent(pathQ+"/role",promote,promote,"promote player");
string tq=await Login("admin",Q);
await Call(pathQ+"/role",tb,new {version=await Version(Q),role="player",reason});
await Call("admin/config",tq,null,401);
Pass("demotion revokes admin token");
var pChange=new {version=await Version(P),hidden=true,reason};
var qChange=new {version=await Version(Q),hidden=true,reason};
var independent=await Task.WhenAll(Send(pathP+"/leaderboard",ta,pChange),Send(pathQ+"/leaderboard",tb,qChange));
Check(independent.All(x=>x.status==200),"independent");
Pass("independent targets 200/200");
const string row=".config-row[data-key='market.listingHours']";
async Task Settings(IPage page,string value) {
    await page.ClickAsync("a[data-tab=config]");
    await page.FillAsync(row+" input",value);
    await Expect(page.Locator(row+" button")).ToBeEnabledAsync();
}
string va=Random.Shared.Next(73,95).ToString(),vb=Random.Shared.Next(96,112).ToString();
await Task.WhenAll(Settings(a,va),Settings(b,vb));
var (saved,oldPage)=await Race("admin/config","PUT",row+" button");
await Expect(oldPage.Locator("#config-status")).ToContainTextAsync("Data changed");
await Expect(oldPage.Locator(row+" input")).ToHaveValueAsync(saved==a?va:vb);
await Expect(oldPage.Locator(row+" button")).ToBeDisabledAsync();
Pass("configuration 200/409 + UI shows winner, no retry");
Check(errors==0,"unhandled JS error");

var av=await Version(A); var bv=await Version(B);
Check((long)await Sql("select count(*) from players where role='admin' and not is_suspended")==2,"require exactly two QA admins, use a fresh S4 DB");
// Hold both actor slots until the two role handlers have passed authentication and are waiting inside their transactions.
await using var gate=await conn.BeginTransactionAsync();
await Sql("select player_id from game_slots where player_id in ($1,$2) order by player_id for update",Guid.Parse(aid),Guid.Parse(bid));
var attempts=Task.WhenAll(
    Send("admin/players/"+aid+"/role",tb,new{role="player",version=av,reason}),
    Send("admin/players/"+bid+"/role",ta,new{role="player",version=bv,reason}));
await using var watcher=new NpgsqlConnection(new NpgsqlConnectionStringBuilder{Host="127.0.0.1",Port=55484,Username="lumi_qa",Database=database,Password=Environment.GetEnvironmentVariable("PGPASSWORD"),Pooling=false}.ConnectionString);
await watcher.OpenAsync();
int waiting=0;
for(int i=0;i<100 && waiting<2;i++) {
    await Task.Delay(30);
    await using var wait=new NpgsqlCommand("select count(*)::int from pg_stat_activity where datname=current_database() and wait_event_type='Lock' and query like 'select player_id from game_slots%'",watcher);
    waiting=(int)await wait.ExecuteScalarAsync();
}
await gate.CommitAsync();
var results=await attempts;
Check(waiting==2,"did not observe both writes inside transactions");
Check(results.Select(x=>x.status).Order().SequenceEqual(new[]{200,401}),"demotion race "+string.Join(",",results.Select(x=>x.status)));
Check((long)await Sql("select count(*) from players where role='admin' and not is_suspended")==1,"last admin");
bool aLost=results[0].status==200;
await Call("admin/config",aLost?ta:tb,null,401);
await Call("admin/config",aLost?tb:ta);
await Call("auth/game/heartbeat",gameA,new{});
await (aLost?a:b).ReloadAsync();
await Expect((aLost?a:b).Locator("#login-user")).ToBeVisibleAsync();
Pass("two simultaneous reciprocal demotions inside transactions, one active admin remains, revoked session rejected");
const string testLog=" from action_log where player_id in ($1,$2) and action like 'admin.%' and action<>'admin.login'";
async Task<long> Log(string clause)=> (long)await Sql("select count(*)"+testLog+clause,Guid.Parse(aid),Guid.Parse(bid));
Check(await Log(" and (at is null or coalesce(details->>'requestId','')='' or not details ? 'result' or not details ? 'reason' or (details->>'playerId' is null and details->>'key' is null and details->>'operation' is null))")==0,"audit metadata");
Check(await Log(" and details->>'result'='ok' and (not details ? 'before' or not details ? 'after' or coalesce(details->>'reason','')='')")==0,"audit changes");
Check(await Log(" and action='admin.sessions.revoke'")==1 && await Log(" and action='admin.sessions.revoke_all'")==1,"duplicate revocation log");
Check(await Log(" and details->>'result'='409'")>=6 && await Log(" and details->>'result'='401'")==1,"rejected changes");
Check((long)await Sql("select count(distinct details->>'requestId')"+testLog,Guid.Parse(aid),Guid.Parse(bid))==await Log(""),"unique request IDs");
Check((long)await Sql("select count(*) from action_log where details::text like '%'||$1||'%' or details::text like '%'||$2||'%'",password,ta)==0,"secret in audit");
Pass("audit fields, rejection, unique request IDs, no password or admin JWT, entries="+await Log(""));
Check(errors==0,"JS errors");
