# A5 · Cấu hình hệ thống

**13/12/2026 · Hoàn tất 6/6 mục trên QA.** [Mở Admin QA](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd) rồi chọn **Cấu hình** ở cuối thanh điều hướng. Đây là máy chủ thử nghiệm, chưa triển khai lên hệ thống thật.

## Kiểm tra trước demo

| Mục | Thao tác và kết quả |
| --- | --- |
| Tham số | Tìm theo tên tiếng Việt hoặc khóa kỹ thuật trong 77 khóa đang có trên QA. Bốn nhóm gồm Trò chơi, Kinh tế, Quảng cáo và Video. [Máy tính](settings.png) · [Điện thoại](settings-mobile.png) |
| Chỉnh sửa | Chọn **Chỉnh sửa** để so sánh giá trị và đọc tác động. Nhập lý do rồi lưu. Nếu quá 5 phút từ lần xác minh gần nhất, nhập mã mới. Đây là kiểm tra trước thao tác nhạy cảm, phiên admin vẫn được giữ. [So sánh](compare.png) · [Thư mục video](media-mobile.png) |
| Khôi phục | Mở **Lịch sử** ở đúng dòng, chọn **Khôi phục bản …**. Hệ thống lấy giá trị trước thay đổi đó từ lịch sử, kiểm tra lại các ràng buộc và tạo phiên bản mới. Chỉ áp dụng cho một tham số mỗi lần. [Lịch sử và người thực hiện](history.png) |
| Bản phát hành | Đối chiếu phiên bản trên trang tải với kênh cập nhật Vercel. Xem kênh R2 và gói game trên máy ở hai ô riêng. [Máy tính](releases.png) · [Điện thoại](releases-mobile.png) |
| Thông báo | Soạn, xem trước, chọn kênh dự kiến và giờ Việt Nam, rồi **Lưu nháp**. Có thể mở lại và chỉnh sửa. Đến giờ dự kiến vẫn không gửi. Chưa có kênh nhận được duyệt, tác vụ gửi, email hoặc quà. [Soạn thảo](preview.png) · [Danh sách](notices-mobile.png) |
| Trạng thái | Kiểm tra kết nối, thời điểm nhận dữ liệu và độ cũ của kết quả. Nếu mất kết nối hoặc có xung đột, đóng hộp thoại và **Làm mới** để đối chiếu trước khi thao tác tiếp. |

## Kết quả

- Đạt 178/178 kiểm thử .NET, 36 lượt kiểm tra A5 và 57 lượt hồi quy dashboard trên Edge. [Kết quả đã lọc](checks.txt).
- Hai phiên admin cùng đọc giới hạn đảo 500 ô. Admin A xác minh lại và tăng lên 501. Admin B gửi phiên bản cũ, nhận HTTP 409 và thấy giá trị mới. Admin A khôi phục về 500. Đã đối chiếu phiên bản mới với người thực hiện và nhật ký. Vai trò DB của ứng dụng không được sửa hoặc xóa lịch sử.
- Chặn ghi trực tiếp và khôi phục vào `site.download.*`, kể cả khi dữ liệu đúng định dạng. Thư mục video vẫn nhận URL HTTPS hợp lệ hoặc giá trị trống. Thử từ chối cấu hình sai kiểu, vượt giới hạn, khôi phục giá trần thấp hơn giá sàn hiện tại và sửa bản nháp cũ.
- Đã thử mất mạng và mô phỏng API trả 503. Giao diện giữ thời điểm thành công gần nhất và phục hồi sau khi tải lại.

## Phạm vi phát hành

- Website và kênh launcher Vercel cùng hiển thị **0.4.1**. Đã xác minh chữ ký ECDSA của metadata cập nhật. SHA-256 trên trang tải thuộc bộ cài EXE, SHA-256 trong gói cập nhật thuộc tệp NUPKG. Dashboard so sánh phiên bản và không tải lại các tệp lớn để tính hash.
- R2 trả 404 cho `channels/stable.json` nên game công khai hiện **Sắp ra mắt**. Bản 1.2.3 trên máy chỉ có chữ ký thử. Chưa có bản game công khai để kiểm tra đối chiếu hai bản thật. Khi không kết nối được hoặc chữ ký sai, hiển thị lỗi riêng.
- Lịch sử bắt đầu từ thay đổi đầu tiên qua API sau migration 028. Giá trị trước lần sửa đó cũng có thể khôi phục. Cache của tiến trình ghi được làm mới khi đọc tiếp, tiến trình khác có thể giữ cache đến 30 giây. Giới hạn mới trong `SettingRules.cs` cần được đối chiếu với thông số vận hành trước khi đưa lên máy thật.

## Tái kiểm tra trên máy QA

- Backend ở worktree `admin-a01/LumiWorld`, nhánh `backend`. Tài liệu ở nhánh `T.Anh`. Đã sao lưu riêng PostgreSQL QA trước migration `028_admin_config.sql`. Chưa cập nhật DB thật hay máy chủ thật.
- Biến `AdminReleases__Profile` trỏ đến hồ sơ phân phối chứa khóa **công khai**. `AdminReleases__Local` trỏ đến thư mục LumiWorldPublisher của máy QA. Không cần nhập khóa ghi R2 hoặc khóa ký. Máy chưa có hồ sơ sẽ báo chưa cấu hình.
- Chạy `api/tests/AdminSettings/Test-Settings.ps1` trong worktree backend với hai tài khoản mẫu và QA đang mở. Bài thử dùng cơ sở dữ liệu QA riêng, tạo bản nháp thử và hai bản ghi lịch sử, khôi phục số ô ban đầu. Phần kiểm tra kênh phát hành giả định trạng thái hiện tại trước khi phát hành game.
- API quản trị dưới `/api/v1/admin` gồm `GET/PUT /config`, `GET /config/history`, `POST /config/restore`, `GET /releases/status`, `GET/PUT /notices`. Không có API phát hành hoặc gửi thông báo.
