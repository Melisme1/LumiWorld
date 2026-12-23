# A3 · Tài khoản và xử lý vi phạm

**Đạt 8/8 nhóm trên QA ngày 13/12/2026.** [Mở bản thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd) · [Biên bản kiểm tra](checks.txt) · [Kế hoạch quản trị](../Plan-Admin-LumiWorld.md)

## Xem thử

1. Chạy `Open-AdminQA.cmd` trên máy demo, giữ cửa sổ lệnh mở. Chọn **Vào trang quản trị** trong trình duyệt được mở. Công cụ QA điền OTP ban đầu cho tài khoản giả. Bấm **Tiếp tục**. Nếu mã vừa dùng, chờ chu kỳ 30 giây tiếp theo và xóa mã cũ.
2. Trong **Tài khoản**, tìm theo ID hoặc tên. Chọn một tài khoản thử có tiền tố `qaP`. Xem bản lưu, Gem, trạng thái xếp hạng và các liên kết đơn nạp, lịch sử, hồ sơ. Danh sách mặc định 20 dòng, API tối đa 50. Lọc ngày theo giờ Việt Nam, tối đa 90 ngày mỗi lần.
3. **Quản lý phiên** cho phép chọn một phiên hoặc tất cả. Đọc kỹ thiết bị, phạm vi và ảnh hưởng, điền lý do rồi xác nhận mật khẩu quản trị **của môi trường thử**. Không nhập thông tin đăng nhập thật. Phiên đã thu hồi không tự phục hồi.
4. **Khóa tài khoản** có lựa chọn 1 giờ, 1 ngày, 7 ngày, thời điểm cụ thể theo UTC+7 hoặc vô thời hạn. Ô lý do tối đa 200 ký tự tính cả nhóm đã chọn. Dùng **Mở khóa** để kết thúc sớm. Đăng nhập lại sau khi mở. Xem nhật ký để đối chiếu cả hai hành động.
5. **Tạo hồ sơ vi phạm** từ chi tiết tài khoản. Mở **Hồ sơ vi phạm**, chọn **Bắt đầu xem xét**, sau đó xử lý hoặc bác bỏ. Khi xử lý có thể nhập số dòng nhật ký của hành động đã thực hiện trên đúng tài khoản. Đóng hồ sơ không tự áp dụng chế tài. Tổng quan chỉ đếm các hồ sơ thủ công chưa đóng. Chưa có nguồn báo cáo từ game.
6. Thử ẩn xếp hạng rồi tìm tên trong **Người chơi bị ẩn** ở bảng còn lại. Cờ ẩn áp dụng trên cả Hài hòa và Thành tựu. Bỏ ẩn không mở khóa tài khoản.
7. Trong **Có thể cấp quyền**, chọn player, kiểm tra ID, quyền trước và sau, ghi lý do và nhập chính xác username. Xác minh lại bằng OTP hoặc mã khôi phục nếu đã quá 5 phút. Khi cấp quyền, máy chủ thu hồi phiên web cũ. Game và launcher tiếp tục với quyền người chơi. Quản trị viên mới cần đăng nhập web lại và được thiết lập OTP riêng theo A1. Khi hạ quyền, phiên quản trị bị thu hồi ngay. Không có role thứ ba.
8. **Nhật ký quản trị** cho phép lọc theo người thực hiện, đối tượng, ngày, kết quả, mã dòng hoặc mã yêu cầu. Mở tên thao tác để xem thời điểm UTC, môi trường, thay đổi và lý do. Dòng cũ thiếu dữ liệu hiển thị dấu gạch ngang. Không có thao tác sửa hoặc xóa log.

## Bằng chứng

| Mục | Ảnh kiểm tra |
|---|---|
| Tài khoản | [Danh sách](players.png) · [Hồ sơ](profile.png) · [Phiên](sessions.png) |
| Xử lý | [Khóa có hạn](suspend.png) · [Vi phạm](cases.png) · [Xếp hạng](leaderboard.png) |
| Quyền và log | [Cấp quyền](promote.png) · [Nhật ký](audit.png) |
| Máy tính bảng 768 px | [Danh sách admin](admins-tablet.png) · [Hồ sơ vi phạm](cases-tablet.png) |
| Điện thoại 390 px | [Tìm kiếm](players-mobile.png) · [Chi tiết](profile-mobile.png) · [Xác nhận](confirm-mobile.png) · [Vi phạm](cases-mobile.png) · [Nhật ký](history-mobile.png) |

- .NET đạt 168/168. Kiểm thử hết hạn đặt mốc khóa của tài khoản thử về quá khứ rồi gọi lại API đăng nhập, kiểm tra token cũ và thử yêu cầu mở khóa từ phiên bản cũ. Không thay đồng hồ hệ thống.
- Edge đạt 74 lượt kiểm tra A3 và 55 lượt hồi quy dashboard, bao gồm các bước đăng nhập và bố cục. Đã thử hai admin cùng cập nhật, hai admin hạ quyền lẫn nhau, từ chối sai username, OTP cần xác minh lại, một hoặc mọi phiên, lịch sử bị từ chối, liên kết sai tài khoản, chặn ghi trùng và cache xếp hạng. Độ trễ tìm kiếm p95 trên 30 lượt tại máy QA là 12 ms.
- Các lần chụp và chạy thử có tạo tài khoản, đơn vị dữ liệu thử và lịch sử. Các tài khoản được thăng quyền trong lượt thử đã được hạ lại. Không xóa dữ liệu. Số liệu QA không đại diện cho môi trường thật.
- Mã kiểm tra được lưu trong [AdminModeration](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tests/AdminModeration). Chạy `Test-Moderation.ps1` bằng PowerShell trong môi trường AdminQA đã bật, lần lượt dùng `-Group flows`, `-Group roles`, `-Group duel`. Các nhóm này có ghi vào DB thử. Không dùng trên production.

## Phạm vi vận hành

Chỉ cập nhật [worktree backend](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld) và AdminQA trên máy này. Website thử ở cổng 18120, quản trị ở 18121, PostgreSQL thử ở 55484. Chưa triển khai Vercel, API thật hay DB thật. Không dùng mật khẩu, mã OTP hoặc tài khoản người chơi thật để demo. Việc cấp OTP cá nhân vẫn qua kênh riêng theo A1.

### Migration và phục hồi

- [026_admin_moderation.sql](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/database/migrations/026_admin_moderation.sql) bổ sung thời hạn khóa, hàm kiểm tra hiệu lực, bảng hồ sơ, chỉ mục và cập nhật hai view. Cần áp dụng theo thứ tự sau 024 và 025 trước khi chạy API mới. Mọi instance dùng cùng DB phải cùng hiểu thời hạn. Không có tác vụ nền ghi đè lệnh khóa mới.
- Đã sao lưu QA trước 026 tại `D:/LumiDeploy/AdminQA/A3/before.dump`. Nếu cần quay lui, dừng ghi ở QA, sao lưu trạng thái hiện tại, phục hồi bản trước 026 vào một DB thử **mới**, kiểm tra phiên bản schema rồi trỏ API cũ tới DB đó. Giữ DB mới có hồ sơ và log để đối chiếu. Không dùng dump QA cho hệ thống thật. Không chạy API cũ với DB 026 khi còn khóa có hạn vì API cũ chỉ đọc cờ khóa.
- Có thể kiểm tra lại giao diện với công cụ mở nhanh. Chưa diễn tập phục hồi toàn hệ thống và chưa thử qua Internet.
