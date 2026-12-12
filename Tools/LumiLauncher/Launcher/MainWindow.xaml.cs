using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Lumi.Distribution;
using Microsoft.Win32;

namespace LumiWorld.Launcher;

public partial class MainWindow : Window
{
    const string SiteUrl=LauncherAccount.Site;
    static readonly Version BuildVersion=Version.Parse(Assembly.GetExecutingAssembly().GetName().Version!.ToString(3));
    LauncherUpdates? updater;
    LauncherAccount account;
    bool updateChecked;
    readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false}) { Timeout=TimeSpan.FromSeconds(45) };
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(30)};
    string settings="", folder="";
    Installer? installer;
    GameState? state;
    InstalledVersion? latest;
    bool newer => state!=null && latest!=null && Version.Parse(latest.Release.Version)>Version.Parse(state.Current.Release.Version);
    CancellationTokenSource? operation;
    bool ready, closing;
    Task<bool>? healthCheck;
    Process? game;
    enum Mode { Retry, Install, Play, Pause, Running }
    Mode mode;
    public MainWindow()
    {
        InitializeComponent();
        Title="LumiWorld Launcher "+BuildVersion;
        account=new LauncherAccount(http);
        Loaded+=async (_,_)=>{
            try
            {
                using var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("feed.json")
                    ?? throw new InvalidDataException("Thiếu cấu hình kho phát hành. Hãy dùng bộ cài chính thức.");
                using var data=new MemoryStream();
                src.CopyTo(data);
                var config=Check.Read<BuildConfig>(data.ToArray());
                
                var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string name=config.Preview ? "LumiWorldPreview" : "LumiWorld";
                if(config.Preview && new Uri(config.Origin).Port==18422) name="LumiWorldPatchPreview";
                if(config.Preview && config.LauncherId=="LumiWorld.LoginPreview") name="LumiWorldLoginPreview";
                settings=Path.Combine(local,name+"Settings","folder.txt");
                if(config.LauncherId!=null)updater=new LauncherUpdates(http,config,Path.GetDirectoryName(settings)!);
                installer=new Installer(http,config,Path.GetDirectoryName(settings),BuildVersion);
                folder=File.Exists(settings) ? File.ReadAllText(settings) : Path.Combine(local,"Games",name);
                if(config.Preview) Edition.Text="THỬ NỘI BỘ   •   WINDOWS 64 BIT";
                Location.Text=folder;
                Location.ToolTip=folder;
                _=CheckServer();
                timer.Tick+=async (_,_)=>await CheckServer();
                timer.Start();
                await Inspect();
            }
            catch(Exception ex){ Error(ex); }
        };
        Closing+=(_,e)=>{
            if(operation==null)return;
            closing=true;
            e.Cancel=true;
            operation.Cancel();
        };
        Closed+=(_,_)=>{timer.Stop();http.Dispose();};
    }
    static string Size(long n) => n<1024 ? $"{n} B" : n<1_000_000 ? $"{n/1024d:0.0} KiB" : n>=1_000_000_000 ? $"{n/1e9:0.00} GB" : $"{n/1e6:0.0} MB";
    Task<bool> CheckServer() => healthCheck is {IsCompleted:false} ? healthCheck : healthCheck=ReadHealth();
    async Task<bool> ReadHealth()
    {
        bool online=false;
        try
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var result=await http.GetByteArrayAsync(SiteUrl+"/health",timeout.Token);
            online=System.Text.Json.JsonDocument.Parse(result).RootElement.GetProperty("status").GetString()=="ok";
        }
        catch(Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or KeyNotFoundException){}

        Dot.Fill=new SolidColorBrush(online ? Color.FromRgb(87,225,178):Color.FromRgb(255,174,95));
        Health.Text=online?"Máy chủ đang hoạt động":"Chưa kết nối máy chủ game";
        return online;
    }
    void Show(Mode next,string action,string title,string detail)
    {
        mode=next;
        Status.Text=title; Status.ToolTip=title;
        Detail.Text=detail; Detail.ToolTip=detail;
        Primary.Content=action;
        Primary.IsEnabled=next!=Mode.Running;
        Choose.IsEnabled=updateChecked && next is Mode.Play or Mode.Install or Mode.Retry;
        AccountButton.IsEnabled=Choose.IsEnabled;
        Restore.IsEnabled=Repair.IsEnabled=UpdateGame.IsEnabled=Choose.IsEnabled;
    }
    void Error(Exception ex)
    {
        string line=ex is HttpRequestException or OperationCanceledException
            ? "Kiểm tra kết nối mạng và thử lại." : ex.Message;
        Show(Mode.Retry,"Thử lại","Không thể hoàn tất",line);
    }
    void FinishAction()
    {
        operation?.Dispose();
        operation=null;
        if(closing) Close();
    }
    void Offer()
    {
        var release=state?.Current.Release ?? latest?.Release;
        Repair.Visibility=state!=null && ready ? Visibility.Visible:Visibility.Collapsed;
        UpdateGame.Visibility=newer && ready ? Visibility.Visible:Visibility.Collapsed;
        Restore.Visibility=state?.Previous!=null ? Visibility.Visible:Visibility.Collapsed;
        Restore.Content="Quay lại "+state?.Previous?.Release.Version;
        UpdateGame.Content="Cập nhật "+latest?.Release.Version;
        if(release==null)return;
        VersionLabel.Text="Phiên bản "+release.Version+"   •   "+release.Date;
        Notes.Text=release.Notes;
        Bar.Value=ready?100:0;
        if(ready) Show(Mode.Play,"Chơi  ▶",newer?"Có bản cập nhật "+latest!.Release.Version:"Sẵn sàng khám phá",
            Size(release.InstallBytes)+"  •  Đã kiểm tra bản cài");
        else if(state!=null)Show(Mode.Install,"Sửa game","Bản cài thiếu file hoặc bị hỏng","Chỉ tải lại phần cần sửa.");
        else Show(Mode.Install,"Cài game","Tải "+Size(release.DownloadBytes),
            $"Sau khi cài {Size(release.InstallBytes)}   •   Cần trống {Size(release.RequiredBytes)}");
    }
    async Task Inspect()
    {
        if(operation!=null||installer==null)return;
        operation=new();
        var ct=operation.Token;
        try
        {
            if(!updateChecked)
            {
                if(updater!=null && await UpdateLauncher(ct))return;
                updateChecked=true;
            }
            state=null; latest=null; ready=false;
            Offer();
            VersionLabel.Text="";
            Show(Mode.Running,"Đang kiểm tra","Đang kiểm tra bản phát hành…","");
            state=await Task.Run(()=>installer.ReadState(folder),ct);
            try
            {
                var (info,catalog)=await installer.Discover(ct);
                latest=new(info,catalog);
            }
            catch(Exception ex) when(state!=null && !ct.IsCancellationRequested &&
                ex is HttpRequestException or TaskCanceledException){}
            if(state==null && latest!=null && Directory.Exists(Installer.Destination(folder,latest.Release)))
            {
                // Adopt a verified installation created before version selection existed.
                if(await Task.Run(()=>Installer.Verify(Installer.Destination(folder,latest.Release),latest.Catalog,_=>{},ct),ct))
                {
                    await Task.Run(()=>installer.Install(folder,latest.Release,latest.Catalog,_=>{},ct),ct);
                    state=installer.ReadState(folder);
                }
            }
            if(state!=null)
                ready=await Task.Run(()=>Installer.Verify(Installer.Destination(folder,state.Current.Release),state.Current.Catalog,_=>{},ct),ct);
            Offer();
        }
        catch(Exception ex){ Error(ex); }
        finally {FinishAction();}
    }
    async void ChooseFolder(object sender,RoutedEventArgs e)
    {
        if(operation!=null || settings=="")return;
        var dialog=new OpenFolderDialog {Title="Chọn thư mục chứa game",Multiselect=false};
        if(dialog.ShowDialog(this)!=true)return;
        folder=Path.Combine(dialog.FolderName,"LumiWorld");
        Location.Text=folder;
        Location.ToolTip=folder;
        await Inspect();
    }
    async void Act(object sender,RoutedEventArgs e)
    {
        if(mode==Mode.Pause){Primary.IsEnabled=false; operation?.Cancel(); return;}
        if(operation!=null)return;
        if(mode==Mode.Retry){await Inspect();return;}
        if(installer==null || (latest==null && state==null))return;
        bool rollback=sender==Restore;
        bool update=sender==UpdateGame;
        bool play=sender==Primary && mode==Mode.Play;
        if(play && account.Username!=null && state?.Current.Release.LauncherLogin!=true &&
            MessageBox.Show(this,"Bản game này chưa hỗ trợ đăng nhập chung. Mở màn đăng nhập riêng của game?",
                "LumiWorld",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
        if(rollback && MessageBox.Show(this,"Quay lại bản "+state?.Previous?.Release.Version+
            "? Tệp lưu và cài đặt cá nhân sẽ được giữ nguyên.","LumiWorld",MessageBoxButton.YesNo,
            MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        operation=new();
        var ct=operation.Token;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
            File.WriteAllText(settings,folder);
            if(play)
            {
                Show(Mode.Running,"Đang mở","Đang xác minh game…","Vui lòng chờ trong giây lát.");
                if(!await CheckServer())
                {
                    Show(Mode.Play,"Thử lại","Chưa kết nối được máy chủ","Kiểm tra mạng hoặc đợi máy chủ hoạt động.");
                    return;
                }
                ct.ThrowIfCancellationRequested();
                using var pipe=account.Username!=null && state!.Current.Release.LauncherLogin ? new GameLoginPipe():null;
                game=await Task.Run(()=>installer.Launch(folder,state!.Current.Release.ManifestHash,ct,pipe),ct);
                Show(Mode.Running,"Đang chơi","LumiWorld đang chạy","Thoát trò chơi để mở lại.");
                if(pipe!=null)
                {
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(60));
                    try
                    {
                        var send=pipe.Send(account,game,timeout.Token);
                        var exited=game.WaitForExitAsync(timeout.Token);
                        if(await Task.WhenAny(send,exited)==send)await send;
                    }
                    catch(Exception)
                    {
                        Detail.Text="Không chuyển được phiên. Đăng nhập trực tiếp trong game.";
                        RefreshAccount();
                    }
                    finally {timeout.Cancel();}
                }
                game.EnableRaisingEvents=true;
                game.Exited+=(_,_)=>Dispatcher.InvokeAsync(Offer);
                if(game.HasExited) Offer();
                return;
            }
            Show(Mode.Pause,"Tạm dừng","Đang kiểm tra dữ liệu…","Giữ nguyên bản hiện tại cho tới khi xác minh xong.");
            var before=state?.Current.Release.ManifestHash;
            var elapsed=Stopwatch.StartNew();
            long last=-300;
            void Report(Transfer t)
            {
                lock(elapsed)
                {
                    if(elapsed.ElapsedMilliseconds-last<180 && t.Done<t.Total)return;
                    last=elapsed.ElapsedMilliseconds;
                    var speed=t.Done/Math.Max(elapsed.Elapsed.TotalSeconds,.1);
                    Dispatcher.InvokeAsync(()=>{
                        if(mode!=Mode.Pause)return;
                        Bar.Value=t.Total==0?0:100d*t.Done/t.Total;
                        Status.Text=$"{t.Phase}   {Bar.Value:0}%";
                        Detail.Text=$"{Size(t.Done)} / {Size(t.Total)}   •   Còn {Size(t.Total-t.Done)}"+
                            (t.Phase=="Đang tải" ? $"   •   {Size((long)speed)}/s" : "");
                    });
                }
            }
            if(rollback)await Task.Run(()=>installer.Rollback(folder,before!,Report,ct),ct);
            else
            {
                var chosen=(update?latest:state?.Current??latest)!;
                await Task.Run(()=>installer.Install(folder,chosen.Release,chosen.Catalog,Report,ct,before),ct);
            }
            state=installer.ReadState(folder);
            ready=true;
            Offer();
            Status.Text=rollback?"Đã khôi phục "+state!.Current.Release.Version : update?"Đã cập nhật "+state!.Current.Release.Version :
                before!=null?"Đã kiểm tra và sửa game":"Cài đặt hoàn tất";
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested)
        {
            if(state==null)Show(Mode.Install,"Tiếp tục","Đã tạm dừng","Các mảnh tải xong đã được lưu trên máy.");
            else {Offer();Status.Text="Đã tạm dừng";Detail.Text="Chọn lại thao tác để tiếp tục từ các mảnh đã lưu.";}
        }
        catch(Exception ex){Error(ex);}
        finally {FinishAction();}
    }
    static void Open(string path)=>Process.Start(new ProcessStartInfo(SiteUrl+path){UseShellExecute=true});
    async void CopyAddress(object sender,RoutedEventArgs e)
    {
        try { Clipboard.SetText(SiteUrl); CopyServer.Content="Đã sao chép"; }
        catch(System.Runtime.InteropServices.COMException){CopyServer.Content="Thử sao chép lại";}
        await Task.Delay(1800);
        CopyServer.Content="Sao chép link server";
    }
    void Site(object sender,RoutedEventArgs e)=>Open("/");
    void Guide(object sender,RoutedEventArgs e)=>Open("/huong-dan/");
}
