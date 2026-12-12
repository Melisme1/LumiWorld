# LumiWorld · Quản lý phiên đăng nhập trước Admin

**Thứ tự đã chốt ngày 12/12/2026** — Làm S0 → S1 → S2 → S3 → S4 → S5 trước khi bắt đầu A0 của [kế hoạch Admin](Plan-Admin-LumiWorld.md). [Checklist demo](Checklist-demo-website.md) theo dõi tiến độ. [Kết quả S0–S1](Phien-S0-S1.md) ghi riêng phần thử trên máy, chưa triển khai thật.

**Mục tiêu** — Một tài khoản có tối đa một phiên game được server cho phép ghi. Đăng nhập web, mở launcher hoặc làm việc ở dashboard không cướp phiên game. Hai tài khoản khác nhau dùng đồng thời không nhìn thấy dữ liệu hoặc thực hiện thao tác thay nhau. Chỉ có hai role `player`, `admin`. Web, launcher, game và quản trị là bốn loại phiên.

## Quy tắc sử dụng

| Tình huống | Kết quả bắt buộc |
|---|---|
| Hai tài khoản khác nhau trên hai máy | Cùng chơi được, kể cả cùng mạng. Không giới hạn theo IP. |
| Hai tài khoản trên hai tab cùng trình duyệt | Đăng nhập, số dư, đơn nạp và đăng xuất tách theo tab. Tab A không chuyển sang tài khoản B khi B đăng nhập. |
| Cùng tài khoản chơi trên máy A, muốn chơi trên máy B | Máy B phải xác nhận chuyển. Chọn Hủy, đóng hộp thoại hoặc để hết hạn thì A tiếp tục. Xác nhận thành công thì chỉ B được ghi. |
| Game đang mở, cùng tài khoản đăng nhập website và launcher | Cả ba dùng được. Xem tài khoản, nạp Gem, tải bản vá hoặc mở launcher không chuyển máy. Chỉ yêu cầu vào game mới xét tranh chấp. |
| Admin vừa chơi vừa quản trị | Phiên quản trị riêng. Đóng quản trị không đăng xuất game. Hạ quyền chặn quản trị ở yêu cầu tiếp theo. |
| Hai admin khác nhau cùng thao tác | Được phép. Nếu ghi lên cùng dữ liệu đã thay đổi, người gửi sau phải xem lại bản mới trước khi xác nhận. Không ghi đè ngầm. |

### Chuyển máy trong game

1. B đăng nhập trực tiếp hoặc đổi vé launcher. Server xác nhận danh tính trước khi thông báo có phiên khác. Khi chưa xác nhận, B chưa được tải vào đảo, tạo đảo mới hoặc ghi dữ liệu gameplay.
2. Nếu A đang có quyền chơi, B thấy **Tài khoản đang được chơi trên thiết bị khác**. Hiện tên thiết bị đã rút gọn, lần đồng bộ thành công gần nhất nếu có và cảnh báo tiến độ chưa đồng bộ có thể chưa có trên B. Hai lựa chọn là **Hủy** và **Chuyển sang máy này**. Mặc định chọn Hủy.
3. Khi B xác nhận, server kiểm tra lại yêu cầu, thay quyền chơi trong một giao dịch và trả kết quả cho B. B đọc save mới nhất đã được server xác nhận trước khi cho chơi. Không lấy bản cục bộ cũ trên B làm mặc định.
4. A nhận thông báo **Phiên chơi đã kết thúc vì tài khoản đã chuyển sang thiết bị khác** ở lần liên lạc tiếp theo, dừng gửi dữ liệu và quay về đăng nhập. Không yêu cầu A lưu lần cuối sau khi mất quyền. Khi A mất mạng, server vẫn chặn ghi từ A ngay sau khi chuyển thành công.
5. Nếu B mất phản hồi, B hỏi lại trạng thái của chính yêu cầu đó. Nếu C đã thay A trước khi B xác nhận, yêu cầu của B hết hiệu lực và phải xin xác nhận mới. Máy cũ không tự giành lại quyền qua đăng nhập tự động hoặc thử lại.

## S0 · Chốt hiện trạng và môi trường thử

- [x] Rà mã hiện tại. `AuthEndpoints.Logout` tăng `token_version` cho cả tài khoản. `admin_token_version` tách riêng. Web và trang nạp dùng chung khóa `lumiTopupToken` trong sessionStorage. Vé launcher dùng một lần. API save có `baseRevision`, Unity có hàng đợi gửi lại và xử lý `SAVE_CONFLICT`. Kết quả mốc E chưa chứng minh giới hạn một phiên game.
- [x] Dựng DB mới, khóa ký và API thử riêng, tạo tối thiểu hai player, hai admin, hai client game và hai tab chung trình duyệt. Ghi phiên bản mã và số dư, revision, lịch sử mẫu trước thử. Không chạy công cụ tạo lại schema trên DB có dữ liệu người dùng.
- [x] Phân loại endpoint theo loại phiên được phép. Rà mọi đường ghi gồm save, tạo đảo, kho, chợ, giao dịch, quảng cáo, tiêu/thưởng Gem và thay đổi tài khoản. Tách hành động của client khỏi callback thanh toán và tác vụ server.
- [x] Lập bảng tương thích cho bản Windows 0.1.0, launcher 0.3.1, Unity Editor và API triển khai thực tế. Cấu hình hai API đều trỏ DB `lumi` và có kết nối PostgreSQL cổng 5432. [Cần xác minh lúc triển khai](Phien-S0-S1.md) vì cấu hình có thể bị biến môi trường ghi đè.

**Đạt khi** có môi trường lặp lại được và danh sách các đường ghi cần bảo vệ. Chưa đụng dữ liệu thật.

## S1 · Database, API và thu hồi phiên

- [x] Bổ sung migration trong `D:\LumiDB\migrations` theo thứ tự thực tế. Bảng phiên lưu ID, tài khoản, loại phiên, liên kết phiên nguồn khi cần, nhãn thiết bị rút gọn, thời gian tạo/hoạt động/hết hạn/thu hồi và lý do. Mỗi tài khoản có một bản ghi quyền chơi hiện hành với ID phiên game và số thế hệ tăng dần. DB là nguồn quyết định chung cho các tiến trình API.
- [x] Server xác định loại phiên bằng luồng cấp đã kiểm chứng. Không tin role, device ID, tên tab hoặc loại phiên tự khai. Duy trì xác minh JWT và trạng thái khóa hiện có, gắn ID phiên với tài khoản, loại và thế hệ. Phân biệt ID phiên với mã JWT `jti`. Không lưu mật khẩu, JWT, OTP, vé thô trong log hoặc danh sách thiết bị.
- [x] API đã thử dưới `/api/v1/auth` gồm `GET /sessions`, `POST /sessions/{id}/revoke`, `POST /logout-current`, `POST /logout-all`, `POST /game/start`, `POST /game/confirm`, `GET /game/status` và `POST /game/heartbeat`. Xem [hợp đồng S1](Phien-S0-S1.md). Chỉ cho xem hoặc thu hồi phiên thuộc chính mình, xác thực lại với thao tác nhạy cảm.
- [x] Cả đăng nhập trực tiếp và đổi vé launcher phải đi qua cùng thao tác xin quyền chơi. Nếu chưa có phiên hợp lệ thì cấp ngay. Nếu có thì trả xung đột kèm yêu cầu xác nhận ngắn hạn, một lần, gắn tài khoản, B và đúng thế hệ của A. Không dùng lại vé launcher đã đổi để xác nhận và không cấp quyền ghi tạm.
- [x] Trong transaction, khóa bản ghi quyền chơi theo tài khoản, kiểm tra lại thế hệ và quyền rồi mới đổi chủ. Mọi ghi gameplay phải kiểm tra cùng quyền trong transaction ghi, theo cùng thứ tự khóa. Ghi đã hoàn tất trước chuyển phải có trong dữ liệu B đọc. Ghi cũ không được commit sau chuyển. Thử hai yêu cầu đồng thời và trường hợp chưa từng có save.
- [x] Giữ kiểm soát `baseRevision` cho save và khóa chống lặp cho giao dịch. Phân biệt `409 GAME_SESSION_ACTIVE`, xác nhận đã cũ, `401 GAME_SESSION_REPLACED`, `409 SAVE_CONFLICT` và lỗi mạng. Mã xác nhận cũ là `409 GAME_CONFIRM_STALE`. S2 kiểm tra client không biến lỗi mạng thành đăng xuất hay tự động xác nhận.
- [x] API trả nhịp heartbeat mỗi 30 giây, coi phiên mất liên lạc sau 120 giây để hiển thị. Mất heartbeat không tự cấp quyền cho máy khác và không xóa save. Khi phiên còn hạn, vẫn yêu cầu B xác nhận. Nếu phiên thực sự hết hạn, giải phóng quyền khi nhận yêu cầu mới. Đã mô phỏng 121 giây và hết hạn ở DB thử. Đo lại với ngủ máy, mất focus và mất mạng ở S2 trước khi chốt.

### Phạm vi đăng xuất đích

| Thao tác | Thu hồi | Giữ lại |
|---|---|---|
| Đăng xuất ở một tab web | Phiên web đó, phiên quản trị và yêu cầu chuyển cổng gắn với chính phiên này | Tab đăng nhập độc lập, game và launcher |
| Thoát quản trị | Phiên quản trị đang dùng | Website, game, launcher và admin khác |
| Đăng xuất launcher | Phiên launcher và vé chưa đổi của phiên đó | Game đã đổi vé thành công, phiên web |
| Đăng xuất hoặc chuyển máy trong game | Quyền chơi và phiên game cũ | Website, launcher và phiên quản trị độc lập |
| Thu hồi từ xa | Đúng phiên đã chọn và các quyền phụ thuộc như trên | Các phiên độc lập còn lại |
| Đăng xuất tất cả hoặc khóa tài khoản | Mọi phiên, quyền chơi, vé và yêu cầu chuyển chưa dùng của tài khoản | Save, tài sản và lịch sử. Mở khóa không khôi phục phiên cũ |

- [x] Giữ rõ nghĩa của `POST /auth/logout` cũ trong giai đoạn tương thích. Đã kiểm tra hạ role chỉ thu hồi phiên quản trị, khóa/mở không phục hồi phiên cũ. S2–S3 chuyển từng client sang API theo phạm vi và báo chưa xác nhận thu hồi khi offline. Yêu cầu chuyển cổng admin liên kết web sẽ kiểm tra khi có luồng đó.

## S2 · Unity, launcher và bảo toàn tiến độ

- [x] Tích hợp ở `Assets/Project/Script/Auth`, `Network/ApiClient.cs`, `Network/SaveSync.cs`, `UI/MainMenuController.cs` và `Tools/LumiLauncher`. Xác nhận chuyển máy ở game, không hỏi hai lần từ launcher. Đóng launcher không làm mất game đã đăng nhập.
- [x] Khi mất quyền, dừng autosave, gửi lại, thao tác kinh tế và xử lý phản hồi muộn thuộc phiên cũ. Chặn cả ghi khi thoát, thu nhỏ hoặc chuyển scene. Dùng một thông báo duy nhất. Không để handler 401 chung che mất lý do chuyển máy.
- [x] Giữ bản local chưa đồng bộ, gắn tài khoản, thế hệ và revision. Không tự đẩy lại bản đó sau khi đăng nhập mới, không đè lên bản server hoặc tự xóa bản local. Có trạng thái cần đối chiếu. Nếu tải save lỗi thì không hiểu nhầm là tài khoản mới.
- [x] Kiểm tra trạng thái khi nối mạng lại, mở lại và quay về từ nền. Một máy offline có thể chưa nhận thông báo ngay. Quyền ghi lên server chỉ thuộc phiên được xác nhận. Xác minh lại trước khi gửi hàng đợi.
- [x] Dùng Play Mode và client thử độc lập cho hai phía. Ghi riêng kết quả compile, kiểm thử logic, Play Mode và giao diện. Để kiểm thử trên hai bản Windows thật ở danh sách trước phát hành khi có bản được duyệt. Không build game hoặc upload R2 trong bước lập kế hoạch.

[Kết quả S2 ngày 12/12](Phien-S2.md) · Đã thử bằng Editor và client độc lập trên máy QA. Chưa bật trên server thật.

## S3 · Website, hai tab và quản lý thiết bị cá nhân

- [x] Tại `wwwroot/assets/js/api.js`, `session.js`, `login.js` và trang tài khoản, tách ngữ cảnh phiên theo tab. Đề xuất cookie HttpOnly giới hạn host cho trình duyệt kết hợp mã tham chiếu theo tab được server kiểm tra. Không dùng một cookie chọn tài khoản chung, không coi mã tab là bằng chứng đăng nhập độc lập. Không lưu bearer mới trong bộ nhớ JavaScript dài hạn.
- [x] Xử lý tab mới, tab nhân bản, Back, Refresh, đổi tài khoản và phản hồi đến muộn. Phát hiện ngữ cảnh bị sao chép, yêu cầu xác nhận danh tính hoặc đăng nhập độc lập trước thao tác nhạy cảm. Đồng bộ sự kiện thu hồi theo đúng ID phiên, không phát token giữa tab. Trước khi ghi kiểm tra tài khoản đang hiển thị và phiên đích còn khớp.
- [x] `/tai-khoan/` có mục **Phiên đăng nhập** với loại, nhãn thiết bị, lần hoạt động gần nhất, đánh dấu phiên hiện tại, **Đăng xuất phiên này** và **Đăng xuất tất cả**. Hiện tác động, xác thực lại, cho hủy và tải lại danh sách sau khi server xác nhận. Không công khai token hay thông tin thiết bị chi tiết.
- [x] Web và `/topup/` dùng cùng phiên trong một tab. Cô lập số dư, đơn, lịch sử và kết quả trả về theo tài khoản. Khi đổi tài khoản giữa chừng, không hiển thị đơn của người cũ. Callback hợp lệ ghi đúng chủ đơn gốc, đúng một lần, kể cả khi game đã chuyển máy. Không thay nút, đường dẫn, chuyển hướng hay nghiệp vụ nạp. Đồng bộ hình thức trang nạp vẫn thuộc A2.1.

[Kết quả S3 ngày 12/12](Phien-S3.md) · 15/15 nhóm kiểm tra QA và 166/166 kiểm thử API cũ đạt. Chưa phát hành lên Vercel hoặc server thật.

## S4 · Hai admin đồng thời, trước khi làm dashboard mới

- [x] Dùng API và trang admin nội bộ hiện có để kiểm tra hai tài khoản quản trị độc lập. Tách phiên admin theo ngữ cảnh tab nếu cùng trình duyệt. Chỉ phiên admin hợp lệ mới xem được phiên của người chơi trong phạm vi hỗ trợ. Không mở quản trị trên host người chơi.
- [x] Tối thiểu trên công cụ nội bộ hiện tại, cho admin xem trạng thái và **Buộc đăng xuất** một phiên player cụ thể hoặc tất cả phiên của player sau khi xác nhận phạm vi, xác thực lại, ghi lý do và log. Không cho dùng thao tác này để loại admin khác hoặc tự đổi quyền. Dashboard A3 sẽ dùng lại API và quy tắc này.
- [x] Các thao tác khóa, đổi role, sửa cấu hình, ẩn xếp hạng và thu hồi phiên phải phát hiện dữ liệu đã thay đổi. Dùng phiên bản bản ghi hoặc điều kiện tương đương, trả 409 và hiển thị trạng thái mới nếu xung đột. Không tự gửi lại lệnh cũ. Hai thao tác trên các đối tượng độc lập vẫn thành công.
- [x] Ghi người thực hiện, đối tượng, mã yêu cầu, thời gian, lý do, thay đổi và kết quả. Kiểm tra lại quyền trong transaction, ngăn tự khóa, tự hạ quyền và làm mất admin hoạt động cuối cùng. Chỉ dùng hai role hiện tại. Chuyển cổng theo A1 và dashboard mới thực hiện sau S5.

[Kết quả S4 ngày 13/12](Phien-S4.md) · Đạt 14/14 nhóm kiểm tra QA, 166/166 kiểm thử tương thích API. Chưa triển khai trên hệ thống thật.

## S5 · Kiểm thử tích hợp và quyết định chuyển sang Admin

[Biên bản S5 ngày 13/12/2026](Phien-S5.md) · Đạt 14/14 ca trên QA. [Log đã lọc](Phien-S5/Ket-qua.txt). Đã thử migration và quay lui API người chơi. Chưa triển khai trên demo hoặc hai máy Windows thật.

| ID | Kịch bản cần chạy | Điều kiện đạt |
|---|---|---|
| SES-01 | Hai tài khoản chơi đồng thời, cùng IP | Không đẩy nhau, không lẫn save hoặc ví. |
| SES-02 | A đang chơi, B đăng nhập rồi hủy hoặc để xác nhận hết hạn | A tiếp tục, B chưa được ghi. |
| SES-03 | B xác nhận, A còn online | Chỉ B ghi được. A báo đúng lý do rồi về đăng nhập. |
| SES-04 | A offline có save chờ, B chuyển máy, A kết nối lại | Không ghi đè, còn bản local để đối chiếu. |
| SES-05 | B và C đồng thời xác nhận thay A, mất phản hồi hoặc gửi lặp | Một phiên thắng, xác nhận cũ không thay thế người thắng, không cộng/trừ lặp. |
| SES-06 | A đang lưu, mua bán hoặc tiêu Gem đúng lúc B chuyển | Hoặc hoàn tất trước chuyển, hoặc bị từ chối. B thấy đúng revision, số dư và sổ cái. |
| SES-07 | Đăng nhập trực tiếp, qua launcher, vé dùng lại, mất pipe, mở launcher khi A chơi | Cùng quy tắc chuyển máy, vé không dùng lại được, mở launcher không đá game. |
| SES-08 | Hai tab cùng trình duyệt, hai tài khoản, nhân bản, đổi tab và đăng xuất một tab | Không lẫn hồ sơ, quyền, số dư, lịch sử hoặc phiên còn lại. |
| SES-09 | Nạp sandbox khi game đang chạy, đổi tài khoản trong tab khác, callback lặp | Gem về đúng chủ đơn một lần, không mất phiên game. |
| SES-10 | Xem thiết bị, thu hồi từ xa, đăng xuất tất cả, khóa rồi mở khóa | Chỉ đúng phạm vi bị thu hồi, không hồi sinh phiên hoặc vé. |
| SES-11 | Admin vừa chơi vừa quản trị, hai admin vào cùng lúc | Tách quyền và phiên, admin A thoát không ảnh hưởng B hay game. |
| SES-12 | Hai admin sửa cùng dữ liệu, thu hồi lặp và hạ quyền lẫn nhau | Không ghi đè, không mất admin cuối, lịch sử truy được từng thao tác. |
| SES-13 | API restart, lỗi 503, pause, ngủ máy, đăng nhập lại | Không tạo hai quyền chơi, không nhầm mất mạng với bị thu hồi, không mất bản local. |
| SES-14 | Client hoặc JWT cũ, rollback và nhiều tiến trình API | Đường cũ không được ghi bỏ qua kiểm tra phiên. Có đường phục hồi an toàn. |

- [ ] Dùng migration bổ sung tương thích, kiểm thử trên môi trường tách biệt, triển khai server và client theo đợt. Với client cũ không hỗ trợ xác nhận, không tự đá phiên khác. Chặn ghi không có phiên hợp lệ khi bật bắt buộc, hiển thị cần cập nhật. Chưa áp dụng bắt buộc lên demo khi chưa có client phù hợp.
- [ ] Nếu phát hiện ghi sai chủ, hai phiên cùng ghi hoặc mất dữ liệu, dừng ghi bị ảnh hưởng, giữ bằng chứng và khôi phục phiên bản tương thích đã kiểm thử. Không khôi phục bằng bỏ kiểm tra quyền, xóa DB hoặc xóa save.
- [x] **Chỉ bắt đầu Admin A0** khi SES-01 đến SES-14 đạt trong môi trường tích hợp, gồm ít nhất một Unity Play Mode và một client độc lập tranh quyền, hai tab thật và hai admin thử. Ghi rõ giới hạn mô phỏng. Kiểm thử cuối trên hai máy Windows thật là điều kiện phát hành sau này, không tự đánh dấu đạt.

Căn cứ kỹ thuật để triển khai gồm [OWASP về phiên đồng thời](https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html#simultaneous-session-logons), [MDN về sessionStorage của tab và opener](https://developer.mozilla.org/en-US/docs/Web/API/Window/sessionStorage) và [khóa bản ghi PostgreSQL](https://www.postgresql.org/docs/current/explicit-locking.html). Giới hạn một phiên chơi là quyết định của LumiWorld.
