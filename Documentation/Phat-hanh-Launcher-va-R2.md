# Phát hành LumiWorld bằng Publish-Game.cmd

Cập nhật ngày 13/12/2026. Chưa phát hành game. Chưa có thao tác ghi thử lên Cloudflare R2.

## Đường dẫn và trách nhiệm

| Nơi lưu | Nội dung |
|---|---|
| [Vercel](https://lumiworld-tanh.vercel.app/tai-game/) | Website, bộ cài Windows, `channels/launcher.json` và gói tự cập nhật `updates/*.nupkg` |
| [R2 lumiworldbuild](https://pub-848133d6c0cd4a088efb5b8b6cf0c7eb.r2.dev/) | Mảnh game đã nén `chunks/*.zst`, danh sách file `manifests/x.y.z.json` và thông tin phiên bản game `channels/stable.json` |
| Máy đóng gói | Thư mục Unity Release, khóa ký Windows và đầu ra trong `%LOCALAPPDATA%\LumiWorldPublisher` |

Launcher 0.4.1 kiểm tra bản cập nhật trên Vercel rồi đọc game trực tiếp từ R2. Website đọc thông tin game có chữ ký qua [đường dẫn cùng tên trên Vercel](https://lumiworld-tanh.vercel.app/channels/stable.json). Vercel chuyển tiếp đúng một file JSON tới R2. Liên kết bộ cài luôn ở Vercel. Xem [tài liệu về rewrite](https://vercel.com/docs/routing/rewrites).

Khi chưa có game, đường dẫn stable.json trả 404. Launcher báo **Game chưa phát hành** và cho bấm **Kiểm tra lại**. Nếu kho lỗi hoặc đứt mạng, kiểm tra kết nối trước khi thử lại. Người đã cài 0.4.0 có thể mở lại hoặc bấm **Kiểm tra lại** để nhận 0.4.1 khi kênh mới hoạt động.

## 1. Chạy thử, không đưa file lên mạng

Cần Windows có .NET SDK tương thích với [global.json](../Tools/LumiLauncher/global.json). Dùng máy đóng gói hiện tại. Chưa cần khóa R2.

1. Chọn một thư mục riêng, chỉ chứa bản Windows x64 Release có sẵn của Unity. Cần có `LumiWorld.exe`, `UnityPlayer.dll` và `LumiWorld_Data/boot.config`. Rà lại thư mục, tránh để file riêng, nhật ký, bộ cài hoặc dữ liệu máy chủ trong đó. Không chọn thư mục dự án Unity.
2. Mở PowerShell trong thư mục gốc LumiWorld. Chạy lệnh bên dưới để chọn thư mục. Có thể dùng chuột mở file CMD bình thường rồi nhấn Enter ở bước xác nhận. Chế độ thử dùng khóa tạm, không có quyền phát hành và không cần kết nối R2. Lần khởi động đầu có thể cần khôi phục thư viện .NET.

```powershell
.\Publish-Game.cmd --dry-run
```

3. Nhập phiên bản ba số, ví dụ `0.2.0`, và ghi chú cập nhật. Chỉ trả lời `y` cho đăng nhập chung sau khi kiểm thử nhận vé từ launcher với chính bản game đó. Mặc định dùng đăng nhập trong game.
4. Khi thấy `DRY RUN OK`, kiểm tra số file, dung lượng và đường dẫn đầu ra. Không upload thư mục thử. Mỗi lượt chạy có thư mục riêng và không xóa đầu ra cũ.
5. Nếu cần chạy lại không dùng hộp thoại, dùng `.\Publish-Game.cmd --dry-run "D:\Builds\LumiWorld-Release" 0.2.0 "Ghi chú thử"`. Chế độ này mặc định không bật nhận vé.

## 2. Chuẩn bị quyền R2 một lần

Bucket đã được đặt tên `lumiworldbuild`. Không cần tạo lại hoặc tự kéo thả file. Kiểm tra bucket trong [Cloudflare Dashboard](https://dash.cloudflare.com/) → **R2 Object Storage → Overview → lumiworldbuild → Settings**. Địa chỉ đọc công khai phải khớp [distribution.json](../Tools/LumiLauncher/distribution.json). URL gốc có thể trả 404 dù bucket tồn tại.

1. Ở **R2 → Overview**, lấy **Account ID** của tài khoản quản lý bucket.
2. Chọn **Manage API Tokens** trong R2, tạo token R2. Cấp **Object Read & Write**, chọn **Apply to specific buckets only** và chỉ chọn `lumiworldbuild`. [Hướng dẫn tạo khóa S3 cho R2](https://developers.cloudflare.com/r2/api/tokens/).
3. Cất **Access Key ID** và **Secret Access Key** trong trình quản lý mật khẩu. Chỉ nhập trực tiếp ở cửa sổ phát hành khi được hỏi. Không gửi khóa qua chat, không lưu vào mã nguồn, file CMD, Vercel hay thư mục build. Công cụ cũng nhận `LUMI_R2_ACCOUNT`, `LUMI_R2_KEY_ID` và `LUMI_R2_KEY_SECRET` nếu môi trường tiến trình đã cung cấp sẵn. Bucket lấy cố định từ file cấu hình.
4. Địa chỉ `r2.dev` có giới hạn lưu lượng và dành cho thử nghiệm. Trước khi phát hành diện rộng, cân nhắc tên miền tải riêng và phát hành launcher mới trỏ đúng tên miền. [Lưu ý của Cloudflare về URL công khai](https://developers.cloudflare.com/r2/buckets/public-buckets/).

## 3. Khi game đã được duyệt

- Dùng bản Unity Release đã xác minh đăng nhập, lưu và chuyển máy với API phù hợp. Công cụ kiểm tra cấu trúc và một số dấu hiệu Development, không thể thay thế kiểm thử Unity. Bản thử cũ chưa tương thích chính sách phiên mới. Giữ khóa ký `LumiWorld.Distribution.v1` của đúng tài khoản Windows. Không thay khóa đang dùng.
- Mở [Publish-Game.cmd](../Publish-Game.cmd). Chọn thư mục, phiên bản lớn hơn bản công khai, nội dung cập nhật và khả năng đăng nhập chung. Giữ nguyên thư mục, không ZIP/RAR, không tải nguyên thư mục lên R2. Chờ nén xong.
- Kiểm tra nguồn, số phiên bản, ghi chú, dung lượng và bucket. Gõ chính xác `PHAT HANH 0.2.0` nếu phiên bản bạn chọn là `0.2.0`. Nhấn Enter hoặc gõ khác để chỉ kiểm tra cục bộ.
- Công cụ đối chiếu khóa ký, kiểm tra kênh Vercel và yêu cầu thông tin R2 còn thiếu. Nếu kênh còn ở bản chờ 0.4.0, công cụ dừng trước khi ghi R2. Các mảnh tối đa 4 MiB được nén Zstandard và nhận diện bằng SHA-256. Công cụ bỏ qua file đã tồn tại, đọc qua đường dẫn công khai để kiểm tra, sau đó đổi stable.json cuối cùng. Kiểm tra có thể tải lại lượng dữ liệu tương đương toàn bộ game ngay cả khi chỉ gửi vài mảnh mới.
- Chỉ coi là hoàn tất khi thấy **Đã phát hành và xác minh game**. Mở website, launcher và máy thử thứ hai. Kiểm tra tải lần đầu, cập nhật, sửa file, quay lui và đăng nhập. Không cần deploy lại web cho từng bản game.
- Nếu lỗi trước khi ghi stable.json, file đã tải có thể còn trên R2. Không tự xóa. Sửa kết nối và thử lại với đúng nội dung. Nếu phiên bản đã có, kiểm tra bản công khai trước khi chọn số mới. Nếu lỗi xác minh sau khi ghi stable.json, kiểm tra kênh và mã băm trước khi thử lại. Không ghi đè thủ công. Khi có phiên bản trước, bản sao thông tin kênh cũ nằm cạnh thư mục feed của lần chạy.

## 4. Phát hành launcher riêng

Xem [quy trình đóng gói launcher](../Tools/LumiLauncher/README.md). Bộ cài và nupkg trên Vercel dùng cùng gói Velopack. Để tiết kiệm dung lượng nguồn, bước build Vercel lấy gói cập nhật từ cuối bộ cài và đối chiếu chữ ký, mã băm. Nếu định dạng bộ cài thay đổi, bước này sẽ dừng khi mã băm sai. Xem [giới hạn Vercel](https://vercel.com/docs/limits).

[Bộ cài mới nhất 0.4.1](https://lumiworld-tanh.vercel.app/launcher/0.4.1/LumiWorldSetup.exe) có 74.047.296 byte, SHA-256 `04288D05AD6DE37DBCDE2A91B23DFB71BC333461F27A82FD94763706EF948E7C`. [Kết quả kiểm tra](Checklist-demo-website.md) bao gồm việc tải gói cập nhật bằng thư viện 0.4.0.

Trên trang tải, đối chiếu SHA-256 trước khi mở bộ cài bằng `Get-FileHash .\LumiWorldSetup.exe -Algorithm SHA256`. Kênh cập nhật có chữ ký ECDSA. Bộ cài chưa có chứng thư Authenticode, Windows có thể cảnh báo nhà phát hành. Không tắt bảo vệ Windows.
