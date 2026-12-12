# S3 · Phiên website và đăng xuất từ xa

**12/12/2026 · Đạt trên môi trường QA cục bộ. Chưa phát hành.** [Kế hoạch phiên](Plan-Quan-ly-phien-LumiWorld.md) · [Checklist demo](Checklist-demo-website.md)

## Cách dùng

Sau khi đăng nhập, mở **Tài khoản → Phiên đăng nhập**. Mỗi dòng cho biết loại phiên, tên thiết bị, thời điểm đăng nhập và hoạt động gần nhất. Game có thêm trạng thái đang chơi, đang chờ hoặc mất kết nối. Với nhiều tab web có tên giống nhau, đối chiếu mã ngắn cạnh tên và nhãn **Phiên hiện tại** trước khi xác nhận.

- **Đăng xuất phiên này** chỉ kết thúc phiên đang dùng cùng quyền phụ thuộc.
- **Đăng xuất** ở dòng khác yêu cầu nhập lại mật khẩu. Kiểm tra tên phiên và tác động trong hộp thoại. Hủy hoặc nhập sai mật khẩu sẽ giữ nguyên phiên.
- **Đăng xuất tất cả** yêu cầu mật khẩu và kết thúc cả phiên đang dùng của tài khoản đó, kể cả game, launcher và quản trị. Tài khoản khác vẫn hoạt động.
- Khi máy chủ chưa xác nhận, giao diện báo lỗi. Có thể kiểm tra lại qua **Làm mới** sau khi có mạng. Đóng tab không thay thế việc đăng xuất trên máy dùng chung.

## Kết quả kiểm thử

API Release biên dịch thành công. **15/15 nhóm kiểm tra** trong bộ thử S3 đạt trên Edge headless, dùng tài khoản mới và dữ liệu giả. **166/166** kiểm thử API cũ đạt khi tắt Sessions trên một database QA riêng. Đây là kết quả kiểm thử API cũ, không xác nhận giao diện v9 tương thích với API tắt Sessions.

| Tình huống | Kết quả quan sát |
|---|---|
| Hai tab cùng hồ sơ Edge đăng nhập đồng thời | A thấy 55 Gem và đơn A, B thấy 0 Gem và đơn B. Tải lại giữ đúng người. Không có bearer trong JSON đăng nhập web hay bộ nhớ lưu trữ của JavaScript. |
| Kiểm tra thông tin phiên | Mã tham chiếu thiếu cookie hoặc gắn nhầm ID người chơi và phiên bị từ chối 401. Cả hai tab hợp lệ vẫn hoạt động. |
| Tab mới, bản sao và Back | Mở tab bằng window.open để tái hiện sao chép sessionStorage. Tab sao chép phải đăng nhập lại. Back sau đăng xuất không khôi phục quyền. Chưa thao tác lệnh Duplicate trong menu trình duyệt. |
| Đổi A sang B ngay tại trang nạp | Xóa số dư, lịch sử, lựa chọn và tên cũ trên giao diện. Giữ lại phản hồi số dư 200 và mô phỏng phản hồi đơn hàng 401 đến muộn. B không bị đổi số dư hay đăng xuất. |
| Nạp và chuyển máy | Tạo đơn A, chuyển máy qua API game, gửi IPN ký bằng khóa QA hai lần, lần lượt nhận 00 và 02. Chỉ cộng một lần. Chi tiết Return chỉ hiện trên tài khoản A. Chữ ký sai bị từ chối. Tạo thêm đơn B qua giao diện và đi đến trang thanh toán giả lập tại localhost. |
| Thiết bị | Kiểm tra ở chiều rộng 390 px và 1366 px. Hủy và nhập sai mật khẩu giữ heartbeat. Thu hồi game đúng mật khẩu làm heartbeat trả 401, launcher vẫn dùng được. Thu hồi launcher riêng làm API của launcher trả 401. |
| Đăng xuất theo phạm vi | Thu hồi đúng tab phụ, đăng xuất tab hiện tại, đăng xuất toàn bộ A, sau mỗi thao tác B vẫn dùng được. B không thể thu hồi phiên C, nhận 404. |
| Mất mạng và hai tiến trình | Đăng ký C qua trang web, chặn yêu cầu đăng xuất, kiểm tra thông báo và tải lại vẫn có phiên. Hồ sơ Edge độc lập chạy bản tĩnh chuẩn bị cho Vercel cùng API demo QA thứ hai. Sau khi thu hồi tại API thứ nhất, API thứ hai từ chối yêu cầu kiểm tra sau 15 giây. |
| Giới hạn | Không có lỗi JavaScript chưa xử lý trong hồ sơ chính. S3 dùng API mô phỏng client game và launcher, không chạy lại Play Mode hoặc thử hai máy vật lý. Không gọi VNPay thật hay Vercel công khai. |

## Tích hợp và chạy lại

- Mã nguồn máy này ở `D:/Lumi/src/Lumi.Api`, mẫu trang và công cụ sinh bản tĩnh ở `D:/Lumi/tools/site`. Các thư mục này nằm ngoài kho Git LumiWorld. Bản trước khi sửa được lưu ở `D:/LumiDeploy/StageS3/base`.
- API `POST /api/v1/auth/web/login` và `/web/register` phát cookie riêng cho phiên, giới hạn host, HttpOnly, Secure, SameSite=Lax. Tab lưu mã chọn cookie, ID phiên và ID người chơi. Máy chủ kiểm tra cả ba với cookie đã ký và bản ghi phiên. Web Locks ngăn hai trang đang mở dùng chung mã. BroadcastChannel chỉ báo ID phiên thu hồi để tab liên quan hỏi lại API. Khi trang hiển thị, kiểm tra lại mỗi 15 giây và lúc lấy lại tiêu điểm.
- Các tab cùng origin không phải ranh giới bảo mật giữa những người có toàn quyền dùng chung máy. Dùng hồ sơ trình duyệt riêng khi cần cách ly người dùng. Trang Return tra cứu trong 20 đơn gần nhất của người đang đăng nhập. Đơn ngoài danh sách này chỉ có thông báo chung.
- Bộ kiểm thử ở `D:/Lumi/tests/BrowserSessions`. Bản đã chạy và kết quả ở `D:/LumiDeploy/StageS3/tests`, `passed.txt`, `devices.png` và `compat.log` trong thư mục StageS3. Chỉ dùng PostgreSQL QA tại `D:/LumiDeploy/StageS1/pg` trên 127.0.0.1 cổng 55484. Hai API QA và cụm PostgreSQL QA đã dừng sau kiểm thử. Không xóa dữ liệu.
- Để chạy lại đúng bản QA đã lưu, khởi động riêng cụm QA trên cổng 55484. Chạy `pwsh -NoProfile -File D:/LumiDeploy/StageS3/run.ps1 -Port 18085` và lệnh tương tự với cổng 18084 ở hai terminal riêng. Tại `D:/LumiDeploy/StageS3/tests`, chạy `dotnet run -p:NuGetAudit=false`. Kiểm thử kiểm tra dấu nhận diện QA trước khi tạo người chơi. Thư mục `../portal/public` là bản tĩnh thử cục bộ. Dừng hai API và cụm QA sau khi thử. Không đổi địa chỉ sang máy chủ thật.

## Trước khi phát hành

- [ ] Phát hành đồng bộ website v9 với API bật `Sessions__Enabled=true` và migration `024_sessions` đã kiểm tra. Chưa bật trên server thật. Bản v9 yêu cầu cookie, sessionStorage, Web Locks và HTTPS ngoài localhost. Không dùng bản v9 riêng với API cũ.
- [ ] Xác minh trên bản xem trước HTTPS rằng proxy cùng origin chuyển cookie, Set-Cookie và các header X-Lumi, không cache phản hồi riêng tư. Kiểm tra lại nhiều tab, nhân bản bằng menu, quay về từ cổng thanh toán, đóng và mở lại trình duyệt.
- [ ] Chủ dự án duyệt hai câu cập nhật tại trang chính sách. Bản đã duyệt trước đây vẫn mô tả lưu phiên trong sessionStorage và đăng xuất trên mọi thiết bị. Đề xuất ghi “Website dùng cookie đăng nhập HttpOnly và lưu mã tham chiếu của từng tab trong sessionStorage. Bạn có thể đăng xuất phiên hiện tại, một phiên đã chọn hoặc tất cả phiên của tài khoản.” Chưa sửa nội dung chính sách đã duyệt.
