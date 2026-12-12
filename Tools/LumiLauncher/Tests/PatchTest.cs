using Lumi.Distribution;

static class PatchTest
{
    static void Expect(bool ok,string detail)
    {
        if(!ok) throw new Exception("FAIL "+detail);
        Console.WriteLine("PASS "+detail);
    }

    sealed class Store(byte[]? previous):DelegatingHandler(new HttpClientHandler{AllowAutoRedirect=false})
    {
        public long Limit=long.MaxValue, Bytes;
        public int Requests;
        public HashSet<string> Hashes=new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            string path=request.RequestUri!.AbsolutePath;
            if(previous!=null && path=="/channels/stable.json")
                return new(System.Net.HttpStatusCode.OK){Content=new ByteArrayContent(previous)};
            if(!path.EndsWith(".zst"))return await base.SendAsync(request,ct);
            if(Interlocked.Read(ref Bytes)>=Limit)throw new HttpRequestException("Simulated outage");
            var response=await base.SendAsync(request,ct);
            response.EnsureSuccessStatusCode();
            Interlocked.Add(ref Bytes,response.Content.Headers.ContentLength!.Value);
            Interlocked.Increment(ref Requests);
            lock(Hashes) Hashes.Add(Path.GetFileNameWithoutExtension(path));
            return response;
        }
    }

    public static async Task Run(string lab,string step)
    {
        var root=Path.Combine(lab,"play");
        var marker=Path.Combine(root,"patch-test.marker");
        var cfg=Check.Read<BuildConfig>(File.ReadAllBytes(Path.Combine(lab,"config/feed.json")));
        if(!cfg.Preview || cfg.Origin!="http://127.0.0.1:18422/")throw new Exception("Local preview only");
        Check.NoLinks(root);
        if(step=="interrupt")
        {
            if(Directory.Exists(root))throw new IOException("Test folder already exists");
            Directory.CreateDirectory(root);
            File.WriteAllText(marker,"LumiWorld patch test");
        }
        if(File.ReadAllText(marker)!="LumiWorld patch test")throw new IOException("Invalid test folder");
        var store=new Store(step is "interrupt" or "resume"? File.ReadAllBytes(Path.Combine(lab,"previous/stable.json")):null);
        using var http=new HttpClient(store);
        var engine=new Installer(http,cfg);
        var ct=CancellationToken.None;
        var state=engine.ReadState(root);
        var cache=Path.Combine(root,".lumi-cache");
        void Report(Transfer t){}
        bool Valid(InstalledVersion version)=>Installer.Verify(Installer.Destination(root,version.Release),version.Catalog,Report,ct);
        Console.WriteLine($"Process {Environment.ProcessId} / {step}");
        if(step is "interrupt" or "resume")
        {
            var (release,catalog)=await engine.Discover(ct);
            Expect(release.Version=="0.1.0" && state==null,"no active install");
            if(step=="interrupt")
            {
                store.Limit=release.DownloadBytes/2;
                try { await engine.Install(root,release,catalog,Report,ct); throw new Exception("No outage"); }
                catch(HttpRequestException e) when(e.Message=="Simulated outage"){}
                long cached=Directory.GetFiles(cache,"*.zst").Sum(f=>new FileInfo(f).Length);
                Expect(cached>=store.Limit && cached<release.DownloadBytes*0.52 && engine.ReadState(root)==null &&
                    !Directory.Exists(Installer.Destination(root,release)), $"outage at {cached} / {release.DownloadBytes} bytes, no activation");
                return;
            }
            var saved=catalog.Pieces.Values.Where(p=>File.Exists(Path.Combine(cache,p.PackedHash+".zst"))).ToList();
            await engine.Install(root,release,catalog,Report,ct);
            Expect(saved.Count>0 && !saved.Any(p=>store.Hashes.Contains(p.Hash)) &&
                saved.Sum(p=>(long)p.PackedLength)+store.Bytes==release.DownloadBytes,
                $"reused {saved.Count} pieces, received {store.Requests} pieces / {store.Bytes} bytes, no duplicate");
            Expect(Valid(engine.ReadState(root)!.Current),"verified complete A after restart");
            return;
        }
        await ValidatePatch(step,root,state!,engine,store,http,cfg);
    }

    static async Task ValidatePatch(string step,string root,GameState state,Installer engine,Store store,HttpClient http,BuildConfig cfg)
    {
        var ct=CancellationToken.None;
        var active=state.Current;
        var info=active.Release;
        var dir=Installer.Destination(root,info);
        void Report(Transfer t){}
        bool Valid(InstalledVersion v)=>Installer.Verify(Installer.Destination(root,v.Release),v.Catalog,Report,ct);
        var sentinel=Path.Combine(dir,"patch-test.settings");
        const string keep="do not change this file";
        var fresh=new Installer(http,cfg);
        if(step=="update")
        {
            var (next,cat)=await engine.Discover(ct);
            Expect(info.Version=="0.1.0" && next.Version=="0.1.1","A -> B");
            var delta=cat.Pieces.Values.Where(p=>!active.Catalog.Pieces.ContainsKey(p.Hash)).ToArray();
            using(var held=File.Open(Path.Combine(dir,"LumiWorld.exe"),FileMode.Open,FileAccess.Read,FileShare.None))
            {
                try { await engine.Install(root,next,cat,Report,ct,info.ManifestHash);throw new Exception("Updated while locked"); }
                catch(IOException) { Expect(store.Requests==0,"locked player blocks patch before download"); }
            }
            using(var pause=new CancellationTokenSource())
            {
                try
                {
                    await engine.Install(root,next,cat,t=>{
                        if(t.Phase=="Đang tải" && t.Done==t.Total)pause.Cancel();
                    },pause.Token,info.ManifestHash);
                    throw new Exception("Ignored cancel");
                }
                catch(OperationCanceledException) when(pause.IsCancellationRequested){}
            }
            Expect(fresh.ReadState(root)!.Current.Release==info && Valid(active),"cancelled patch leaves verified A active");
            await engine.Install(root,next,cat,Report,ct,info.ManifestHash);
            var result=fresh.ReadState(root)!;
            Expect(result.Previous?.Release==info && result.Current.Release==next && Valid(result.Current),"B verified, A retained");
            Expect(store.Requests==delta.Length && store.Hashes.SetEquals(delta.Select(p=>p.Hash))
                && store.Bytes==delta.Sum(p=>(long)p.PackedLength),
                $"downloaded only {store.Requests} changed pieces / {store.Bytes} bytes of {cat.DownloadBytes}");
            return;
        }
        if(step=="repair")
        {
            Expect(info.Version=="0.1.1" && state.Previous?.Release.Version=="0.1.0" && Valid(active),"verified B before damage");
            var big=active.Catalog.Files.Single(f=>f.Path=="LumiWorld_Data/data.unity3d");
            var small=active.Catalog.Files.Single(f=>f.Path.EndsWith("/Tutorial/index.html"));
            string player=Path.Combine(dir,"UnityPlayer.dll");
            var stamp=File.GetLastWriteTimeUtc(player);
            using(var writer=new StreamWriter(new FileStream(sentinel,FileMode.CreateNew)))writer.Write(keep);
            File.Move(Path.Combine(dir,small.Path),Path.Combine(root,"missing-index.html"));
            using(var file=File.Open(Path.Combine(dir,big.Path),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                file.Position=Check.Chunk+123;
                int b=file.ReadByte();
                file.Position--;
                file.WriteByte((byte)(b^1));
            }
            Expect(!Valid(active),"damage detected");
            await engine.Install(root,info,active.Catalog,Report,ct,info.ManifestHash);
            var expected=new[]{big.Parts[1],small.Parts.Single()};
            Expect(store.Hashes.SetEquals(expected) && store.Requests==2,
                $"repaired one corrupted chunk in {big.Length} bytes + one missing file, {store.Bytes} bytes / {store.Requests} chunks");
            Expect(Valid(active) && Valid(state.Previous!) && File.GetLastWriteTimeUtc(player)==stamp &&
                File.ReadAllText(sentinel)==keep && fresh.ReadState(root)!.Previous?.Release.Version=="0.1.0",
                "both versions verified, untouched DLL, settings and rollback retained");
            return;
        }
        if(step=="rollback")
        {
            Expect(info.Version=="0.1.1" && state.Previous?.Release.Version=="0.1.0","B with rollback to A");
            http.Dispose(); // no HTTP client for rollback or startup verification
            var old=state.Previous!;
            var file=Path.Combine(Installer.Destination(root,old.Release),"LumiWorld_Data/StreamingAssets/Tutorial/index.html");
            string held=file+".patch-test";
            File.Move(file,held);
            try
            {
                try { engine.Rollback(root,info.ManifestHash,Report,ct);throw new Exception("Broken A accepted"); }
                catch(InvalidDataException){Expect(fresh.ReadState(root)!.Current.Release==info,"missing file in A blocks rollback and preserves B");}
            }
            finally {File.Move(held,file);}
            engine.Rollback(root,info.ManifestHash,Report,ct);
            Expect(fresh.ReadState(root)!.Current.Release==old.Release && Valid(old) && Valid(active)
                && File.ReadAllText(sentinel)==keep,"offline rollback A verified, B and extra settings retained");
            return;
        }
        if(step=="restart")
        {
            var (remote,_)=await engine.Discover(ct);
            Expect(remote.Version=="0.1.1" && info.Version=="0.1.0" &&
                fresh.ReadState(root)!.Current.Release==info && Valid(active) && store.Requests==0,
                "restart keeps A active with B available, no chunks requested");
            return;
        }
        throw new ArgumentException(step);
    }
}
