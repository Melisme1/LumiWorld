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
    async void AccountClick(object sender,RoutedEventArgs e)
    {
        if(account.Username!=null)
        {
            AccountButton.IsEnabled=false;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                if(!await account.Logout(timeout.Token))
                    MessageBox.Show(this,"Đã thoát trên máy. Chưa xác nhận được đăng xuất trên máy chủ.","LumiWorld");
            }
            finally { AccountButton.IsEnabled=true; }
        }
        else new AccountWindow(account){Owner=this}.ShowDialog();
        RefreshAccount();
    }

    void ShowWaiting()
    {
        Notes.Text="Bạn đã cài xong launcher. Khi LumiWorld phát hành, hãy mở lại launcher hoặc bấm Kiểm tra lại để cài game.";
        VersionLabel.Text="Launcher "+BuildVersion;
        Show(Mode.Retry,"Kiểm tra lại","Game chưa phát hành","Bạn chưa cần tải thêm dữ liệu.");
    }

    async Task<bool> UpdateLauncher(CancellationToken ct)
    {
        Show(Mode.Running,"Đang kiểm tra","Đang kiểm tra launcher…","Phiên bản "+BuildVersion);
        var policy=await updater!.Read(ct);
        if(policy.WaitingForGame && BuildVersion>=Version.Parse(policy.Version))
        {
            ShowWaiting();
            return true;
        }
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
