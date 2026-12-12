using Lumi.Distribution;

static class UpdateTest
{
    sealed class MonitorFeed():DelegatingHandler(new HttpClientHandler{AllowAutoRedirect=false})
    {
        public int ManifestRequests;
        public bool Interrupt;
        public bool Offline;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if(Offline)throw new HttpRequestException("Offline");
            var path=request.RequestUri!.AbsolutePath;
            if(path.StartsWith("/manifests/"))ManifestRequests++;
            var response=await base.SendAsync(request,ct);
            if(Interrupt && path.EndsWith(".nupkg"))
            {
                // Cut a real local HTTP response in half.
                var input=await response.Content.ReadAsStreamAsync(ct);
                var half=new byte[(int)response.Content.Headers.ContentLength!.Value/2];
                await input.ReadExactlyAsync(half,ct);
                response.Dispose();
                return new(System.Net.HttpStatusCode.OK){Content=new ByteArrayContent(half)};
            }
            return response;
        }
    }
    static void Expect(bool ok,string detail)
    {
        if(!ok)throw new Exception("FAIL "+detail);
        Console.WriteLine("PASS "+detail);
    }
    public static async Task Run(string lab)
    {
        var feed=new MonitorFeed();
        using var http=new HttpClient(feed);
        var cfg=Check.Read<BuildConfig>(File.ReadAllBytes(Path.Combine(lab,"config/feed.json")));
        Expect(cfg.Preview && cfg.Origin=="http://127.0.0.1:18423/","isolated preview");
        var local=Path.Combine(lab,"check-"+Guid.NewGuid().ToString("N"));
        var ct=CancellationToken.None;
        var updater=new LauncherUpdates(http,cfg,local);
        var policy=await updater.Read(ct);
        var before=new Version(0,3,0);
        Expect(before<Version.Parse(policy.Minimum),"0.3.0 below minimum "+policy.Minimum);
        try {await new Installer(http,cfg,null,before).Discover(ct);throw new Exception("old launcher accepted");}
        catch(InvalidDataException){Expect(feed.ManifestRequests==0,"no request for game manifest below minimum");}
        var target=Path.Combine(local,"updates",policy.Sha256,policy.Name);
        feed.Interrupt=true;
        int pct=0;
        try {await updater.Stage(policy,p=>pct=p,ct);throw new Exception("partial file accepted");}
        catch(InvalidDataException){Expect(pct is >=49 and <=50 && !File.Exists(target),"interruption at half, package not activated");}
        feed.Interrupt=false;
        using(var held=File.Open(target,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
        {
            held.WriteByte(0);
            try {await updater.Stage(policy,_=>{},ct);throw new Exception("locked file replaced");}
            catch(IOException){Expect(held.Length==1,"locked package preserved");}
        }
        await updater.Stage(policy,_=>{},ct);
        Expect(Check.FileSha(target)==policy.Sha256,"retry after unlock verifies SHA256");
        var release=await new Installer(http,cfg,null,Version.Parse(policy.Version)).Discover(ct);
        Expect(feed.ManifestRequests==1 && !release.Release.LauncherLogin,"new launcher reads game manifest once, legacy game manual login");
        feed.Offline=true;
        Expect(await updater.Read(ct)==policy,"signed policy offline");
        var signed=Check.Read<Envelope>(File.ReadAllBytes(Path.Combine(local,"launcher.signed")));
        var fake=signed with {Signature=Convert.ToBase64String(new byte[64])};
        try{LauncherPolicy.Verify(Check.Encode(fake),cfg);throw new Exception("forgery");}
        catch(InvalidDataException){Expect(true,"forged update rejected");}
    }
}
