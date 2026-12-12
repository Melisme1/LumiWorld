using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Amazon.S3;
using Lumi.Distribution;

internal static class GameCommand
{
    static string Ask(string label)
    {
        Console.Write(label+" ");
        return Console.ReadLine()?.Trim() ?? throw new OperationCanceledException("Đã hủy.");
    }

    static string ChooseBuild()
    {
        string? chosen=null;
        var thread=new Thread(()=>
        {
            using var dialog=new FolderBrowserDialog{
                Description="Chọn thư mục Windows Release có LumiWorld.exe",
                UseDescriptionForTitle=true,ShowNewFolderButton=false
            };
            if(dialog.ShowDialog()==DialogResult.OK)chosen=dialog.SelectedPath;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return chosen ?? throw new OperationCanceledException("Đã hủy chọn thư mục.");
    }

    static string Secret(string variable,string label)
    {
        if(Environment.GetEnvironmentVariable(variable) is {Length:>0} value)return value;
        if(Console.IsInputRedirected)throw new InvalidOperationException("Cần nhập khóa trực tiếp trên máy.");
        Console.Write(label+" (ẩn khi nhập) ");
        var input=new StringBuilder();
        while(true)
        {
            var key=Console.ReadKey(true);
            if(key.Key==ConsoleKey.Enter)break;
            if(key.Key==ConsoleKey.Escape)throw new OperationCanceledException("Đã hủy.");
            if(key.Key==ConsoleKey.Backspace && input.Length>0)input.Length--;
            else if(!char.IsControl(key.KeyChar))input.Append(key.KeyChar);
        }
        Console.WriteLine();
        if(input.Length==0)throw new InvalidOperationException("Thiếu "+label);
        return input.ToString().Trim();
    }

    static void ValidateBuild(string source)
    {
        Check.NoLinks(source);
        foreach(var name in new[]{"LumiWorld.exe","UnityPlayer.dll","LumiWorld_Data/boot.config"})
        {
            var path=Path.Combine(source,name);
            Check.NoLinks(path);
            if(!File.Exists(path) || new FileInfo(path).Length==0)
                throw new InvalidDataException("Thiếu hoặc rỗng: "+name);
        }
        if(Directory.Exists(Path.Combine(source,"Assets")) || Directory.Exists(Path.Combine(source,".git")) ||
            Directory.Exists(Path.Combine(source,"ProjectSettings")))
            throw new InvalidDataException("Chọn thư mục build riêng, không chọn thư mục dự án.");
        if(File.ReadLines(Path.Combine(source,"LumiWorld_Data/boot.config")).Any(line=>
            Regex.IsMatch(line.Trim(),@"^(player-connection-mode=Listen|wait-for-managed-debugger=1|development=1)$",RegexOptions.IgnoreCase)) ||
            File.Exists(Path.Combine(source,"UnityPlayer_s.debug")))
            throw new InvalidDataException("Phát hiện Development Build. Cần bản Windows Release.");
    }

    public static async Task Run(string[] args)
    {
        Console.OutputEncoding=Encoding.UTF8;
        if(!Console.IsInputRedirected)Console.InputEncoding=Encoding.UTF8;
        var cfg=Check.Read<BuildConfig>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"distribution.json")));
        if(cfg.Preview || cfg.MinimumLauncher==null || cfg.GameOrigin==null || cfg.Bucket==null ||
            !Uri.TryCreate(cfg.GameOrigin,UriKind.Absolute,out var origin) || origin.Scheme!="https" ||
            origin.AbsolutePath!="/" || origin.UserInfo!="" || origin.Query!="" || origin.Fragment!="" ||
            origin.Host==new Uri(cfg.Origin).Host || cfg.Origin!=LauncherAccount.Site+"/")
            throw new InvalidOperationException("Sai cấu hình phân phối.");
        Console.WriteLine($"LumiWorld | Game Windows | {cfg.Bucket}\n{cfg.GameOrigin}");
        bool dry=args.Length>0 && args[0]=="--dry-run";
        if(args.Length>0 && (!dry || args.Length is not (1 or 4)))
            throw new ArgumentException("Publish-Game.cmd [--dry-run [folder x.y.z \"notes\"]]");
        bool batch=args.Length==4;
        string source=Path.TrimEndingDirectorySeparator(Path.GetFullPath(batch?args[1]:ChooseBuild()));
        ValidateBuild(source);
        string version=batch?args[2]:Ask("Phiên bản game (x.y.z)");
        Check.Version(version);
        if(Version.Parse(version).ToString(3)!=version)throw new ArgumentException("Dùng dạng 1.2.3, không thêm số 0 ở đầu.");
        string notes=(batch?args[3]:Ask("Nội dung cập nhật")).Trim();
        if(notes.Length is 0 or >2000)throw new ArgumentException("Ghi chú cần từ 1 đến 2000 ký tự.");
        bool login=!batch && Ask("Game đã được kiểm thử nhận vé đăng nhập từ launcher? [y/N]").Equals("y",StringComparison.OrdinalIgnoreCase);
        string output=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LumiWorldPublisher",version+"-"+Guid.NewGuid().ToString("N"));
        string root=Path.Combine(output,"feed");
        Console.WriteLine($"Nguồn {source}\nThư mục đóng gói {output}\nĐang nén và kiểm tra…");
        var catalog=GamePack.Create(source,root,version,true);
        var info=new ReleaseInfo(version,Check.FileSha(Path.Combine(root,$"manifests/{version}.json")),
            catalog.DownloadBytes,catalog.InstallBytes,catalog.RequiredBytes,null,0,null,
            DateTime.Today.ToString("yyyy-MM-dd"),notes,false,cfg.MinimumLauncher,login);
        Console.WriteLine($"Game {version} | {catalog.Files.Length} file | {catalog.Pieces.Count} mảnh | {catalog.DownloadBytes:N0} byte nén");
        Console.WriteLine($"Ghi chú: {notes}\nĐăng nhập chung: {(login?"có":"không")}\nĐích: {cfg.Bucket} | {cfg.GameOrigin}");
        if(!dry)
        {
            if(Console.IsInputRedirected)throw new InvalidOperationException("Chỉ xác nhận phát hành tại máy.");
            dry=Ask($"Nhập PHAT HANH {version} để đưa bản Release lên R2. Enter chỉ kiểm tra cục bộ.")!="PHAT HANH "+version;
        }
        using var privateKey=dry?null:CngKey.Open("LumiWorld.Distribution.v1");
        using var signing=dry?ECDsa.Create(ECCurve.NamedCurves.nistP256):new ECDsaCng(privateKey!);
        string actual=Convert.ToBase64String(signing.ExportSubjectPublicKeyInfo());
        if(dry)cfg=cfg with {PublicKey=actual};
        else if(cfg.PublicKey!=actual)throw new InvalidOperationException("Sai khóa phát hành trên máy.");
        var payload=Check.Encode(info);
        var signed=Check.Encode(new Envelope(Convert.ToBase64String(payload),
            Convert.ToBase64String(signing.SignData(payload,HashAlgorithmName.SHA256))));
        Directory.CreateDirectory(Path.Combine(root,"channels"));
        File.WriteAllBytes(Path.Combine(root,Publisher.Channel),signed);
        var plan=Publisher.CheckLocal(root,cfg);
        if(dry)
        {
            File.WriteAllBytes(Path.Combine(output,"test-config.json"),Check.Encode(cfg));
            Console.WriteLine("DRY RUN OK. Dùng khóa thử, không kết nối R2 và không phát hành.");
            return;
        }

        using var reader=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=origin};
        var launcher=LauncherPolicy.Verify(await reader.GetByteArrayAsync(new Uri(new Uri(cfg.Origin),LauncherPolicy.Channel)),cfg);
        if(launcher.WaitingForGame || Version.Parse(launcher.Version)<Version.Parse(cfg.MinimumLauncher))
            throw new InvalidOperationException("Launcher trên Vercel chưa sẵn sàng.");
        string account=Environment.GetEnvironmentVariable("LUMI_R2_ACCOUNT")??Ask("Cloudflare Account ID");
        if(!Regex.IsMatch(account,@"\A[a-f0-9]{32}\z"))throw new InvalidOperationException("Sai Account ID.");
        using var s3=new AmazonS3Client(Secret("LUMI_R2_KEY_ID","Access Key ID"),
            Secret("LUMI_R2_KEY_SECRET","Secret Access Key"),new AmazonS3Config{
                ServiceURL=$"https://{account}.r2.cloudflarestorage.com",AuthenticationRegion="auto",ForcePathStyle=true
            });
        await Publisher.UploadGame(root,cfg,plan,s3,reader);
    }
}
