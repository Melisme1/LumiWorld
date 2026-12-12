# S2 · Unity và launcher · 12/12/2026

[Checklist demo](Checklist-demo-website.md) · [Quy tắc quản lý phiên](Plan-Quan-ly-phien-LumiWorld.md) · [Hợp đồng S1](Phien-S0-S1.md)

## Môi trường

- Nhánh T.Anh, máy Windows, Unity Editor 6000.5.1f1. Dùng bản sao dự án tại `D:/LumiDeploy/StageS2/UnityQA`. Đổi company và product thành LumiSessionLab và S2QA trên bản sao để tách PlayerPrefs và thư mục lưu.
- PostgreSQL riêng tại 127.0.0.1 cổng 55484. Unity và launcher dùng API 18084, client .NET độc lập dùng 18085. Cả hai API dùng chế độ S1. Tài khoản tạo ngẫu nhiên, không dùng tài khoản hoặc save thật. Không khởi động lại server 8080 và 18080. Đã dừng tiến trình thử, giữ dữ liệu giả để đối chiếu.
- Chưa triển khai. Client mới cần backend S1 bật quản lý phiên. Đăng nhập game và launcher không tự chuyển về API đăng nhập web cũ nếu máy chủ chưa hỗ trợ. API demo hiện vẫn ở chế độ cũ.

## Kết quả theo lớp kiểm thử

| Nhóm | Kết quả |
|---|---|
| Biên dịch | Launcher WPF và Tests bản Debug thành công, không lỗi hay cảnh báo. Unity biên dịch không có lỗi C#. Có cảnh báo sẵn trong dự án. |
| Logic và API | Từ chối cấp vé ẩn danh, chỉ một lần đổi thành công khi tranh vé, đúng tài khoản và token độc lập. Từ chối vé sai, vé sau 62 giây và vé bị thu hồi. Sau thử, DB QA có 0 tài khoản giữ hai phiên game hoạt động, 0 quyền sai chủ/thế hệ và 0 save chứa dấu hiệu của dữ liệu offline mẫu. |
| Play Mode | Mở thật các scene Login, MainMenu và MapBuilding. Dùng GameLoginPipe của launcher với tiến trình Unity, hai API và client .NET ngoài Editor. Xem từng ca bên dưới. |
| Giao diện | Kiểm tra tự động tên tài khoản, tên thiết bị, cảnh báo tiến độ, nội dung vừa khung TMP, mặc định chọn Cancel, bấm nút thật qua sự kiện Unity và đọc thông báo ở Login. Chưa duyệt trực quan trên nhiều độ phân giải hay thao tác thủ công trên hai máy. |

## Các luồng đã chạy

| Tình huống | Kết quả quan sát |
|---|---|
| Đăng nhập trực tiếp | Điền form, mở MainMenu, nhãn tài khoản và /auth/me trùng nhau. |
| B đổi vé launcher, chọn Hủy | B chưa được vào đảo và trở về Login. Client A tiếp tục heartbeat. B đăng nhập bằng mật khẩu, xác nhận một lần và nhận thế hệ 2. |
| B đổi vé và xác nhận trong game | Không có câu hỏi chuyển máy ở launcher. A nhận 401 GAME_SESSION_REPLACED. Logout launcher không chấm dứt B. B bấm Continue và vào MapBuilding từ revision 1. |
| C chuyển trước khi B xác nhận | Yêu cầu cũ của B nhận 409, hiện thông báo hết hiệu lực và quay về Login. B không tự thử lại. C tiếp tục heartbeat. |
| Mất kết nối khi kiểm tra save | Chuyển riêng API của bản thử tới địa chỉ loopback không nhận kết nối. Kết quả Unknown, không tự tạo đảo hoặc đăng xuất. Kết nối lại rồi đọc bản server. |
| B đang chơi, C lấy quyền | Thử cả khi B online và khi mô phỏng mất kết nối, mất focus rồi quay lại. B phát hiện qua heartbeat, ngừng gửi, về Login với đúng một lý do chuyển máy. Một phản hồi HTTP đã nhận nhưng bị giữ lại đến sau khi đổi phiên không kích hoạt callback. Không xếp lại save. Chợ, đổi thẻ và tiêu Gem từ chối thao tác khi đã mất quyền. Client C đọc revision 1. |
| Thoát hẳn, chuyển máy, mở lại | Tạo đảo trên thế hệ 1, đánh dấu save chưa gửi và thoát Editor. Client khác chuyển máy rồi ghi revision 2. Mở tiến trình Editor mới, chặn phiên đã lưu trước khi chơi. Đăng nhập lại và xác nhận thế hệ 3, đọc đúng bản server revision 2. Tìm thấy nội dung offline cũ trong bản đối chiếu. Logout-current thành công. |

## Lưu và đối chiếu

- Chỉ lưu token đã được cấp quyền chơi. Token chờ được giữ trong lần đăng nhập. Nếu phản hồi chuyển quyền không rõ kết quả, hỏi trạng thái bằng chính token chờ, không gửi lại xác nhận tự động.
- Heartbeat theo nhịp 30 giây. Kiểm tra lại khi mở game, quay về từ nền, sau lỗi mạng và trước khi đẩy hàng đợi save. Các thao tác chợ và đổi thẻ chờ phản hồi phải trùng tài khoản và thế hệ mới được thử lại.
- Bản cục bộ cần đối chiếu nằm trong `Application.persistentDataPath/SessionReview/<mã bản sao>/`, gồm file có sẵn và `review.json` ghi tài khoản, thế hệ, revision. Nếu không lưu được bản đối chiếu, chặn ghi đè. Menu hiển thị trạng thái cần đối chiếu. Chưa có chức năng tự hợp nhất hay xóa các bản này. Không tự hoàn trả giao dịch chưa rõ kết quả.

## Bằng chứng và phần còn mở

Các file kết quả đã lọc nằm trong `D:/LumiDeploy/StageS2` với tiền tố `direct.result`, `guardCancel`, `guardConfirm`, `guardStale`, `persist-` và `resume-`. Bộ thử trong mã nguồn gồm `SessionPlayCheck.cs` và `Tools/LumiLauncher/Tests/SessionPlayTest.cs`. Script cục bộ `Run-SessionPlay.ps1` dùng bản sao và cụm QA trên máy này. Không đưa khóa máy, log thô hoặc dữ liệu QA lên Git.

Log Editor có ngoại lệ `ArgumentOutOfRangeException` trong `UnityEditor.Search.SearchDatabase` khi khởi tạo chỉ mục và cảnh báo thiếu Audio Listener lúc chuyển scene. Các ca Play Mode kể trên kết thúc với mã 0. Chưa xác nhận trên hai bản Windows thật, ngủ máy thật, Wi-Fi/4G hay mất phản hồi qua tunnel thật. Các ca SES tích hợp vẫn để mở tới S5. Không build game, phát hành launcher, thay đổi Vercel hoặc tải R2.
