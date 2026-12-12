# LumiWorld · Máy chủ và website

Mốc chốt ngày 13/12/2026. Nhánh `backend` chứa mã API, PostgreSQL, trang người chơi, quản trị và công cụ triển khai. Nhánh `T.Anh` chứa Unity, launcher, công cụ phát hành game và biên bản trong `Documentation/Admin-A7`. Cần giữ cả hai nhánh. Push GitHub chỉ lưu mã nguồn. Máy chủ vẫn chạy từ PC.

## Vận hành trên PC hiện tại

- Mở `D:\LumiDeploy\Start-LumiWorld.cmd` khi máy chủ đang tắt. Chờ tab trạng thái báo Local OK, Web OK, API READY và Admin READY. Tab còn lại theo dõi log. Dừng có kiểm soát bằng `D:\LumiDeploy\Stop-LumiWorld.cmd`.
- Website [LumiWorld](https://lumiworld-tanh.vercel.app/) và [API người chơi](https://lumiworld-api-tanh.vercel.app/health) dùng các địa chỉ cố định. Chỉ dùng trình khởi động trên để cập nhật đường dẫn tunnel khi bật máy chủ. Script cũ `share-server.ps1` dành cho hệ thống trước đây.
- Admin đăng nhập ở [trang tài khoản](https://lumiworld-tanh.vercel.app/tai-khoan/) rồi chọn **Vào trang quản trị**. Giữ Vercel Authentication cho mọi môi trường của cổng admin. Supervisor phát hành lại cổng riêng khi đổi tunnel. Không lưu URL tạm trong Unity hoặc Git.
- Bản Release đang chạy ở `D:\LumiDeploy\AdminRemote\api`. Thư mục cấu hình trên PC là `D:\Lumi\src\Lumi.Api`. DB hiện ở migration 028. Chỉ chạy migration trên đúng database đã sao lưu và kiểm tra các bản còn thiếu.
- Các file `.env`, cấu hình máy, khóa ký, thông tin đăng nhập, bản sao PostgreSQL, dữ liệu phiên và Vercel project link nằm ngoài Git. Clone mới cần cấp riêng những thành phần này.

## Nguồn triển khai

| Thành phần | Vị trí |
| --- | --- |
| Server | `api/src/Lumi.Api` |
| Khởi động, dừng và giám sát | `api/tools/vercel/windows` → `D:\LumiDeploy` |
| Định tuyến người chơi | `database/scripts/share-vercel.ps1`, `routes.mjs`, `player-methods.json` → `D:\LumiDB\scripts` |
| Giao diện và bridge admin thật | `api/tools/vercel/remote/stage.mjs` chuẩn bị `D:\LumiDeploy\AdminRemote\portal`. Thư mục `admin-portal` riêng dùng cho demo |
| Website và launcher trước khi mở tải game | `api/tools/vercel/web/Prepare-Website.ps1` |
| Kiểm tra | `api/tools/vercel/check-hosts.mjs`, `test-routes.mjs` và `acceptance/Run-Browser.ps1` trên máy có QA riêng |

## Dựng lại bản chốt để đối chiếu

Chạy PowerShell 7.4+ từ gốc nhánh backend trên PC đã cấu hình. Các lệnh này chỉ dựng ra thư mục mới. Giữ nguyên bản phát hành launcher đã ký và thư mục lưu bộ cài trước đó.

```powershell
$out = Join-Path 'D:\LumiDeploy' ('verify-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
dotnet publish .\api\src\Lumi.Api\Lumi.Api.csproj -c Release -o "$out\server"
.\api\tools\vercel\web\Prepare-Website.ps1 -Output "$out\portal" -ClientRoot 'C:\Users\nguye\Documents\GitHub\LumiWorld' -Release 'D:\LumiDeploy\Launcher-0.4.1\release' -Version '0.4.1' -ReleaseDate '2026-12-13' -PreviousPortal 'D:\LumiDeploy\Launcher-0.4.1\portal-backup'
node .\api\tools\vercel\test-routes.mjs
node .\api\tools\vercel\check-hosts.mjs
```

Sau khi phát hành game lần đầu, dùng quy trình trong `Documentation/Phat-hanh-Launcher-va-R2.md` trên nhánh T.Anh để giữ đúng kênh game. Không đưa thư mục server, cấu hình máy hay bản sao dữ liệu lên Vercel. A8 đang tạm hoãn.
