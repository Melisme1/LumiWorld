# A2 · Giao diện quản trị LumiWorld

**Đạt trên QA ngày 13/12/2026.** [Biên bản 55 kiểm tra](checks.txt) · [Ảnh trước A2](../Admin-A01/before-overview.png) · [Tổng quan mới](overview-1440.png)

## Xem thử

Mở [Open-AdminQA.cmd](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd) trên máy demo. Giữ cửa sổ lệnh mở. Edge sẽ đăng nhập tài khoản giả trong hồ sơ tạm. Chọn **Vào trang quản trị** và bấm **Tiếp tục** sau khi công cụ thử điền mã. Nếu vừa dùng cùng mã, đợi chu kỳ 30 giây tiếp theo và xóa mã cũ. Chỉ công cụ QA tự điền mã.

- Website thử dùng cổng 18120, quản trị thử dùng cổng 18121. Cả hai chỉ lắng nghe tại máy này. Không dùng mật khẩu thật ở đây.
- Mã nguồn nằm trong [worktree backend](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld). Không triển khai lên Vercel, không chép vào thư mục chạy thật và không kết nối DB thật. Không thay đổi trang nạp tiền của người chơi.
- Bản QA mới khôi phục từ bản sao lưu A0, giữ nguyên DB thử trước đó. Có 32 tài khoản giả gồm 25 player và 7 admin, 11 bản lưu và 7 đơn. Để thử biểu đồ, bộ dữ liệu A2 phân bố lại ngày tạo, thêm 735 hành động mô phỏng trong 89 ngày trước và đặt một tên hiển thị dài. Không dùng các số này làm báo cáo thật.

## Bằng chứng giao diện

| Mục | Ảnh |
|---|---|
| Tổng quan | [1440](overview-1440.png) · [1280](overview-1280.png) · [768](overview-768.png) · [390](overview-390.png) |
| Thanh tài khoản | [Khách](guest-1440.png) · [Player](player-1440.png) · [Admin](admin-1440.png) · [Khách 390](guest-390.png) · [Player 390](player-390.png) · [Admin 390](admin-390.png) |
| Xác minh | [Máy tính](otp.png) · [Điện thoại](otp-390.png) |
| Tài khoản | [Danh sách](players.png) · [Chi tiết bên phải](detail-1440.png) · [Chi tiết toàn màn](detail-390.png) |
| Các màn hình còn lại | [Bảng xếp hạng](ranking.png) · [Đơn nạp Gem](orders.png) · [Báo cáo ngày](reports.png) · [Nhật ký](history.png) · [Cấu hình](settings.png) |
| Gián đoạn | [Một khối lỗi](partial.png) · [Ngoại tuyến](offline.png) |

## Cách đọc số liệu

- **Người chơi** đếm role player, gồm tài khoản bị khóa. Bấm thẻ để xem danh sách. Dòng người chơi bị khóa trong **Cần xử lý** lọc riêng trạng thái này.
- **Hoạt động hôm nay** tính tài khoản duy nhất có sự kiện ngoài nhóm `admin.*`, kể cả quản trị viên dùng chức năng thường. So với hôm qua đến cùng giờ Việt Nam. Đây là số hoạt động trong ngày, không phải số người đang trực tuyến.
- **Tài khoản mới** tính cả hai role theo ngày tạo. **Đơn đã thanh toán** tính theo thời điểm thanh toán và giá VND chốt trên đơn. Hai thẻ này so với khoảng liền trước cùng số ngày và cùng giờ cắt nếu có hôm nay. Đơn QA chỉ dùng để thử. Không phân loại doanh thu thật dựa trên nhà cung cấp.
- **Cần xử lý** kiểm tra đơn đã trả tiền thiếu dòng cộng Gem và đơn chờ quá hạn tại thời điểm xem, không giới hạn theo kỳ báo cáo. Chưa có nguồn báo cáo vi phạm nên giao diện ghi “Chưa kết nối”. Nhật ký chỉ hiện trường đã chọn, không gửi chi tiết thô.
- Chọn 7, 30, 90 ngày hoặc khoảng tùy chỉnh đến 90 ngày. **Bảng dữ liệu** mở số liệu theo ngày của đúng khoảng chọn, tách lượt bán, Coins, chia sẻ đảo, lượt thăm và quảng cáo.

## Kiểm thử

- Edge tự động trên Windows, mô phỏng kích thước cửa sổ, chưa đo trên điện thoại thật. Đã kiểm tra menu bằng bàn phím, trả focus, vùng cuộn, tên dài, phân trang, lọc và truy cập chi tiết. Đã tính [độ tương phản của các cặp màu văn bản](contrast.txt), thấp nhất 4,74 trên 1. Chưa kiểm định toàn bộ theo WCAG.
- Mô phỏng một API trả 503, mạng ngoại tuyến rồi kết nối lại, khối phản hồi chậm, xung đột 409, mất phản hồi sau thao tác và 401 hết phiên. Hai ca thay đổi dữ liệu bị chặn tại trình duyệt trong bộ thử. Giao diện đọc lại trạng thái trước khi cho thao tác tiếp, không tự gửi lại. Không có lỗi JavaScript trong lượt cuối.
- Khi API QA đã sẵn sàng, từ lúc nhập mã xác minh đến khi xuất hiện biểu đồ, danh sách hoạt động, số người chơi và đơn thanh toán là **90 ms** trong lượt nghiệm thu. **P95 tìm kiếm là 13 ms** trên 30 lần thay đổi giữa hai tên, đo từ lúc nhấn Enter đến khi hàng đúng xuất hiện. Chỉ là phép đo cục bộ trên mẫu nhỏ, không gồm khởi động nguội hay độ trễ Internet.
- [Bộ thử Edge](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tests/AdminDashboard) dùng cơ sở dữ liệu mẫu cho 13/12/2026. Có thể chạy lại bằng [Test-Dashboard.ps1](D:/LumiDeploy/AdminQA/Test-Dashboard.ps1) khi API QA đang mở. Nếu đổi ngày thử, cập nhật ngày và kỳ vọng dữ liệu tương ứng.

