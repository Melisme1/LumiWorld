using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Lumi.Distribution;
using System.Net;
using System.Security.Cryptography;

static class PublishTest
{
    // No real network or credentials. Both S3 writes and public downloads are in memory.
    sealed class Store():AmazonS3Client(new AnonymousAWSCredentials(),new AmazonS3Config{
        ServiceURL="http://127.0.0.1:1",ForcePathStyle=true,AuthenticationRegion="auto",MaxErrorRetry=0})
    {
        public readonly Dictionary<string,byte[]> Data=new();
        public readonly List<string> Writes=[];
        public bool Race;
        static AmazonS3Exception Missing()=>new("Missing"){StatusCode=HttpStatusCode.NotFound};
        public override Task<GetObjectResponse> GetObjectAsync(string bucket,string key,CancellationToken ct=default)
            =>Task.FromResult(new GetObjectResponse{ResponseStream=new MemoryStream(Data.TryGetValue(key,out var bytes)?bytes:throw Missing()),ETag="old"});
        public override Task<GetObjectMetadataResponse> GetObjectMetadataAsync(string bucket,string key,CancellationToken ct=default)
            =>Data.ContainsKey(key)?Task.FromResult(new GetObjectMetadataResponse()):throw Missing();
        public override Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request,CancellationToken ct=default)
        {
            if(request.BucketName!="test" || (Data.ContainsKey(request.Key)?request.IfMatch!="old":request.IfNoneMatch!="*"))
                throw new Exception("missing conditional write");
            if(Race && request.Key==Publisher.Channel)throw new AmazonS3Exception("stale"){StatusCode=HttpStatusCode.PreconditionFailed};
            Data[request.Key]=request.InputStream is MemoryStream ms?ms.ToArray():File.ReadAllBytes(request.FilePath);
            Writes.Add(request.Key);
            return Task.FromResult(new PutObjectResponse());
        }
    }
    sealed class Reader(Store store):HttpMessageHandler
    {
        public bool Corrupt;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct)
        {
            if(r.RequestUri!.Host!="game.invalid")throw new Exception("game requested from wrong host");
            string path=r.RequestUri.AbsolutePath.TrimStart('/');
            if(!store.Data.TryGetValue(path,out var bytes))return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(Corrupt?[1]:bytes)});
        }
    }
    internal static async Task Run(string root,ECDsa key,BuildConfig cfg,Action<bool,string> expect)
    {
        cfg=cfg with {GameOrigin="https://game.invalid/",Bucket="test",MinimumLauncher="0.4.1"};
        var source=Directory.CreateDirectory(Path.Combine(root,"fake","LumiWorld_Data")).Parent!.FullName;
        foreach(var path in new[]{"LumiWorld.exe","UnityPlayer.dll","LumiWorld_Data/boot.config"})
            File.WriteAllText(Path.Combine(source,path),path);
        string feed=Path.Combine(root,"offline-feed");
        Directory.CreateDirectory(Path.Combine(feed,"channels"));
        Publisher.Plan Pack(string version)
        {
            var cat=GamePack.Create(source,feed,version,true);
            var info=new ReleaseInfo(version,Check.Sha(Check.Encode(cat)),cat.DownloadBytes,cat.InstallBytes,
                cat.RequiredBytes,null,0,null,"2026-12-13","release",false,cfg.MinimumLauncher);
            var bytes=Check.Encode(info);
            File.WriteAllBytes(Path.Combine(feed,Publisher.Channel),Check.Encode(new Envelope(
                Convert.ToBase64String(bytes),Convert.ToBase64String(key.SignData(bytes,HashAlgorithmName.SHA256)))));
            return Publisher.CheckLocal(feed,cfg);
        }
        using var store=new Store();
        var handler=new Reader(store);
        using var reader=new HttpClient(handler){BaseAddress=new Uri(cfg.GameOrigin)};
        var installer=new Installer(reader,cfg,null,new Version(0,4,1));
        try{await installer.Discover(default);throw new Exception("expected wait");}
        catch(GameNotReleasedException){expect(true,"empty stable channel means waiting");}
        var first=Pack("1.0.0");
        await Publisher.UploadGame(feed,cfg,first,store,reader);
        expect(store.Writes.Last()==Publisher.Channel && store.Data.Keys.All(k=>k.StartsWith("chunks/") ||
            k.StartsWith("manifests/") || k==Publisher.Channel),"R2 game objects only, pointer last");
        var (game,catalog)=await installer.Discover(default);
        string installed=Path.Combine(root,"installed");
        await installer.Install(installed,game,catalog,_=>{},default);
        expect(Installer.Verify(Installer.Destination(installed,game),catalog,_=>{},default),"install from separate game origin");
        var original=store.Data[Publisher.Channel];
        store.Writes.Clear();
        try{await Publisher.UploadGame(feed,cfg,first,store,reader); throw new Exception("duplicate version");}
        catch(InvalidOperationException){expect(store.Writes.Count==0,"repeated version rejected before upload");}
        File.AppendAllText(Path.Combine(source,"UnityPlayer.dll"),"v2");
        var next=Pack("1.0.1");
        handler.Corrupt=true;
        try{await Publisher.UploadGame(feed,cfg,next,store,reader);throw new Exception("accepted corruption");}
        catch(IOException){expect(store.Data[Publisher.Channel]==original,"bad public read leaves old channel");}
        handler.Corrupt=false;
        store.Race=true;
        try{await Publisher.UploadGame(feed,cfg,next,store,reader);throw new Exception("accepted race");}
        catch(AmazonS3Exception){expect(store.Data[Publisher.Channel]==original,"concurrent write protected by ETag");}
        store.Race=false;
        await Publisher.UploadGame(feed,cfg,next,store,reader);
        expect(store.Writes.Count==3 && store.Writes.Count(x=>x.StartsWith("chunks/"))==1 &&
            store.Writes.Last()==Publisher.Channel,"one new chunk only, resume without duplicates");
        expect((await installer.Discover(default)).Release.Version=="1.0.1","launcher sees new stable version");
        var oldChannel=store.Data[Publisher.Channel];
        var bad=next with {Objects=[..next.Objects,("updates/fake.nupkg","bad")]};
        try{await Publisher.UploadGame(feed,cfg,bad,store,reader);throw new Exception("launcher allowed in game upload");}
        catch(InvalidOperationException){expect(store.Data[Publisher.Channel]==oldChannel,"launcher package blocked from R2 upload");}
        File.WriteAllText(Path.Combine(source,"LumiWorldSetup.exe"),"not game content");
        try{Pack("1.0.2");throw new Exception("installer embedded");}
        catch(InvalidDataException){expect(true,"reject installer inside game folder");}
        var mix=next.Game with {Installer="launcher/1.0.1/LumiWorldSetup.exe",InstallerBytes=1,InstallerHash=Check.Sha([1])};
        var body=Check.Encode(mix);
        var signed=Check.Encode(new Envelope(Convert.ToBase64String(body),
            Convert.ToBase64String(key.SignData(body,HashAlgorithmName.SHA256))));
        try{Check.Verify(signed,cfg);throw new Exception("mixed metadata accepted");}
        catch(InvalidDataException){expect(true,"signed game cannot override launcher URL");}
    }
}
