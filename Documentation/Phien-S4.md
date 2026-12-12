# S4 · Hai admin và quản lý phiên của player

**13/12/2026 · Đã kiểm tra tại QA nội bộ.** [Kế hoạch phiên](Plan-Quan-ly-phien-LumiWorld.md) · [Checklist demo](Checklist-demo-website.md)

## Dùng công cụ hiện có

1. Đăng nhập ở `/admin/` trên host nội bộ. Chọn **Players → Sessions** tại dòng của player. Hai tab có thể đăng nhập bằng hai tài khoản admin độc lập.
2. Đối chiếu username, kênh web/game/launcher, thiết bị, mã ngắn và thời điểm hoạt động theo giờ Việt Nam. Chọn **Force sign out** trên một dòng hoặc **Force sign out all** cho toàn bộ phiên của player.
3. Đọc lại phạm vi và tác động. Nhập lý do hỗ trợ, mật khẩu của chính admin và xác nhận. Có thể hủy. Không nhập thông tin bí mật vào ô lý do vì nội dung sẽ được ghi vào nhật ký.
4. Khi có thay đổi đồng thời, giao diện tải trạng thái mới. Xem lại trước khi quyết định gửi lệnh mới. Khi mất quyền, đăng nhập lại bằng tài khoản còn quyền.

## Bằng chứng ngày 13/12

API Release biên dịch thành công. **14/14 nhóm kiểm tra S4 đạt** trên Edge headless và API. Cụm PostgreSQL QA dùng cổng 55484. Lượt xác minh cuối dùng database mới chạy 24 migration, ban đầu không có player. Tạo bốn tài khoản giả, cấp quyền cho đúng hai admin. API nội bộ chạy cổng 18085 và API mô phỏng host người chơi chạy cổng 18084. Cả ba dịch vụ QA đã dừng. Giữ lại dữ liệu QA, không chạy migration hoặc truy vấn trên database thật.

| Ca kiểm tra | Kết quả |
|---|---|
| Hai admin cùng trình duyệt | Hai tab sử dụng hai phiên riêng. Tải lại vẫn đúng người. Tab sao chép qua window.open phải đăng nhập. Admin A thoát không làm B hoặc phiên game của A mất quyền. |
| Phân quyền | Không đăng nhập nhận 401. Player và phiên web thông thường của admin nhận 403. Công cụ hỗ trợ từ chối xem hoặc thu hồi phiên của tài khoản admin, kể cả chính mình. Host player QA trả 404 với trang, đăng nhập và API quản trị. |
| Buộc thoát một phiên | Hủy, thiếu lý do, sai phạm vi hoặc sai mật khẩu không thu hồi. Hai admin xác nhận cùng phiên game nhận 200 và 409. Game nhận 401 khi heartbeat, web và launcher vẫn dùng được. |
| Buộc thoát tất cả | Khi có thêm thiết bị trước lúc xác nhận, lệnh nhận 409 và danh sách hiển thị ba phiên. Xác nhận mới kết thúc đúng ba phiên. Player khác vẫn đăng nhập. |
| Khóa, ẩn xếp hạng, cấp quyền và cấu hình | Mỗi cặp yêu cầu cùng phiên bản có một 200 và một 409. Giao diện khóa và cấu hình hiển thị dữ liệu mới, không gửi lại lệnh cũ. Mở khóa không phục hồi phiên đã thu hồi. Thay đổi hai player độc lập nhận 200/200. |
| Bảo toàn quyền | Chặn tự khóa, tự đổi role, khóa trực tiếp admin khác và role ngoài player/admin. Giữ cả hai yêu cầu hạ quyền lẫn nhau cho tới khi quan sát thấy cả hai đang đợi khóa trong giao dịch. Sau khi nhả khóa, một yêu cầu thành công, yêu cầu của admin mất quyền nhận 401. Còn đúng một admin hoạt động. |
| Nhật ký | Đối chiếu 38 dòng thao tác và từ chối của hai admin, không tính đăng nhập. Kiểm tra thời gian, người thực hiện, đối tượng, mã yêu cầu duy nhất, lý do, kết quả và thay đổi. Mỗi thao tác thu hồi thành công chỉ ghi một lần. Không tìm thấy mật khẩu thử hay JWT admin A trong nhật ký. |

Khi tắt Sessions, 166/166 kiểm thử hồi quy API đạt ở database QA riêng. Bộ kiểm thử này không xác nhận giao diện mới chạy với API cũ. Hai admin dùng hai tab cùng máy, game và launcher được mô phỏng bằng client API. Không thay cho S5 có Unity Play Mode.

## Hợp đồng cho dashboard sau này

- Dùng `POST /api/v1/admin/web/login` cho trang nội bộ với cookie HttpOnly, Secure và mã tham chiếu theo tab tách khỏi website player. API admin cũ dùng bearer vẫn kiểm tra quyền và giới hạn kênh. Chưa chuyển sang luồng đăng nhập chung A1.
- `GET /api/v1/admin/players/{id}/sessions` trả username, version và danh sách các phiên player còn hiệu lực. Dùng `POST /api/v1/admin/players/{id}/sessions/revoke` với scope one kèm sessionId hoặc scope all không kèm ID, version, reason và password. Đọc lại sau khi thành công. Không đưa mật khẩu hoặc token vào log.
- Khi bật Sessions, các lệnh ghi S4 cần lý do và phiên bản. Thiếu phiên bản nhận 428, xung đột nhận 409. Dùng phiên bản dòng PostgreSQL xmin cho player và từng khóa cấu hình. Đăng nhập có thể đổi phiên bản player do cập nhật lần đăng nhập cuối. Danh sách phiên tính thêm ID và thế hệ game, không tính riêng thay đổi thời điểm heartbeat.
- Máy chủ khóa theo thứ tự cố định, kiểm tra lại quyền người thực hiện trong giao dịch và ghi thay đổi thành công cùng giao dịch. Yêu cầu bị từ chối sau khi vào bộ lọc admin có nhật ký riêng. Mã yêu cầu trả qua X-Request-Id. Không mở quyền admin trên host player.

## Mã và kiểm tra lại

- Mã API và giao diện nằm ngoài kho Git LumiWorld, trong `D:/Lumi/src/Lumi.Api/Features/Admin`, `Infrastructure/BrowserSession.cs`, `wwwroot/admin` và `wwwroot/assets/js/api.js`. Cần phát hành đồng bộ với Sessions bật và migration 024. Chưa deploy hoặc đổi máy chủ đang dùng.
- Bộ thử tại `D:/Lumi/tests/AdminSessions`. Kết quả và ảnh tại `D:/LumiDeploy/StageS4/passed.txt`, `sessions.png`, `compat.log`. Bản trước thay đổi ở `D:/LumiDeploy/StageS4/base`. Mã SHA-256 của DLL QA là `9458E32E34F9CBD0A779D9054A004452DA67C180F0337CE23EEC8CEE34AA8F91`.
- Chạy riêng từng bước trên máy QA bằng PowerShell 7. Từ thư mục bộ thử, chạy `pwsh -NoProfile -File ./Prepare-Lab.ps1` khi cụm QA đã dừng. Tại hai terminal riêng chạy `pwsh -NoProfile -File D:/LumiDeploy/StageS4/run.ps1 -Port 18085` và lệnh tương tự cho 18084. Chạy `pwsh -NoProfile -File ./Check-Lab.ps1` một lần trên database QA mới. Dừng hai API bằng Ctrl+C rồi dừng PostgreSQL QA bằng `pg_ctl stop -D D:/LumiDeploy/StageS1/pg -m fast -w` sau khi xác minh đúng cụm. Không đổi sang database thật.
- Đã cập nhật bốn lệnh quản trị của bộ thử S1 để gửi lý do và phiên bản. Đã kiểm tra cú pháp các script PowerShell. Chưa chạy lại toàn bộ S1 hoặc chạy lại từ đầu bằng hai script đóng gói mới. Bộ S4 nêu trên đã chạy trực tiếp với cùng mã kiểm thử.
