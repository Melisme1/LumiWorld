using Lumi.Distribution;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;


if(args.Length>0 && args[0]=="game")
{
    try { await GameCommand.Run(args.Skip(1).ToArray()); }
    catch(Exception e) { Console.Error.WriteLine("Dừng phát hành. "+e.Message); Environment.ExitCode=1; }
    return;
}
if (args.Length < 2) throw new ArgumentException("See README.md for usage.");
var root = Path.GetFullPath(args[1]);
Directory.CreateDirectory(root);
Check.NoLinks(root);
if(args[0] is "check" or "publish")
{
    if(args[0]=="publish")throw new InvalidOperationException("Use Publish-Game.cmd instead.");
    Publisher.CheckLocal(root,Check.Read<BuildConfig>(File.ReadAllBytes(args[2])));
    return;
}
string Target(string key) => Path.Combine(root, key);
void Save(string key, byte[] bytes, bool replace = false)
{
    string file = Target(key);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    if (File.Exists(file) && Check.FileSha(file) == Check.Sha(bytes)) return;
    string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
    File.WriteAllBytes(temp, bytes);
    File.Move(temp, file, replace);
}
if (args[0] == "serve")
{
    var builder = WebApplication.CreateBuilder();
    builder.Logging.SetMinimumLevel(LogLevel.Warning);
    var port=args.Length==2 ? "18421" : args[2];
    if (port is not ("18421" or "18422" or "18423")) throw new ArgumentException("Invalid preview port.");
    builder.WebHost.UseUrls("http://127.0.0.1:"+port);
    var app = builder.Build();
    app.Use(async (ctx, next) =>
    {
        if (ctx.Request.Host.Host != "127.0.0.1") { ctx.Response.StatusCode = 400; return; }
        ctx.Response.Headers.CacheControl = "no-store";
        await next();
    });
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(root) });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root),
        ServeUnknownFileTypes = true, DefaultContentType = "application/octet-stream" });
    await app.RunAsync();
    return;
}
if (args[0] == "config")
{
    bool preview = args[3]=="preview";
    var origin=new Uri(args[2]);
    if ((!preview && (origin.Scheme!="https" || origin.IsLoopback)) ||
        (preview && args[2] is not ("http://127.0.0.1:18421/" or "http://127.0.0.1:18422/" or "http://127.0.0.1:18423/")) ||
        origin.AbsolutePath!="/" || origin.UserInfo!="" || origin.Query!="" || origin.Fragment!="")
        throw new ArgumentException("Invalid feed origin.");
    string name = preview ? "LumiWorld.LocalPreview.v1" : "LumiWorld.Distribution.v1";
    using var key = CngKey.Exists(name) ? CngKey.Open(name) : CngKey.Create(CngAlgorithm.ECDsaP256,name);
    using var signer = new ECDsaCng(key);
    Save("feed.json", Check.Encode(new BuildConfig(origin.AbsoluteUri,Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo()),preview,args.Length>4?args[4]:null)),true);
    return;
}
string version = args[2];
Check.Version(version);
string manifest = $"manifests/{version}.json";
if (args[0]=="update")
{
    var cfg=Check.Read<BuildConfig>(File.ReadAllBytes(args[3]));
    if(string.IsNullOrEmpty(cfg.LauncherId))throw new InvalidDataException("Launcher package ID required.");
    Check.Version(args[5]);
    var pkg=File.ReadAllBytes(args[4]);
    var mode=args.Length>6 ? args[6] : "normal";
    if(mode is not ("normal" or "waiting") || (mode!="normal" && cfg.Preview))
        throw new ArgumentException("Invalid release mode.");
    var policy=new LauncherPolicy(cfg.LauncherId,version,args[5],cfg.Preview,pkg.Length,Check.Sha(pkg),
        Convert.ToHexString(SHA1.HashData(pkg)),mode=="waiting");
    if(Path.GetFileName(args[4])!=policy.Name)throw new InvalidDataException("Wrong package.");
    using var key=CngKey.Open(cfg.Preview?"LumiWorld.LocalPreview.v1":"LumiWorld.Distribution.v1");
    using var signer=new ECDsaCng(key);
    if(Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo())!=cfg.PublicKey)
        throw new InvalidDataException("This machine does not have the pinned launcher signing key.");
    var body=Check.Encode(policy);
    var signed=Check.Encode(new Envelope(Convert.ToBase64String(body),
        Convert.ToBase64String(signer.SignData(body,HashAlgorithmName.SHA256))));
    LauncherPolicy.Verify(signed,cfg);
    Save(policy.Key,pkg);
    Save(LauncherPolicy.Channel,signed,true);
    Console.WriteLine($"Signed launcher {version}, minimum {args[5]}, bytes {pkg.Length}.");
    return;
}
if (args[0]=="pack")
{
    var catalog=GamePack.Create(Path.GetFullPath(args[3]),root,version,false);
    var files=catalog.Files;
    var pieces=catalog.Pieces;
    Console.WriteLine($"Files={files.Length} unique chunks={pieces.Count} download={catalog.DownloadBytes} installed={catalog.InstallBytes} reserve={catalog.RequiredBytes}");
    return;
}
if(args[0]!="seal") throw new ArgumentException("Unknown operation.");
var config=Check.Read<BuildConfig>(File.ReadAllBytes(args[3]));
var package=$"launcher/{version}/LumiWorldSetup.exe";
var data=Check.Read<Catalog>(File.ReadAllBytes(Target(manifest)));
data.Validate();
if (data.Version!=version) throw new InvalidDataException("Wrong manifest.");
Save(package,File.ReadAllBytes(args[4]));
using var signingKey=CngKey.Open(config.Preview ? "LumiWorld.LocalPreview.v1" : "LumiWorld.Distribution.v1");
using var ecdsa=new ECDsaCng(signingKey);
byte[] payload=Check.Encode(new ReleaseInfo(version,Check.FileSha(Target(manifest)),data.DownloadBytes,
    data.InstallBytes,data.RequiredBytes,package,new FileInfo(Target(package)).Length,Check.FileSha(Target(package)),
    DateTime.Today.ToString("yyyy-MM-dd"),File.ReadAllText(args[5]).Trim(),config.Preview,
    args.Length>6?args[6]:null,args.Length>7 && args[7]=="login"));
var envelope=Check.Encode(new Envelope(Convert.ToBase64String(payload),
    Convert.ToBase64String(ecdsa.SignData(payload, HashAlgorithmName.SHA256))));
var info=Check.Verify(envelope,config);
Save("channels/stable.json",envelope,true);
Console.WriteLine($"Setup={info.InstallerBytes} SHA256={info.InstallerHash}");
