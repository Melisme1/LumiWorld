# A6.5 · Quản trị từ xa · 13/12/2026

[A7 đã xác nhận hai lượt chuyển phiên trên host thật và cập nhật bản triển khai](../Admin-A7/README.md). ID bên dưới ghi lại mốc A6.5.

Theo quyết định của chủ dự án, dùng một tunnel tạm riêng với mã hóa giữa Vercel Function và tiến trình trên PC. Giữ bảo vệ Vercel. Bỏ OTP LumiWorld trên cổng từ xa, giữ xác nhận mật khẩu cho thao tác nhạy cảm sau 5 phút. MFA nội bộ A1 vẫn ở chế độ thử cũ. Chỉ có player và admin. Điều chỉnh Gem vẫn tắt.

- [x] Đã đối chiếu máy chủ, dự án Vercel và phiên bản DB 024. Đã biên dịch hai chế độ Player và Admin.
- [x] Kênh riêng đạt kiểm tra AES-GCM hai chiều, khóa sai, hết hạn, trả lời sai yêu cầu, gói trùng, gói bị sửa và mất relay. QA trả 401 khi thiếu phiên, 403 sai origin, 404 sai tuyến hoặc truy cập thẳng API nội bộ.
- [x] Edge QA qua Quick Tunnel riêng đạt. Player không có nút và bị từ chối 403. Admin vào dashboard không OTP, URL sạch, cookie Secure và HttpOnly. Phiên quá 5 phút chặn cập nhật, sai mật khẩu bị từ chối, xác nhận đúng đạt. Đăng xuất admin vẫn giữ phiên web. Không thay đổi cấu hình. Gửi lại mã đã sử dụng trả 409, thiếu CSRF trả 403. Khi phiên web bị thu hồi, dashboard mất quyền và quay về website. [13 kiểm tra trên Edge QA](QA.txt).
- [x] Backend đạt 178/178 kiểm thử trên DB riêng mới tạo tại 55484. Có cảnh báo nullable trong LeaderboardTests.
- [x] Đã sao lưu lumi trước thay đổi tại D:\LumiDB\backups\lumi_before_admin_20261213_041435.dump. Đã đọc toàn bộ archive qua pg_restore, đối chiếu danh mục và SHA-256 8E27EF2C8D13B37CC94DBBECB23ED9F43588340059F9906F65DB7BA159171735. Áp dụng 025–028 trong một giao dịch. Kiểm tra phiên bản 028_admin_config và quyền lumi_app đạt. Có 0 phiên admin cũ cần thu hồi. Không xóa dữ liệu.
- [x] Tab PowerShell hiển thị riêng trạng thái web, API và admin. Start-LumiWorld.cmd đã bật tự động Player và Admin riêng. Website production dpl_7FzocsoBjEfEjH86iJvXka2hDX2R dùng nút Vào trang quản trị. Đã xác nhận kênh đến PC trong build production của admin và xác nhận Vercel Authentication bật trên mọi môi trường.
- [x] [43/43 kiểm tra trên host thật](hosts.txt) và 7 kiểm tra quy tắc định tuyến đều đạt. Website trả 401 khi xin chuyển phiên không có đăng nhập, API player trả 404. Khách mở cổng quản trị hoặc /api/bridge bị chuyển đến Vercel Authentication trên cả Production và Preview. Chỉ Production có biến sensitive LUMI_ADMIN_LINK.
- [x] Đã thử ngắt riêng tunnel admin khi không có phiên admin thật đang hoạt động. Phát hiện lỗi lúc 04:17:39 và READY trở lại lúc 04:18:34 giờ Việt Nam, deployment dpl_8wZzfv4QKyv75Fgx9fHvAMmgxzBP. Tiến trình player và website không cần khởi động lại. Tab trạng thái kiểm tra lúc 04:19:06 báo Local OK, Web OK, API READY, Admin READY.
- [ ] Chủ tài khoản xác nhận phiên cá nhân bằng trình duyệt trên website thật. Công cụ không đọc được phiên Opera hiện có. Chưa thử thao tác ghi trên tài khoản thật.

## Vào quản trị

1. Mở [Tài khoản LumiWorld](https://lumiworld-tanh.vercel.app/tai-khoan/) và đăng nhập bằng tài khoản admin hiện có. Nếu đang mở trang cũ, tải lại bằng Ctrl+F5.
2. Chọn **Vào trang quản trị** ở thanh tài khoản hoặc menu di động. Giữ nguyên tab. Nếu được hỏi, xác thực Vercel bằng tài khoản có quyền vào dự án lumiworld-admin-tanh. Nếu Vercel đưa về website, chọn lại nút một lần để tạo yêu cầu mới.
3. Trên [cổng quản trị](https://lumiworld-admin-tanh.vercel.app/admin/), kiểm tra tên của mình, nhãn **Máy chủ thật** và số liệu tổng quan. Bấm **Đăng xuất** trong quản trị để về website. Phiên web vẫn hoạt động. Không cần sửa dữ liệu để xác nhận bước này.
4. Với đổi vai trò, lưu hoặc phục hồi cấu hình sau 5 phút, nhập lại mật khẩu LumiWorld trong hộp thoại của cổng đúng tên miền. Không gửi mật khẩu qua chat. Tắt MFA LumiWorld làm giảm một lớp bảo vệ. Vercel Authentication vẫn bắt buộc.

## Vận hành trên máy chủ

- Bật bằng [Start-LumiWorld.cmd](D:/LumiDeploy/Start-LumiWorld.cmd), tắt bằng [Stop-LumiWorld.cmd](D:/LumiDeploy/Stop-LumiWorld.cmd). Tab trạng thái đã mở từ phiên bản trước có thể còn ghi DEMO cho đến khi mở lại tab đó. READY của web có thể xuất hiện trước admin. Chờ Admin READY. Nếu vừa đổi kênh, trở về website và chọn lại nút quản trị.
- Xem log trong PowerShell bằng `Get-Content D:\LumiDeploy\AdminRemote\status.log -Tail 20 -Wait`. Log này dùng UTC. Dùng `Get-Content D:\LumiDeploy\AdminRemote\service.log -Tail 20 -Wait` cho HTTP nội bộ. Không gửi file cấu hình, cookie hay khóa lên chat.
- Lệnh bật chạy bản .NET đã publish và kiểm tra tại `D:\LumiDeploy\AdminRemote\api`. Mã nguồn backend nằm trong worktree admin-a01. Việc sửa riêng `D:\Lumi\src` không tự cập nhật DLL khi bật lại. Thư mục Vercel quản trị đang dùng là `D:\LumiDeploy\AdminRemote\portal`. Không deploy lại thư mục admin-portal DEMO cũ. Bản web đã đồng bộ về `D:\LumiDeploy\portal`.
- Cổng 18081 chỉ nhận kết nối loopback có xác thực. Cổng 18082 chỉ nhận gói đã mã hóa. Vercel Function và tiến trình trên PC là hai đầu giải mã, trình duyệt dùng HTTPS đến Vercel. Tách hai chiều bằng HKDF, dùng AES-256-GCM, kiểm tra thời gian trong 30 giây, lưu nonce chống phát lại và xác thực đầu kia trước khi chuyển phiên. Kênh này chỉ dành cho quản trị. Luồng đăng nhập web gốc đi qua tuyến player hiện có.
- Khi mất kênh, supervisor thử lại với thời gian chờ tăng dần, thay khóa và triển khai riêng project admin. Khóa kênh tối đa 24 giờ, hệ thống chủ động thay sớm 2 phút. Mỗi lần thay kênh cần CLI Vercel đăng nhập và còn hạn mức triển khai. Không thử chờ đủ 24 giờ. [Cloudflare mô tả Quick Tunnel dành cho thử nghiệm](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/). Chuyển sang tên miền và tunnel cố định tại A8.
- Muốn ngắt riêng admin khi có sự cố, tạo file trống `D:\LumiDeploy\AdminRemote\disabled`. Tiến trình theo dõi sẽ đóng kênh và API quản trị. Đổi tên file này khi muốn bật lại. Nếu cần quay về bản A6, tắt server trước, dùng hai script cũ ở `D:\LumiDeploy\AdminRemote\before`, khôi phục deployment web `dpl_Cvnw2boBhpU1n9wGkUr6CzPQqxdr` và admin `dpl_FK2EzrbaoNBHHN7x5HLQMBugVeG9`, rồi kiểm tra lại ba host. Giữ nguyên DB. Khôi phục dump vào DB khác để đối chiếu trước khi quyết định thay thế dữ liệu.
