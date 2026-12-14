# LumiWorld · Kế hoạch hoàn thiện quản trị và hạ tầng Vercel

**Bản kế hoạch ngày 12/12/2026** · [Kế hoạch website và launcher](Plan-Vercel-Launcher-LumiWorld.md) · [Checklist demo](Checklist-demo-website.md)

**Phạm vi đã chốt** — Chỉ có hai giá trị `player` và `admin`. Mọi admin có cùng quyền nghiệp vụ. Không thêm vai trò con, cờ chủ sở hữu, danh sách ID đặc quyền hay nhóm quyền riêng cho từng nhân viên. Không sửa dữ liệu, tạo project hoặc mở truy cập Internet trong bước lập kế hoạch.

**Đích demo** — Người chơi tiếp tục dùng link cũ. Admin đăng nhập cùng trang với player, chủ động chọn **Vào trang quản trị** rồi xem số liệu đúng nguồn, tra người chơi, xử lý vi phạm, đối chiếu Gem và kiểm tra lịch sử. Mỗi thao tác quan trọng phải trả lời được ai làm, làm gì, với ai, lúc nào, lý do và kết quả.

**Ưu tiên đã chốt** — Hoàn thành [quản lý phiên S0–S5](Plan-Quan-ly-phien-LumiWorld.md) và nghiệm thu SES-01 đến SES-14 trước khi bắt đầu A0. S4 chỉ dùng công cụ nội bộ hiện có để kiểm tra hai admin, chưa xây dashboard mới. Sau S5, hoàn thành A0–A3 trên máy để demo. A4–A5 bổ sung nghiệp vụ. A6 có thể chuẩn bị sau A0. A7 kiểm thử và chuyển đổi. A8 dành cho tên miền đã được duyệt.

## 1. A0 · Chốt hiện trạng và tạo môi trường thử

**13/12 · Đạt trên QA.** [Nguồn, đối chiếu API và DB](Admin-A01/A0.txt) · [Overview](Admin-A01/before-overview.png) · [Players](Admin-A01/before-players.png) · [Leaderboard](Admin-A01/before-leaderboard.png) · [Settings](Admin-A01/before-config.png). Số liệu dưới đây mô tả thiết kế cũ. Hiện 8080 và 18080 cùng một API người chơi, đều chặn admin. D:/Lumi và D:/LumiDB là thư mục vận hành, chưa đồng bộ Git tự động. Đã đối chiếu và đưa các nguồn cần thiết vào worktree backend 6005ea0e9. Chỉ chạy bản mới ở QA.

- [x] Kiểm tra biên bản S5 trong [checklist demo](Checklist-demo-website.md). Dùng lại môi trường thử, quy tắc thu hồi và bằng chứng hai admin đồng thời. Nếu chưa đạt thì tiếp tục nhóm S trước.

| Hạng mục | Đã xác nhận từ dự án | Việc cần xử lý |
|---|---|---|
| Địa chỉ | [Trang người chơi](https://lumiworld-tanh.vercel.app) dùng Vercel và Quick Tunnel tới 18080. [Admin cục bộ](http://localhost:8080/admin/) nằm ở dịch vụ khác. | Không bỏ chặn ở 18080. Xác minh phiên bản, nguồn dữ liệu và cổng thực tế trước mỗi đợt thử. |
| Định danh | `players.role` có ràng buộc hai giá trị. Hai loại phiên có `token_version` và `admin_token_version` riêng. | Duy trì hai vai trò trong DB, DTO, giao diện và kiểm thử. Chỉ tạo player qua đăng ký công khai. |
| Đăng nhập | `/api/v1/admin/login` trả phiên admin riêng. Trang lưu JWT trong sessionStorage rồi gọi `/auth/me`. Tuổi thọ mặc định 8 giờ. | Thay form admin riêng bằng đăng nhập web chung và chuyển phiên theo A1. Gỡ JWT quản trị khỏi bộ nhớ trình duyệt. Bổ sung MFA, hết hạn do không hoạt động và thu hồi phiên. |
| Giao diện | Có Overview, Players, Leaderboard, Settings trong `wwwroot/admin`. Đã có tra cứu, khóa, đổi quyền, ẩn bảng xếp hạng và chỉnh cấu hình. | Chuyển sang giao diện quản trị tiếng Việt, thêm chi tiết, đối soát và nhật ký. Dùng lại API đã đạt. |
| Dữ liệu | `report_*_daily`, `payment_orders`, `gem_wallets`, `gem_ledger`, `action_log` và metadata phát hành ký số đã có. | Xác minh trường phân biệt sandbox, log lịch sử, dữ liệu nào được phép hiển thị. Không suy diễn từ tên cột. |

- [x] Đối chiếu mã admin, xác thực, giao diện và các quy tắc Vercel với tài liệu mốc A–E. Xác nhận trang 8080 trả HTML và tuyến demo 18080 từ chối trang quản trị trong lần rà trước. Chưa xác nhận giao diện bằng phiên admin thật.
- [x] Lưu danh sách phiên bản API, migration, nguồn web đang chạy và cấu hình tuyến đã che thông tin riêng. Xác nhận mã tại `D:\Lumi` và `D:\LumiDB` được quản lý phiên bản trên đúng nhánh backend trước khi triển khai.
- [x] Dựng DB, khóa ký, cookie, kho log và API thử riêng. Tạo dữ liệu giả gồm ít nhất hai admin, một player mới, một player có save, một player bị khóa, một người bị ẩn và các trạng thái đơn. Hai admin là hai tài khoản cùng role.
- [x] Không chạy trực tiếp bộ test có thao tác tạo lại schema trên DB hiện hữu. Xác nhận đích test mới, sao lưu và thử khôi phục tách biệt. Không dọn tài khoản, log, đơn hay save cũ.
- [x] Chụp màn hình bốn mục hiện tại, lưu kết quả API mẫu đã che thông tin và số liệu đối chiếu trước khi sửa.

**Điều kiện qua A0** — Có thể lặp lại ca kiểm thử bằng dữ liệu giả mà không tác động DB demo. Xác định rõ bên nào vận hành API để không chạy trùng các tác vụ thanh toán.

## 2. A1 · Một trang đăng nhập, hai vai trò, chuyển sang quản trị theo yêu cầu

### Điều hướng trên website

**Quyết định mới** — Khi đăng nhập website, cả `player` và `admin` dùng cùng trang `/dang-nhap/`, cùng biểu mẫu và API đăng nhập. Không bắt chọn role, không tự mở dashboard. Admin vẫn có thể chơi, nạp Gem và xem tài khoản như player. Chỉ khi chọn **Vào trang quản trị** mới chuyển sang khu vực riêng.

| Trạng thái | Thanh điều hướng đề xuất | Sau khi bấm |
|---|---|---|
| Khách | Đăng nhập · Đăng ký | Dùng biểu mẫu chung. Đăng ký công khai luôn tạo player. |
| Đã đăng nhập, role player | Thanh tài khoản như hiện tại | Giữ trải nghiệm người chơi. Không có mục quản trị. |
| Đã đăng nhập, role admin | Thanh tài khoản như hiện tại, thêm **Vào trang quản trị** | Tự chọn tiếp tục dùng web hay chuyển sang dashboard. Nạp Gem luôn vào tài khoản của chính mình. |
| Đang trong dashboard | **Về website** · Tên admin · **Thoát quản trị** | Trở về web mà không mất phiên thường. Thoát quản trị thu hồi phiên admin. |

1. Sau `POST /api/v1/auth/login`, quay về trang vừa xem theo `safeNext`, mặc định về trang chủ. Trên trang đích, dùng `GET /api/v1/auth/me` lấy role từ server. Giữ nguyên các đích điều hướng hiện có.
2. Chỉ hiển thị **Vào trang quản trị** sau khi xác minh `role === "admin"`. Đề xuất đặt cạnh khu vực tài khoản trên desktop, trong menu tài khoản di động và trang `/tai-khoan/`. Không chớp nút lúc tải. Khi chưa xác minh được quyền thì ẩn nút, giữ truy cập bảng giá.
3. Bấm nút để chuyển trong **cùng tab**. Nếu phiên quản trị còn hiệu lực cho đúng tài khoản thì mở **Tổng quan**. Nếu chưa, xác minh bước hai khi cần rồi mở dashboard, không hỏi lại mật khẩu LumiWorld khi phiên web còn hợp lệ. Hủy bước xác minh thì về website, không mất phiên thường.
4. Mở thẳng host quản trị khi chưa có phiên quản trị hợp lệ thì quay qua website để xác minh. Nếu chưa đăng nhập, chỉ dùng `/dang-nhap/` và quay về trang nội bộ có nút tiếp tục. Player không đủ quyền nhận thông báo và nút **Về website**, không lặp chuyển hướng. Chỉ khôi phục tab quản trị thuộc danh sách cho phép sau khi xác minh.
5. Nếu cổng quản trị đang bảo trì, hiển thị lý do và cho thử lại. Không gửi người dùng từ bản public tới localhost, URL tunnel hay bản thử khác môi trường. Trang nạp và website vẫn dùng được độc lập.

### Chuyển phiên giữa hai địa chỉ

- [x] Dùng lại `tools/site/layout.html`, `assets/js/login.js`, `session.js`, `api.js` và trang tài khoản. Kiểm tra lại hồ sơ khi quay về tab, đổi tài khoản, nhận 401/403 hoặc trước khi chuyển. Ẩn liên kết và xóa trạng thái quản trị cục bộ ngay khi mất quyền.
- [x] Dùng phiên **web** theo tab đã nghiệm thu ở S3, gắn yêu cầu chuyển với đúng tài khoản, phiên nguồn và phiên bản thu hồi. Chỉ phiên web hợp lệ mới có thể bắt đầu chuyển cổng. JWT player đơn lẻ, vé launcher và phiên Unity không đủ. Không cấp quyền chỉ dựa vào role lưu phía trình duyệt.
- [x] QA đã thử luồng mã ủy quyền một lần với PKCE S256 và `state` ràng buộc trình duyệt. Project admin khởi tạo yêu cầu, website xác minh phiên web và quyền, máy chủ admin đổi mã qua kênh riêng. Đăng ký chính xác callback theo môi trường. Mã chỉ dùng một lần, hạn 60 giây. Không đưa mật khẩu, JWT hay cookie vào URL. Che mã trong log và làm sạch địa chỉ sau callback. Không dùng `next` làm URL ngoài website.
- [x] Trước khi cấp phiên admin, kiểm tra lại role, trạng thái khóa, phiên web nguồn, tài khoản và MFA. Không dùng phiên admin cũ của người A khi người B đăng nhập trên cùng máy. Nếu mã hết hạn, chỉ khởi tạo lại khi người dùng bấm thử lại. Đặt nút **Về website** theo host đã cấu hình.
- [x] Tách cookie và API. Thử chuyển trong cùng tab bằng Edge, bật cờ chặn cookie bên thứ ba. Phiên quản trị hết hạn vẫn giữ web và yêu cầu xác minh lại. Thử lớp bảo vệ Vercel được theo dõi riêng bên dưới.

### Ma trận quyết định trên server

| Hành động | `player` | `admin` dùng phiên thường | `admin` dùng phiên quản trị |
|---|---|---|---|
| Chơi game, nạp Gem, xem dữ liệu cá nhân | Có, của mình | Có, của mình | Chọn Về website để dùng phiên thường |
| Hiện nút và yêu cầu chuyển vào quản trị | Không | Có trên web sau khi xác minh role, không có trong game hay launcher | Duy trì nếu đúng tài khoản và còn hiệu lực |
| Xem tổng quan, tìm tài khoản, xem đơn và nhật ký đã lọc | Không | Không | Có |
| Ẩn/hiện xếp hạng, khóa/mở khóa người chơi | Không | Không | Có, kiểm tra đối tượng, lý do và xác nhận |
| Đổi `player ↔ admin`, thay đổi cấu hình ảnh hưởng game | Không | Không | Có, xác thực lại và ghi nhật ký |
| Xác nhận yêu cầu điều chỉnh Gem nếu được duyệt triển khai | Không | Không | Chỉ một admin khác người đề nghị, cùng role |
| Tự đổi role, tự khóa, xóa log, sửa thẳng số dư, tự đặt đơn thành Paid | Không | Không | Không |
| Xóa dữ liệu hay tải bản game lên R2 | Không | Không | Ngoài phạm vi, không có nút hoặc API tương ứng trong kế hoạch này |

**Giới hạn chủ đích** — Với hai role, mọi admin đều có thể xem các số liệu vận hành và đề nghị thay đổi quan trọng. Nếu muốn một người chỉ được đọc báo cáo thì chưa cấp tài khoản admin cho người đó. Kiểm tra chéo hai người là quy tắc của giao dịch, không phải một role mới.

### Checklist kỹ thuật

- [x] Giữ kiểm tra `RequireAdmin` ở nhóm route và kiểm tra từng đối tượng trên server. Kiểm tra trạng thái khóa, role hiện tại, loại phiên, hạn phiên, phiên bản thu hồi và phạm vi hành động. API mới mặc định từ chối nếu thiếu chính sách. Không tin dữ liệu role gửi từ client.
- [x] Trang quản trị dùng cookie phiên riêng `HttpOnly`, `Secure`, `SameSite=Strict`, giới hạn đúng host, không chia sẻ cookie cho tên miền cha. Dùng lại cơ chế ngữ cảnh từng tab ở S3–S4. Cookie dùng chung trong một trình duyệt không được tự quyết định tài khoản quản trị của mọi tab. Phiên thật tập trung phía server. Không đưa JWT vào URL, log hoặc browser storage. Dùng CSRF token và kiểm tra Origin với yêu cầu thay đổi dữ liệu. Chặn cache phản hồi riêng tư.
- [x] Trước khi triển khai, thay màn nhập mật khẩu riêng trên cổng admin bằng luồng chuyển phiên A1. Dùng `GET /api/v1/admin/me` để xác minh phiên đích. Chỉ giữ `POST /api/v1/admin/login` cũ trong môi trường chuyển đổi nội bộ, tắt trước khi mở từ xa và thu hồi phiên cũ. Cookie admin không dùng để gọi gameplay.
- [x] QA đã kiểm tra TOTP, chống dùng lại mã, mã khôi phục một lần dạng băm, ghi nhận thành công và thất bại. Công cụ xem thử chỉ điền mã của tài khoản giả.
- [x] Quyết định 13/12/2026 · Tạm thời không tự khóa do không thao tác. Tối đa 8 giờ và không vượt hạn phiên web. Đổi role hoặc cấu hình cần xác minh trong vòng 5 phút. Giới hạn đăng nhập riêng với OTP.
- [x] **Về website** chỉ đổi màn hình. **Thoát quản trị** thu hồi phiên admin hiện tại. Đăng xuất web ở một tab thu hồi phiên web đó, phiên quản trị liên kết và yêu cầu chuyển đang chờ. Giữ nguyên game, launcher và các phiên độc lập. Đăng xuất tất cả hoặc khóa tài khoản thu hồi mọi phiên và vé theo S1. Hạ quyền chặn quản trị ở yêu cầu kế tiếp. Mở khóa không hồi sinh phiên cũ.
- [x] Không cho tự hạ quyền, tự khóa hoặc khóa trực tiếp admin khác. Muốn khóa phải hạ về player trước. Không thăng quyền người đang bị khóa.
- [x] Khi thay đổi role hoặc trạng thái, kiểm tra lại người thao tác trong transaction, tuần tự hóa các thay đổi có thể ảnh hưởng admin cuối cùng. Duy trì ít nhất một admin hoạt động có thể đăng nhập. Ghi thay đổi và lịch sử trong cùng transaction. Lỗi ghi lịch sử phải hủy thay đổi.
- [x] Kiểm tra đăng nhập sai, phiên hết hạn, role đã đổi, hai admin hạ quyền lẫn nhau cùng lúc, yêu cầu gửi lặp và link trở về không hợp lệ. Quy ước 401 cho thiếu/hết phiên, 403 cho sai quyền, 409 cho xung đột, 429 cho quá hạn mức. Đường dẫn quản trị trên cổng công khai tiếp tục trả 404.

**Kết quả A1 trên máy** · [65 lượt kiểm tra, ảnh và cách mở demo](Admin-A01/README.md). Phạm vi hiện tại chỉ dùng dữ liệu giả.

- [ ] Trước khi triển khai thật, duyệt quy trình cấp admin đầu tiên nếu cần, đăng ký MFA với chủ tài khoản và kiểm tra quy trình phục hồi có xác minh. Không tạo tài khoản mặc định.
- [ ] A6–A7 · Thử callback HTTPS và lớp bảo vệ Vercel. Chưa chạy migration 025 trên DB thật.

**Điều kiện qua A1** — Cả hai role đăng nhập cùng trang, chỉ admin thấy nút chuyển cổng. Không nhập lại mật khẩu LumiWorld nếu phiên web còn hiệu lực. Phiên thường không có quyền gọi trực tiếp nghiệp vụ admin.

Căn cứ thiết kế theo [OWASP Authorization](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html), [OWASP MFA](https://cheatsheetseries.owasp.org/cheatsheets/Multifactor_Authentication_Cheat_Sheet.html) và [OWASP Session Management](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html). Các mốc thời gian là đề xuất riêng cho LumiWorld.

## 3. A2 · Thiết kế lại dashboard và điều hướng

**Mục tiêu 30 giây đầu** — Admin biết hệ thống đang hoạt động hay mất kết nối, thấy việc nào cần xử lý và mở đúng danh sách từ một chỉ số. Dùng lại HTML, CSS, JavaScript hiện tại. Tách theo màn hình và một lớp gọi API dùng chung. Không cần đổi framework để đạt mục tiêu này.

### Bố cục đề xuất cho desktop

```text
┌───────────────────┬───────────────────────────────────────────────────────┐
│ LumiWorld Admin   │ Tổng quan       [DEMO]  API ●   Cập nhật …   [Tên ▾] │
│                   ├───────────────────────────────────────────────────────┤
│ ● Tổng quan       │ Hôm nay theo giờ Việt Nam       [7 ngày ▾] [Làm mới] │
│                   │ Tổng tài khoản │ Hoạt động hôm nay │ Mới │ Đơn Paid  │
│ NGƯỜI CHƠI        │                                                       │
│   Tài khoản       │ Người chơi theo ngày              │ Cần xử lý         │
│   Vi phạm         │ ─ Hoạt động  ┄ Đăng ký mới        │ Đơn cần đối chiếu │
│   Xếp hạng        │           Biểu đồ                 │ Báo cáo đang chờ  │
│                   │                                   │ Lỗi đồng bộ       │
│ KINH TẾ           ├───────────────────────────────────┴───────────────────┤
│   Nạp Gem         │ Hoạt động quản trị gần đây                            │
│   Chợ và giao dịch│ Giờ │ Admin │ Thao tác │ Đối tượng │ Kết quả │ Chi tiết│
│                   │                                                       │
│ VẬN HÀNH          │ Khi mất mạng, ghi rõ lần đồng bộ cuối và khóa ghi.    │
│   Cấu hình        │                                                       │
│   Bản phát hành   │                                                       │
│   Thông báo       │                                                       │
│   Phân quyền      │                                                       │
│   Nhật ký         │                                                       │
└───────────────────┴───────────────────────────────────────────────────────┘
```

**13/12/2026 · Đạt trên QA.** [55 lượt kiểm tra, số liệu và ảnh theo kích thước](Admin-A2/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Báo cáo vi phạm đang chờ nguồn dữ liệu. Không sửa trang nạp A2.1 hay triển khai thật.

- [x] Thiết kế mẫu thanh tài khoản cho khách, player và admin trên desktop/mobile, màn xác minh bước hai, Tổng quan và Chi tiết người chơi. Ở header dashboard đặt **Về website** và **Thoát quản trị** riêng biệt. Kiểm tra trường hợp tài khoản dài và menu hẹp.
- [x] Thanh bên khoảng 232 px, đầu trang khoảng 64 px, lưới 12 cột, khoảng cách theo bội 8 px. Nền sáng trung tính, sidebar xanh rừng đậm, điểm nhấn xanh ngọc, đỏ dành cho hành động nguy hiểm. Dùng chữ hỗ trợ dấu tiếng Việt, số tiền căn phải và độ rộng chữ số đều.
- [x] Thanh đầu hiển thị tên màn, nhãn **Nội bộ / Sandbox / Chính thức**, trạng thái API và giờ cập nhật cuối, tài khoản đang thao tác, đăng xuất. Không dùng màu làm tín hiệu duy nhất. Không đặt thay đổi quyền hoặc số dư trên trang tổng quan.
- [x] Màn danh sách có ô tìm, bộ lọc, phân trang, sắp xếp ổn định, liên kết mở chi tiết và giữ bộ lọc khi quay lại. Chi tiết mở ở bảng bên phải trên desktop, trang toàn màn trên điện thoại. Dữ liệu dài có cắt gọn và nút sao chép ID.
- [x] Nút chỉ số mở danh sách đúng khoảng thời gian và bộ lọc. Chọn 7/30/90 ngày hoặc khoảng tùy chỉnh có giới hạn. Giờ hiển thị theo Việt Nam, tiền theo VND, Gem và Coins tách biệt. So sánh với kỳ trước cùng độ dài, không so nửa ngày với trọn ngày mà không chú thích.
- [x] Thiết kế đủ trạng thái đang tải, rỗng, lỗi từng khối, kết nối chậm, offline, hết phiên và đã thay đổi ở tab khác. Đang gửi thì khóa nút. Nếu không biết giao dịch đã thành công chưa, tra lại trạng thái trước khi cho thử lại.
- [x] Kiểm ở 1440, 1280, 768 và 390 px. Dưới 1024 px dùng menu thu gọn. Dưới 640 px ưu tiên nội dung một cột, bảng chỉ cuộn trong vùng riêng. Điều hướng bàn phím, focus rõ, nhãn biểu đồ và bảng dữ liệu thay thế, tương phản văn bản thường tối thiểu 4,5:1.
- [x] Hiệu năng QA tại máy, API đã sẵn sàng. Khối chính 90 ms, p95 tìm kiếm 13 ms trên 30 lượt với 32 tài khoản. Không tính khởi động nguội và độ trễ qua Internet.

### Quy ước số liệu

| Chỉ số | Nguồn và quy tắc | Khi bấm |
|---|---|---|
| Tổng tài khoản | Đếm tài khoản theo bộ lọc, ghi rõ có tính admin và tài khoản khóa hay không. Mặc định đề xuất đếm player, hiển thị số bị khóa riêng. | Danh sách theo đúng bộ lọc |
| Hoạt động hôm nay | ID người chơi duy nhất có hành động trong ngày theo `report_players_daily`, loại sự kiện quản trị. Không gọi là đang online. | Biểu đồ và định nghĩa |
| Người chơi mới | Đăng ký trong kỳ, ghi rõ kỳ trên thẻ. Một tài khoản chỉ đếm một lần. | Người chơi theo ngày tạo |
| Đơn đã thanh toán | Đếm đơn `Paid` theo `paid_at`, tổng VND từ giá chốt trên đơn. Tách môi trường. Nếu thiếu bằng chứng môi trường, hiện “Chưa phân loại”, không ghi nhận doanh thu thật. | Danh sách đơn Paid |
| Cần xử lý | Đơn Paid thiếu dòng Gem, đơn quá hạn còn Pending, báo cáo chưa xử lý khi có nguồn. Không có dữ liệu thì hiện “Chưa kết nối”, không tạo cảnh báo giả. | Danh sách có nguyên nhân |
| Chợ, quảng cáo, đảo | Dùng các báo cáo ngày hiện có. Số giao dịch Coins tách khỏi tiền nạp VND. | Chi tiết theo ngày |

**Điều kiện qua A2** — Dùng dashboard mở được đúng dữ liệu nguồn. Một khối lỗi không làm mất cả trang. Số 0, chưa có dữ liệu và lỗi tải hiển thị khác nhau.

### A2.1 · Đồng bộ giao diện trang nạp Gem hiện có

**13/12/2026 · Đạt 6/6 mục trên QA.** [Ảnh trước và sau, 14 kiểm thử thanh toán và kết quả trên Edge](Admin-A21/README.md) · [Mở thử bằng tài khoản QA](D:/LumiDeploy/AdminQA/Open-TopupQA.cmd). Chưa triển khai thật.

**Giới hạn đã chốt** — Chỉ chỉnh phần trình bày tại `/topup/`. Giữ nguyên vị trí, điều kiện hiển thị nút nạp, đường dẫn, đăng nhập tại trang nạp, cách chọn gói, tạo đơn, chuyển sang VNPay, Return và IPN. Không thêm nút dẫn tới trang nạp, không thêm chuyển hướng qua trang đăng nhập hay cơ chế ghi nhớ gói. Phần chuyển cổng ở A1 chỉ dành cho quản trị.

- [x] Đối chiếu `wwwroot/topup/index.html`, `topup.css` và chuỗi hiển thị trong `topup.js` với phong cách website người chơi. Dùng cùng logo, phông chữ có dấu, màu nền, khoảng cách, kiểu thẻ, nút và trạng thái focus. Dùng lại quy chuẩn trình bày mà không thêm mục điều hướng hay thay đổi hành vi các nút.
- [x] Việt hóa tiêu đề, nhãn đăng nhập hiện có, gói Gem, phương thức thanh toán, thông báo lỗi và lịch sử. Đặt ngôn ngữ trang là `vi`. Giữ tên thương hiệu, mã đơn và giá trị trạng thái API. Giữ rõ cảnh báo sandbox và lời nhắc phụ huynh theo điều kiện đang có.
- [x] Bố cục từ trên xuống gồm tiêu đề **Nạp Gem**, tài khoản và số dư khi đã đăng nhập, thông báo môi trường, danh sách gói, phần thanh toán đã chọn và lịch sử đơn. Bố trí thẻ gói thành lưới linh hoạt, ưu tiên tổng Gem, phân biệt Gem cơ bản và thưởng, giá VND dễ đọc. Dùng dữ liệu server, không tự thêm ưu đãi.
- [x] Gói đang chọn có viền và nhãn **Đã chọn**. Khu vực thanh toán nêu rõ gói, số Gem và số tiền. Phương thức chưa khả dụng, đang xử lý và lỗi kết nối có trạng thái dễ phân biệt. Giữ nguyên các điều kiện bật/tắt và cơ chế chống gửi lặp đang có.
- [x] Lịch sử có mã đơn, số Gem, số tiền, phương thức, thời gian và trạng thái bằng tiếng Việt. Trạng thái có cả chữ và màu. Trên điện thoại cho bảng cuộn trong vùng riêng hoặc hiển thị thẻ, không làm tràn trang.
- [x] Nghiệm thu bằng ảnh trước/sau ở 390, 768 và 1440 px với khách, người đã đăng nhập, chưa có đơn, đã chọn gói và lỗi tải. Kiểm tra bàn phím, chữ dài, số tiền và cảnh báo. Đối chiếu luồng thanh toán sandbox cũ, bảo đảm không thay đổi URL, request, số tiền, Gem hay hành vi trả về.


## 4. A3 · Tài khoản, vi phạm, phân quyền và nhật ký

**13/12/2026 · Đạt 8/8 nhóm trên QA.** [Ảnh và kiểm thử](Admin-A3/README.md) · [Mở bản thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Migration 026 chỉ áp dụng ở QA. Chưa triển khai thật.

- [x] **Người chơi.** Mở rộng tìm theo username, tên hiển thị, ID. Lọc role, trạng thái khóa, ngày tạo. Mặc định 20 dòng, tối đa 50 theo API hiện tại. Chi tiết có hồ sơ tối thiểu, trạng thái save, lịch sử xử lý, xếp hạng và liên kết tới đơn nạp. Không hiển thị mật khẩu, hash, JWT, dữ liệu save thô hoặc thông tin cá nhân không cần thiết.
- [x] **Phiên đăng nhập.** Đưa chức năng nội bộ S4 vào chi tiết người chơi. Hiện loại phiên, thiết bị rút gọn, lần hoạt động gần nhất, máy đang có quyền chơi và nút buộc đăng xuất đúng phạm vi. Hiển thị lý do, yêu cầu xác thực lại, lưu log và báo xung đột khi admin khác đã xử lý.
- [x] **Khóa/mở khóa.** Xem đúng ID và tên, chọn lý do, ghi chú tối đa 200 ký tự theo API hiện có, xác nhận tác động. Thêm thời hạn hoặc vô thời hạn. Hết hạn phải có hiệu lực ở kiểm tra đăng nhập lẫn API, không phụ thuộc trang admin đang mở. Không tự mở khóa thủ công nếu có lệnh khóa mới hơn.
- [x] **Vi phạm.** Bản đầu tạo hồ sơ xử lý do admin nhập và liên kết tài khoản. Luồng Mới → Đang xem xét → Đã xử lý hoặc Bác bỏ. Lưu lý do quyết định và liên kết hành động. Chưa có nguồn báo cáo từ game thì không hiển thị số báo cáo tự phát sinh.
- [x] **Xếp hạng.** Xem theo từng bảng, tìm người bị ẩn, ẩn/hiện có lý do và làm mới cache công khai. Cờ hiện tại áp dụng toàn tài khoản, ghi rõ trong xác nhận. Khóa tài khoản và ẩn bảng xếp hạng là hai nghiệp vụ độc lập.
- [x] **Phân quyền.** Danh sách admin, tìm player đủ điều kiện, xem quyền trước/sau, nhập lý do, xác thực lại, xác nhận bằng username. Cấp quyền không nâng cấp phiên player đang mở. Hạ quyền hủy phiên admin ngay. Kiểm tra lại quyền ở thời điểm ghi, kể cả hai cửa sổ làm việc đồng thời.
- [x] **Nhật ký.** Dùng `action_log` cho hành động đã có, bổ sung mã yêu cầu, thời gian UTC, actor, target, loại thao tác, thay đổi trước/sau đã lọc, lý do, kết quả và môi trường. Ghi thất bại truy cập riêng, không ghi bí mật. Tìm theo khoảng ngày, actor, đối tượng, kết quả. Không có nút sửa hoặc xóa lịch sử.
- [x] **Thông báo xác nhận.** Riêng mỗi thao tác nhạy cảm phải nêu đối tượng, tác động, cách khôi phục nếu có. Thành công hiển thị trạng thái mới và liên kết tới log. Thất bại giữ nội dung hợp lệ, không lưu mật khẩu hoặc OTP.

**Demo nội bộ tối thiểu** — Đăng nhập tại trang chung, chọn **Vào trang quản trị**, kiểm tra đúng tài khoản. Admin tra một player thử, khóa có thời hạn, xác nhận phiên cũ mất hiệu lực, mở khóa, kiểm tra đăng nhập lại. Tiếp theo cấp rồi thu quyền tài khoản thử và đối chiếu nhật ký. Dùng dữ liệu thử, không tác động người chơi thật.

## 5. A4 · Nạp Gem, đối soát và chợ

**13/12/2026 · Đạt 4/4 mục chỉ đọc trên QA.** [Kết quả và ảnh](Admin-A4/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Tách thanh toán thật, sandbox và chưa phân loại. Đã thử hai admin đọc lặp, không phát sinh bút toán. Migration 027 chỉ ở QA. IPN thật vẫn tạm hoãn và điều chỉnh Gem chưa được duyệt riêng.

- [x] **Tra cứu đơn.** Lọc mã đơn, người chơi, nhà cung cấp, môi trường, khoảng ngày và trạng thái Pending/Paid/Failed/Cancelled/Expired. Chi tiết hiển thị gói đã chốt, VND, Gem, thời gian, mã giao dịch đã che và dòng sổ cái. Tách thời gian tạo khỏi thời gian thanh toán.
- [x] **Đối soát chỉ đọc.** So sánh `payment_orders`, `gem_ledger` và `gem_wallets`. Đánh dấu đơn Paid thiếu bút toán, sai số Gem, bút toán không khớp đơn hoặc đơn quá hạn. Kiểm tra số dư theo toàn bộ sổ cái và số dư đầu kỳ, tính cả tiêu và thưởng. Không tự chuyển trạng thái, không tự cộng Gem.
- [x] **VNPay.** Phân biệt dấu hiệu đã nhận Return, IPN và kết quả truy vấn nhà cung cấp khi có bằng chứng. Không suy luận IPN thành công từ trạng thái Paid. Giữ IPN thật ở trạng thái tạm hoãn. Không đưa URL callback chứa chữ ký hoặc dữ liệu thô lên UI.
- [x] **Chợ.** Bản đầu chỉ xem lô, người bán/mua, vật phẩm, số lượng, giá, phí, thời gian, trạng thái và lịch sử. Không sửa giá sau giao dịch, chuyển hàng hay ghi đè save.
- [ ] **Điều chỉnh Gem nếu chủ dự án duyệt riêng.** Mặc định tắt. Admin A đề nghị, admin B cùng role duyệt hoặc từ chối. Cả hai xác thực lại. Một admin duy nhất thì chức năng tiếp tục tắt. Duyệt một lần trong transaction, dùng khóa chống lặp, ghi bút toán mới, số dư trước/sau, lý do và mã hồ sơ. Không chỉnh dòng cũ. Sai sót dùng bút toán bù được phê duyệt riêng.

**Điều kiện qua A4** — Phân biệt dữ liệu thử và thật, số liệu tổng khớp danh sách lọc. Làm mới, bấm lặp hoặc hai người cùng xử lý không phát sinh lần cộng thứ hai. Phần điều chỉnh Gem không chặn nghiệm thu chế độ chỉ đọc.

## 6. A5 · Cấu hình, phiên bản và thông báo

**13/12/2026 · Đạt 6/6 mục trên QA.** [Kết quả và ảnh](Admin-A5/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Đã thử hai admin sửa cùng tham số, xác minh lại, chặn ghi đè và khôi phục 500 → 501 → 500. Launcher 0.4.1 trùng phiên bản website. Game công khai chưa phát hành, thông báo chỉ lưu nháp. Migration 028 chỉ áp dụng ở QA.

- [x] Nhóm cấu hình gameplay, kinh tế, quảng cáo và media. Chỉ khóa trong danh sách cho phép mới được sửa. Kiểm kiểu, biên và phụ thuộc chéo ở backend. Từ chối khi phiên bản dữ liệu đã thay đổi, hiện so sánh giá trị cũ/mới.
- [x] Chọn cấu hình → xem tác động → nhập lý do → xác thực lại → ghi trong transaction → làm mới cache. Khôi phục bằng một phiên bản cấu hình mới có log. Không khôi phục bằng ghi đè DB.
- [x] Bản phát hành hiển thị phiên bản game, launcher tối thiểu, dung lượng, ngày, SHA-256, khả năng đăng nhập chung, tình trạng xác minh và chênh lệch giữa snapshot website với kho. Thông tin từ metadata ký số chỉ đọc cả API lẫn UI. Rà lại các khóa `site.download.*` cũ còn cho ghi qua `PUT /config`. Vẫn cho đổi thư mục video đã kiểm tra.
- [x] Phân biệt kho local và kênh công khai. Chưa có bản phát hành thì hiển thị “Sắp ra mắt”. Không đưa khóa R2 hoặc khóa ký vào dashboard. Không build Unity, upload, rollback game công khai hoặc deploy từ nút quản trị.
- [x] Thông báo vận hành gồm bản nháp, xem trước, thời gian hiển thị, kênh nhận và trạng thái. Chỉ cho xuất bản khi đã có kênh nhận thực tế và được chủ dự án duyệt. Bản đầu không phát quà, không gửi email hoặc thông báo thật.
- [x] Trạng thái dịch vụ gồm API, độ mới của dữ liệu, tình trạng kết nối và thời gian kết quả gần nhất. Không công khai chuỗi kết nối, tên máy, URL tunnel, khóa hoặc log thô.

**Điều kiện qua A5** — Không thể ghi metadata đã ký từ giao diện hoặc API cấu hình. Khôi phục được cấu hình thử và đối chiếu được người thực hiện.

## 7. A6 · Tách website, API và admin trên Vercel hiện tại

**13/12/2026 · Web và API READY, Admin DEMO.** [Vận hành và kết quả](Admin-A6/README.md) · [180 lượt kiểm tra, có lặp giữa các lần chạy](Admin-A6/checks.txt) · [Hợp đồng API QA](Admin-A6/API.md). Đã bật Vercel Authentication cho toàn bộ deployment admin. Hai lần Stop/Start và một lần mất tunnel đều phục hồi. Chỉ kiểm tra đăng nhập chung và MFA thành công trên QA. Chưa nối web thật với admin, chưa mở quản trị từ xa.

### A6.1. Địa chỉ và trách nhiệm

Đã dùng cùng tài khoản Vercel hiện có, giữ nguyên project người chơi và tạo hai project mới. Các tên dưới đây đã được cấp và kiểm tra. Cột nội dung mô tả đích triển khai sau khi mở quản trị từ xa. Không giả định được cấp `admin.lumiworld-tanh.vercel.app` hoặc `api.lumiworld-tanh.vercel.app`. Khi có tên miền riêng mới gắn đúng tiền tố `admin.`, `api.` qua DNS. Xem [tên miền của Vercel](https://vercel.com/docs/domains/working-with-domains/add-a-domain).

| Đích | Khi chưa có tên miền | Sau khi tên miền được duyệt | Nội dung |
|---|---|---|---|
| Website | `lumiworld-tanh.vercel.app` đang dùng | `<domain>`, `www.<domain>` chuyển về tên chính | Trang game, đăng nhập chung cho player và admin, nút chuyển cổng theo role, launcher, nạp Gem |
| API người chơi | `lumiworld-api-tanh.vercel.app` đang dùng | `api.<domain>` | Chỉ gateway tới API player trên PC, không đưa DB lên Vercel |
| Quản trị | `lumiworld-admin-tanh.vercel.app` DEMO | `admin.<domain>` | Dashboard và API admin cùng nguồn, nhận phiên từ web chung, bảo vệ toàn bộ project |
| Tải game | Giữ trang `/tai-game/` và kho thử local | `download.<domain>` khi duyệt R2 | Kênh tải, không dùng để đăng nhập |
| Địa chỉ gốc của dịch vụ | URL tạm do script quản lý, không gửi cho người dùng | Host tunnel ổn định riêng cho từng dịch vụ nếu cần | Không dùng hostname admin công khai làm đích viết lại của chính nó |

### A6.2. Tuyến truyền và ranh giới

```mermaid
flowchart LR
    W[Web hiện tại và client cũ] -->|API cùng nguồn| P[Tunnel player]
    C[Client thử địa chỉ API mới] --> G[Project API]
    G --> P
    P --> U[Lumi.Api 18080 chỉ cho người chơi]
    U --> D[(PostgreSQL trên PC)]
    W -->|Admin chủ động chọn Vào trang quản trị| V[Project Admin được bảo vệ]
    V --> B[Hàm server cùng nguồn]
    B -->|Kênh quản trị độc lập| M[Dịch vụ admin riêng trên PC]
    M --> D
```

**Sơ đồ đích.** Trong thời gian thử, nhánh quản trị online chỉ được nối dữ liệu giả trong DB riêng. Khi chưa có kênh quản trị được xác thực, giao diện trên Vercel dùng dữ liệu mẫu. Dịch vụ thật vẫn chỉ dùng nội bộ. Không chuyển tiếp từ project API người chơi tới admin.

| Nguồn | Cho phép | Từ chối hoặc giới hạn |
|---|---|---|
| Web hiện tại | Giữ tuyến hiện có cho `/health`, nhóm player, `/topup/pay`, Return/IPN hiện tại. Cho phép bước xác nhận chuyển cổng trong nhóm auth của web. Giữ trang tĩnh khi PC tắt. | `/admin`, `/api/v1/admin`, Swagger trả 404. Không copy thư mục admin vào gói web. |
| Project API | `/health` và danh sách rõ các đường dẫn, phương thức phục vụ player, có hai đường cấp/đổi vé launcher. Để nguyên tiền tố `/api/v1`. | Chặn admin, Swagger, thư mục tĩnh, trang quản trị và đường dẫn chưa khai báo. Không đổi URL callback VNPay trong mốc này. |
| Project Admin | HTML/CSS/JS quản trị, `/api/v1/admin/*` qua hàm server cùng nguồn với danh sách route và phương thức cụ thể. Cho phép bước khởi tạo và callback đã đăng ký. Xác minh `/api/v1/admin/me` trước khi hiển thị dashboard. | Không cho gọi gameplay, endpoint công khai không cần thiết, callback thanh toán, proxy tùy ý tới URL do trình duyệt đưa vào. |
| PC | API game demo 18080 tiếp tục chặn admin. Dịch vụ quản trị mới chỉ bind loopback, đề xuất 18081 nếu trống, chỉ map nhóm admin, không khởi chạy thêm worker thanh toán hoặc chợ. | Không mở trực tiếp DB hay dịch vụ 8080 đầy đủ ra Internet. Không dùng một URL Quick Tunnel cho cả hai cổng. |

- [x] **Web cũ.** Giữ địa chỉ và tuyến API cùng nguồn để không làm hỏng CORS, CSP, launcher và game đang cài. Không cập nhật đồng loạt URL trong Unity, JS, launcher, OAuth hay callback. Kiểm kê riêng các URL nghiệp vụ dùng để mở trang web.
- [x] **API mới.** Tạo thư mục deploy và liên kết project riêng, ví dụ `D:\LumiDeploy\player-api`. Dùng [Vercel Rewrites](https://vercel.com/docs/routing/rewrites) hoặc Project Routes phù hợp với CLI hiện tại. API chỉ chuyển tiếp tới tunnel player đã xác minh. Không tạo vòng lặp web ↔ API. Chính sách mặc định không cache dữ liệu cá nhân. Nếu web chuyển sang gọi khác nguồn sau này mới thêm danh sách Origin và thay CSP, kiểm tra OPTIONS, không dùng wildcard cho phiên có credentials.
- [x] **Admin mới.** Dựng riêng `D:\LumiDeploy\admin-portal`, có cấu hình project, biến môi trường, build và kiểm tra gói riêng. Không copy `.env`, thư mục server, khóa, DB hay log. Dùng Vercel Authentication **All Deployments**, kiểm tra kể cả Production, Preview và URL deployment bằng cửa sổ chưa đăng nhập. Standard Protection không đủ cho Production. Kiểm tra quyền thực tế trên tài khoản trước khi bật. Nếu chưa bảo vệ được thì chỉ hiển thị bản mẫu hoặc giữ local. [Vercel công bố phạm vi bảo vệ](https://vercel.com/changelog/protect-production-deployments-for-free-on-every-plan).
- [x] **Kênh quản trị DEMO.** Đã dựng frontend chỉ xem trên Vercel, cổng quản trị đầy đủ trên QA loopback. Đã kiểm tra gói không chứa mã đăng nhập hoặc kết nối mạng đến PC.
- [x] **Kênh quản trị từ xa A6.5.** Đã dùng kênh mã hóa riêng qua Quick Tunnel sau khi QA đạt, theo quyết định ngày 13/12. [Kiểm tra và vận hành](Admin-A65/README.md).
- [x] **Cách ly dữ liệu ở chế độ DEMO.** Gói tĩnh không có API, bí mật hay dữ liệu thật. Đã kiểm tra đăng nhập và MFA nội bộ, từ chối truy cập trực tiếp trái quyền. Không có phiên chuyển tiếp nào cần thu hồi trên Vercel.
- [x] **Bảo vệ dữ liệu khi mở kênh từ xa.** Kiểm tra danh tính đích trước khi chuyển dữ liệu phiên. Host đích do server quản lý theo danh sách cho phép, có hạn hiệu lực và kiểm tra mã phiên khởi động. Không dùng redirect tới tunnel. Bỏ các header nội bộ do client tự gửi. Tách bí mật Production và Preview. Không ghi nội dung yêu cầu đăng nhập vào log. Chưa đáp ứng đủ thì không nối dữ liệu thật.
- [x] **Giới hạn truy cập.** Giữ lớp bảo vệ Vercel độc lập với tài khoản LumiWorld. Không cần cấp quyền quản lý project cho người chỉ dùng dashboard. Cổng Vercel có thể yêu cầu xác minh quyền truy cập hạ tầng. Không dựng thêm form mật khẩu LumiWorld trên host admin. Server kiểm tra role và phiên nguồn. Từ A6.5, cổng từ xa bỏ OTP LumiWorld theo quyết định của chủ dự án. Thử truy cập trực tiếp dịch vụ gốc trong môi trường kiểm thử được kiểm soát.
- [x] **Sức khỏe vận hành.** Kiểm tra giới hạn thời gian, dung lượng, chi phí và hạn mức thực tế của tài khoản trước khi bật. Không dùng gateway này để truyền tệp build. Khi người chơi đang hoạt động, lỗi quản trị không được đưa API game về bảo trì.

### A6.3. Tự cập nhật link mỗi khi bật server

- [x] Mở rộng `D:\LumiDB\scripts\share-vercel.ps1` và hai lệnh Start/Stop hiện tại. Tách cấu hình cho từng project, xác thực team, project ID, tên quy tắc, tiến trình và cổng. Không thay liên kết của `D:\LumiDeploy\portal`. Giữ `LumiPrivate` và kiểm tra thứ tự ưu tiên trước các quy tắc cho phép.
- [x] Khi bật, giữ khóa phiên → kiểm tra DB và API → lấy mã instance mới → mở tunnel player → kiểm tra instance qua HTTPS → xem diff của từng project. Nếu có thay đổi ngoài phạm vi, dừng phần đó và giữ trạng thái an toàn. Không xuất bản nháp của người khác.
- [x] Ghi đích theo từng project độc lập. Bước đầu thử địa chỉ API mới, sau đó web hiện tại. Kiểm tra `/health`, instance, endpoint đọc công khai, đăng nhập thử, trạng thái chặn admin trên cả hai host. Chỉ hiện READY nếu đường người chơi đang hoạt động. Báo riêng API mới và Admin là READY, LOCAL, DEMO, OFFLINE hoặc ERROR.
- [x] Giai đoạn A6 ban đầu dùng bản DEMO. A6.5 bật quản trị thật qua dịch vụ riêng. Đã ngắt và phục hồi kênh thực tế độc lập với player.
- [x] Đã bật dịch vụ quản trị riêng trên PC. Cập nhật đích trong cấu hình **phía server** của project admin và deploy lại riêng project đó nếu phương án dùng biến môi trường. Không sửa rule thành rewrite thẳng bỏ qua lớp xác thực. Sau khi có đích ổn định ở A8 thì bỏ bước đổi đích tạm cho admin.
- [x] Nếu một project lỗi, giữ/khôi phục đích trước **chỉ khi còn xác minh được instance thuộc mình**. Nếu không, chuyển riêng tuyến đó về 503. Tự thử lại có giới hạn và log đã che bí mật. Không giả định Vercel cập nhật nhiều project trong cùng một transaction.
- [x] Tunnel đổi URL hoặc mất kết nối thì xác minh lại đích mới trước khi chuyển. Stop chủ động chuyển tuyến động về 503 và thu hồi phiên chuyển tiếp trước khi đóng tiến trình. Tắt đột ngột có thể để đích cũ, cần hạn sử dụng ở gateway quản trị và kiểm tra lại khi khởi động. Web tĩnh vẫn dùng được.
- [x] Thử hai lần khởi động liên tiếp, một lần mất tunnel, CLI hết phiên, một project có diff lạ, admin mất kết nối và khôi phục, web cũ vẫn phục vụ, không còn tuyến trỏ nhầm. [Tài liệu về cập nhật routing độc lập deployment](https://vercel.com/changelog/vercels-cdn-now-supports-updating-routing-rules-without-a-new-deployment).

**Điều kiện qua A6** — Có bằng chứng cho từng host và từng mức truy cập. Admin không lộ qua API người chơi kể cả khi mở admin thử. Nếu mới đạt giao diện mẫu thì đánh dấu đúng là DEMO, không đánh dấu quản trị thật đã lên mạng.

### A6.4. Hợp đồng API cần thống nhất trước khi nối giao diện

**Đối chiếu thực tế.** [API.md](Admin-A6/API.md) ghi đường dẫn QA đang chạy, dùng admin-transfer và exchange. Bảng dưới giữ các đề xuất ban đầu để tham khảo.

**Website chung** dùng `POST /api/v1/auth/login` và `GET /api/v1/auth/me` hiện có. Dự kiến bổ sung `POST /api/v1/auth/authorize` trên nguồn web để xác nhận yêu cầu chuyển đã ràng buộc với phiên. Việc đổi mã diễn ra giữa hai server được xác thực. Không đưa endpoint đổi mã lên gateway player. Giữ danh sách callback và khóa riêng cho từng môi trường.

Mọi đường dẫn trong bảng dưới có tiền tố `/api/v1/admin`. Tên mới là đề xuất cho bước thiết kế API. Chỉ mở endpoint tương ứng khi chức năng được duyệt, có kiểm tra quyền và có test. Không dùng endpoint ví cá nhân của player để tra cứu ví người khác.

| Màn hình | Tái sử dụng hoặc nâng cấp | Bổ sung dự kiến |
|---|---|---|
| Chuyển từ website vào quản trị | `POST /logout` | `GET /sso/start`, `GET /sso/callback`, `POST /mfa/verify`, `GET /me`, `POST /reauth`. Chỉ cấp phiên sau khi kiểm tra mã, danh tính, quyền và yếu tố xác minh cần thiết. |
| Tổng quan | `GET /stats`, `GET /stats/daily` | `GET /alerts`, kèm nguồn, kỳ đo, thời điểm cập nhật và liên kết bộ lọc. |
| Người chơi | `GET /players`, `POST /players/{id}/suspend`, `/unsuspend`, `/role` | `GET /players/{id}`, `GET /players/{id}/history`. Khi thay đổi gửi lý do, phiên bản dữ liệu đã thấy và mã yêu cầu. |
| Vi phạm và xếp hạng | `GET /leaderboards/{board}`, `POST /players/{id}/leaderboard` | `GET/POST /cases`, `POST /cases/{id}/decision`. Gắn vụ việc với hành động thực tế. |
| Kinh tế | Tái sử dụng truy vấn nghiệp vụ server, không chia sẻ token game | `GET /payments/orders`, `GET /payments/orders/{id}`, `GET /players/{id}/ledger`, `GET /market/listings` chỉ đọc. |
| Cấu hình và phát hành | `GET /config`, `PUT /config`, metadata đã ký | `GET /config/history`, `POST /config/restore`, `GET /releases/status`. Không cấp API ghi metadata ký số. |
| Thông báo và nhật ký | Tái sử dụng `action_log` | `GET/POST /announcements` cho bản nháp, `GET /audit` và `GET /audit/{id}` chỉ đọc. |

- [x] [Hợp đồng hiện hành và mẫu QA](Admin-A6/API.md). Tài liệu hóa request/response mẫu đã ẩn thông tin, mã lỗi, phân trang, trường sắp xếp cho phép, giới hạn thời gian, đơn vị tiền, nhận diện môi trường và quy tắc gửi lặp. Mọi trường nhạy cảm phải được lọc tại server trước khi trả về.
- [x] Giữ tắt điều chỉnh Gem. Chưa xác nhận nhân sự hoặc cho phép bật tính năng này.
- [ ] Khi có duyệt riêng cho quy trình hai người, hai tài khoản phải đại diện cho hai người thật độc lập, có MFA riêng. Không để người đề nghị tự tạo thêm tài khoản rồi dùng tài khoản đó để duyệt. Khi chưa có quy trình xác nhận nhân sự độc lập thì giữ điều chỉnh Gem ở trạng thái tắt.

### A6.5 · Cổng từ xa trên PC

[Checklist và quyết định mới về tunnel, đăng nhập và xác nhận lại](Admin-A65/README.md) thay thế yêu cầu OTP từ xa và trạng thái DEMO của A6 khi chuyển sang vận hành. Giữ kiểm tra role và bảo vệ Vercel.

## 8. A7 · Kiểm thử, bàn giao và quay lui

**13/12/2026 · Đã nghiệm thu kỹ thuật 12 nhóm.** [Kết quả, ảnh và log theo từng ID](Admin-A7/README.md) · [Vận hành, xử lý sự cố và quay lui](Admin-A7/Van-hanh.md). Cổng từ xa theo quyết định A6.5. Kết quả trên thiết bị 4G, IPN thật và xác nhận cá nhân được theo dõi riêng.

| ID | Ca kiểm thử | Kết quả bắt buộc |
|---|---|---|
| ADM-01 | Đăng nhập cùng `/dang-nhap/` với từng role trên desktop/mobile, tải lại, trở lại tab và mở thẳng host admin | Player không có nút, admin có thêm **Vào trang quản trị**. Không tự chuyển trang sau đăng nhập. Chặn gọi API admin bằng phiên thường. |
| ADM-02 | Bấm chuyển, kiểm tra phiên nguồn, hủy, mã hết hạn/đã dùng, callback sai, đổi tài khoản, quay về và đăng xuất | Không hỏi lại mật khẩu khi phiên chung hợp lệ. Đúng người, đúng đích, không lặp chuyển hướng. Không lộ dữ liệu giữa hai tài khoản. Thoát quản trị giữ phiên thường. |
| ADM-03 | Cấp quyền, hạ quyền, hai admin hạ lẫn nhau đồng thời | Không tự nâng phiên, hạ quyền có hiệu lực ngay, luôn còn admin hoạt động. |
| ADM-04 | Khóa có hạn, mở khóa, ẩn và hiện xếp hạng | Đúng người, lý do và lịch sử. Không tự phục hồi token cũ. |
| ADM-05 | Lọc, phân trang, khoảng ngày trống, giao ngày Việt Nam | Tổng trên dashboard khớp nguồn và màn chi tiết. Không lẫn ngày UTC hoặc sandbox. |
| ADM-06 | Đơn Paid, đơn thiếu bút toán, gọi lặp và mất mạng | Phân loại được bất thường, không đổi số dư từ truy vấn hoặc retry. |
| ADM-07 | Hai tab sửa cấu hình, dữ liệu sai, rollback, sửa metadata phát hành | Từ chối ghi đè, có log, khôi phục được bản hợp lệ. Chặn sửa thông tin đã ký. |
| ADM-08 | CSRF, phiên sai host, quyền vừa thu hồi, lỗi ghi log | Không thay đổi dữ liệu trái quyền. Không có mật khẩu, OTP, JWT trong log và URL. |
| ADM-09 | Máy tính, điện thoại, bàn phím, bảng dài, mất mạng và hết phiên | Kiểm tra cả trang nạp theo A2.1. Đọc được số liệu, không tràn trang, dữ liệu riêng biến mất khi mất quyền. |
| ADM-10 | Web, API, admin và origin, Preview và Production | Thử chuyển phiên trên hai host Vercel khác nhau, đúng ma trận A6, không lộ admin từ public, không dùng cache của tài khoản khác. |
| ADM-11 | Start/Stop, đổi tunnel, lỗi một project, rollback | Giữ web tĩnh, báo đúng trạng thái, không ghi nhầm project hoặc đích cũ. |
| ADM-12 | Hồi quy web, launcher, Unity, save, tutorial, quảng cáo, VNPay sandbox | So sánh giao diện nạp và hành vi thanh toán trước/sau. Luồng đã đạt ở A–E không bị đổi URL hoặc quyền. IPN thực và kiểm thử 4G ghi riêng. |

- [x] Tự động hóa các ca API và phân quyền với DB thử riêng. Bổ sung vào nhóm `AdminTokenTests`, `AdminPlayerTests`, `AdminDailyStatsTests`, `AdminPageTests` và các ca mới về phiên, nhật ký, thanh toán, routing.
- [x] Chạy trình duyệt với hai phiên admin và player riêng. Thu minh chứng cho từng ID, gồm build, môi trường, dữ liệu giả, thời gian, kết quả mong đợi/thực tế, ảnh và log đã lọc. Ghi “chưa thử” khi thiếu môi trường.
- [x] Triển khai thử theo thứ tự migration tương thích ngược → API → admin nội bộ → gateway thử → kiểm tra hồi quy → chuyển từng host. Giữ bản triển khai cũ, cấu hình tuyến và danh sách rollback. Không rollback bằng xóa DB.
- [x] Đã bàn giao quy trình sự cố. Nếu lộ dữ liệu, sai quyền, số dư thay đổi ngoài dự kiến hoặc mất admin cuối, ngừng ghi và đóng cổng admin từ xa, thu hồi phiên liên quan, giữ nhật ký và phục hồi bản ổn định. Chỉ bật lại sau khi chạy lại ca lỗi và hồi quy.
- [x] Demo theo kịch bản 5 phút gồm đăng nhập trang chung bằng tài khoản admin, chọn **Vào trang quản trị** → dashboard → người chơi → xử lý → nhật ký, đối soát một đơn sandbox, chứng minh player không mở được quản trị. Chủ dự án tự thử máy khác qua 4G theo kế hoạch trước.

## 9. A8 · Gắn tên miền thật sau khi được duyệt

**Tạm hoãn ngày 13/12/2026 theo quyết định của chủ dự án.** Giữ ba địa chỉ Vercel đang dùng trong thời gian chờ phê duyệt hosting. [Chốt web, server và các bước build Unity](Chot-ban-2026-12-13.md).

- [ ] Xác nhận tên miền chính, chủ thể DNS và quyền Vercel/Cloudflare. Gắn tên chính và `www.` cho web, `api.` cho project API, `admin.` cho project admin. Chỉ tạo `download.` khi kho phát hành được duyệt. Dùng bản ghi đúng theo hướng dẫn xác minh của từng nhà cung cấp, không đặt hai đích cho cùng hostname.
- [ ] Chuyển sang Cloudflare Tunnel cố định, tách origin player/admin. Với admin, bảo vệ đường tới origin bằng Cloudflare Access và danh tính dịch vụ phía server, kiểm tra chữ ký, issuer, audience và hạn JWT ở origin. Không để URL thay thế đi vòng. [Hướng dẫn kiểm tra JWT của Cloudflare](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/authorization-cookie/validating-json/).
- [ ] Cập nhật cặp host web/admin và callback chính xác cho luồng A1. Thử **Vào trang quản trị** và **Về website** trên tên miền mới. Kiểm tra TLS, DNS, cookie chỉ đúng host, CSRF, CORS, CSP, redirect và URL thay thế `*.vercel.app`. Giữ giới hạn truy cập cả domain gốc lẫn alias. Chỉ bật dữ liệu quản trị thật khi đạt toàn bộ kiểm tra.
- [ ] Giữ link cũ cho bản Unity/launcher đã cài. Chuyển client mới theo đợt, kiểm tra đăng nhập và vé dùng một lần. Đổi callback thanh toán theo quy trình riêng sau khi nhà cung cấp xác nhận. Giữ chế độ quay lui khi còn người dùng địa chỉ cũ.

## 10. Việc cần chốt và nơi triển khai

| Có thể bắt đầu khi được giao triển khai | Cần chủ dự án chốt trước khi bật tính năng tương ứng |
|---|---|
| Sau nghiệm thu S5 mới làm A0, đăng nhập chung, mẫu chuyển cổng, giao diện trang nạp, kiểm thử với DB giả | Tài khoản admin đầu tiên, phương án MFA và khôi phục. Không gửi mật khẩu hay OTP qua chat. |
| Danh sách người chơi, phân quyền hai role, nhật ký, dashboard và đối soát chỉ đọc | Quy tắc khóa, thời hạn giữ log, có hay không điều chỉnh Gem và phát thông báo thật. Nếu chưa chốt, để các thao tác tùy chọn tắt. |
| Chuẩn bị hai bộ cấu hình Vercel và kiểm tra cục bộ | Xác nhận tên project khi tạo, người được truy cập từ xa và phương án bảo vệ khả dụng. Tên miền chính chỉ cần ở A8. |

**Bản đồ mã nguồn**

- Admin UI tại `D:\Lumi\src\Lumi.Api\wwwroot\admin\`. Nguồn website và đóng gói Vercel tại `D:\Lumi\tools\site\`. Tách gói admin khỏi script web công khai.
- Thanh tài khoản website tại `D:\Lumi\tools\site\layout.html`, `wwwroot/assets/js/session.js` và `login.js`. Giao diện nạp tại `wwwroot/topup/`. Giữ các thay đổi A2.1 trong phần hiển thị.
- API tại `D:\Lumi\src\Lumi.Api\Program.cs`, `Features\Admin`, `Features\Auth`, `Features\Site` và `Features\Payments`. Dùng lại lớp kiểm tra quyền và nghiệp vụ hiện có. Test nằm ở `D:\Lumi\tests\Lumi.Api.Tests`.
- PostgreSQL tại `D:\LumiDB\migrations`. Rà lại migration mới nhất trước khi đánh số. Dùng lại bảng phiên từ S1, dự kiến bổ sung MFA, thời hạn khóa, hồ sơ vi phạm và trường log còn thiếu. Không thay ràng buộc hai role. Mỗi migration có kịch bản phục hồi và không xóa dữ liệu.
- Vận hành tại `D:\LumiDB\scripts\share-vercel.ps1` và `D:\LumiDeploy\`. Tên thư mục, cổng mới và project mới trong tài liệu này đều là đề xuất tới khi được triển khai.
