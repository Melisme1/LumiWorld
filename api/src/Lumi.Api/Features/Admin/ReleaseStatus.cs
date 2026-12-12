using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lumi.Api.Features.Admin;

// Read only the publisher's public distribution profile. Never use a URL from an admin request.
internal static class ReleaseStatus
{
    private static readonly HttpClient Client=new(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false})
        { Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=131072 };
    private record Package(string State,string? Version=null,string? Minimum=null,long? Bytes=null,
        string? Hash=null,string? Date=null,bool? Login=null,long? Installed=null);
    private record Snapshot(string State,string? Version=null,string? Hash=null,string? Date=null,string? Size=null);
    private static bool Version(string? v)=>v!=null && Regex.IsMatch(v,@"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z");
    private static bool Hash(string? v)=>v!=null && Regex.IsMatch(v,@"\A[0-9a-fA-F]{64}\z");
    private static string Text(JsonElement e,string field)=>e.GetProperty(field).GetString()??"";
    private static JsonElement FileJson(string path)
    {
        if(new FileInfo(path).Length>131072) throw new InvalidDataException();
        return JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(path));
    }

    private static Package Verify(JsonElement envelope,string trustedKey,bool game,bool test=false)
    {
        var payload=Convert.FromBase64String(Text(envelope,"payload"));
        using var signer=ECDsa.Create();
        signer.ImportSubjectPublicKeyInfo(Convert.FromBase64String(trustedKey),out _);
        if(signer.KeySize!=256 || !signer.VerifyData(payload,Convert.FromBase64String(Text(envelope,"signature")),HashAlgorithmName.SHA256))
            return new("invalid");
        var info=JsonSerializer.Deserialize<JsonElement>(payload);
        var version=Text(info,"version");
        var minimum=Text(info,game?"minimumLauncher":"minimum");
        var hash=Text(info,game?"manifestHash":"sha256");
        var bytes=info.GetProperty(game?"downloadBytes":"size").GetInt64();
        if(info.GetProperty("preview").GetBoolean() || !Version(version) || !Version(minimum) || !Hash(hash) || bytes<=0)
            return new("invalid");
        if(!game)
            return Text(info,"packageId")=="LumiWorld.Launcher" && Text(info,"name")==$"LumiWorld.Launcher-{version}-full.nupkg"
                ? new("verified",version,minimum,bytes,hash) : new("invalid");
        var date=Text(info,"date");
        long installed=info.GetProperty("installBytes").GetInt64();
        if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,out _) || installed<=0 ||
            info.TryGetProperty("installer",out var installer) && installer.ValueKind!=JsonValueKind.Null ||
            info.TryGetProperty("installerHash",out var setup) && setup.ValueKind!=JsonValueKind.Null ||
            info.TryGetProperty("installerBytes",out var length) && length.GetInt64()!=0) return new("invalid");
        return new(test?"test":"verified",version,minimum,bytes,hash,date,info.GetProperty("launcherLogin").GetBoolean(),installed);
    }

    private static async Task<byte[]?> Fetch(string root,string path,CancellationToken ct)
    {
        var origin=new Uri(root);
        if(origin.Scheme!="https" || origin.UserInfo!="" || origin.AbsolutePath!="/" || origin.Query!="" || origin.Fragment!="")
            throw new InvalidDataException();
        using var req=new HttpRequestMessage(HttpMethod.Get,new Uri(origin,path));
        req.Headers.CacheControl=new() { NoCache=true };
        using var response=await Client.SendAsync(req,ct);
        if(response.StatusCode==System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    private static async Task<Package> Public(string origin,string key,bool game,CancellationToken ct)
    {
        try
        {
            var data=await Fetch(origin,game?"channels/stable.json":"channels/launcher.json",ct);
            return data==null?new("missing"):Verify(JsonSerializer.Deserialize<JsonElement>(data),key,game);
        }
        catch(HttpRequestException){return new("offline");}
        catch(OperationCanceledException) when(!ct.IsCancellationRequested){return new("offline");}
        catch(Exception) when(!ct.IsCancellationRequested){return new("invalid");}
    }

    private static Package Local(string? root,string key)
    {
        if(string.IsNullOrWhiteSpace(root)) return new("unconfigured");
        try
        {
            var path=new DirectoryInfo(root).EnumerateDirectories()
                .Select(d=>new FileInfo(Path.Combine(d.FullName,"feed","channels","stable.json")))
                .Where(f=>f.Exists).OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
            if(path==null) return new("missing");
            string test=Path.Combine(path.Directory!.Parent!.Parent!.FullName,"test-config.json");
            bool dry=File.Exists(test);
            return Verify(FileJson(path.FullName),dry?Text(FileJson(test),"publicKey"):key,true,dry);
        }
        catch{return new("invalid");}
    }

    // The download page advertises Setup.exe. Its hash differs from that of the update package.
    private static async Task<Snapshot> Website(string origin,CancellationToken ct)
    {
        try
        {
            var data=await Fetch(origin,"tai-game/",ct);
            if(data==null) return new("missing");
            var html=Encoding.UTF8.GetString(data);
            string Field(string id)=>Regex.Match(html,"id=\""+id+"\"[^>]*>([^<]{1,80})<").Groups[1].Value.Trim();
            string version=Field("dlVersion"),hash=Field("dlSha"),size=Field("dlSize"),date=Field("dlDate");
            if(!Version(version)||!Hash(hash)||!Regex.IsMatch(size,@"\A[0-9,. ]{1,16}[KMG]B\z")
                || !Regex.IsMatch(date,@"\A[0-9]{2}/[0-9]{2}/[0-9]{4}\z")
                ||!html.Contains($"href=\"/launcher/{version}/LumiWorldSetup.exe\"")) return new("invalid");
            return new("snapshot",version,hash,date,size);
        }
        catch(Exception) when(!ct.IsCancellationRequested){return new("offline");}
    }

    internal static async Task<IResult> Read(HttpContext http,IConfiguration config,CancellationToken ct)
    {
        http.Response.Headers.CacheControl="no-store";
        try
        {
            string? path=config["AdminReleases:Profile"];
            if(string.IsNullOrWhiteSpace(path)) return Results.Ok(new {state="unconfigured",checkedAt=DateTimeOffset.UtcNow});
            var profile=FileJson(path);
            if(profile.GetProperty("preview").GetBoolean()) throw new InvalidDataException();
            var origin=Text(profile,"origin");
            var key=Text(profile,"publicKey");
            var launcher=Public(origin,key,false,ct);
            var game=Public(Text(profile,"gameOrigin"),key,true,ct);
            var website=Website(origin,ct);
            var local=Local(config["AdminReleases:Local"],key);
            await Task.WhenAll(launcher,game,website);
            var site=await website;
            var update=await launcher;
            var stable=await game;
            string comparison=site.State!="snapshot" || update.State!="verified" ? "unknown"
                : site.Version==update.Version?"match":"different";
            string gameComparison=local.State!="verified" || stable.State!="verified"?"unknown":
                local==stable?"match":"different";
            return Results.Ok(new {state="ready",checkedAt=DateTimeOffset.UtcNow,website=site,launcher=update,
                game=stable,local,comparison,gameComparison});
        }
        catch(Exception) when(!ct.IsCancellationRequested){return Results.Ok(new {state="invalid",checkedAt=DateTimeOffset.UtcNow});}
    }
}
