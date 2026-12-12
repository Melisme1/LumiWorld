using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace Lumi.Distribution;

public record LauncherPolicy(string PackageId,string Version,string Minimum,bool Preview,long Size,string Sha256,string Sha1,
    bool WaitingForGame=false,string? UpdateOrigin=null)
{
    public string Name=>$"{PackageId}-{Version}-full.nupkg";
    public string Key=>"updates/"+Name;
    public const string Channel="channels/launcher.json";
    public static LauncherPolicy Verify(byte[] envelope,BuildConfig config)
    {
        var p=Check.Read<LauncherPolicy>(Check.OpenEnvelope(envelope,config));
        Check.Version(p.Version);
        Check.Version(p.Minimum);
        Check.Hash(p.Sha256);
        Check.Relative(p.Name);
        if(p.PackageId!=config.LauncherId || p.Preview!=config.Preview || p.Size is <=0 or > 536870912
            || System.Version.Parse(p.Minimum)>System.Version.Parse(p.Version) || p.Sha1.Length!=40 ||
            !p.Sha1.All(Uri.IsHexDigit))throw new InvalidDataException("Sai kênh cập nhật launcher.");
        if(p.UpdateOrigin!=null && (p.Preview || p.WaitingForGame ||
            !Uri.TryCreate(p.UpdateOrigin,UriKind.Absolute,out var origin) ||
            origin.Scheme!=Uri.UriSchemeHttps || origin.IsLoopback || origin.HostNameType!=UriHostNameType.Dns ||
            origin.UserInfo!="" || origin.AbsolutePath!="/" || origin.Query!="" || origin.Fragment!="" || !origin.IsDefaultPort))
            throw new InvalidDataException("Địa chỉ cập nhật launcher không hợp lệ.");
        return p;
    }
    public byte[] Feed()=>JsonSerializer.SerializeToUtf8Bytes(new {Assets=new[]{
        new {PackageId,Version,Type="Full",FileName=Name,SHA1=Sha1,SHA256=Sha256.ToUpperInvariant(),Size}}});
}

public sealed class LauncherUpdates(HttpClient client, BuildConfig config,string local)
{
    Uri Url(string key)
    {
        var u=new Uri(new Uri(config.Origin),key);
        if(u.Scheme!="https" && !(config.Preview && u.IsLoopback))throw new InvalidDataException("Kho tải không hợp lệ.");
        return u;
    }

    public async Task<LauncherPolicy> Read(CancellationToken ct)
    {
        Directory.CreateDirectory(local);
        string cache=Path.Combine(local,"launcher.signed");
        Check.NoLinks(cache);
        var old=File.Exists(cache)?LauncherPolicy.Verify(await File.ReadAllBytesAsync(cache,ct),config):null;
        byte[] data;
        try
        {
            using var response=await client.GetAsync(Url(LauncherPolicy.Channel),HttpCompletionOption.ResponseHeadersRead,ct);
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(128*1024,ct);
            data=await response.Content.ReadAsByteArrayAsync(ct);
        }
        catch(Exception e) when(old!=null && !ct.IsCancellationRequested && e is HttpRequestException or TaskCanceledException)
        {return old;}
        var next=LauncherPolicy.Verify(data,config);
        if(old!=null && (Version.Parse(next.Version)<Version.Parse(old.Version) ||
            Version.Parse(next.Minimum)<Version.Parse(old.Minimum) || next.Version==old.Version && next.Sha256!=old.Sha256))
            throw new InvalidDataException("Kênh launcher cũ hơn bản đã xác minh.");
        string tmp=cache+"."+Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(tmp,data,ct);
        File.Move(tmp,cache,true);
        return next;
    }

    public async Task<string> Stage(LauncherPolicy policy,Action<int> progress,CancellationToken ct)
    {
        string dir=Path.Combine(local,"updates",policy.Sha256);
        var path=Path.Combine(dir,policy.Name);
        var index=Path.Combine(dir,"releases.win.json");
        Check.NoLinks(path);
        Check.NoLinks(index);
        Directory.CreateDirectory(dir);
        var guard=Path.Combine(dir,"update.lock");
        Check.NoLinks(guard);
        using var exclusive=new FileStream(guard,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        if(!File.Exists(path) || Check.FileSha(path)!=policy.Sha256)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".part";
            try
            {
                var source=policy.UpdateOrigin==null ? Url(policy.Key) : new Uri(new Uri(policy.UpdateOrigin),policy.Key);
                using var response=await client.GetAsync(source,HttpCompletionOption.ResponseHeadersRead,ct);
                response.EnsureSuccessStatusCode();
                await using var stream=await response.Content.ReadAsStreamAsync(ct);
                using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    long total=0;
                    var buf=new byte[131072];
                    int count,last=-1;
                    while((count=await stream.ReadAsync(buf,ct))!=0)
                    {
                        total+=count;
                        if(total>policy.Size)throw new InvalidDataException("Sai kích thước gói launcher.");
                        digest.AppendData(buf,0,count);
                        await file.WriteAsync(buf.AsMemory(0,count),ct);
                        int pct=(int)(total*100/policy.Size);
                        if(pct!=last)progress(last=pct);
                    }
                    if(total!=policy.Size || Convert.ToHexStringLower(digest.GetHashAndReset())!=policy.Sha256)
                        throw new InvalidDataException("Gói launcher chưa đủ hoặc sai SHA-256.");
                    file.Flush(true);
                }
                ct.ThrowIfCancellationRequested();
                File.Move(temp,path,true);
            }
            finally {File.Delete(temp);}
        }
        var tmp=index+"."+Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(tmp,policy.Feed(),ct);
        File.Move(tmp,index,true);
        return dir;
    }
}
