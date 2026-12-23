# A2.1 · Nạp Gem trên website LumiWorld

**Đạt trên QA ngày 13/12/2026.** [Mở bản thử với tài khoản giả](D:/LumiDeploy/AdminQA/Open-TopupQA.cmd) · [Xem dưới dạng khách](http://localhost:18120/topup/) · [Kết quả kiểm thử](checks.txt)

## Cách xem

Mở `Open-TopupQA.cmd` trên máy demo và giữ cửa sổ lệnh mở. Edge dùng hồ sơ tạm, đăng nhập bằng tài khoản QA và chọn sẵn gói 55 Gem để bạn xem. Bấm **Đăng xuất** để xem giao diện khách. Công cụ thử tự chọn gói trong trình duyệt, website không ghi nhớ lựa chọn. Tránh dùng tài khoản thật trên QA.

Cổng 18120 chỉ mở tại máy này. VNPay trỏ về địa chỉ thử cục bộ không nhận thanh toán. Nếu tự bấm nút thanh toán, bạn sẽ tạo đơn QA rồi gặp trang không kết nối được. Phép thử tự động bên dưới dùng trang mô phỏng thay cho bước mở ngân hàng.

## Đối chiếu trước và sau

| Tình huống | Điện thoại 390 px | Máy tính bảng 768 px | Máy tính 1440 px |
|---|---|---|---|
| Chưa đăng nhập | [Trước](before-guest-390.png) · [Sau](after-guest-390.png) | [Trước](before-guest-768.png) · [Sau](after-guest-768.png) | [Trước](before-guest-1440.png) · [Sau](after-guest-1440.png) |
| Đã đăng nhập, có lịch sử | [Trước](before-history-390.png) · [Sau](after-history-390.png) | [Trước](before-history-768.png) · [Sau](after-history-768.png) | [Trước](before-history-1440.png) · [Sau](after-history-1440.png) |
| Tên dài, chưa có đơn | [Trước](before-empty-390.png) · [Sau](after-empty-390.png) | [Trước](before-empty-768.png) · [Sau](after-empty-768.png) | [Trước](before-empty-1440.png) · [Sau](after-empty-1440.png) |
| Chọn gói 55 Gem | [Trước](before-selected-390.png) · [Sau](after-selected-390.png) | [Trước](before-selected-768.png) · [Sau](after-selected-768.png) | [Trước](before-selected-1440.png) · [Sau](after-selected-1440.png) |
| Lỗi tải gói (503) | [Trước](before-error-390.png) · [Sau](after-error-390.png) | [Trước](before-error-768.png) · [Sau](after-error-768.png) | [Trước](before-error-1440.png) · [Sau](after-error-1440.png) |

Ảnh bổ sung gồm [nhắc phụ huynh](after-minor-390.png), [mất kết nối khi tạo đơn](after-checkout-error-390.png) và [kết quả thanh toán](after-return-390.png).

- Bản cũ ở 390 px tràn ngang 177 px khi có lịch sử và 9 px khi tên dài. Bản mới không tràn trang ở cả 15 trường hợp. Lịch sử chuyển sang thẻ trên điện thoại. Thời gian hiển thị theo giờ Việt Nam.
- Dùng lại `site.css` của website cho nhận diện, màu sắc, phông chữ, nút và viền tiêu điểm. Sáu gói hiển thị tổng Gem, phần cơ bản, phần thưởng nếu có và số tiền từ API. Gói mới ngoài danh sách dịch giữ tên từ máy chủ.
- Đã thử chọn gói bằng Enter và phím cách, kiểm tra tiêu điểm, đăng nhập tại chỗ, tải lại, đăng xuất, số tiền 1.000.000 ₫, SePay chưa khả dụng, nhắc phụ huynh và lỗi kết nối.

## Nghiệp vụ và giới hạn kiểm thử

- Đạt 14/14 kiểm thử .NET cả trước và sau trên cơ sở dữ liệu thử riêng. Kiểm tra vé một lần, chữ ký, số tiền, trạng thái đơn, hủy, xác nhận và chống cộng trùng. Có cảnh báo kiểu nullable CS8631 ở `LeaderboardTests.cs` ngoài phạm vi.
- Trên Edge, trước và sau đều gửi một POST tới `/api/v1/payments/orders` có khóa chống trùng khi bấm hai lần. Gói `gems_55` qua `vnpay` nhận 55 Gem với giá 50.000 ₫. GET `/api/v1/payments/orders/{id}/checkout` trả đúng mã đơn, `vnp_Amount=5000000` và đường dẫn `/payments/vnpay/return`.
- Dùng khóa thử cục bộ, gửi IPN hai lần nhận mã 00 và 02. Số dư chỉ tăng 55 Gem một lần. Trang trả về hiển thị kết quả cho chủ đơn, ẩn thông tin khi đăng xuất và báo lỗi tiếng Việt khi chữ ký sai. Không gọi ngân hàng hay VNPay từ xa.
- Thay đổi tại [giao diện nạp](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/src/Lumi.Api/wwwroot/topup) và phần dựng HTML trả về trong [VnPayEndpoints.cs](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/src/Lumi.Api/Features/Payments/VnPayEndpoints.cs). Khi triển khai cần đưa cả tài nguyên tĩnh và giao diện trả về của API lên cùng đợt.
- Chưa triển khai lên Vercel hoặc máy chủ thật. Tài khoản, đơn và số dư phát sinh chỉ nằm ở QA. Các phép thử có tạo thêm tài khoản và đơn nên tổng trên dashboard QA có thể khác mốc A2.
