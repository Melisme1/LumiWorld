# A4 · Đơn nạp, đối soát Gem và chợ

**Đạt 4/4 mục chỉ đọc trên QA ngày 13/12/2026.** [Mở bản thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd) · [Biên bản kiểm thử](checks.txt) · [Kế hoạch quản trị](../Plan-Admin-LumiWorld.md)

## Xem thử

1. Chạy `Open-AdminQA.cmd`, giữ cửa sổ lệnh mở. Chọn **Vào trang quản trị**, rồi **Tiếp tục** khi công cụ QA đã điền OTP. Nếu mã vừa được dùng, đợi chu kỳ 30 giây tiếp theo và xóa mã cũ để công cụ điền lại. Chỉ dùng tài khoản thử.
2. Vào **Đơn nạp Gem**, nhập `QA-`, chọn **Sandbox** và bấm **Áp dụng**. Ba đơn minh họa đã thanh toán có tổng giá trị 170.000 ₫. Đây là dữ liệu giả. Chọn mã đơn để xem căn cứ đối soát.
3. Vào **Đối soát ví Gem**, tìm `qaGem`. So sánh hai ví bên dưới. Mở tài khoản để xem các dòng sổ cái từ mới đến cũ.
4. Trong **Chợ và giao dịch**, tìm `capybara`. Lô thử giá 120 Coins, phí 6 Coins, người bán nhận 114 Coins. Chọn **Đổi thẻ** để xem giao dịch 2 thẻ rái cá đổi 1 thẻ cáo và lịch sử chấp nhận. Đổi thẻ không sử dụng Coins.
5. Có thể mở các danh sách đã lọc theo ID từ chi tiết người chơi. Dùng **Đặt lại** để bỏ bộ lọc. Thời gian hiển thị theo UTC+7. Bảng kết quả có 20 dòng mỗi trang. Tổng tính theo toàn bộ kết quả đã lọc.

| Đơn thử | Bằng chứng VNPay giả lập | Kết quả |
|---|---|---|
| QA-LIME-01 | Return có chữ ký | 50.000 ₫, 55 Gem, khớp. Ví qaGemLime có đầu sổ 100, nạp 55, thưởng 4 và tiêu 5, còn 154. |
| QA-MINT-02 | QueryDR | 20.000 ₫, 20 Gem, đã thanh toán nhưng thiếu bút toán. |
| QA-MINT-03 | IPN | 100.000 ₫, chốt 115 Gem nhưng ghi 111. Ví qaGemMint thực tế 110, theo sổ 111. |

Các sai lệch trên do bộ dữ liệu QA tạo có chủ đích. Không tự sửa đơn, cộng Gem, chuyển thẻ, hoàn hàng hay ghi bản lưu. Chức năng điều chỉnh số dư chưa được duyệt riêng nên không có nút hoặc API điều chỉnh trong A4. IPN thật vẫn tạm hoãn.

## Cách đọc số liệu

- Từ thẻ **Đơn đã thanh toán**, hệ thống lọc theo ngày thanh toán. Danh sách tra cứu mặc định theo ngày tạo. Hai mốc được hiển thị riêng. Bộ lọc ngày bao gồm cả ngày cuối và giới hạn 90 ngày mỗi lần. Bỏ trống cả hai ngày để xem toàn bộ.
- Chỉ số tiền của đơn Paid thuộc nhóm **Thật** được coi là tiền thật. Đơn cũ không có bằng chứng môi trường nằm ở **Chưa phân loại**. Không suy ngược từ máy đang chạy. Đơn thử mới được gắn Sandbox tại thời điểm tạo. Với VNPay, chỉ nhận nhóm thật khi cấu hình môi trường kênh là `live`, ứng dụng chạy Production và có cấu hình cổng phù hợp. Không thay cấu hình thanh toán thật.
- Kiểm tra người nhận, lý do bút toán, số Gem, thời điểm, đơn chờ quá hạn và bút toán gắn sai đơn. Số dư đầu sổ được suy ra từ số dư sau dòng đầu tiên trừ biến động của dòng đó. Đây không phải xác nhận độc lập cho số dư gốc. Ví không có bút toán sẽ báo **Chưa đủ dữ liệu**. Phép kiểm tra tính toàn bộ biến động, kể cả tiêu, thưởng và điều chỉnh lịch sử, kiểm tra tính liên tục từng dòng và tổng cuối so với ví.
- Nguồn VNPay chỉ phản ánh phản hồi gần nhất mà hệ thống lưu. Chưa rõ IPN không đồng nghĩa chưa nhận IPN. A4 không gọi tra soát VNPay từ xa. Mã giao dịch đã che, không trả về URL, chữ ký, dữ liệu phản hồi thô hoặc vé thanh toán.
- Phí chợ lấy từ nhật ký mua đúng lô. Nếu thiếu chứng cứ, không lấy mức phí hiện tại để ước tính. Tổng thu phí chỉ tính phần đã có bằng chứng.

## Kiểm thử và hình ảnh

Đạt 173/173 kiểm thử .NET, 45 lượt kiểm tra A4 trên Edge và 57 lượt hồi quy dashboard. Đã kiểm tra phân quyền, tách môi trường, ngày Việt Nam, lệch chủ bút toán, đứt quãng số dư, đơn thiếu bút toán, phí lô hàng, lỗi 503, bàn phím và hai phiên admin đọc lặp. So sánh trước và sau cho thấy dữ liệu đơn mẫu, ví, sổ, lô hàng, trao đổi và bản lưu không thay đổi khi tra cứu. Cảnh báo biên dịch CS8631 tại LeaderboardTests.cs có từ trước.

| Giao diện | Máy tính | Máy tính bảng 768 px | Điện thoại 390 px |
|---|---|---|---|
| Đơn nạp | [Danh sách](orders.png) · [Chi tiết](payment.png) · [Thiếu bút toán](missing.png) · [VNPay](vnpay.png) | [Danh sách](orders-768.png) · [Chi tiết](order-768.png) | [Danh sách](orders-390.png) · [Chi tiết](order-390.png) |
| Ví Gem | [Đối soát](wallets.png) · [Sổ cái](wallet.png) | [Danh sách](wallets-768.png) · [Chi tiết](wallet-768.png) | [Danh sách](wallets-390.png) · [Chi tiết](wallet-390.png) |
| Chợ | [Các lô](market.png) · [Chi tiết lô](listing.png) | [Chợ](market-768.png) | [Chợ](market-390.png) |
| Đổi thẻ | [Chi tiết](trade.png) | [Đổi thẻ](trades-768.png) | [Đổi thẻ](trades-390.png) |

## Triển khai và phục hồi

Mã nguồn nằm trong [worktree backend](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld). Chỉ áp dụng [migration 027](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/database/migrations/027_commerce_audit.sql) cho QA và DB kiểm thử riêng. Bản chạy mới cần 027 sau 026. Chưa triển khai Vercel, API thật hoặc DB thật.

Để chạy lại kiểm thử trên máy này, bật AdminQA và chạy [Test-Commerce.ps1](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tests/AdminCommerce/Test-Commerce.ps1) bằng PowerShell. Script kiểm tra cụm QA, tạo dữ liệu giả nếu chưa có và lưu ảnh riêng trong thư mục AdminQA. Kết quả dashboard QA có thể khác A3 do đã thêm hai tài khoản, ba đơn mẫu và giao dịch thử.

Bản sao lưu trước 027 nằm tại `D:/LumiDeploy/AdminQA/A4/before.dump`. Đã kiểm tra danh mục bản sao lưu. Nếu cần quay lui, dừng ghi trên QA, sao lưu trạng thái hiện tại, khôi phục bản trước 027 vào DB thử mới, xác minh schema và chuyển API cũ sang DB đó. Giữ DB hiện tại để đối chiếu. Chưa diễn tập khôi phục toàn bộ.
