using System.Net;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Lumi.Distribution;

internal static class Publisher
{
    public const string Channel="channels/stable.json";
    internal record Plan(ReleaseInfo Game,byte[] Signed,List<(string Key,string Hash)> Objects);

    public static Plan CheckLocal(string root,BuildConfig cfg)
    {
        var envelope=File.ReadAllBytes(Path.Combine(root,Channel));
        var info=Check.Verify(envelope,cfg);
        var manifestKey=$"manifests/{info.Version}.json";
        var manifest=File.ReadAllBytes(Path.Combine(root,manifestKey));
        if(Check.Sha(manifest)!=info.ManifestHash)throw new InvalidDataException("Sai mã manifest.");
        var catalog=Check.Read<Catalog>(manifest);
        catalog.Validate();
        if(info.Version!=catalog.Version || info.DownloadBytes!=catalog.DownloadBytes ||
            info.InstallBytes!=catalog.InstallBytes || info.RequiredBytes!=catalog.RequiredBytes)
            throw new InvalidDataException("Dung lượng game không khớp.");
        var objects=catalog.Pieces.Values.Select(p=>(Key:p.Key,Hash:p.PackedHash)).ToList();
        objects.Add((manifestKey,info.ManifestHash));
        if(cfg.GameOrigin==null)
        {
            // Only legacy local test feeds contain an installer.
            objects.Add((info.Installer!,info.InstallerHash!));
            if(cfg.LauncherId!=null)
            {
                var policy=LauncherPolicy.Verify(File.ReadAllBytes(Path.Combine(root,LauncherPolicy.Channel)),cfg);
                objects.Add((policy.Key,policy.Sha256));
                if(info.MinimumLauncher!=null && Version.Parse(info.MinimumLauncher)>Version.Parse(policy.Version))
                    throw new InvalidDataException("Required launcher version not published.");
            }
        }
        foreach(var obj in objects)
        {
            var path=Path.Combine(root,obj.Key);
            Check.NoLinks(path);
            if(Check.FileSha(path)!=obj.Hash)throw new InvalidDataException("File hỏng: "+obj.Key);
        }
        Console.WriteLine($"Đã kiểm tra {objects.Count} file và chữ ký game {info.Version}.");
        return new(info,envelope,objects);
    }

    internal static void CheckVersion(ReleaseInfo current,ReleaseInfo next)
    {
        if(Version.Parse(next.Version)<=Version.Parse(current.Version))
            throw new InvalidOperationException("Cần phiên bản lớn hơn "+current.Version+".");
    }

    internal static async Task UploadGame(string root,BuildConfig cfg,Plan plan,IAmazonS3 s3,HttpClient reader)
    {
        if(cfg.Preview || cfg.GameOrigin==null || string.IsNullOrEmpty(cfg.Bucket) ||
            reader.BaseAddress!=new Uri(cfg.GameOrigin) || reader.BaseAddress.Scheme!="https" ||
            plan.Game.Installer!=null || plan.Objects.Any(o=>!o.Key.StartsWith("chunks/") && !o.Key.StartsWith("manifests/")))
            throw new InvalidOperationException("Kênh tải game không hợp lệ.");
        string bucket=cfg.Bucket;
        string? etag=null;
        try
        {
            using var old=await s3.GetObjectAsync(bucket,Channel);
            using var data=new MemoryStream();
            await old.ResponseStream.CopyToAsync(data);
            var bytes=data.ToArray();
            var previous=Check.Verify(bytes,cfg);
            CheckVersion(previous,plan.Game);
            etag=old.ETag;
            if(string.IsNullOrWhiteSpace(etag))throw new IOException("Thiếu ETag của phiên bản đang chạy.");
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(root)!,
                $"stable-{previous.Version}-{Check.Sha(bytes)[..12]}.json"),bytes);
        }
        catch(AmazonS3Exception e) when(e.StatusCode==HttpStatusCode.NotFound && e.ErrorCode!="NoSuchBucket"){}
        async Task VerifyRemote(string key,string hash)
        {
            using var response=await reader.GetAsync(key,HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var stream=await response.Content.ReadAsStreamAsync();
            if(Convert.ToHexStringLower(await SHA256.HashDataAsync(stream))!=hash)
                throw new IOException("Nội dung công khai không khớp: "+key);
        }
        async Task Put(string key,string hash)
        {
            bool stable=key==Channel;
            var request=new PutObjectRequest{
                BucketName=bucket,Key=key,ContentType=key.EndsWith(".json")?"application/json":"application/octet-stream",
                DisablePayloadSigning=true,UseChunkEncoding=false
            };
            if(stable)request.InputStream=new MemoryStream(plan.Signed,false);
            else request.FilePath=Path.Combine(root,key);
            request.Headers.CacheControl=stable?"no-store":"public,max-age=31536000,immutable";
            if(stable && etag!=null)request.IfMatch=etag;
            else request.IfNoneMatch="*";
            request.Metadata["sha256"]=hash;
            try{await s3.PutObjectAsync(request);}
            catch(AmazonS3Exception e) when(!stable && e.StatusCode==HttpStatusCode.PreconditionFailed)
            { /* A concurrent upload must pass the same public hash check. */ }
        }
        int count=0,sent=0;
        foreach(var obj in plan.Objects)
        {
            try{await s3.GetObjectMetadataAsync(bucket,obj.Key);}
            catch(AmazonS3Exception e) when(e.StatusCode==HttpStatusCode.NotFound)
            {
                await Put(obj.Key,obj.Hash);
                sent++;
            }
            await VerifyRemote(obj.Key,obj.Hash);
            if(++count%25==0 || count==plan.Objects.Count)
                Console.WriteLine($"Đã xác minh {count}/{plan.Objects.Count}, tải mới {sent} file.");
        }
        var digest=Check.Sha(plan.Signed);
        if(Check.FileSha(Path.Combine(root,Channel))!=digest)throw new IOException("Kênh đã thay đổi.");
        await Put(Channel,digest);
        try{await VerifyRemote(Channel,digest);}
        catch(Exception ex){throw new IOException("Đã ghi stable.json nhưng chưa xác minh được qua URL công khai. Kiểm tra trước khi thử lại. "+ex.Message);}
        Console.WriteLine("Đã phát hành và xác minh game "+plan.Game.Version);
    }
}
