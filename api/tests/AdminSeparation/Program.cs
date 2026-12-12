using Microsoft.Playwright;
using var pw=await Playwright.CreateAsync();
await using var browser=await pw.Chromium.LaunchAsync(new(){Channel="msedge",Headless=true});
var p=await browser.NewPageAsync(new(){ViewportSize=new(){Width=1440,Height=950}});
var errors=new List<string>();
p.PageError+=(_,s)=>errors.Add(s);
var folder=Path.GetFullPath(args[0]);
await p.RouteAsync("**/*",async r=>{
    var uri=new Uri(r.Request.Url);
    if(uri.Host!="sample.test"||uri.AbsolutePath.Contains("/api/")){
        errors.Add("network");await r.AbortAsync();return;
    }
    var f=Path.GetFullPath(folder+uri.AbsolutePath);
    if(!f.StartsWith(folder+Path.DirectorySeparatorChar)||!File.Exists(f)){errors.Add("missing");await r.AbortAsync();return;}
    await r.FulfillAsync(new(){Path=f,Headers=new Dictionary<string,string>{{"Content-Security-Policy","default-src 'none'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self'; connect-src 'none'; form-action 'none'; base-uri 'none'; frame-ancestors 'none'"}}});
});
await p.GotoAsync("https://sample.test/admin/index.html");
p.SetDefaultTimeout(4500);
await p.WaitForSelectorAsync("#chart svg");
if(await p.Locator("form,input[type=password]").CountAsync()!=0)throw new Exception("login");
await p.ScreenshotAsync(new(){Path=args[1]+"/demo.png",FullPage=true});
foreach(var panel in new[]{"players","orders","cases","history","reports","overview"}){
    await p.ClickAsync("[data-tab="+panel+"]");
    await p.WaitForSelectorAsync(panel=="overview"?"#chart svg":"#view tbody tr");
    Console.WriteLine("PASS demo "+panel);
}
await p.SetViewportSizeAsync(390,844);
await p.WaitForTimeoutAsync(350);
if(errors.Count>0||!await p.EvaluateAsync<bool>("()=>document.documentElement.scrollWidth<=innerWidth"))throw new Exception(string.Join(" ",errors));
await p.ScreenshotAsync(new(){Path=args[1]+"/mobile.png"});
Console.WriteLine("PASS static sample 390 and 1440 / no network or forms");
foreach(string url in args.Skip(2)){
    var tab=await browser.NewPageAsync();
    var response=await tab.GotoAsync(url+"/admin/",new(){WaitUntil=WaitUntilState.Commit,Timeout=18000});
    if(new Uri(tab.Url).Host!="vercel.com" && response?.Status!=401)throw new Exception("no access gate");
    Console.WriteLine("PASS signed out browser requires Vercel "+url);
    await tab.CloseAsync();
}
