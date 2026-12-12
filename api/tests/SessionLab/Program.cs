using Microsoft.Playwright;
using System.Net.Http.Json;
using System.Text.Json;

const string origin = "http://127.0.0.1:18084";
var password = Environment.GetEnvironmentVariable("DUMMY_PASSWORD") ?? throw new Exception();
using var client = new HttpClient(new HttpClientHandler {UseProxy=false}) {BaseAddress=new Uri(origin)};
if((await client.GetFromJsonAsync<JsonElement>("/health")).GetProperty("instance").GetString()!="stage-s1-18084")throw new Exception();
if ((await client.GetStringAsync("http://127.0.0.1:18085/session-lab.txt")).Trim()!="local-s1")throw new Exception();
using var pw = await Playwright.CreateAsync();
await using var browser = await pw.Chromium.LaunchAsync(new(){ Channel="msedge", Headless=true });
var context = await browser.NewContextAsync();
await context.RouteAsync("**/*",r=>r.Request.Url.StartsWith(origin+"/")?r.ContinueAsync():r.AbortAsync());
var tabs=new[]{await context.NewPageAsync(), await context.NewPageAsync()};
int i=0;
foreach (var page in tabs){
    var name=i++==0?"qaone":"qatwo";
    await page.GotoAsync(origin+"/health");
    await page.EvaluateAsync(@"async data=>{
        const res=await fetch('/api/v1/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
        if(!res.ok) throw Error(res.status);
        sessionStorage.setItem('lumiTopupToken',(await res.json()).accessToken)
    }",new {username=name,password});
}
foreach(var page in tabs){
    var name=await page.EvaluateAsync<string>(@"async()=> (await (await fetch('/api/v1/auth/me',{headers:{Authorization:'Bearer '+sessionStorage.getItem('lumiTopupToken')}})).json()).username");
    if(name!=(page==tabs[0]?"qaone":"qatwo"))throw new Exception();
    Console.WriteLine("PASS same context tab "+name);
}
foreach(var name in new[]{"qaone","qatwo","qaadm1","qaadm2"}){
    using var sim=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri(origin)};
    var login=name.StartsWith("qaadm")?"admin/login":args.Contains("sessions")?"auth/game/login":"auth/login";
    var response=await sim.PostAsJsonAsync((name.StartsWith("qaadm")?"http://127.0.0.1:18085":"")+"/api/v1/"+login,new {username=name,password});
    response.EnsureSuccessStatusCode();
    Console.WriteLine("PASS independent "+login+" "+name);
}
