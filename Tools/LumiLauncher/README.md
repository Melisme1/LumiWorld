# LumiWorld Launcher cho Windows x64

## Bộ cài công khai trước ngày phát hành game

Xem [hướng dẫn phát hành và R2](../../Documentation/Phat-hanh-Launcher-va-R2.md). `Build-LauncherOnly.ps1` tạo bộ cài và kênh chờ ký số. `Prepare-LauncherOnlySite.ps1` nhận bản sao sạch của portal tĩnh trước khi phát hành. Chỉ đưa thư mục public và cấu hình Vercel đã kiểm tra lên web. Không đưa thư mục làm việc, khóa hay bộ thử nội bộ lên web. Bản 0.4.0 dùng kênh Vercel để nhận gói chuyển sang R2 khi game sẵn sàng.

## Dùng bản thử trên máy demo

- Bật server qua `D:\LumiDeploy\Start-LumiWorld.cmd` nếu chưa chạy, chờ READY. Mở shortcut **LumiWorld Preview** trên Desktop. Launcher sẽ kiểm tra bản cài trước khi cho chơi.
- Muốn thử lại trang tải và cài, mở `D:\LumiDeploy\StageC\Start-Preview.cmd`. Trang thử [Tải launcher](http://127.0.0.1:18421/tai-game/) chỉ truy cập được trên máy này. Trang này mô phỏng kho phát hành, không có API tài khoản. Website và API demo thật ở [Vercel](https://lumiworld-tanh.vercel.app).
- Chọn **Chơi** trong bản thử nội bộ. Bản Development cũ mở vào MainMenu. Chọn **Log In** ở góc phải, **Server settings** bên dưới nút Log In, nhập `https://lumiworld-tanh.vercel.app` trước khi đăng nhập. Không dùng bản này để phát hành công khai.
- Thư mục game mặc định là `%LOCALAPPDATA%\Games\LumiWorldPreview`. Launcher lưu đường dẫn và bản sao metadata đã ký ở `%LOCALAPPDATA%\LumiWorldPreviewSettings`. Kho tải nội bộ lắng nghe duy nhất ở 127.0.0.1, cổng 18421. Khởi động lại Windows thì bật lại kho nếu muốn tải thêm. Bản đã cài có thể mở từ dữ liệu đã xác minh khi kho tắt và API game còn hoạt động.

## Thử cập nhật và quay lui

Mở [Start-StageD.cmd](/D:/LumiDeploy/StageD/Start-StageD.cmd) trên máy demo. Lệnh kiểm tra kho nội bộ ở cổng 18422 và mở launcher 0.2.0. Thư mục thử là `D:\LumiDeploy\StageD\play`, cấu hình ở `%LOCALAPPDATA%\LumiWorldPatchPreviewSettings`. Shortcut LumiWorld Preview cũ vẫn dùng kho C ở cổng 18421.

1. Đóng game rồi chọn **Cập nhật 0.1.1**. Launcher giữ 0.1.0 đến khi bản mới đã được xác minh. Nếu tạm dừng, chọn lại thao tác để dùng tiếp các mảnh đã có. Trên máy demo đã có đủ hai bản nên có thể chỉ cần kiểm tra file.
2. Bấm **Sửa game** để quét bản đang chọn. Nếu phát hiện tệp hỏng ngay lúc mở, nút chính chuyển thành **Sửa game**. Tệp ngoài manifest được giữ lại.
3. Bấm **Quay lại 0.1.0** rồi xác nhận. Nếu bản trước thiếu dữ liệu, launcher từ chối chuyển và giữ phiên bản hiện tại. Sau khi quay lại thành công, lần mở tiếp theo vẫn dùng 0.1.0. Muốn quay về 0.1.1 thì chọn cập nhật.

Xem [checklist và log](../../Documentation/Checklist-demo-website.md) để đối chiếu. Chạy `dotnet run --project Tests -c Release` cho bộ kiểm thử nhỏ. Bộ tích hợp `Tests/PatchTest.cs` cố ý làm hỏng tệp. Chỉ chạy trên một kho thử riêng mới có `config/feed.json`, `previous/stable.json` đã ký cho 0.1.0, kho HTTP 18422 chứa cả hai manifest và kênh 0.1.1. Thư mục `play` phải chưa tồn tại khi bắt đầu. Chạy lần lượt `dotnet run --project Tests -c Release -- <thư-mục-thử-mới> <bước>` với `interrupt`, `resume`, `update`, `repair`, `rollback`, `restart`. Không chạy bộ tích hợp trong thư mục người chơi.

## Đăng nhập chung và cập nhật launcher

Trên máy demo, mở [Start-StageE.cmd](/D:/LumiDeploy/StageE/Start-StageE.cmd) để bật kho cổng 18423 và mở **LumiWorld Login Preview**. Hồ sơ này dùng thư mục game `D:\LumiDeploy\StageE\play`. Launcher 0.3.2 giữ nút Đăng nhập và bỏ nút sao chép địa chỉ server. Gói game 0.1.0 vẫn dùng màn đăng nhập riêng. C và D giữ nguyên. Xem [kết quả thử](../../Documentation/Checklist-demo-website.md).

### Phiên đăng nhập

- Launcher đăng nhập qua `POST /api/v1/auth/login`, chỉ giữ JWT trong bộ nhớ. Đăng xuất ở launcher chỉ quên phiên cục bộ. API đăng xuất toàn tài khoản vẫn thu hồi các JWT game và vé chưa đổi.
- Với bản game hỗ trợ, tiến trình con chỉ nhận tên pipe ngẫu nhiên từ biến môi trường. Launcher xác minh tài khoản Windows và PID của tiến trình kết nối rồi gọi `POST /api/v1/auth/launcher/ticket` bằng JWT người chơi. Game nhận vé qua pipe và đổi qua `POST /api/v1/auth/launcher/exchange` để nhận JWT riêng. Không truyền JWT hoặc mật khẩu qua dòng lệnh. Phiên game từ launcher không ghi đè đăng nhập độc lập đã lưu.
- Mã API ở `D:\Lumi\src\Lumi.Api\Features\Auth` và `Program.cs`, ngoài kho Unity. API hiện chạy một tiến trình, lưu hash vé trong bộ nhớ tối đa 60 giây. Khởi động lại làm mất vé đang chờ. Nếu chạy nhiều bản sao API cần kho chung hỗ trợ lấy và xóa vé trong một thao tác.
- Sau khi server demo chạy mã mới, chỉ dùng cờ `-SupportsLauncherLogin` của Build-Launcher.ps1 với bản game đã chứa LauncherLogin. Khi không có cờ, launcher giữ đăng nhập trong game. Cần kiểm tra lại bản Windows đó trên Vercel trước phát hành.

### Kiểm tra phiên bản

Launcher có mã gói cố định, đọc và xác minh chữ ký `channels/launcher.json` trước khi tải manifest game. Gói đầy đủ nằm trong `updates/`. Khi có bản mới, launcher kiểm kích thước và SHA-256 trước khi chuyển cho Velopack cài và khởi động lại. Nếu lỗi, bấm Thử lại. Phiên bản launcher được đóng gói cũng là mức tối thiểu cho bản game mới theo script hiện tại. Mỗi lần thay đổi gói dùng số phiên bản mới. Các launcher C và D cũ chưa có trình tự cập nhật này.

### Kiểm thử

- `dotnet run --project Tests -c Release -- update D:/LumiDeploy/StageE` thử kho nội bộ, tải bị ngắt, khóa tệp, chữ ký và phiên bản tối thiểu.
- `dotnet run --project Tests -c Release -- ticket` chỉ dành cho API thử độc lập trên cổng 18083 với database thử riêng. Bài thử tạo một tài khoản ngẫu nhiên và chờ 62 giây để kiểm tra hết hạn. Không trỏ API thử về database người chơi.
- `Tests/LoginTest.cs` chạy Unity Editor ở batch mode với `LauncherPlayCheck.Begin`, không build game. Tham số sau `unity-login` là đường dẫn Unity.exe, gốc dự án, tệp log và chế độ `direct`, `missing` hoặc `sso`. Chế độ sso dùng tài khoản LauncherQA trên API thử, lấy mật khẩu qua đầu vào chuẩn. Đóng Editor đang mở cùng dự án trước khi chạy.

## Dựng lại bản thử

Cần Windows, .NET SDK 10 trở lên, PowerShell 7.4 trở lên và các asset của dự án Unity trong cùng checkout. Chạy từ thư mục này. Mỗi lần dùng một thư mục đầu ra mới nằm ngoài kho Git. Lệnh dưới chỉ đọc bản Windows đã có. Giữ một kho thử hoạt động trên cổng 18421 tại một thời điểm.

```powershell
dotnet run --project Tests -c Release
$dest = "D:\LumiDeploy\NewPreview"
./Build-Launcher.ps1 -GameDir D:\LumiDemo-20261212 -Version 0.1.0 -LauncherVersion 0.1.1 -Notes D:\LumiDeploy\StageC\notes.txt -Output $dest
./Prepare-PreviewSite.ps1 -Output $dest
./Start-Preview.ps1 -Output $dest
```

`Core` kiểm tra chữ ký ECDSA P-256 và SHA-256 của manifest, mảnh nén, mảnh giải nén và tệp đầy đủ. Mảnh có kích thước tối đa 4 MiB, nén Zstandard. Khi cập nhật, launcher dùng lại mảnh có hash đúng, ghép vào thư mục tạm cùng ổ và kiểm tra trước khi đổi phiên bản. Khi sửa, chỉ thay thế tệp thiếu hoặc hỏng. Tệp `.lumi-cache/active.json` lưu metadata có chữ ký của bản đang dùng và bản trước, được thay thế bằng thao tác đổi tên sau khi ghi xong. Các thư mục phiên bản cũ được giữ lại. Chưa có tự cập nhật launcher hoặc gỡ riêng game.

`Release` dùng khóa CNG theo tài khoản Windows. Khóa riêng của bản thử và kênh phát hành tách riêng, không ghi ra thư mục web. Chỉ đưa thư mục feed đã kiểm tra lên kho tải. Việc ký manifest độc lập với ký Authenticode cho ứng dụng Windows. Bộ cài nội bộ chưa ký Authenticode.

## Khi chủ dự án duyệt phát hành

1. Chọn bản Unity Release Windows x64 đã duyệt. Kiểm tra nội dung thư mục game, loại file nội bộ và chuẩn bị ghi chú phát hành. Chọn máy Windows và tài khoản giữ khóa CNG lâu dài, chuẩn bị phương án quản lý khóa trước khi phân phối. Nếu đổi khóa, launcher cũ không thể xác minh kênh mới.
2. Dựng bằng `Build-Launcher.ps1` với `-PublicOrigin https://<host-tải>/`. Dùng thư mục mới và mã phiên bản mới. Dùng URL gốc của bucket công khai, không dùng địa chỉ S3 cần xác thực. Cân nhắc ký Authenticode trước bước seal. Kiểm tra bộ cài và metadata sau khi ký.
3. `./publish.ps1 -Output <thư-mục>` chỉ kiểm tra tại máy. Bản thử bị chặn khi dùng tùy chọn Upload. Việc phát hành thật chưa được chạy hoặc kiểm chứng trên R2.
4. Chỉ sau khi được duyệt, nạp biến môi trường riêng cho tiến trình phát hành gồm `LUMI_R2_ACCOUNT`, `LUMI_R2_BUCKET`, `LUMI_R2_KEY_ID` và `LUMI_R2_KEY_SECRET`. Quyền đọc và ghi giới hạn ở bucket đã chọn. Giữ các biến này ngoài launcher, Git và Vercel. `./publish.ps1 -Output <thư-mục> -Upload` kiểm tra file, đưa mảnh còn thiếu lên, kiểm tra lại qua HTTPS và đổi stable.json cuối cùng. Việc kiểm tra có thể tải lại toàn bộ game. Thử trước trên bucket kiểm thử có hạn mức phù hợp.
5. Sau khi xác minh kho, script tạo snapshot đã ký ở `D:\Lumi\src\Lumi.Api\wwwroot\assets\js\release-config.js`. Dựng lại website theo [hướng dẫn vận hành](../../Documentation/Plan-Vercel-Launcher-LumiWorld.md) rồi triển khai Vercel. Giao diện admin và web đọc cùng snapshot. Bản web chỉ thay đổi khi deploy lại. Mã nguồn web và admin nằm ở D:\Lumi, ngoài kho Unity.
6. Nghiệm thu lại bằng máy Windows sạch, thử installer, đường dẫn có dấu, quyền ghi, mất mạng, mở game và đăng nhập. Trước khi upload thật cần duyệt chi phí, quyền bucket và trạng thái chứng thư.

Tham khảo [Velopack cho .NET](https://docs.velopack.io/getting-started/csharp) và [kết nối Cloudflare R2 từ .NET](https://developers.cloudflare.com/r2/examples/aws/aws-sdk-net/).
