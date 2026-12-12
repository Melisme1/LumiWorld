using System.Net;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Lumi.Distribution;

internal static class Publisher
{
    // Public reads must also work outside the authenticated S3 API.
    public static async Task Run(string root, string configFile, bool upload)
    {
        var cfg=Check.Read<BuildConfig>(File.ReadAllBytes(configFile));
        const string channel="channels/stable.json";
        var envelope=File.ReadAllBytes(Path.Combine(root,channel));
        var info=Check.Verify(envelope,cfg);
        var manifestKey=$"manifests/{info.Version}.json";
        var manifest=File.ReadAllBytes(Path.Combine(root,manifestKey));
        if(Check.Sha(manifest)!=info.ManifestHash)throw new InvalidDataException("Manifest differs from signed metadata.");
        var catalog=Check.Read<Catalog>(manifest);
        catalog.Validate();
        if (info.Version!=catalog.Version||info.DownloadBytes!=catalog.DownloadBytes||info.InstallBytes!=catalog.InstallBytes)
            throw new InvalidDataException("Catalog out of sync.");
        if (upload && (cfg.Preview || !cfg.Origin.StartsWith("https://",StringComparison.Ordinal)))
            throw new InvalidDataException("Preview builds must stay local.");
        var objects=catalog.Pieces.Values.Select(p=>(Key:p.Key,Hash:p.PackedHash)).ToList();
        objects.Add((manifestKey,info.ManifestHash));
        objects.Add((info.Installer,info.InstallerHash));
        string? updateHash=null;
        if(cfg.LauncherId!=null)
        {
            var update=File.ReadAllBytes(Path.Combine(root,LauncherPolicy.Channel));
            var policy=LauncherPolicy.Verify(update,cfg);
            updateHash=Check.Sha(update);
            objects.Add((policy.Key,policy.Sha256));
            if(info.MinimumLauncher!=null && Version.Parse(info.MinimumLauncher)>Version.Parse(policy.Version))
                throw new InvalidDataException("Required launcher version not published.");
        }
        foreach(var obj in objects)
        {
            var path=Path.Combine(root,obj.Key);
            Check.NoLinks(path);
            if(Check.FileSha(path)!=obj.Hash)throw new InvalidDataException("Corrupt file "+obj.Key);
        }
        Console.WriteLine($"Verified {objects.Count} local objects and signed channel for {info.Version}.");
        if(!upload)return;

        static string Setting(string key)=>Environment.GetEnvironmentVariable(key) is {Length:>0} v ? v :
            throw new InvalidOperationException($"Missing {key}.");
        string account=Setting("LUMI_R2_ACCOUNT");
        string bucket=Setting("LUMI_R2_BUCKET");
        if (!System.Text.RegularExpressions.Regex.IsMatch(account,"^[a-f0-9]{32}$"))
            throw new InvalidOperationException("Invalid account ID.");
        using var s3=new AmazonS3Client(Setting("LUMI_R2_KEY_ID"),Setting("LUMI_R2_KEY_SECRET"),new AmazonS3Config{
            ServiceURL=$"https://{account}.r2.cloudflarestorage.com",AuthenticationRegion="auto",ForcePathStyle=true
        });
        using var reader=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri(cfg.Origin)};
        async Task Upload(string key,string hash,bool mutable)
        {
            var request=new PutObjectRequest{
                BucketName=bucket, Key=key, FilePath=Path.Combine(root,key),
                ContentType=key.EndsWith(".json")?"application/json":"application/octet-stream",
                DisablePayloadSigning=true, UseChunkEncoding=false
            };
            request.Headers.CacheControl=mutable?"no-store":"public,max-age=31536000,immutable";
            if(!mutable)request.IfNoneMatch="*";
            request.Metadata["sha256"]=hash;
            if (key.EndsWith(".exe")) request.Headers.ContentDisposition="attachment; filename=\"LumiWorldSetup.exe\"";
            try{await s3.PutObjectAsync(request);}
            catch(AmazonS3Exception e) when(!mutable && e.StatusCode==HttpStatusCode.PreconditionFailed)
            { /* existing object must match the public hash below */ }
        }
        async Task VerifyRemote(string key,string hash)
        {
            using var response=await reader.GetAsync(key,HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var stream=await response.Content.ReadAsStreamAsync();
            if(Convert.ToHexStringLower(await SHA256.HashDataAsync(stream))!=hash)
                throw new IOException("Public content mismatch: "+key);
        }
        foreach(var obj in objects)
        {
            bool exists=true;
            try{ await s3.GetObjectMetadataAsync(bucket,obj.Key); }
            catch(AmazonS3Exception ex) when(ex.StatusCode==HttpStatusCode.NotFound){exists=false;}
            if(!exists)await Upload(obj.Key,obj.Hash,false);
            await VerifyRemote(obj.Key,obj.Hash);
        }
        if (Check.FileSha(Path.Combine(root,channel))!=Check.Sha(envelope))throw new IOException("Channel changed while uploading.");
        // Save the previous pointer before switching. No deletes in the bucket.
        using var old=await reader.GetAsync(channel);
        if (old.IsSuccessStatusCode)
        {
            byte[] bytes=await old.Content.ReadAsByteArrayAsync();
            var previous=Check.Verify(bytes,cfg);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(configFile)!,
                $"stable-{previous.Version}-{Check.Sha(bytes)[..12]}.json"),bytes);
        }
        else if(old.StatusCode!=HttpStatusCode.NotFound)old.EnsureSuccessStatusCode();
        if(updateHash!=null)
        {
            if(Check.FileSha(Path.Combine(root,LauncherPolicy.Channel))!=updateHash)
                throw new IOException("Launcher channel changed.");
            await Upload(LauncherPolicy.Channel,updateHash,true);
            await VerifyRemote(LauncherPolicy.Channel,updateHash);
        }
        await Upload(channel,Check.Sha(envelope),true);
        await VerifyRemote(channel,Check.Sha(envelope));
        Console.WriteLine("Verified public release "+info.Version);
    }
}
