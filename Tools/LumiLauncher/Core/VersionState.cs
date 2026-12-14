using System.Diagnostics;

namespace Lumi.Distribution;

public record InstalledVersion(ReleaseInfo Release, Catalog Catalog);
public record GameState(InstalledVersion Current, InstalledVersion? Previous);

public sealed partial class Installer
{
    // Persist the signed channel and exact manifest, independent of the latest online channel.
    private record Receipt(byte[] Channel, byte[] Manifest);
    private record StateFile(Receipt Current, Receipt? Previous);
    private readonly Dictionary<string, Receipt> trusted=new();

    InstalledVersion Validate(Receipt receipt)
    {
        var info=Check.Verify(receipt.Channel,config);
        if (Check.Sha(receipt.Manifest)!=info.ManifestHash)
            throw new InvalidDataException("Danh sách file sai mã SHA-256.");
        var catalog=Check.Read<Catalog>(receipt.Manifest);
        catalog.Validate();
        if (catalog.Version!=info.Version || catalog.DownloadBytes!=info.DownloadBytes ||
            catalog.RequiredBytes!=info.RequiredBytes || catalog.InstallBytes!=info.InstallBytes)
            throw new InvalidDataException("Dữ liệu phiên bản không khớp.");
        trusted[info.ManifestHash]=receipt;
        return new(info,catalog);
    }

    static string Pointer(string root) => Path.Combine(root,".lumi-cache","active.json");

    public GameState? ReadState(string root)
    {
        var path=Pointer(root);
        Check.NoLinks(path);
        if(!File.Exists(path))return null;
        var state=Check.Read<StateFile>(File.ReadAllBytes(path));
        return new(Validate(state.Current), state.Previous==null ? null : Validate(state.Previous));
    }

    static FileStream Lock(string root)
    {
        var path=Path.Combine(root,".lumi-cache","install.lock");
        Check.NoLinks(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }

    static void RequireClosed(string root, params ReleaseInfo?[] releases)
    {
        foreach(var info in releases)
        {
            if(info==null)continue;
            var path=Path.Combine(Destination(root,info),"LumiWorld.exe");
            Check.NoLinks(path);
            if(!File.Exists(path))continue;
            try { using var handle=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None); }
            catch(IOException e){throw new IOException("Hãy đóng game trước khi thay đổi bản cài.",e);}
        }
        foreach(var process in Process.GetProcessesByName("LumiWorld"))
        {
            using(process)
            {
                try
                {
                    string? exe=process.MainModule?.FileName;
                    if(exe!=null && releases.Any(r=>r!=null && string.Equals(Path.GetFullPath(Path.Combine(
                        Destination(root,r),"LumiWorld.exe")),exe,StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Hãy đóng game trước khi thay đổi bản cài.");
                }
                catch(InvalidOperationException) when(process.HasExited) {}
            }
        }
    }

    void Activate(string root, ReleaseInfo next, ReleaseInfo? previous, CancellationToken ct)
    {
        var path=Pointer(root);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            var state=new StateFile(trusted[next.ManifestHash],previous==null?null:trusted[previous.ManifestHash]);
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                file.Write(Check.Encode(state));
                file.Flush(true);
            }
            RequireClosed(root,next,previous);
            ct.ThrowIfCancellationRequested();
            File.Move(temp,path,true);
        }
        finally { File.Delete(temp); }
    }

    public void Rollback(string root, string expectedCurrent, Action<Transfer> report, CancellationToken ct)
    {
        using var guard=Lock(root);
        var state=ReadState(root);
        if(state?.Previous==null || state.Current.Release.ManifestHash!=expectedCurrent)
            throw new InvalidDataException("Bản cài đã thay đổi hoặc chưa có bản trước.");
        var previous=state.Previous;
        RequireClosed(root,state.Current.Release,previous.Release);
        if(!Verify(Destination(root,previous.Release),previous.Catalog,report,ct))
            throw new InvalidDataException("Bản trước không còn nguyên vẹn. Giữ bản đang dùng.");
        Activate(root,previous.Release,null,ct);
    }

    public Process Launch(string root, string expectedCurrent, CancellationToken ct, GameLoginPipe? login=null)
    {
        using var guard=Lock(root);
        var current=ReadState(root)?.Current;
        if(current==null || current.Release.ManifestHash!=expectedCurrent)
            throw new InvalidDataException("Bản cài đã thay đổi. Vui lòng kiểm tra lại.");
        var dir=Destination(root,current.Release);
        RequireClosed(root,current.Release);
        if(!Verify(dir,current.Catalog,_=>{},ct))
            throw new InvalidDataException("Hãy sửa game trước khi chơi.");
        ct.ThrowIfCancellationRequested();
        var start=new ProcessStartInfo(Path.Combine(dir,"LumiWorld.exe")){WorkingDirectory=dir,UseShellExecute=false};
        if(current.Release.LauncherLogin) login?.Attach(start);
        return Process.Start(start)
            ?? throw new IOException("Không mở được LumiWorld.");
    }
}
