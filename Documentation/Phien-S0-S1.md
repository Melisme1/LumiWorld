# Kết quả S0 và S1 · 12/12/2026

## S0 · Môi trường, phạm vi và tương thích

- Mốc Unity `25862b82` có thay đổi cục bộ. Backend ngoài Git, bản sao mã C# trước sửa ở `D:/LumiDeploy/StageS1/baseline`, SHA-256 DLL thử trước sửa bắt đầu bằng `8C3A2B5D5235`.
- PostgreSQL 18 mới, riêng ở `127.0.0.1:55484/postgres`, thư mục `D:/LumiDeploy/StageS1/pg`, 23 migration đầu, role API `lumi_app`. Cả hai API thử dùng chung DB này và khóa JWT ngẫu nhiên riêng. Cổng 18084 mô phỏng demo chặn admin (404), cổng 18085 nội bộ cho admin. Không có tunnel.
- Trước thử có qaone, qatwo, qaadm1 và qaadm2. Hai tài khoản sau là admin. Cả bốn chưa có dòng ví (0 Gem), chưa có save (baseRevision 0), không có giao dịch hay đơn nạp. Hai HttpClient mô phỏng game và hai admin đăng nhập thành công. Hai tab Edge Playwright chung context dùng sessionStorage và fetch /auth/me nhận đúng qaone và qatwo. Đây là thử API trong tab, chưa nghiệm thu UI hoặc Unity.

| Thành phần | Trước S1 | Điều kiện bật quản lý phiên |
|---|---|---|
| Windows 0.1.0 và Unity Editor | JWT player cũ, save dựa vào revision | Cần S2, không cho JWT cũ hoặc token web ghi gameplay. |
| Launcher 0.3.1 | Đăng nhập chung, vé 60 giây | Cần S2 đổi đường đăng nhập và gọi start trong game. |
| Web và trang nạp | Dùng chung khóa theo tab, logout cũ ảnh hưởng nhiều phiên | Chuyển logout-current ở S3. |
| API demo PID 17132 cổng 18080 | DLL 25992C957028, script share-vercel đặt DB lumi | Không đổi tiến trình này. |
| API nội bộ PID 34224 cổng 8080 | DLL C3D40AAA1A14 | Cả hai kết nối tới ::1 cổng 5432 theo TCP. Cấu hình Development của API nội bộ đặt DB lumi. Chưa kiểm tra biến ghi đè lúc chạy. |

**Chặn triển khai** — Coi hai API thật có thể ghi chung DB. Trước khi bật phải xác minh tên DB từng tiến trình, ngừng nhận ghi từ tất cả bản cũ, chuyển cả hai API đồng thời và kiểm tra không còn lối vào cũ. Không truy vấn PostgreSQL thật để xác nhận trong lượt này.

## Phân loại API hiện có

| Bên gọi | Phạm vi |
|---|---|
| Chưa đăng nhập | Đăng ký, đăng nhập, cấu hình công khai, site, gói nạp, nhà cung cấp, BXH công khai. Không có quyền ghi gameplay. |
| Web và game đang hoạt động | Hồ sơ, số dư, xem và tạo đơn của mình, checkout. Tạo đơn dùng Idempotency-Key. |
| Launcher | Hồ sơ, phiên và cấp vé. Đổi vé một lần chỉ nhận danh tính chờ vào game. |
| Game đang hoạt động | Đọc và PUT saves/me kể cả tạo đảo, reset và bỏ chia sẻ. Đọc, PUT và DELETE worlds/me, vị trí, thăm đảo và obstacles. Rivers, settlements và BXH trong game. Không có API kho riêng, kho đi qua save, inbox, chợ và giao dịch. |
| Game đang hoạt động | Inbox ack và dev-item, tạo/mua/hủy listing, đề nghị/nhận/từ chối/hủy trade, spend Gem, nhận thưởng thành tích, cấp/xem/nhận vé quảng cáo. Các ghi của hành động vào tài khoản đối tác thuộc cùng giao dịch của người gửi. |
| Trang quảng cáo | start/complete dùng vé của game. Phải kiểm tra phiên nguồn khi ghi. |
| Admin | Login nội bộ kiểm tra role, token riêng cho admin, config, đình chỉ/mở khóa, đổi role, BXH, thống kê và logout. Không cấp quyền game qua token admin. |
| Server, thanh toán | Tách /topup/pay theo vé, VNPay return/IPN, đối soát, ghi có, hết hạn đơn/listing/trade và thư hoàn trả. Không yêu cầu phiên game còn sống để đối soát. Không gọi nhà cung cấp khi thử. |

## S1 · Hợp đồng API cho S2 và S3

Bật riêng khi cấu hình `Sessions__Enabled=true` và có migration `024_sessions`. Thiếu migration thì API từ chối khởi động ở chế độ này. Mặc định tắt. Chế độ mới dùng audience JWT riêng. `sid` là mã phiên, `jti` là mã của từng JWT, `gen` là thế hệ quyền chơi. Backend lấy loại phiên theo endpoint xác thực và đối chiếu lại DB. Nhãn thiết bị chỉ để hiển thị, tối đa 32 ký tự sau lọc.

Các đường dưới đây nằm sau `/api/v1/auth`. Các thao tác dùng Bearer trừ đăng nhập, đăng ký và đổi vé.

| Yêu cầu | Kết quả và cách dùng |
|---|---|
| POST /login, /register | Tạo phiên web. Token này không được vào đảo. Sau đăng ký trong game cần đăng nhập qua /game/login. |
| POST /game/login | Gửi username, password và deviceLabel tùy chọn. Nhận accessToken chờ tối đa 5 phút, gen 0. Không dùng token này cho save. |
| POST /launcher/login → POST /launcher/ticket → POST /launcher/exchange | Launcher đăng nhập bằng mật khẩu. Cấp vé 60 giây, đổi một lần bằng trường ticket. DB lưu hash, dùng được giữa hai API. Đổi xong nhận token chờ như đăng nhập game trực tiếp. |
| POST /game/start | Nếu trống hoặc phiên cũ hết hạn thì nhận state active, generation và accessToken chơi. Nếu đang có máy khác thì 409 GAME_SESSION_ACTIVE kèm challengeId, expiresAt, deviceLabel, lastSyncAt và stale. Hủy bằng logout-current của phiên chờ, hoặc để hết hạn. |
| POST /game/confirm | Chỉ gửi challengeId sau khi người dùng đồng ý. Hạn tối đa 60 giây, gắn với phiên chờ và thế hệ đang chơi. Sai, hết hạn, gửi lặp hay đã đổi chủ thì 409 GAME_CONFIRM_STALE. Không tự xác nhận lại. |
| GET /game/status | Khi mất phản hồi, dùng đúng token chờ còn hạn của yêu cầu. pending nghĩa là chưa có quyền. active trả lại token chơi với cùng sid và thế hệ, giữ hạn gốc. Sau khi được cấp quyền, đọc save mới nhất trước khi cho chơi. |
| POST /game/heartbeat | Token chơi, nhịp gợi ý 30 giây. Quá 120 giây chỉ báo stale. Phiên chưa hết hạn vẫn yêu cầu xác nhận chuyển. |
| GET /sessions | Chỉ phiên còn hiệu lực thuộc tài khoản, kèm cờ current và activeGame. Không trả mật khẩu, JWT, mã xác nhận hay vé. |
| POST /sessions/{id}/revoke, /logout-all | Gửi trường password để xác thực lại. Sai trả 403 REAUTH_REQUIRED, phiên không thuộc mình trả 404. Logout-all thu hồi cả quản trị, vé launcher và link nạp chưa dùng, giữ đơn và lịch sử. |
| POST /logout-current | Chỉ phiên hiện tại và quyền phụ thuộc. Game đã đổi vé tiếp tục chạy nếu launcher thoát. Đăng xuất game giải phóng quyền, không xóa save. |
| POST /logout | Tương thích cũ, thu hồi mọi phiên player kể cả web, launcher và game. Không dùng cho nút thoát thông thường mới. |
| /api/v1/admin/login và /api/v1/admin/logout | Chỉ dùng nội bộ như trước. Ở S1 logout thoát đúng phiên admin. Hạ role vô hiệu phiên admin, giữ quyền game. Không mở đường dẫn admin công khai. |

Khi chuyển máy, API chặn máy cũ bằng `401 GAME_SESSION_REPLACED`. Lệch revision vẫn là `409 SAVE_CONFLICT`. Mất mạng hoặc 5xx không xác nhận kết quả. S2 cần giữ bản cục bộ và kiểm tra lại trạng thái. Không tự thử xác nhận hoặc ghi đè.

## Kết quả kiểm tra

- Build Release bản thử sạch, không lỗi hoặc cảnh báo. SHA-256 rút gọn của DLL là `B542C5DB625F`, của migration là `08E583508992`. Bộ hồi quy chế độ cũ đạt 166/166 trên DB mới riêng của cùng cụm QA. Bản Debug của project test có cảnh báo nullable CS8631 ở LeaderboardTests.cs dòng 150.
- 29 điểm kiểm tra tự động trên hai API bật S1, gồm tranh quyền khi chưa có save, hai yêu cầu lưu đầu cùng revision, hai xác nhận chuyển đồng thời, hủy, hết hạn, thử lại, khôi phục qua status và cô lập hai tài khoản cùng IP. Kiểm tra riêng cho thấy hai chế độ từ chối JWT của nhau. Không chạy song song chế độ cũ và mới trên DB thật.
- Đã giữ khóa dòng save hoặc ví ở DB thử để tạo hai thao tác chờ thật. Khi lệnh ghi đến trước, máy mới đọc đúng revision và số dư. Gửi lại lệnh trừ 7 Gem với cùng Idempotency-Key chỉ có một dòng sổ cái cho khóa đó. Khi chuyển đến trước, lệnh lưu cũ đã qua xác thực vẫn bị từ chối trong transaction. Không có quyền chơi sai chủ hoặc hai phiên game hoạt động cùng tài khoản trong truy vấn đối chiếu.
- Đã kiểm tra đăng xuất theo phạm vi, vé launcher dùng lại, chặn liên kết quảng cáo máy cũ, chủ phiên, mật khẩu sai, khóa/mở tài khoản, hạ và trả role. Tạo đơn giả trên DB thử, đăng xuất tất cả vô hiệu link nạp nhưng trạng thái đơn vẫn Pending. Không gọi VNPay hay SePay.
- Hai tab Edge thử trực tiếp với API và sessionStorage, hai client game mô phỏng và hai tài khoản admin. Chưa chạy Unity, bản Windows, launcher thực, ngủ máy, mất focus, mạng 4G, giao diện hai tab hay IPN. Những ca SES tích hợp còn mở. Chưa bật demo, chưa đổi Vercel, chưa build game hay tải R2.

## Chạy lại trên máy này

Mã server ở `D:/Lumi/src/Lumi.Api`, migration ở `D:/LumiDB/migrations/024_sessions.sql`. Thử lại bằng PowerShell 7 với `pwsh -NoProfile -File D:/Lumi/tests/SessionLab/Invoke-LabChecks.ps1` khi cụm QA đang dừng. Script dùng cụm QA đã chuẩn bị, kiểm tra đường dẫn dữ liệu, cổng và định danh API, chạy các ca trên tài khoản giả, giữ dữ liệu mẫu và dừng tiến trình QA. Kết quả ở `D:/LumiDeploy/StageS1/results.txt` và hồi quy riêng ở `compat.log`. Không sao chép thư mục lab hoặc khóa máy vào Git. Không dùng lệnh test mặc định trỏ DB có sẵn.

**Trước triển khai thật** phải xác nhận cấu hình hiệu lực cả hai tiến trình, có client S2–S3 đã thử và được duyệt thay đổi DB. Nếu phải quay lui thì dừng nhận ghi, giữ save, lịch sử và thế hệ, chỉ mở lại với bản hỗ trợ kiểm tra quyền phiên. Không chuyển riêng một API về chế độ cũ.
