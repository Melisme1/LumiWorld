using System.Net.Http;
using System.Security.Cryptography;
using ZstdSharp;

namespace Lumi.Distribution;

public sealed class GameNotReleasedException() : HttpRequestException("Game chưa phát hành.");
public record Transfer(string Phase, long Done, long Total);
public sealed partial class Installer(HttpClient http, BuildConfig config, string? local=null, Version? launcherVersion=null)
{
    private async Task<byte[]> Fetch(string key, int limit, CancellationToken ct)
    {
        var url = new Uri(new Uri(config.GameOrigin ?? config.Origin),key);
        if (url.Scheme != "https" && !(config.Preview && url.IsLoopback))
            throw new InvalidDataException("Địa chỉ tải không hợp lệ.");
        using var response = await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);
        if(config.GameOrigin!=null && key=="channels/stable.json" &&
            response.StatusCode==System.Net.HttpStatusCode.NotFound)throw new GameNotReleasedException();
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(limit,ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
    public async Task<(ReleaseInfo Release,Catalog Catalog)> Discover(CancellationToken ct)
    {
        byte[] signed,bytes;
        ReleaseInfo info;
        bool remote=true;
        string cache = Path.Combine(local??"", "latest.signed");
        try
        {
            signed=await Fetch("channels/stable.json",128*1024,ct);
            info=Check.Verify(signed,config);
            if(info.MinimumLauncher!=null && (launcherVersion==null || launcherVersion<Version.Parse(info.MinimumLauncher)))
                throw new InvalidDataException("Cần cập nhật launcher lên "+info.MinimumLauncher+" trước khi đọc gói game.");
            bytes=await Fetch($"manifests/{info.Version}.json",32*1024*1024,ct);
        }
        catch(Exception ex) when(local!=null && File.Exists(cache) && !ct.IsCancellationRequested &&
            ex is HttpRequestException or TaskCanceledException)
        {
            remote=false;
            signed=await File.ReadAllBytesAsync(cache,ct);
            info=Check.Verify(signed,config);
            bytes=await File.ReadAllBytesAsync(Path.Combine(local,info.ManifestHash+".catalog"),ct);
        }
        if(info.MinimumLauncher!=null && (launcherVersion==null || launcherVersion<Version.Parse(info.MinimumLauncher)))
            throw new InvalidDataException("Cần cập nhật launcher lên "+info.MinimumLauncher+".");
        var catalog=Validate(new Receipt(signed,bytes)).Catalog;
        if (remote && local!=null)
        {
            Directory.CreateDirectory(local);
            await File.WriteAllBytesAsync(Path.Combine(local,info.ManifestHash+".catalog"),bytes,ct);
            await File.WriteAllBytesAsync(cache+".tmp",signed,ct);
            File.Move(cache+".tmp",cache,true);
        }
        return (info,catalog);
    }
    public static string Destination(string root, ReleaseInfo info) =>
        Path.Combine(root,"releases",info.Version+"-"+info.ManifestHash[..12]);

    public static bool Verify(string path, Catalog catalog, Action<Transfer> report, CancellationToken ct)
    {
        if (!Directory.Exists(path)) return false;
        Check.NoLinks(path);
        long done=0;
        foreach(var file in catalog.Files)
        {
            ct.ThrowIfCancellationRequested();
            var target=Path.Combine(path,file.Path);
            Check.NoLinks(target);
            if (!File.Exists(target) || new FileInfo(target).Length!=file.Length || Check.FileSha(target)!=file.Hash)
                return false;
            report(new("Đang kiểm tra",done+=file.Length,catalog.InstallBytes));
        }
        return true;
    }
    record Source(string Path,long Offset);

    static Dictionary<string,Source> FindSources(string path, Catalog source, HashSet<string> needed,
        Action<Transfer> report, CancellationToken ct)
    {
        var result=new Dictionary<string,Source>();
        if(needed.Count==0 || !Directory.Exists(path))return result;
        var buffer=new byte[Check.Chunk];
        long done=0;
        foreach(var file in source.Files)
        {
            var input=Path.Combine(path,file.Path);
            Check.NoLinks(input);
            if(!File.Exists(input) || !file.Parts.Any(needed.Contains)) continue;
            using var stream=File.OpenRead(input);
            long offset=0;
            foreach(var id in file.Parts)
            {
                ct.ThrowIfCancellationRequested();
                int size=source.Pieces[id].Length;
                if(offset+size>stream.Length)break;
                if(needed.Contains(id) && !result.ContainsKey(id))
                {
                    stream.Position=offset;
                    stream.ReadExactly(buffer,0,size);
                    if(Convert.ToHexStringLower(SHA256.HashData(buffer.AsSpan(0,size)))==id)
                        result.Add(id,new(input,offset));
                }
                offset+=size;
                report(new("Đang đối chiếu",done+=size,source.InstallBytes));
            }
        }
        return result;
    }

    public async Task Install(string root, ReleaseInfo info, Catalog catalog, Action<Transfer> report,
        CancellationToken ct, string? expectedCurrent=null)
    {
        catalog.Validate();
        if (!trusted.TryGetValue(info.ManifestHash,out var receipt) || Check.Verify(receipt.Channel,config)!=info ||
            Check.Sha(Check.Encode(catalog))!=info.ManifestHash)
            throw new InvalidDataException("Bản phát hành chưa được xác thực.");
        root=Path.GetFullPath(root);
        using var guard=Lock(root);
        var current=ReadState(root)?.Current;
        if (expectedCurrent!=null && current?.Release.ManifestHash!=expectedCurrent)
            throw new InvalidDataException("Bản cài đã thay đổi. Vui lòng kiểm tra lại.");
        bool repair=current?.Release.ManifestHash==info.ManifestHash;
        if(current!=null && !repair && Version.Parse(info.Version)<=Version.Parse(current.Release.Version))
            throw new InvalidDataException("Dùng chức năng quay lại để khôi phục bản trước.");
        var target=Destination(root,info);
        var cache=Path.Combine(root,".lumi-cache");
        Check.NoLinks(target);
        RequireClosed(root,current?.Release,info);
        var broken=new List<GameFile>();
        long checkedBytes=0;
        foreach(var file in catalog.Files)
        {
            ct.ThrowIfCancellationRequested();
            var path=Path.Combine(target,file.Path);
            Check.NoLinks(path);
            if(!File.Exists(path) || new FileInfo(path).Length!=file.Length || Check.FileSha(path)!=file.Hash)
                broken.Add(file);
            report(new("Đang kiểm tra",checkedBytes+=file.Length,catalog.InstallBytes));
        }
        var needed=broken.SelectMany(f=>f.Parts).ToHashSet();
        var sources=FindSources(target,catalog,needed,report,ct);
        needed.ExceptWith(sources.Keys);
        if(!repair && current!=null)
        {
            var reused=FindSources(Destination(root,current.Release),current.Catalog,needed,report,ct);
            foreach(var pair in reused)sources.Add(pair.Key,pair.Value);
            needed.ExceptWith(reused.Keys);
        }
        long outputBytes=broken.Sum(f=>f.Length);
        string PiecePath(Piece p) => Path.Combine(cache,p.PackedHash+".zst");
        var pending=new List<Piece>();
        foreach (var p in needed.Select(id=>catalog.Pieces[id]))
        {
            ct.ThrowIfCancellationRequested();
            var path=PiecePath(p);
            Check.NoLinks(path);
            if (!File.Exists(path)||new FileInfo(path).Length!=p.PackedLength||Check.FileSha(path)!=p.PackedHash)
                pending.Add(p);
        }
        long total=pending.Sum(p=>(long)p.PackedLength);
        if(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace < total+outputBytes+128L*1024*1024)
            throw new IOException("Ổ đĩa không đủ dung lượng trống để cài game.");
        long loaded=0;
        report(new("Đang tải",0,total));
        await Parallel.ForEachAsync(pending,new ParallelOptions { MaxDegreeOfParallelism=4,CancellationToken=ct },
            async (piece,token) =>
        {
            for (int attempt=1;;attempt++)
            {
                try
                {
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(60));
                    var bytes=await Fetch(piece.Key,piece.PackedLength,timeout.Token);
                    if (bytes.Length!=piece.PackedLength||Check.Sha(bytes)!=piece.PackedHash)
                        throw new InvalidDataException("Mảnh tải về bị hỏng.");
                    string final=PiecePath(piece);
                    string temp=final+"."+Guid.NewGuid().ToString("N");
                    try
                    {
                        await File.WriteAllBytesAsync(temp,bytes,token);
                        File.Move(temp,final,true);
                    }
                    finally { File.Delete(temp); }
                    report(new("Đang tải",Interlocked.Add(ref loaded,bytes.Length),total));
                    break;
                }
                catch(Exception ex) when (attempt<3 && !token.IsCancellationRequested &&
                    ex is HttpRequestException or InvalidDataException or TaskCanceledException)
                { await Task.Delay(attempt*650,token); }
            }
        });
        string staging=Path.Combine(root,".install-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        using var decoder=new Decompressor();
        var buffer=new byte[Check.Chunk];
        long written=0;
        try
        {
            foreach (var file in broken)
            {
                ct.ThrowIfCancellationRequested();
                string output=Path.Combine(staging,file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                using var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                foreach (string id in file.Parts)
                {
                    ct.ThrowIfCancellationRequested();
                    var piece=catalog.Pieces[id];
                    int n=piece.Length;
                    if(sources.TryGetValue(id,out var source))
                    {
                        Check.NoLinks(source.Path);
                        using var input=File.OpenRead(source.Path);
                        input.Position=source.Offset;
                        input.ReadExactly(buffer,0,n);
                    }
                    else
                    {
                        byte[] packed=File.ReadAllBytes(PiecePath(piece));
                        if (Check.Sha(packed)!=piece.PackedHash) throw new InvalidDataException("Mảnh lưu tạm bị hỏng.");
                        n=decoder.Unwrap(packed,buffer.AsSpan(0,piece.Length));
                    }
                    if (n!=piece.Length || Convert.ToHexStringLower(SHA256.HashData(buffer.AsSpan(0,n)))!=id)
                        throw new InvalidDataException("Dữ liệu giải nén không hợp lệ.");
                    stream.Write(buffer,0,n);
                    hash.AppendData(buffer,0,n);
                    report(new("Đang cài",written+=n,outputBytes));
                }
                if (stream.Length!=file.Length || Convert.ToHexStringLower(hash.GetHashAndReset())!=file.Hash)
                    throw new InvalidDataException("File cài đặt sai SHA-256.");
            }
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (Directory.Exists(target))
            {
                RequireClosed(root,current?.Release,info);
                foreach(var file in broken)
                {
                    var dest=Path.Combine(target,file.Path);
                    Check.NoLinks(dest);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Move(Path.Combine(staging,file.Path),dest,true);
                }
            }
            else Directory.Move(staging,target);
            if(!Verify(target,catalog,report,ct))throw new InvalidDataException("Bản cài chưa hoàn chỉnh.");
            if(!repair)Activate(root,info,current?.Release,ct);
        }
        finally
        {
            // Only the random temporary tree created by this invocation is disposable.
            if (Directory.Exists(staging)) Directory.Delete(staging,true);
        }
        foreach(var piece in needed.Select(id=>catalog.Pieces[id]))
        {
            try { File.Delete(PiecePath(piece)); } catch(IOException) { /* cache is reusable */ }
        }
    }
}
