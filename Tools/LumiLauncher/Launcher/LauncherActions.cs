using System.IO;
using System.Windows;
using Velopack;
using Velopack.Sources;

namespace LumiWorld.Launcher;

public partial class MainWindow
{
    void RefreshAccount()
    {
        AccountButton.Content=account.Username==null?"Đăng nhập":"Đăng xuất · "+account.Username;
        AccountButton.ToolTip=account.Username==null?"Dùng tài khoản LumiWorld":"Kết thúc phiên trên launcher";
    }
    void AccountClick(object sender,RoutedEventArgs e)
    {
        if(account.Username!=null)account.Forget();
        else new AccountWindow(account){Owner=this}.ShowDialog();
        RefreshAccount();
    }

    async Task<bool> UpdateLauncher(CancellationToken ct)
    {
        Show(Mode.Running,"Đang kiểm tra","Đang kiểm tra launcher…","Phiên bản "+BuildVersion);
        var policy=await updater!.Read(ct);
        if(BuildVersion>=Version.Parse(policy.Version))return false;
        bool required=BuildVersion<Version.Parse(policy.Minimum);
        Show(Mode.Running,"Đang cập nhật","Đang tải launcher "+policy.Version,
            required?"Cần nâng cấp trước khi chơi.":"Launcher sẽ tự mở lại.");
        var dir=await updater.Stage(policy,p=>Dispatcher.InvokeAsync(()=>Bar.Value=p),ct);
        var manager=new UpdateManager(new SimpleFileSource(new DirectoryInfo(dir)));
        if(!manager.IsInstalled || manager.AppId!=policy.PackageId)
            throw new IOException("Hãy mở launcher từ bộ cài LumiWorld để cập nhật.");
        var update=await manager.CheckForUpdatesAsync();
        if(update==null || update.TargetFullRelease.FileName!=policy.Name)
            throw new InvalidDataException("Không tìm được đúng gói launcher đã xác minh.");
        Status.Text="Đang cài launcher "+policy.Version;
        await manager.DownloadUpdatesAsync(update,null,ct);
        ct.ThrowIfCancellationRequested();
        manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
        return true;
    }
}
