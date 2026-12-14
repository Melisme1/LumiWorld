using System.Security.Cryptography;
using Lumi.Distribution;
using ZstdSharp;
using System.Net;

if(args.Length>0 && args[0]=="session-play"){await SessionPlayTest.Run(args);return;}
if(args.Length>0 && args[0]=="ticket"){await TicketTest.Run();return;}
if(args.Length>0 && args[0]=="update"){await UpdateTest.Run(args[1]);return;}
if(args.Length>0 && args[0]=="unity-login"){await LoginTest.Run(args);return;}
if(args.Length>0){await PatchTest.Run(args[0],args[1]);return;}

using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var config=new BuildConfig("https://example.invalid/",Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()),false);
var root=Path.Combine(Path.GetTempPath(),"LumiWorldLauncherQA-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var handler=new MockStore();
using var http=new HttpClient(handler);
using var zstd=new Compressor();
var plain="LumiWorld test data"u8.ToArray();
var packed=zstd.Wrap(plain).ToArray();
var piece=new Piece(Check.Sha(plain),Check.Sha(packed),plain.Length,packed.Length);
var files=new[]{"LumiWorld.exe","UnityPlayer.dll","LumiWorld_Data/app.info"}.Select(path=>
    new GameFile(path,plain.Length,piece.Hash,[piece.Hash])).ToArray();
var catalog=new Catalog("1.0.0",files,new(){{piece.Hash,piece}});
ReleaseInfo Put(Catalog cat)
{
    var manifest=Check.Encode(cat);
    var info=new ReleaseInfo(cat.Version,Check.Sha(manifest),cat.DownloadBytes,cat.InstallBytes,cat.RequiredBytes,
        "launcher/1.0.0/LumiWorldSetup.exe",1,piece.Hash,"2026-12-12","",false);
    var payload=Check.Encode(info);
    var signature=key.SignData(payload,HashAlgorithmName.SHA256);
    handler.Data["channels/stable.json"]=Check.Encode(new Envelope(Convert.ToBase64String(payload),Convert.ToBase64String(signature)));
    handler.Data["manifests/1.0.0.json"]=manifest;
    handler.Data[piece.Key]=packed;
    return info;
}
void Expect(bool result,string name)
{
    if(!result) throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);
}
async Task Reject(Func<Task> action,string name)
{
    try{await action();}
    catch(InvalidDataException){Console.WriteLine("PASS "+name);return;}
    throw new Exception("Accepted "+name);
}
var engine=new Installer(http,config,Path.Combine(root,"meta"));
var info=Put(catalog);
var dest=Installer.Destination(root,info);
var ct=CancellationToken.None;
var publicConfig=config with {LauncherId="LumiWorld.Launcher"};
var waitPolicy=new LauncherPolicy(publicConfig.LauncherId,"0.4.0","0.4.0",false,plain.Length,
    Check.Sha(plain),Convert.ToHexString(SHA1.HashData(plain)),true);
byte[] SignPolicy(LauncherPolicy policy)
{
    var data=Check.Encode(policy);
    return Check.Encode(new Envelope(Convert.ToBase64String(data),
        Convert.ToBase64String(key.SignData(data,HashAlgorithmName.SHA256))));
}
var updates=new LauncherUpdates(http,publicConfig,Path.Combine(root,"launcher-check"));
handler.Data[LauncherPolicy.Channel]=SignPolicy(waitPolicy);
Expect((await updates.Read(ct)).WaitingForGame,"signed launcher-only release");
var bridge=waitPolicy with {WaitingForGame=false,Version="0.4.1",Minimum="0.4.1"};
foreach(var invalidOrigin in new[]{"https://public.example.invalid/","http://public.example.invalid/","https://localhost/","https://example.invalid/path","https://user@example.invalid/"})
    await Reject(()=>{LauncherPolicy.Verify(SignPolicy(bridge with {UpdateOrigin=invalidOrigin}),publicConfig);return Task.CompletedTask;},"reject "+invalidOrigin);
handler.Data[LauncherPolicy.Channel]=SignPolicy(bridge);
handler.Data[bridge.Key]=plain;
await updates.Stage(await updates.Read(ct),_=>{},ct);
Expect(handler.LastUrl==new Uri(new Uri(config.Origin),bridge.Key),"launcher update stays on Vercel");
await PublishTest.Run(root,key,publicConfig,Expect);
handler.Data[LauncherPolicy.Channel]=SignPolicy(waitPolicy);
await Reject(()=>updates.Read(ct),"cannot roll updated launcher back to waiting");
foreach(var invalid in new[]{"../x","C:/x","/x","A\\..\\x","NUL.txt","x:y","x."})
    await Reject(()=>{Check.Relative(invalid);return Task.CompletedTask;},"path "+invalid);
await Reject(()=>{(catalog with {Files=[..files,files[0]]}).Validate();return Task.CompletedTask;},"duplicate files");
var wrong=Check.Read<Envelope>(handler.Data["channels/stable.json"]) with{Signature=Convert.ToBase64String(new byte[64])};
handler.Data["channels/stable.json"]=Check.Encode(wrong);
await Reject(async ()=>await engine.Discover(ct),"bad signature");
Put(catalog);
handler.Data["manifests/1.0.0.json"]=[0];
await Reject(async ()=>await engine.Discover(ct),"manifest hash");
Put(catalog);
var result=await engine.Discover(ct);
handler.Data[piece.Key]=new byte[packed.Length];
await Reject(()=>engine.Install(root,info,result.Catalog,_=>{},ct),"corrupt chunk");
Expect(handler.Chunks==3&&!Directory.Exists(dest),"3 attempts and no partial install");
Put(catalog);
using var pause=new CancellationTokenSource();
try { await engine.Install(root,info,catalog,p=>{if(p.Phase=="Đang tải"&&p.Done>0)pause.Cancel();},pause.Token); }
catch(OperationCanceledException){}
Expect(!Directory.Exists(dest)&&pause.IsCancellationRequested,"pause before activation");
int requests=handler.Chunks;
await engine.Install(root,info,catalog,_=>{},ct);
Expect(handler.Chunks==requests && Installer.Verify(dest,catalog,_=>{},ct),"resume from verified cache");
var bad=catalog with {Files=[files[0] with {Hash=piece.PackedHash},files[1],files[2]]};
var wrongFile=Put(bad);
var isolated=new Installer(http,config);
await isolated.Discover(ct);
await Reject(()=>isolated.Install(Path.Combine(root,"invalid"),wrongFile,bad,_=>{},ct),"invalid assembled file");
Expect(Installer.Verify(dest,catalog,_=>{},ct),"original install retained");
File.WriteAllBytes(Path.Combine(dest,"UnityPlayer.dll"),new byte[plain.Length]);
Expect(!Installer.Verify(dest,catalog,_=>{},ct),"changed game blocked");
handler.Down=true;
Expect((await engine.Discover(ct)).Release==info,"signed cache when store offline");
var pointer=Path.Combine(root,".lumi-cache","active.json");
var persisted=File.ReadAllBytes(pointer);
File.WriteAllBytes(pointer+".interrupted.tmp",[0]);
Expect(new Installer(http,config).ReadState(root)!.Current.Release==info,"interrupted activation leaves original pointer");
var altered=System.Text.Json.Nodes.JsonNode.Parse(persisted)!;
altered["current"]!["channel"]=Convert.ToBase64String(Check.Encode(wrong));
File.WriteAllText(pointer,altered.ToJsonString());
await Reject(()=>{engine.ReadState(root);return Task.CompletedTask;},"forged offline release");
File.WriteAllBytes(pointer,persisted);
await engine.Install(root,info,catalog,_=>{},ct,info.ManifestHash);
Expect(Installer.Verify(dest,catalog,_=>{},ct),"offline repair with duplicate local piece");
Console.WriteLine("Test files: "+root);

class MockStore:HttpMessageHandler
{
    public Dictionary<string,byte[]> Data=new();
    public Uri? LastUrl;
    public bool Down;
    public int Chunks;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        LastUrl=request.RequestUri;
        if(Down)throw new HttpRequestException();
        var path=request.RequestUri!.AbsolutePath.TrimStart('/');
        if(path.StartsWith("chunks/"))Interlocked.Increment(ref Chunks);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(Data[path])});
    }
}
