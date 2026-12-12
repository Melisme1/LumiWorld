# S5 · Nghiệm thu tích hợp phiên đăng nhập

**13/12/2026 · 14/14 kịch bản đạt trên QA. Đủ điều kiện kỹ thuật để bắt đầu A0.** Chưa chạy A0, chưa phát hành và chưa thay đổi dữ liệu thật.

[Checklist demo](Checklist-demo-website.md) · [Kế hoạch phiên](Plan-Quan-ly-phien-LumiWorld.md) · [Nhật ký kiểm tra đã lọc](Phien-S5/Ket-qua.txt)

## Kết quả theo kịch bản

Mỗi hàng dùng cùng bản thử ghi bên dưới, trừ các lần đổi phiên bản trong SES-14. Cột cuối ghi tên nhóm trong nhật ký đã lọc. Ảnh là dữ liệu thử.

| ID | Kết quả thực tế | Bằng chứng |
|---|---|---|
| SES-01 | Hai tài khoản chơi qua cùng IP. Sau khi A lưu và tiêu 7 Gem, A có revision 2 và 993 Gem, D vẫn ở revision 1 và 37 Gem. | server |
| SES-02 | Hộp thoại ưu tiên Hủy. Hủy trong Unity trở lại Login, A vẫn chơi. Ép hết hạn mã xác nhận trên DB QA cho kết quả 409. Phiên chờ không ghi được save. | cancel, server · [Hộp thoại](Phien-S5/SES-02.png) |
| SES-03 | Chỉ máy xác nhận được cấp thế hệ 2. Khi client C chuyển tiếp, Unity cũ về Login, hiện một thông báo, bỏ phản hồi trễ và chặn ghi mới. C đọc revision 1. | confirm, capture · [Thông báo chuyển máy](Phien-S5/SES-03.png) |
| SES-04 | Unity có save chờ khi mất mạng. Mở lại Editor sau khi máy B ghi revision 2, người chơi xác nhận lại để nhận thế hệ 3. Đọc được revision 2, còn nội dung cũ trong SessionReview. DB không có dấu offline. | cancel, persist, invariants |
| SES-05 | Hai xác nhận đến hai tiến trình API chỉ có một thành công. Gửi lại yêu cầu đã dùng bị từ chối 409. Bỏ qua phản hồi thành công và lấy lại trạng thái qua game/status. Xác nhận cũ trong Unity không đá phiên mới. | server, stale |
| SES-06 | Giữ khóa ở save, ví, lô hàng và quyền chơi để tạo hai thứ tự giao dịch. Ghi trước thì hoàn tất, ghi sau chuyển bị chặn 401. Gửi lại cùng khóa chỉ trừ 7 Gem một lần. Bên mua nhận 10 gỗ một lần, bên bán nhận 47 xu sau phí một lần. Lô bị chặn vẫn còn bán. | server, market |
| SES-07 | Đăng nhập trực tiếp và qua launcher đều cần xác nhận khi có game đang chạy. Hai tiến trình tranh đổi vé chỉ một thành công. Vé sau 62 giây và vé đã thu hồi bị từ chối. Mất pipe trả Unity về Login, game A còn hoạt động. | cancel, confirm, broken, tickets |
| SES-08 | Hai tab cùng hồ sơ Edge độc lập. Mở bản sao qua window.open sao chép sessionStorage buộc đăng nhập lại. Đổi người dùng, Back, Refresh, đăng xuất và phản hồi trễ không làm lẫn tài khoản. | browser · [Tab B](Phien-S5/SES-08.png) |
| SES-09 | Sandbox cục bộ có chữ ký QA. Khi game A đang chơi, tab khác đổi B → A → B. Hai IPN cho cùng đơn trả 00 rồi 02. A nhận đúng 55 Gem, B vẫn 0. Heartbeat còn hiệu lực. Return chỉ hiện chi tiết cho chủ đơn. | browser, invariants · [Tab A](Phien-S5/SES-09.png) |
| SES-10 | Thử thu hồi từng phiên, tất cả, hủy, sai mật khẩu, khóa và mở khóa. Máy khác phát hiện qua lần kiểm tra tiếp theo. Không hồi sinh vé hoặc phiên cũ. | browser, admin, server · [Quản lý thiết bị](Phien-S5/SES-10.png) |
| SES-11 | Hai admin thật trong QA đăng nhập trên hai tab. A thoát trang admin, phiên trò chơi của A và phiên admin B tiếp tục hoạt động. | admin · [Cửa sổ quản lý phiên](Phien-S5/SES-11.png) |
| SES-12 | Cùng phiên bản trả 200/409, hai player độc lập trả 200/200. Cùng hạ quyền trong hai giao dịch trả 200/401 và còn một admin hoạt động tại thời điểm kiểm tra. Đối chiếu 38 bản ghi thao tác, gồm các lệnh bị từ chối. | admin |
| SES-13 | Gửi callback pause, mất focus và trở lại cho Unity. Dừng API QA 18084 và trả HTTP 503 cho hai yêu cầu heartbeat. Phiên cùng file chờ được giữ lại. Sau khi API khởi động lại, xác minh được thế hệ 1. Qua hai lần mở Editor, đăng nhập lại vẫn giữ bản đối chiếu và nội dung server. | persist, cancel |
| SES-14 | Tạo save revision 1 trên schema 023 rồi dừng dịch vụ cũ và thêm 024. JWT cũ nhận 401 UNAUTHORIZED do thay đổi audience. Đăng nhập theo đường cũ không ghi gameplay được, nhận 403 SESSION_SCOPE trên cả hai API. Đã thử quay lui và trở lại bản hiện tại. | rollback |

## Kiểm tra dữ liệu và quay lui

Sáu truy vấn đối chiếu đều trả **0** cho từng nhóm bất thường gồm nhiều phiên game hoạt động cùng chủ, quyền sai chủ hoặc thế hệ, phiên hoạt động không khớp quyền, save chứa dấu offline, đơn nạp cộng nhiều lần và đơn cộng sai tài khoản.

SES-14 dùng database QA riêng. Sau khi máy mới ghi revision 2, dừng cả hai tiến trình đang nhận ghi. Chạy lại API player bản S1 với kiểm tra phiên vẫn bật và đường admin vẫn đóng. Đối chiếu ID phiên, thế hệ, revision và mã băm nội dung save đều khớp. Máy cũ bị chặn. Chủ hợp lệ ghi được revision 3, sau đó dừng S1 và trở về bản hiện tại, đọc lại đúng revision 3. Giữ nguyên schema và dữ liệu. Chưa thử quay lui dashboard hoặc triển khai ngoài máy QA.

## Phiên bản và phạm vi

- Mã dự án từ nhánh T.Anh, HEAD `25862b82a` cùng các thay đổi đang có trong thư mục làm việc. Unity Editor 6000.5.1f1, project riêng `LumiSessionLab/S2QA`. Launcher Core và Tests .NET 10 Debug, dùng pipe thật và client HTTP độc lập. Không build game hay phát hành launcher.
- API .NET 9 Release SHA-256 rút gọn `5407247B7046`, bản quay lui S1 `B542C5DB625F`, migration 024 `08E583508992`, launcher Tests `8D9B2B4351F5`. Biên dịch API và launcher không có lỗi hay cảnh báo. Unity hoàn tất các lượt Play Mode, không có lỗi biên dịch C# chặn chạy.
- PostgreSQL QA riêng trên 127.0.0.1 cổng 55484. Database tích hợp mới tạo với 24 migration, database chuyển đổi bắt đầu ở 23. API cổng 18084–18085 và 18086–18087. Chỉ dùng tài khoản, khóa và giao dịch thử. Đã dừng các API và cụm QA sau kiểm tra. Không xóa dữ liệu. Bộ thử và log chi tiết ở `D:/LumiDeploy/StageS5`. Chỉ đưa kết quả đã lọc và ảnh QA vào tài liệu.
- Play Mode, Edge headless và client độc lập chạy trên cùng một máy. Mất mạng, ngủ và trở lại được mô phỏng. Không cho Windows ngủ thật. SES-09 dùng callback ký cục bộ, chưa gọi VNPay bên ngoài. SES-05 mô phỏng mất phản hồi ở client. Chưa kiểm thử qua 4G, tunnel hoặc Vercel thật.
- Editor ghi ngoại lệ khởi tạo chỉ mục UnityEditor.Search.SearchDatabase. Chế độ không đồ họa trong ca mở lại có lỗi RenderTexture của URP. Các ca logic vẫn đạt. Ảnh Unity được kết xuất từ canvas đang chạy bằng camera tạm trong một lượt QA riêng vì chụp mặc định trong batch không tạo tệp. Chưa dùng kết quả này để duyệt giao diện bản Windows.
- Lượt thử ví đầu tiên đọc số dư sau khi chủ động cho phiên hết hạn nên nhận 401. Đã sửa thứ tự và chạy lại bằng nhóm QA mới. Ca JWT cũ được đối chiếu đúng loại lỗi xác thực trước khi kiểm tra trạng thái thu hồi. Không nới quyền để chạy thử.

## Trước phát hành

Còn thử hai máy Windows thật, ngủ và đánh thức ở cấp hệ điều hành, mạng ngoài và việc hiển thị yêu cầu cập nhật trên bản client cũ. Cần xác minh HTTPS và proxy trước khi bật bắt buộc trên demo. Không bật riêng từng API theo hai chính sách phiên khác nhau. Các việc này tách khỏi điều kiện bắt đầu A0.
