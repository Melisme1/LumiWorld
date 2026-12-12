# LumiWorld Launcher trên Windows và Cloudflare R2

Ngày 13/12/2026 · Đợt đầu chỉ có bộ cài launcher 0.4.0. Chưa mở game. Chưa cần tạo khóa R2 để tải bộ cài từ Vercel.

## 1. Thử bộ cài

1. Mở [trang tải](https://lumiworld-tanh.vercel.app/tai-game/) trong cửa sổ riêng tư. Chọn **Tải launcher cho Windows**. Bản tải về có tên `LumiWorldSetup.exe`, dung lượng 74.046.629 byte.
2. Trong thư mục vừa tải, mở PowerShell và chạy `Get-FileHash .\LumiWorldSetup.exe -Algorithm SHA256`. Mã đúng của bản 0.4.0 là `2EE5D802DACF74CE4064781AA986504D459EDA4A274687CB694E22B0B83556CD`. Nếu khác, dừng lại. Bộ cài chưa có chữ ký Authenticode. Windows có thể cảnh báo nhà phát hành chưa xác định. Không tắt bảo vệ Windows.
3. Khi cài xong, launcher báo **Game chưa phát hành**. Bấm **Kiểm tra lại** để đọc lại kênh cập nhật. Nút đăng nhập và chọn thư mục chưa bật. Chưa thể cài game. Trạng thái máy chủ game và trạng thái phát hành là hai thông tin riêng.
4. Bản **LumiWorld Login Preview** 0.3.1 trong ảnh là bản nội bộ. Mở [Start-StageE.cmd](/D:/LumiDeploy/StageE/Start-StageE.cmd) để chạy kho thử và nhận cập nhật 0.3.2. Bản này vẫn dùng game thử đã có. Không gửi bộ cài trong StageC, D hoặc E cho người chơi.

## 2. Tạo bucket riêng trong Cloudflare

1. Vào [Cloudflare Dashboard](https://dash.cloudflare.com/), chọn tài khoản đã kích hoạt R2. Mở **Storage & databases → R2 Object Storage → Overview**. Nếu menu được thu gọn, tìm “R2” trên thanh tìm kiếm.
2. Chọn **Create bucket**, nhập `lumiworld-releases` hoặc tên khác chưa dùng trong tài khoản. Giữ **Automatic** cho vị trí và **Standard** cho lớp lưu trữ, rồi chọn **Create bucket**. [Hướng dẫn tạo bucket của Cloudflare](https://developers.cloudflare.com/r2/buckets/create-buckets/).
3. Bucket này chỉ để chứa file người chơi được phép tải. Không đưa database, bản sao lưu, file .env, khóa, mã nguồn, nhật ký hay bản Development vào đó.
4. Mở bucket → **Settings → Public Development URL → Enable**. Xác nhận theo hộp thoại, nhập `allow` nếu được yêu cầu. Chép địa chỉ dạng `https://pub-….r2.dev`. Đây là URL đọc để thử, có giới hạn lưu lượng. Khi phát hành chính thức, dùng **Custom Domains → Connect Domain** với tên miền đã quản lý trên Cloudflare, ví dụ `download.tenmiencuaban.vn`. Chọn host lâu dài trước khi đóng gói game. [Quyền truy cập công khai và giới hạn r2.dev](https://developers.cloudflare.com/r2/buckets/public-buckets/).
5. Chỉ cần gửi lại **tên bucket và URL HTTPS công khai**. Không gửi Access Key, Secret, token, mật khẩu hay ảnh màn hình có khóa. Địa chỉ kết thúc bằng `r2.cloudflarestorage.com` là endpoint API ghi, không dùng làm link cho người chơi.

## 3. Tự tải một file lên R2 bằng giao diện

Bước này tùy chọn. Có thể thử chỉ với bộ cài hiện tại. Chưa cần tải game hoặc chuyển web sang R2.

1. Trong bucket chọn **Objects**. Tạo thư mục `launcher`, vào đó tạo tiếp `0.4.0`. Mở thư mục vừa tạo.
2. Chọn **Upload**, chọn [LumiWorldSetup.exe](/D:/LumiDeploy/Public-20261213/release/public/launcher/0.4.0/LumiWorldSetup.exe), xác nhận và đợi hoàn thành. Kiểm tra đường dẫn đối tượng chính xác là `launcher/0.4.0/LumiWorldSetup.exe`. [Hướng dẫn upload của Cloudflare](https://developers.cloudflare.com/r2/objects/upload-objects/).
3. Mở cửa sổ ẩn danh và nhập URL công khai cộng thêm `/launcher/0.4.0/LumiWorldSetup.exe`. Kiểm tra kích thước và SHA-256 theo mục 1. Lỗi 404 thường do sai đường dẫn hoặc chữ hoa, chữ thường. Nếu phải đăng nhập Cloudflare, kiểm tra lại mục 2.4.
4. Upload file này chỉ tạo thêm một bản tải. Launcher 0.4.0 vẫn nhận cập nhật qua Vercel. Giữ nguyên đường dẫn `/channels/launcher.json` trên Vercel khi chuyển sang R2.

## 4. Khi đã có bản game Release được duyệt

Chỉ thực hiện mục này khi có client Windows mới đã kiểm thử phiên đăng nhập và đồng bộ save. Không dùng thư mục game cũ ở StageE.

- Trên tài khoản Windows đã tạo bản 0.4.0, giữ nguyên khóa CNG `LumiWorld.Distribution.v1`. Đổi khóa sẽ làm launcher cũ từ chối cập nhật. Đối chiếu publicKey với `D:\LumiDeploy\Public-20261213\release\config\feed.json` trước khi phát hành. Chữ ký của kênh cập nhật khác chữ ký Authenticode của file EXE.
- Mở **R2 → Overview → Manage API Tokens**. Tạo token cho R2 với quyền **Object Read & Write**, chọn **Apply to specific buckets only** và đúng bucket phát hành. Lưu **Access Key ID** và **Secret Access Key** vào trình quản lý mật khẩu khi Cloudflare hiển thị chúng. Lấy **Account ID** ở trang tổng quan. [Tài liệu khóa R2](https://developers.cloudflare.com/r2/api/tokens/).
- Chạy PowerShell 7.4 trở lên. Ví dụ dưới đây giả định game 0.2.0 và launcher 0.4.1. Đổi đường dẫn, phiên bản, nội dung file ghi chú và URL đúng với bản được duyệt. Thư mục đầu ra phải mới. Chỉ dùng `-SupportsLauncherLogin` khi game đã hỗ trợ vé đăng nhập.

```powershell
Set-Location 'C:\Users\nguye\Documents\GitHub\LumiWorld\Tools\LumiLauncher'
$out = 'D:\LumiDeploy\Release-0.2.0'
$origin = Read-Host 'URL HTTPS công khai của bucket'
.\Build-Launcher.ps1 -GameDir 'D:\Builds\LumiWorld-Release' -Version 0.2.0 -LauncherVersion 0.4.1 -Notes 'D:\Builds\notes.txt' -Output $out -PublicOrigin $origin -SupportsLauncherLogin
.\publish.ps1 -Output $out
```

Lệnh trên chỉ đóng gói bản game có sẵn và kiểm tra tại máy. Sau khi duyệt kết quả, chạy phần sau trong cùng cửa sổ. Khóa chỉ được nhập tại máy và xóa khỏi biến môi trường của tiến trình sau khi xong.

```powershell
$previous = Get-Content 'D:\LumiDeploy\Public-20261213\release\config\feed.json' -Raw | ConvertFrom-Json
$current = Get-Content "$out/config/feed.json" -Raw | ConvertFrom-Json
if ($current.preview -or $current.publicKey -ne $previous.publicKey) { throw 'Kênh hoặc khóa sai' }
try {
    $env:LUMI_R2_ACCOUNT = Read-Host 'Account ID'
    $env:LUMI_R2_BUCKET = Read-Host 'Bucket'
    $env:LUMI_R2_KEY_ID = Read-Host 'Access Key ID' -MaskInput
    $env:LUMI_R2_KEY_SECRET = Read-Host 'Secret Access Key' -MaskInput
    .\publish.ps1 -Output $out -Upload
} finally {
    $env:LUMI_R2_ACCOUNT = $null
    $env:LUMI_R2_BUCKET = $null
    $env:LUMI_R2_KEY_ID = $null
    $env:LUMI_R2_KEY_SECRET = $null
}
```

Chương trình kiểm tra chữ ký và mã băm, đưa các mảnh game, manifest, bộ cài và gói cập nhật lên R2. Kênh phát hành được ghi cuối. Chỉ tiếp tục khi kiểm tra qua URL công khai đạt. Nếu bị lỗi, giữ nguyên website hiện tại và kiểm tra thông báo. Không tự chép đè các file trong channels.

## 5. Chuyển launcher 0.4.0 sang kho phát hành khi game sẵn sàng

Người phụ trách triển khai thực hiện sau khi xác nhận bản mới tải được từ R2. Chạy với cùng phiên bản launcher và gói đã tải lên. Ví dụ với 0.4.1 như trên.

```powershell
& "$out/publisher/Release.exe" update "$out/bridge" 0.4.1 "$out/config/feed.json" "$out/setup/LumiWorld.Launcher-0.4.1-full.nupkg" 0.4.1 bridge
```

- Lấy riêng `$out/bridge/channels/launcher.json` cho đường dẫn `/channels/launcher.json` trên Vercel. File ký này cho 0.4.0 biết URL tải gói cập nhật từ R2. Không tải thư mục bridge lên thay kho R2.
- Dựng lại portal đầy đủ từ nguồn web với `release-config.js` mà lệnh upload đã cập nhật. Thay nội dung chờ bằng giao diện phát hành đầy đủ. Giữ URL bộ cài cũ và kênh chuyển tiếp để người đã cài 0.4.0 vẫn nhận được bản mới. Kiểm tra CSP nếu đổi host. Chạy thử từ 0.4.0 đến 0.4.1 và từ máy cài mới trước khi chuyển tên miền production.
- Trước khi bật chính sách phiên thật, đồng bộ API, web, launcher và game tương thích. Kiểm tra qua HTTPS và hai máy, vô hiệu hóa tiến trình cũ nhận ghi rồi mới bật quản lý phiên đồng nhất. Kiểm tra đăng nhập lại, chuyển máy và lưu. Không quay lại API bỏ kiểm tra phiên sau khi đã chuyển.
