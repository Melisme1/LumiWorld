# A6 · Tách ba project Vercel

Ngày 13/12/2026 · **Web READY · API READY · Admin DEMO**. [Biên bản kiểm tra](checks.txt) · [Hợp đồng API trên QA](API.md) · [Ảnh máy tính](demo.png) · [Ảnh di động](mobile.png).

| Địa chỉ | Vai trò và cách kiểm tra |
|---|---|
| [Website](https://lumiworld-tanh.vercel.app/) | Giữ nguyên project và trang đăng nhập của người chơi. Trang tải launcher và các trang tĩnh vẫn hoạt động khi tắt PC. |
| [API người chơi](https://lumiworld-api-tanh.vercel.app/health) | Mở `/health` khi server bật. Kết quả có status ok và mã phiên khởi động. Truy cập gốc trả 404 theo thiết kế. |
| [Cổng quản trị](https://lumiworld-admin-tanh.vercel.app/admin/) | Đăng nhập Vercel bằng tài khoản có quyền truy cập project. Chỉ xem dữ liệu minh họa. Không nhập mật khẩu LumiWorld tại đây. |
| [Admin QA trên PC](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd) | Thử luồng đăng nhập chung, chọn **Vào trang quản trị** và xác minh lần hai trên DB thử. Chỉ hoạt động trên máy của chủ dự án. |

## Cách vận hành

1. Mở [Start-LumiWorld.cmd](D:/LumiDeploy/Start-LumiWorld.cmd). Chờ dòng **READY** cho website và kiểm tra riêng trạng thái API. Script vẫn mở hai tab theo dõi trạng thái và log. Tiến trình giám sát chạy riêng, đóng cửa sổ lệnh không dừng server. Start lần nữa khi đã chạy sẽ giữ nguyên phiên.
2. Mở [trang kiểm tra web](https://lumiworld-tanh.vercel.app/health) và [trang kiểm tra API](https://lumiworld-api-tanh.vercel.app/health). Khi hoạt động, mã instance của hai địa chỉ phải trùng với máy chủ player trên PC. Cửa sổ trạng thái báo riêng Web, API và Admin. DEMO cho biết lớp xác thực Vercel đang chặn người chưa được cấp quyền.
3. Dừng bằng [Stop-LumiWorld.cmd](D:/LumiDeploy/Stop-LumiWorld.cmd) rồi đợi **Stopped**. Script đưa hai tuyến động về 503 trước khi đóng các tiến trình đã xác nhận quyền sở hữu. Không tắt Admin QA và không thay đổi nội dung trên R2.
4. Nếu hiện ERROR, xem [server-status.log](D:/LumiDeploy/server-status.log). Kiểm tra kết nối, phiên CLI và bản nháp Project Routes. Nếu CLI hết phiên, đăng nhập lại bằng `vercel.cmd login` trên máy chủ. Không bấm Publish khi chưa rõ nguồn gốc bản nháp. Nếu CLI mất quyền lúc Stop, kiểm tra trực tiếp hai tuyến và chạy lại Stop sau khi đăng nhập. Khi mất điện đột ngột, đích tunnel cũ có thể còn tồn tại cho đến khi cập nhật thành công.

## Những gì đã xác minh

- Tạo hai project cùng nhóm Vercel đang dùng. Thư mục website `D:\LumiDeploy\portal` giữ liên kết ban đầu. Hai thư mục mới là `D:\LumiDeploy\player-api` và `D:\LumiDeploy\admin-portal`. Không nạp dữ liệu DB lên Vercel.
- Website và API giữ LumiPrivate trước tuyến cho phép. Project API có danh sách đường dẫn cụ thể, gồm cấp và đổi vé launcher. ASP.NET kiểm tra phương thức. Gửi POST đến site/info trả 405. Tuyến ngoài phạm vi trả 404. Dữ liệu động không cache. API không dùng để chuyển tệp game, không thay callback thanh toán.
- Website, Unity và launcher tiếp tục dùng tên cũ. Đã đối chiếu ApiClient.cs, LauncherAccount.cs và distribution.json. Đăng nhập web, thanh toán, Return/IPN, tải bộ cài, kênh cập nhật launcher và trang trợ giúp vẫn thuộc website. Kênh game và các mảnh dữ liệu vẫn thuộc R2. Chưa chuyển các client đang cài sang hostname API mới.
- Đã tiếp quản đúng API và tunnel bị bỏ lại sau lần dừng cũ bằng mã phiên, PID, thời điểm tạo, đường dẫn và cổng. Hai lần tắt rồi mở đều sinh mã phiên mới. Mỗi lần dừng đạt 33/33 kiểm tra, gồm tuyến động trả 503 và trang tải trả 200. Đã thử mất tunnel thật. Từ 03:59:39 đến 04:00:27 giờ Việt Nam, script tự thay tunnel và giữ nguyên tiến trình API. Không phải đổi URL trong Unity.
- Trước và sau thử nghiệm đạt 43/43 yêu cầu mỗi lần trên ba host. Đã thử đăng nhập không có thông tin hợp lệ và hai tuyến vé launcher qua Internet, nhận 401. Không gửi tài khoản thật qua kênh thử. Đăng nhập thành công và chuyển phiên được kiểm tra ở QA, **chưa được xác nhận trên web thật**.
- 11 kiểm tra trên Edge với tài khoản QA. Player không có nút admin. Admin vượt qua MFA, callback xóa mã, thử mất kết nối rồi tải lại, thoát cổng vẫn giữ phiên web. Khi mất kết nối admin, người chơi tiếp tục dùng website.
- Bản mẫu dùng lại giao diện dashboard và dữ liệu giả lập chỉ đọc. Gói được thử trên Edge ở 1440 và 390 px. Đã đối chiếu danh sách tệp triển khai Production và Preview. Không có .env, mã server, dữ liệu tài khoản, log hoặc API quản trị. CSP chặn kết nối dữ liệu. Cả hostname chính, URL triển khai Production và URL Preview đều yêu cầu Vercel Authentication trong trình duyệt chưa đăng nhập. Đã đọc lại cấu hình All Deployments. Chưa mở thử trong phiên trình duyệt đã đăng nhập Vercel của chủ dự án.
- Đã thử 503 độc lập trên API mới, website thật vẫn trả 200. Bảy nhóm kiểm tra tự động gồm sai thứ tự quy tắc, diff lạ, hết quyền CLI và sai mã phiên. Các lỗi CLI và bản nháp được mô phỏng, không đăng xuất tài khoản hoặc đăng bản nháp ngoài phạm vi. Khi thành công, chỉ phiên bản quy tắc đã đối chiếu được đưa vào hoạt động. Hai project không có thay đổi đang chờ tại lần kiểm tra cuối.
- Tài khoản Hobby khi kiểm tra dùng khoảng 0,44/100 GB truyền dữ liệu và 3.444/1.000.000 yêu cầu CDN trong kỳ CLI báo. Hạn mức truyền từ máy chủ gốc 10 GB. Không nâng gói, không mua tiện ích, không bật hàm admin. [Giới hạn Vercel](https://vercel.com/docs/limits) · [Vercel Authentication](https://vercel.com/docs/deployment-protection/methods-to-protect-deployments/vercel-authentication).

## Phạm vi còn giữ nội bộ

Không có đường từ Vercel Admin đến PC hoặc cơ sở dữ liệu thật. Website thật chưa chuyển phiên sang Admin DEMO. Để bật quản trị từ xa cần kênh riêng đã xác thực, khóa theo môi trường, chữ ký và chống phát lại, hạn hiệu lực, thu hồi khi dừng và kiểm tra QA trước khi chuyển thật. Không chuyển tiếp thẳng tới dịch vụ PC. Không có cổng 18081 hay tunnel admin công khai trong lần này. Hai cổng nội bộ QA 18120 và 18121 chỉ dùng dữ liệu thử. Điều chỉnh Gem tiếp tục tắt.

## Mã nguồn và quay lui

- Nhánh backend, thư mục `database/scripts` có share-vercel.ps1, routes.mjs và player-methods.json. Thư mục `api/tools/vercel` có bộ dựng demo, gói API, kiểm tra endpoint, kiểm tra định tuyến và bản sao các lệnh Windows. Tài liệu ở nhánh T.Anh.
- Bản sao script trước khi thay đổi đặt tại [A6/before](D:/LumiDeploy/A6/before). Nếu phải quay về bản cũ, dừng bằng bản mới trước, xác nhận cả hai tuyến đã về 503, giữ nguyên Vercel Authentication và không khôi phục tệp yêu cầu dừng cũ. Khôi phục riêng bốn script đã sao lưu. Bản cũ chỉ cập nhật website, project API mới phải giữ 503. Không cần khôi phục DB để quay lui thay đổi định tuyến.
