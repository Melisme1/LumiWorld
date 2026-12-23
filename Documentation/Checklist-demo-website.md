# Checklist trước demo website LumiWorld

- [x] **13/12/2026 · Cập nhật sau A7** · [Lưu đảo và giao dịch thời gian thực](Dong-bo-dao-va-giao-dich.md). API thật đã thay bằng bản `9ea78ea10`. 183/183 kiểm thử API và 3/3 luồng Play Mode đạt. Bản Windows cuối và kiểm tra 4G còn chờ.

- [x] **13/12/2026 · Production** · [Chốt web, server và các bước build Unity](Chot-ban-2026-12-13.md). Website đã cập nhật, server khớp bản Release, 11/11 nhóm trình duyệt, 43/43 kiểm tra host và 8/8 tài nguyên tải về đạt. Giữ launcher 0.4.1. A8 tạm hoãn. Chưa phát hành game.

Đối chiếu ngày 12/12/2026 với ghi chú sau các bước 1–5, tin nhắn chốt của Claude sau bước 5 và minh chứng ngày 11/12. Dấu ☐ chỉ việc còn chờ thực hiện hoặc xác nhận.

**Mốc đã đạt.** Ở lượt kiểm cục bộ, website chạy cùng Lumi.Api. Lượt kiểm ngày 11/12 đạt 166/166 test server, 29/29 ca trình duyệt và Unity biên dịch 0 lỗi. Report 5 v1.3, sheet WEB-01, ghi 31/32 đạt, 1 Pending (VNPay sandbox). Font tự host và bản hướng dẫn offline đã hoàn tất. Form lưu thông tin bản tải đã thử bằng dữ liệu mẫu rồi trả về trạng thái “Sắp ra mắt”.

## Unity dùng địa chỉ cố định từ ngày 13/12/2026

- [x] Unity tự kết nối `https://lumiworld-tanh.vercel.app` khi mở trực tiếp hoặc qua launcher. Địa chỉ đã lưu trên máy được giữ nguyên và không còn được dùng. Chỉ bộ kiểm thử tự động trong Editor có thể dùng API cục bộ.
- [x] Biên dịch trên bản sao kiểm thử Unity 6000.5.1f1. [5/5 ca Edit Mode đạt](/D:/LumiDeploy/FixedAddressQA/edit-results.xml).
- [x] Play Mode đã kiểm tra [Log In](/D:/LumiDeploy/FixedAddressQA/login.png) và [Register](/D:/LumiDeploy/FixedAddressQA/register.png). Đã bỏ Server settings. Sau khi mô phỏng hết thời gian chờ, HTTP 404 và 503, biểu mẫu vẫn cho phép thử lại và không hiện ô Server.
- [x] [Đăng nhập thử qua Vercel](/D:/LumiDeploy/FixedAddressQA/play.txt) bằng thông tin giả nhận HTTP 401 `INVALID_CREDENTIALS`. Đã xác nhận đường dẫn API hoạt động. Chưa build game mới hoặc tải lên R2.

## Chuyển phiên lên hệ thống thật ngày 13/12/2026

- [x] Nguyên nhân lỗi Unity là API chưa bật chính sách phiên nên `POST /api/v1/auth/game/login` trả 404. Đã kiểm tra cả 8080 và 18080 trước khi chuyển.
- [x] Đã sao lưu `D:\LumiDB\backups\lumi_session_switch_20261213_012105.dump` và kiểm tra toàn bộ bằng pg_restore. Database đã có migration 024, không chạy lại. Không sửa tài khoản hay xóa dữ liệu.
- [x] Bật `Sessions:Enabled` trong [appsettings.Production.json](D:/Lumi/src/Lumi.Api/appsettings.Production.json). Dừng hai tiến trình cũ. [Script Vercel](D:/LumiDB/scripts/share-vercel.ps1) dùng cùng API cho 18080 và localhost:8080 khi cổng 8080 trống. Mất kết nối tunnel tạm thời sẽ thử lại và giữ API tại máy.
- [x] Đã chuyển [website chính](https://lumiworld-tanh.vercel.app/dang-nhap/) sang web v9, deployment `dpl_Cvnw2boBhpU1n9wGkUr6CzPQqxdr`. Kiểm tra trang tải 0.4.1 và chữ ký launcher không đổi. [Kết quả kiểm tra đường dẫn](D:/LumiDeploy/Session-Live-20261213/production-routes.log) cho thấy hai cổng nội bộ và Vercel cùng một instance. Tài khoản trống trên API game trả 401 INVALID_CREDENTIALS, [Edge trên production](D:/LumiDeploy/Session-Live-20261213/web-live.log) báo sai thông tin cho tài khoản không tồn tại.
- [x] Kiểm tra đăng nhập thành công trên database QA riêng cùng mã nguồn C# với production. Đã xác nhận game/login, game/start, heartbeat, đăng nhập web cùng người chơi, cookie HttpOnly, /auth/me và [đăng xuất trên Edge](D:/LumiDeploy/Session-Live-20261213/qa-web.log). Đã tắt môi trường thử.
- [ ] Chủ tài khoản mở Play Mode trong Unity, chọn **Log In** và đăng nhập lại bằng tài khoản hiện có. Không cần nhập địa chỉ máy chủ. Chưa xác nhận đăng nhập bằng tài khoản thật hoặc ghi save trên hai máy Windows thật. Không dùng bản Development 0.1.0 để ghi save.

Lần khởi động tiếp theo dùng [Start-LumiWorld.cmd](D:/LumiDeploy/Start-LumiWorld.cmd), chờ READY. Chỉ cần một tiến trình quản lý. Không chạy thêm share-server.ps1 riêng trên cổng 8080. Dừng bằng [Stop-LumiWorld.cmd](D:/LumiDeploy/Stop-LumiWorld.cmd).

## Tách launcher và game ngày 13/12/2026

- [x] Đã cấu hình bucket `lumiworldbuild` và URL `https://pub-848133d6c0cd4a088efb5b8b6cf0c7eb.r2.dev/`. Chỉ đọc HEAD của `channels/stable.json`, nhận 404. Chưa kiểm tra quyền ghi.
- [x] [Publish-Game.cmd](../Publish-Game.cmd) chọn thư mục, phiên bản, ghi chú và khả năng nhận vé đăng nhập. Xác nhận bằng `PHAT HANH x.y.z`. [Chạy thử](D:/LumiDeploy/Launcher-0.4.1/dry.log) với 4 file giả, 5 mảnh. Từ chối bản Development, thư mục thiếu file và phiên bản sai định dạng.
- [x] [40 kiểm tra](D:/LumiDeploy/Launcher-0.4.1/tests.log) với kho giả lập, gồm cập nhật tăng dần, ngắt quãng, phát hành đồng thời và chặn phiên bản trùng. R2 chỉ nhận chunks, manifests và channels/stable.json. File launcher và gói cập nhật ở Vercel.
- [x] Đóng gói riêng launcher 0.4.1. [Kiểm tra Edge cục bộ](D:/LumiDeploy/Launcher-0.4.1/browser.log) hiển thị đúng thông tin game ký thử, giữ link bộ cài trên web và kiểm tra màn hình 390 px.
- [x] [Biên dịch launcher](D:/LumiDeploy/Launcher-0.4.1/compile.log) 0 lỗi, 0 cảnh báo. [Giao diện WPF](D:/LumiDeploy/Launcher-0.4.1/window.log) phân biệt chưa phát hành với lỗi 503. [Thư viện 0.4.0](D:/LumiDeploy/Launcher-0.4.1/update-local.log) kiểm tra và chuẩn bị gói 0.4.1 cục bộ. [9 kiểm tra kênh nội bộ](D:/LumiDeploy/Launcher-0.4.1/preview.log) đạt.
- [x] [Trang tải Vercel](https://lumiworld-tanh.vercel.app/tai-game/) đã chạy launcher 0.4.1, deployment `dpl_EF7ZtuYaU5U4pPjhQSjwfLs22ysX`. [Edge tải thực tế](D:/LumiDeploy/Launcher-0.4.1/edge-public.log) 74.047.296 byte, khớp SHA-256, kiểm tra chiều rộng 390 px. Đường dẫn 0.4.0 vẫn trả 200. API trả ok. Đồng bộ 9 file portal và giữ bản sao portal cũ ngoài thư mục triển khai.
- [x] [Core.dll 0.4.0 kiểm tra chữ ký và tải gói 0.4.1 trên Vercel](D:/LumiDeploy/Launcher-0.4.1/update-live.log), 66.533.184 byte khớp bản đóng gói. Kênh game trả 404 kèm no-store khi chưa phát hành.
- [ ] Thử thao tác thay thế và khởi động lại ứng dụng từ bản Windows cài thật 0.4.0. Đợt này dừng ở bước xác minh gói cập nhật.
- [ ] Sau khi duyệt game Release tương thích phiên, thử phát hành thật bằng [hướng dẫn R2](Phat-hanh-Launcher-va-R2.md). Đợt này chưa build game, chưa ghi bất cứ đối tượng nào lên R2.

## Công khai launcher ngày 13/12/2026

Ưu tiên hiện tại là phát hành riêng launcher Windows. Tạm dừng phần Admin. Các ghi nhận ngày 12/12 phía dưới là kết quả tại thời điểm thử. Xem [hướng dẫn cài đặt và tạo bucket R2](Phat-hanh-Launcher-va-R2.md) và [kế hoạch quản lý phiên](Plan-Quan-ly-phien-LumiWorld.md).

- [x] Sao lưu PostgreSQL thật trước migration vào `D:\LumiDB\backups\lumi_pre024_20261213_003308.dump`. Đọc mục lục và giải nén toàn bộ bằng pg_restore ra thiết bị rỗng. Chưa thử khôi phục sang một database khác.
- [x] Chỉ chạy `024_sessions` trong một transaction. Đủ 24 migration, ba bảng mới và cột tùy chọn `ad_tickets.session_id`. Không xóa dữ liệu. API thật trả về ok trước và sau khi phát hành.
- [x] Đã bỏ nút sao chép địa chỉ server và trình xử lý clipboard. Giữ trạng thái máy chủ và phiên bản. Kênh nội bộ StageE có gói 0.3.2, đạt [9 kiểm tra cập nhật](/D:/LumiDeploy/Public-20261213/test-preview.log). Cần mở lại [Start-StageE.cmd](/D:/LumiDeploy/StageE/Start-StageE.cmd) để bản cài 0.3.1 nhận cập nhật.
- [x] Đóng gói launcher 0.4.0, kênh ECDSA chính thức ở Vercel. [28 kiểm tra đạt](/D:/LumiDeploy/Public-20261213/tests.txt). [Kiểm tra WPF](/D:/LumiDeploy/Public-20261213/window.log) dùng phản hồi ký từ gói thật trong môi trường thử. Hiển thị Game chưa phát hành, bấm Kiểm tra lại được, không mở đăng nhập hay cài game.
- [x] Đã triển khai [trang tải thật](https://lumiworld-tanh.vercel.app/tai-game/) bằng Vercel. [Edge tải trực tiếp từ trang chủ](/D:/LumiDeploy/Public-20261213/edge-public.log) qua trang tải, nhận 74.046.629 byte đúng SHA-256 và kiểm tra chiều rộng 390 px. Kênh cập nhật công khai khớp chữ ký đã đóng gói. Không dựng game hay tải game lên R2.
- [x] Đã đồng bộ 89 file tĩnh vào `D:\LumiDeploy\portal\public`. Deployment hiện tại `dpl_4VbhucydUXCC3khLhXunSoa5GV5q`. Bản trước `dpl_4uDt6YSVjNsVCnb9EVdcpT9MVsaE` chưa có bộ cài. Giữ thư mục `channels` và `launcher` khi triển khai các bản web tiếp.
- [ ] Cài thử trên Windows thứ hai qua 4G. Bộ cài hiện chưa ký Authenticode. Cần kiểm tra cảnh báo Windows và cân nhắc chứng thư trước đợt phát hành rộng.
- [x] Đã nhận tên bucket và URL ở mục tách launcher và game bên trên. Chờ game Release để kiểm tra thực tế.
- [x] Đã chuyển API và web thật sang chế độ phiên theo quyết định của chủ dự án để dùng Unity Play Mode hiện tại. Xem mục chuyển phiên ở đầu checklist. Bản Development cũ không hỗ trợ lưu.

## Mốc A · Link cố định ngày 12/12/2026

- [x] [Website LumiWorld](https://lumiworld-tanh.vercel.app) chạy trên project riêng `lumiworld-tanh`. Mở `D:\LumiDeploy\Start-LumiWorld.cmd`, đợi **READY**. Khi xong, mở `D:\LumiDeploy\Stop-LumiWorld.cmd` và đợi **Stopped**. [Hướng dẫn vận hành](Plan-Vercel-Launcher-LumiWorld.md).
- [x] Sau hai lần khởi động lại, mã phiên [API công khai](https://lumiworld-tanh.vercel.app/health) khớp API localhost cổng 18080. Thời gian tới READY lần lượt 42 và 31 giây. Thử ngắt riêng tunnel, tự kết nối lại sau 45 giây. [Nhật ký trên máy](/D:/LumiDeploy/server-status.log).
- [x] Edge mở đủ 10 trang khi API chạy và khi dừng. Khi dừng, API trả 503, đăng nhập, nạp Gem và xếp hạng báo ngoại tuyến. Trang tải hiển thị “Sắp ra mắt”. API công khai trả 200 cho bảng xếp hạng, thông tin phát hành, gói Gem và nhà cung cấp thanh toán. Trang admin, API admin và Swagger trả 404 trên Vercel.
Việc thử mạng ngoài được ghi ở mốc B. Bản Windows đã dựng trước đó dùng cấu hình cũ. Chưa build game mới, chưa phát hành launcher hay tải file lên R2.

## Mốc B · Unity Play Mode qua Vercel ngày 12/12/2026

- [x] **Kết nối Unity.** Từ 13/12, game luôn dùng `https://lumiworld-tanh.vercel.app`, kể cả trên máy đã lưu localhost, Quick Tunnel hoặc địa chỉ tùy chỉnh.
- [x] **Đăng ký và đăng nhập qua Vercel.** Scene Login 640×480 hiện đúng Server, kiểm năm sinh và chấp thuận điều khoản. Tạo `verqa_a1f91a05` (năm 2000), đăng xuất cục bộ, đăng nhập lại bằng UI, vào MainMenu đúng ID. `GET /api/v1/auth/me` có token trả đúng người chơi.
- [x] **Lưu và tải lại thế giới.** Tài khoản QA mới chưa có save. `SaveSync.StartNewGame(firstWorldOnly: true)` tạo thế giới qua PUT, GET trả bản lưu. Đặt revision cục bộ của riêng QA về -1 để thử `PullBeforePlay`, tải lại thành công revision 1, khớp PostgreSQL. Chưa kiểm một đảo đã có công trình trên máy thứ hai.
- [x] **Tutorial online và offline.** Điều chỉnh thời gian chờ `/health` từ 3 lên 15 giây theo ApiClient. Lần đầu bộ thử bỏ sót thao tác mở file trực tiếp của Windows. Lần hai ghi nhận đường dẫn ngay ở lệnh mở file. Khi trỏ tới cổng trống, game chọn `StreamingAssets/Tutorial/index.html`. Edge mở được 3 ảnh mỗi trang, video offline readyState 4. [Kết quả Edge](/D:/docs/website-evidence/2026-12-12/vercel-play/tutorial.log).
- [x] **Watch Ad và Claim Reward.** Hai buồng ấp thử trong bộ nhớ, bật quảng cáo thử. Edge hiện hướng dẫn Claim Reward. Nhấn Claim hai lần, PostgreSQL ghi đúng 1 vé `Claimed` cho `chamber-0` sau 20,39 giây. Buồng đích đạt 50,44%, đối chứng 0,45%. Mất kết nối, màn hình hiện Preview finished, đối chứng dưới 1%.
- [x] **Nạp Gem qua VNPay sandbox.** Play Mode hiện 6 gói. Gói 20 Gem tạo vé `/topup/pay` trên Vercel, Edge tới trang chọn phương thức VNPay (Test). Web `/topup/` đăng nhập và mở được sandbox qua checkout riêng, đạt W-TOPUP-02. Hủy đơn web tại VNPay quay về đúng URL Vercel, đơn `Cancelled`, số dư 0 và không có bút toán Gem.
- [x] **Thanh toán thử và gửi lại kết quả.** Mở lại đơn game đang Pending qua checkout của đúng tài khoản QA, dùng [dữ liệu NCB thử nghiệm của VNPay](https://sandbox.vnpayment.vn/apis/vnpay-demo/). Đơn 20.000 VND mô phỏng chuyển sang Paid qua `return-signed`. Tải lại trang Return, DB vẫn chỉ có 1 bút toán +20 Gem. Đăng nhập Play Mode lần hai, GemWallet trả 20. Đã thử tiếp với đơn riêng ở dòng dưới.
- [x] **Tự cập nhật Gem khi cửa sổ nạp đang mở.** Từ 20 Gem, mua thêm gói 20 Gem bằng thẻ NCB thử trên VNPay sandbox. Không bấm Check Now, không đăng nhập lại. Return tới server lúc 18:42:56, lúc 18:43:00 UI hiện Payment successful, GemWallet và ô số dư đều là 40. Tải lại Return vẫn chỉ cộng 20 Gem cho đơn mới. [Nhật ký Play Mode](/D:/docs/website-evidence/2026-12-12/vercel-play/live-gems/play.txt) · [Nhật ký Edge](/D:/docs/website-evidence/2026-12-12/vercel-play/live-gems/edge.log).
- [x] **Giữ phiên web.** [Edge giả lập lỗi 503](/D:/docs/website-evidence/2026-12-12/vercel-play/session/check.log) trên đăng nhập, xếp hạng và nạp Gem. Sau khi khôi phục API, web hiển thị 20 Gem mà không phải đăng nhập lại.
- [x] **Biên dịch và Edit Mode.** Đã gỡ bộ thử tạm, biên dịch lại thành công. [5/5 ca kiểm tra địa chỉ server](/D:/docs/website-evidence/2026-12-12/vercel-play/edit-results.xml) đạt.
- [x] **Đường dẫn IPN công khai.** GET không kèm chữ ký đến `https://lumiworld-tanh.vercel.app/payments/vnpay/ipn` trả HTTP 200, JSON `RspCode=97`. Đây là phản hồi từ chối yêu cầu thiếu chữ ký.
- [x] **Thử IPN độc lập.** [5/5 ca VnPayTests](/D:/docs/website-evidence/2026-12-12/vercel-play/live-gems/vnpay.trx) đạt trên PostgreSQL riêng, dùng khóa giả. IPN hợp lệ trả 00, lặp lại trả 02, chỉ cộng một lần. Đã thử sai chữ ký, sai số tiền, đơn không tồn tại và hủy. Cụm PostgreSQL thử đã dừng.
- **Tạm hoãn theo quyết định của Tuấn Anh · IPN từ VNPay.** Giữ trình duyệt chờ 25 giây trước khi cho qua Return, đơn vẫn Pending và chưa có request IPN của VNPay trong log. Sau Return, DB ghi `return-signed`. Cần VNPay xác nhận cấu hình rồi kiểm tra một đơn mới. [Hướng dẫn và mẫu email](#ipn-sandbox).
- [ ] **Tuấn Anh tự thử trên thiết bị thứ hai qua 4G.** Mở [trang kiểm tra API](https://lumiworld-tanh.vercel.app/health). Khi có bản Windows hỗ trợ phiên mới, đăng nhập và chọn Continue để kiểm tra đảo đã lưu, giao diện và Tutorial.

**Phạm vi thử.** Unity Editor 6000.5.1f1, Play Mode 640×480. Bộ thử tạm bấm nút trong scene, đưa URL từ lệnh mở trình duyệt cho Edge chạy ẩn. Tạo bảng nạp và hai buồng ấp thử trong bộ nhớ. Đã gỡ mã điều khiển Play Mode. Giữ tài khoản QA, save (revision 2 sau lượt nạp cuối), vé thưởng, 3 đơn (2 Paid, 1 Cancelled) và 2 bút toán, tổng số dư 40 Gem thử. Chờ chủ dự án duyệt trước khi xóa. Không build game hay tải lên R2 ở mốc này.

[Play Mode lượt đầu](/D:/docs/website-evidence/2026-12-12/vercel-play/play-first.txt) · [Kiểm lại Tutorial và Gem](/D:/docs/website-evidence/2026-12-12/vercel-play/retest.txt) · [Claim Reward](/D:/docs/website-evidence/2026-12-12/vercel-play/watched.png) · [VNPay Test](/D:/docs/website-evidence/2026-12-12/vercel-play/sandbox.png) · [Đã hủy](/D:/docs/website-evidence/2026-12-12/vercel-play/web-cancelled.png) · [Thanh toán thành công](/D:/docs/website-evidence/2026-12-12/vercel-play/game-paid.png)

## Mốc C · Tải và cài trên máy demo ngày 12/12/2026

- [x] **Đóng gói nội bộ.** Dùng bản Windows Development có sẵn ở `D:\LumiDemo-20261212`, giữ nguyên bản gốc. Không build Unity mới. Đã loại thư mục DoNotShip, PDB và log. 239 file, 813 mảnh Zstandard, tối đa 4 MiB mỗi mảnh.
- [x] **Trang tải.** [Vercel](https://lumiworld-tanh.vercel.app/tai-game/) hiển thị Sắp ra mắt. [Trang thử trên máy demo](http://127.0.0.1:18421/tai-game/) có file cài, dung lượng tải và sau cài riêng, SHA-256 và hướng dẫn cài. Edge kiểm tra trang chủ và trang tải tại chiều rộng 390 px, tải được file đúng hash, chặn metadata sai chữ ký. [Thử nội bộ](/D:/LumiDeploy/StageC/webcheck.txt) · [Thử Vercel](/D:/LumiDeploy/StageC/livecheck.txt).
- [x] **Bộ cài đã thử.** WPF Windows x64 self-contained, Velopack, launcher 0.1.1 và gói game thử 0.1.0. Cài lần đầu và cài bản launcher mới trên cùng máy qua Setup. Shortcut **LumiWorld Preview** trên Desktop và Start Menu. [Ảnh launcher](/D:/LumiDeploy/StageC/launcher.png).
- [x] **Cài game.** Đã tạm dừng khi ghép, tiếp tục bằng mảnh có sẵn, kiểm hash và vào trạng thái Chơi. Đã kiểm thêm khi tắt kho tải, mở lại launcher dùng metadata đã ký còn lưu trên máy. [18 kiểm tra tự động](/D:/LumiDeploy/StageC/tests.log) đạt, gồm tải lại mảnh, sai chữ ký, sai mã file, giữ bản cũ và chặn file bị sửa.
- [x] **Mở game.** Đã xác nhận đúng đường dẫn bản cài, [MainMenu](/D:/LumiDeploy/StageC/game.png) và màn hình Log In của bản thử nội bộ 0.1.0. Bản này có Server settings và chưa hỗ trợ phiên mới.
- [x] **Công cụ phát hành.** Đã biên dịch và kiểm tra cục bộ 815 đối tượng cùng chữ ký kênh. Giao diện admin được sửa để đọc metadata, vẫn cho sửa thư mục video. Chưa thử admin bằng phiên quản trị. [Hướng dẫn và mã nguồn](../Tools/LumiLauncher/README.md).
- [ ] **Phát hành game** chờ bản Release tương thích và kiểm tra R2 thực tế. Launcher riêng đã phát hành ngày 13/12.
- [ ] **Nghiệm thu trên máy Windows sạch** và đăng nhập từ game đã cài. Chủ dự án tự thử thêm qua 4G. Bản Local Preview chỉ chạy với kho trên máy demo.

| Dung lượng đã đo | Byte | Xấp xỉ |
|---|---:|---:|
| Bộ cài launcher | 74.024.158 | 74,02 MB |
| Dữ liệu game tải từ kho | 1.976.315.903 | 1,98 GB |
| Game sau khi cài | 2.520.049.086 | 2,52 GB |
| Trống tối thiểu khi cài lần đầu, có dự phòng 128 MiB | 4.630.582.717 | 4,63 GB |

Muốn mở lại trang tải thử, dùng [Start-Preview.cmd](/D:/LumiDeploy/StageC/Start-Preview.cmd). Bộ cài chưa ký Authenticode. Khóa ECDSA dùng để kiểm tra dữ liệu phát hành và được giữ riêng trên máy đóng gói.

## Mốc D · Cập nhật và khôi phục ngày 12/12/2026

- [x] Chuẩn bị kho thử riêng `D:\LumiDeploy\StageD` trên `127.0.0.1:18422`. Dùng bản Development sẵn có. Bản thử 0.1.1 chỉ thêm chú thích vào `Tutorial/index.html` và thêm `PreviewNotes.txt`. Giữ nguyên bản gốc, kênh C và R2.
- [x] **Tải tiếp sau khi gián đoạn.** [Mô phỏng mất kết nối](/D:/LumiDeploy/StageD/evidence/interrupt.log) ở 990.037.166 / 1.976.315.903 byte (50,10%). Chưa kích hoạt game. [Tiến trình kiểm thử mới](/D:/LumiDeploy/StageD/evidence/resume.log) dùng lại 495 mảnh đã lưu, chỉ tải 318 mảnh còn lại (986.278.737 byte). Xác minh đủ 239 tệp của 0.1.0.
- [x] [**Cập nhật 0.1.0 → 0.1.1**](/D:/LumiDeploy/StageD/evidence/update.log) chỉ tải 2 mảnh, 9.487 byte trên tổng 1.976.315.965 byte nén. Từ chối khi khóa `LumiWorld.exe`. Hủy sau khi tải vẫn giữ 0.1.0. Tiếp tục dùng lại mảnh đã tải, kiểm đủ 240 tệp rồi mới chuyển sang 0.1.1. [Kho thử đã xác minh chữ ký và 816 đối tượng](/D:/LumiDeploy/StageD/evidence/check.log).
- [x] [**Sửa game**](/D:/LumiDeploy/StageD/evidence/repair.log) phát hiện một byte bị sửa trong `data.unity3d` (2.238.993.125 byte) và thiếu `Tutorial/index.html`. Tải đúng 2 mảnh, 3.402.715 byte. SHA-256 của cả hai bản đều khớp sau sửa. Không ghi lại `UnityPlayer.dll`, giữ tệp cài đặt giả lập ngoài danh sách và quyền quay lui.
- [x] [**Quay lại 0.1.0 khi ngoại tuyến**](/D:/LumiDeploy/StageD/evidence/rollback.log) chặn quay lui nếu bản cũ thiếu tệp, giữ 0.1.1. Sau khi trả tệp về đúng vị trí, khôi phục 0.1.0 không cần mạng, giữ cả hai thư mục. [Khởi động lại tiến trình](/D:/LumiDeploy/StageD/evidence/restart.log) vẫn chọn 0.1.0 dù kho có 0.1.1, không tải mảnh nào.

- [x] **Thao tác thật trên launcher 0.2.0.** Đã bấm Cập nhật lên 0.1.1, làm thay đổi riêng `PreviewNotes.txt` trong bản thử rồi bấm Sửa game. [SHA-256 trở lại như ban đầu](/D:/LumiDeploy/StageD/evidence/ui-repair.log). Bấm Quay lại 0.1.0, đóng và mở lại launcher vẫn giữ 0.1.0 và cho cập nhật tùy chọn.
- [x] [21 kiểm tra tự động](/D:/LumiDeploy/StageD/evidence/regression.log) đạt, gồm nhận diện chữ ký giả, tệp trạng thái ghi dở và sửa bằng dữ liệu trùng khi mất mạng. [239 tệp gốc](/D:/LumiDeploy/StageD/evidence/original.log) trong danh sách 0.1.0 giữ nguyên SHA-256.

**Thử lại trên máy demo** bằng [Start-StageD.cmd](/D:/LumiDeploy/StageD/Start-StageD.cmd). Dùng thư mục `D:\LumiDeploy\StageD\play`. Cả hai phiên bản đã có trên máy nên lần chuyển tiếp theo có thể không tải thêm. Đây là phép thử nội bộ với hai bộ dữ liệu của cùng một bản Unity. Chưa thử cắt điện thật, nâng cấp giữa hai bản Unity khác nhau hoặc phát hành lên R2.

## Mốc E · Đăng nhập chung và tự cập nhật launcher

- [x] [API đăng nhập](/D:/LumiDeploy/StageE/evidence/auth.log) cấp JWT game khác JWT launcher cho cùng tài khoản. Từ chối cấp vé khi chưa đăng nhập, từ chối vé giả, đã dùng và quá hạn 60 giây (thử sau 62 giây). Server thử ở 127.0.0.1:18083 với PostgreSQL riêng.
- [x] [Đăng nhập chung trong Unity Play Mode](/D:/LumiDeploy/StageE/evidence/sso.txt). Lõi đăng nhập launcher → named pipe riêng đúng PID Unity Editor → game đổi vé → MainMenu hiện đúng tên và /auth/me xác nhận cùng người chơi. Phiên qua launcher chỉ lưu trong bộ nhớ. Dùng API nội bộ, không dùng tài khoản thật. [Mở trực tiếp](/D:/LumiDeploy/StageE/evidence/direct.txt) không qua launcher, điền form Login trong Play Mode, kiểm tra tên tại MainMenu và /auth/me đều đạt.
- [x] [Velopack 0.3.0 → 0.3.1](/D:/LumiDeploy/StageE/evidence/upgrade.log) cài bản 0.3.0 vào hồ sơ LumiWorld Login Preview riêng. Tự tải gói từ kho local 18423, xác minh chữ ký và SHA-256, cập nhật và mở lại tiến trình 0.3.1 trước khi nhận manifest 0.1.0. [Kho thử](/D:/LumiDeploy/StageE/evidence/feed.log) đã kiểm 816 đối tượng.
- [x] [9 kiểm tra cập nhật](/D:/LumiDeploy/StageE/evidence/updater-tests.log) đạt. Cắt phản hồi tải ở 50% không kích hoạt gói dở. Khi khóa tệp nupkg không ghi đè, mở khóa và thử lại khớp SHA-256. 0.3.0 bị chặn trước khi tải manifest đòi 0.3.1. Kiểm tra chữ ký giả và cache ngoại tuyến. [21 kiểm tra hồi quy](/D:/LumiDeploy/StageE/evidence/regression.log) đạt.

- [x] [Mất kết nối với launcher](/D:/LumiDeploy/StageE/evidence/missing.txt) trong Play Mode chuyển về màn Login, không tự chọn tài khoản khác. [Hai yêu cầu đổi vé đồng thời](/D:/LumiDeploy/StageE/evidence/tickets.log) chỉ có một yêu cầu thành công. Sau khi đăng xuất trên server, vé đang chờ và phiên cũ đều bị từ chối.
- [x] Khi kiểm tra đồng thời, lần đầu gặp HTTP 429 vì đăng nhập và trao đổi vé dùng chung giới hạn. Đã tách hạn mức cấp và đổi vé (20 yêu cầu/phút/IP) khỏi hạn mức mật khẩu (giữ nguyên). [Chạy lại đồng thời](/D:/LumiDeploy/StageE/evidence/server-http.log) không còn 429.
- [x] Xác nhận cửa sổ WPF 0.3.1 có nút Đăng nhập, nhận đúng game 0.1.0 và hiện trạng thái Chơi. Thử đăng nhập bằng mã dùng chung với launcher và kiểm tra nhãn tài khoản trong Play Mode tự động. Chưa thử gõ tài khoản thật vào WPF.
- [ ] **Khi có bản game Windows hỗ trợ nhận vé**, chạy server demo với mã API mới ở `D:\Lumi\src\Lumi.Api`, đóng gói game với `-SupportsLauncherLogin`, kiểm tra từ nút Chơi qua Vercel. Cần kiểm tra thêm trên máy Windows sạch. Không phát hành R2 ở mốc này.

Mở [Start-StageE.cmd](/D:/LumiDeploy/StageE/Start-StageE.cmd) để chạy kho tải thử 18423 và launcher 0.3.1. Bản game có sẵn 0.1.0 vẫn dùng màn đăng nhập trong game. Đã tắt API và PostgreSQL thử riêng sau khi kiểm tra. Server demo hiện hành không bị khởi động lại. [Hướng dẫn thử lại](../Tools/LumiLauncher/README.md).

## Ưu tiên trước Admin · Quản lý phiên đăng nhập

[Quy tắc chuyển máy, phạm vi đăng xuất và kế hoạch chi tiết](Plan-Quan-ly-phien-LumiWorld.md). Dùng dữ liệu giả. Mỗi ca cần môi trường, phiên bản, kết quả thực tế và bằng chứng đã lọc thông tin nhạy cảm.

- [x] Chốt phương án D và đưa vào kế hoạch. S0–S1 đã thử riêng, chưa bật trên demo.
- [x] **S0** · Dựng DB và API thử riêng, hai player, hai admin, hai client game và hai tab. Rà đường ghi dữ liệu và khả năng tương thích bản cũ. [Kết quả 12/12](Phien-S0-S1.md) có hai tab Edge, client game mô phỏng và hai API thử. Còn xác minh tên DB thật trước triển khai.
- [x] **S1** · Quản lý phiên phía server, một quyền ghi game mỗi tài khoản, chuyển máy có xác nhận, kiểm tra trong transaction và thu hồi đúng phạm vi.
  - [x] Migration 024 trên DB thử, JWT gắn phiên, giới hạn API, thu hồi theo chủ tài khoản, đổi vé một lần giữa hai API. Hai xác nhận đồng thời cho một người thắng, khôi phục phản hồi qua status.
  - [x] Chặn ghi cũ ngay trong transaction, hai lần lưu đầu cùng revision chỉ một lần thành công, thử lại lệnh tiêu Gem chỉ trừ một lần. Kiểm tra heartbeat, hết hạn, logout, khóa/mở, hạ role. Đạt 29/29 điểm kiểm tra S1 và 166/166 bài hồi quy. [Kết quả và giới hạn thử](Phien-S0-S1.md).
- [x] **S2** · Unity và launcher dùng chung quy tắc chuyển máy, giữ save chưa gửi, xử lý mất mạng và thông báo cho máy cũ. [Kết quả Play Mode, môi trường và giới hạn](Phien-S2.md).
  - [x] 12/12 · Build launcher và Tests thành công. Vé dùng một lần, sai, quá 62 giây và thu hồi đều được kiểm tra trên cụm QA. Unity Play Mode đăng nhập trực tiếp qua form, MainMenu và /auth/me đúng tài khoản giả.
  - [x] Play Mode · Vé qua pipe thật đến Unity, Hủy giữ máy A. Xác nhận từ form đăng nhập chỉ hỏi một lần. B vào MapBuilding với revision 1, logout launcher không ngắt game. Mô phỏng B offline rồi C nhận quyền, B trở về Login với một thông báo và bản SessionReview đúng chủ, thế hệ 2, revision 1.
  - [x] Play Mode · Xác nhận trực tiếp từ vé launcher, nhận 401 khi đang online, chặn callback trả muộn, xếp lại save, mua bán, đổi thẻ và tiêu Gem từ phiên cũ. Bộ lọc gửi lại chợ/đổi thẻ từ chối sai chủ hoặc thế hệ. Hộp thoại TMP vừa vùng chữ, focus mặc định nút Hủy.
  - [x] Đóng/mở lại hai tiến trình Editor · Tạo đảo, giữ bản chờ ở thế hệ 1, client khác chuyển quyền rồi ghi revision 2. Mở lại chặn token cũ. Đăng nhập lại tải đúng revision 2, giữ nguyên nội dung cũ trong bản đối chiếu, không gửi lên DB. Logout-current được xác nhận.
  - [x] Play Mode · C nhận quyền khi B còn mở hộp thoại. B xác nhận yêu cầu cũ, bị từ chối và quay về Login, C tiếp tục heartbeat thành công.
- [x] **S3** · Cô lập hai tab, đúng chủ đơn nạp, xem và đăng xuất thiết bị từ xa trong trang tài khoản. Giữ đường dẫn và nghiệp vụ nạp. [15/15 nhóm kiểm tra QA và các việc trước phát hành](Phien-S3.md).
  - [x] Đăng ký tài khoản C, chặn B thu hồi phiên của C (404), báo lỗi và giữ phiên khi chưa gửi được yêu cầu đăng xuất. Trên hồ sơ Edge thứ hai dùng API QA khác, phiên C bị thu hồi được phát hiện sau 15 giây.
  - [x] Tab mở từ tab cũ, Back, Refresh, đổi A → B trên trang nạp, phản hồi 200 và 401 tới muộn. Thử tạo đơn qua nút nạp với cổng giả lập, không chuyển tiền.
  - [x] Xem danh sách ở 390 px, đăng xuất tab hiện tại, thu hồi launcher và đăng xuất tất cả phiên A. Tab B vẫn dùng được.
  - [x] Thu hồi đúng tab phụ và phiên game đang chơi. Hủy hoặc nhập sai mật khẩu vẫn giữ game hoạt động. Khi xác nhận đúng, game nhận 401, launcher và tab B tiếp tục đăng nhập.
  - [x] Mô phỏng chuyển máy game, IPN ký bằng khóa QA gửi hai lần và quay lại từ trang nạp. Chỉ chủ đơn thấy kết quả, chỉ cộng 55 Gem một lần.
  - [x] Hai tài khoản QA đăng nhập đồng thời trên hai tab cùng Edge, thấy đúng số dư 55 và 0 Gem cùng lịch sử riêng. Kiểm tra cookie HttpOnly, Secure, giới hạn host và mã tham chiếu theo tab.
  - [x] Biên dịch API Release và chạy lại 166/166 kiểm thử tương thích khi tắt Sessions trên DB QA riêng.
- [x] **S4** · Hai admin dùng đồng thời trên công cụ nội bộ hiện tại, xem và thu hồi phiên player có lý do, kiểm tra xung đột và nhật ký. [14/14 nhóm kiểm tra QA và hướng dẫn](Phien-S4.md).
  - [x] Hai lệnh hạ quyền lẫn nhau cùng vào giao dịch. Chỉ một lệnh thành công, phiên mất quyền nhận 401 và còn đúng một admin hoạt động. Kiểm tra 38 bản ghi thao tác và từ chối, không thấy mật khẩu hay JWT admin thử.
  - [x] Đã thử xung đột cùng player khi khóa, đổi role, ẩn xếp hạng, thu hồi và cùng khóa cấu hình. Lệnh cũ nhận 409, giao diện tải lại. Hai player khác nhau nhận 200/200.
  - [x] Đã thử hủy, sai mật khẩu, thiếu lý do, chọn một phiên và toàn bộ phiên player. Hai tab cùng thu hồi game nhận 200/409, danh sách tải lại. Thiết bị mới buộc xác nhận lại. Admin A đăng xuất, game A và admin B vẫn hoạt động.
  - [x] Hai admin độc lập trên hai tab cùng Edge, tải lại và mở bản sao. Từ chối phiên player, token web của admin, truy cập chéo admin và đường quản trị trên host player QA.
  - [x] API Release biên dịch thành công. Kiểm thử tương thích khi tắt Sessions đạt 166/166 trên database QA độc lập.
- [x] **S5** · 13/12/2026 · Đạt 14/14 ca tích hợp QA, gồm thử quay lui API player và trở lại bản hiện tại. [Biên bản, ảnh và phạm vi mô phỏng](Phien-S5.md) · [Log đã lọc](Phien-S5/Ket-qua.txt).

### Ca nghiệm thu phiên

- [x] **SES-01** · Hai tài khoản chơi đồng thời, cùng IP. Không đẩy nhau, không lẫn save hoặc ví.
  - Hai tài khoản QA cùng IP, hai save và ví tách biệt. Sau khi A tiêu 7 Gem, A còn 993 Gem ở revision 2, D vẫn 37 Gem và revision 1.
- [x] **SES-02** · A đang chơi, B đăng nhập rồi hủy hoặc để xác nhận hết hạn. A tiếp tục, B chưa được ghi.
  - Play Mode · Hủy trong Unity đưa về Login, heartbeat A vẫn thành công. Xác nhận hết hạn bị từ chối 409 trên API, phiên chờ ghi bị chặn 403.
- [x] **SES-03** · B xác nhận, A còn online. Chỉ B ghi được. A báo đúng lý do rồi về đăng nhập.
  - Play Mode · Xác nhận thế hệ 2, máy cũ nhận GAME_SESSION_REPLACED. Khi C chuyển lúc Unity online, Unity quay về Login, báo đúng một lần và không gửi lại save. C giữ revision 1.
- [x] **SES-04** · A offline có save chờ, B chuyển máy, A kết nối lại. Không ghi đè, còn bản local để đối chiếu.
  - Unity offline giữ save chờ. Sau khi mở Editor lại và xác nhận thế hệ 3, client đọc revision 2 của máy B. Đã tìm thấy nội dung offline trong SessionReview và kiểm tra server không chứa dấu offline.
- [x] **SES-05** · B và C đồng thời xác nhận thay A, mất phản hồi hoặc gửi lặp. Một phiên thắng, xác nhận cũ không thay thế người thắng, không cộng/trừ lặp.
  - Hai API tranh xác nhận nhận 200/409. Bỏ qua phản hồi thành công, lấy lại phiên qua status. Gửi lại mã cũ bị từ chối, không đổi revision.
- [x] **SES-06** · A đang lưu, mua bán hoặc tiêu Gem đúng lúc B chuyển. Hoặc hoàn tất trước chuyển, hoặc bị từ chối. B thấy đúng revision, số dư và sổ cái.
  - Giao dịch lưu và tiêu Gem hoàn tất trước chuyển hoặc bị chặn 401 sau chuyển. Chủ mới đọc revision 2. Gửi lại cùng khóa chỉ có một dòng sổ cái. Chợ giao đúng 10 gỗ và trả 47 xu một lần. Lệnh mua sau khi mất phiên bị từ chối, lô vẫn còn bán.
- [x] **SES-07** · Đăng nhập trực tiếp, qua launcher, vé dùng lại, mất pipe, mở launcher khi A chơi. Cùng quy tắc chuyển máy, vé không dùng lại được, mở launcher không đá game.
  - Play Mode · Đăng nhập trực tiếp và qua pipe thật từ launcher đều hỏi xác nhận. Vé tranh đổi chỉ dùng được một lần, vé 62 giây bị từ chối. Mất pipe trả về Login, máy A vẫn heartbeat thành công.
- [x] **SES-08** · Hai tab cùng trình duyệt, hai tài khoản, nhân bản, đổi tab và đăng xuất một tab. Không lẫn hồ sơ, quyền, số dư, lịch sử hoặc phiên còn lại.
  - QA S5 · Edge chung hồ sơ, hai tab giữ đúng ví, lịch sử và quyền. Bản sao qua window.open phải đăng nhập lại. Back, Refresh, đổi tài khoản và phản hồi trễ đều đạt.
- [x] **SES-09** · Nạp sandbox khi game đang chạy, đổi tài khoản trong tab khác, callback lặp. Gem về đúng chủ đơn một lần, không mất phiên game.
  - QA S5 · Sandbox cục bộ, khóa ký giả. Trong lúc game A hoạt động, tab B đổi B → A → B. IPN gửi hai lần trả 00/02, chủ đơn nhận 55 Gem đúng một lần, B vẫn 0, heartbeat A còn hiệu lực. Chưa gọi VNPay bên ngoài.
- [x] **SES-10** · Xem thiết bị, thu hồi từ xa, đăng xuất tất cả, khóa rồi mở khóa. Chỉ đúng phạm vi bị thu hồi, không hồi sinh phiên hoặc vé.
  - Giao diện Edge và API · Thu hồi web, game, launcher, logout-all, khóa rồi mở khóa. Phiên khác đúng phạm vi vẫn hoạt động. Phiên cũ và vé launcher bị thu hồi không hoạt động lại.
- [x] **SES-11** · Admin vừa chơi vừa quản trị, hai admin vào cùng lúc. Tách quyền và phiên, admin A thoát không ảnh hưởng B hay game.
  - QA S5 · Hai admin trên hai tab Edge độc lập. Đăng xuất A vẫn giữ phiên B và heartbeat game của A.
- [x] **SES-12** · Hai admin sửa cùng dữ liệu, thu hồi lặp và hạ quyền lẫn nhau. Không ghi đè, không mất admin cuối, lịch sử truy được từng thao tác.
  - QA S5 · Cùng sửa nhận 200/409, hai đối tượng riêng nhận 200/200. Hai giao dịch hạ quyền nhau nhận 200/401, còn đúng một admin. Đối chiếu 38 bản ghi.
- [x] **SES-13** · API restart, lỗi 503, pause, ngủ máy, đăng nhập lại. Không tạo hai quyền chơi, không nhầm mất mạng với bị thu hồi, không mất bản local.
  - Mô phỏng pause và đánh thức qua callback Unity, nhận HTTP 503 thật từ dịch vụ QA, khởi động lại API 18084. Giữ phiên thế hệ 1 và file chờ, đăng nhập lại thành công. Chưa cho máy Windows ngủ thật.
- [x] **SES-14** · Client hoặc JWT cũ, rollback và nhiều tiến trình API. Đường cũ không được ghi bỏ qua kiểm tra phiên. Có đường phục hồi an toàn.
  - DB QA riêng từ 023 → 024. JWT trước chuyển đổi nhận 401 UNAUTHORIZED, đăng nhập kiểu cũ không ghi được (403) trên hai API. Quay lui API player về bản S1 có kiểm tra phiên giữ nguyên chủ, thế hệ, revision và nội dung. Chủ hợp lệ ghi revision 3, trở lại bản hiện tại vẫn đọc được.

- [x] **Đủ điều kiện kỹ thuật để bắt đầu A0** · Đã kiểm tra với Unity Play Mode, client độc lập, hai tab Edge và hai admin QA. [Phạm vi mô phỏng](Phien-S5.md).
- [ ] **Trước phát hành** · Thử lại trên hai máy Windows thật sau khi có bản game phù hợp. Tách khỏi điều kiện chuyển sang A0, chưa build game hay đưa lên R2.

## Quản trị · Tiến độ theo giai đoạn

[Kế hoạch chi tiết, ma trận quyền, bố cục dashboard, tên miền và 12 ca nghiệm thu](Plan-Admin-LumiWorld.md). Chỉ đánh dấu hoàn thành một mốc khi có bằng chứng. Các mốc dưới đây thuộc kế hoạch admin, tách khỏi mốc A–E của website và launcher.

- [x] Đã rà soát hiện trạng và lập kế hoạch chỉ dùng hai role `player` và `admin`. Chưa thay đổi quyền, dữ liệu hay cấu hình online.
- [x] **A0** · Khôi phục riêng DB thử S5. Hai admin QA, 32 tài khoản, 11 save, đủ 5 trạng thái đơn. [Đối chiếu](Admin-A01/A0.txt) · [Ảnh và phạm vi](Plan-Admin-LumiWorld.md).
- [x] **A1 trên QA** · Đăng nhập chung, nút riêng cho admin, chuyển cùng tab, OTP, quyền và thu hồi phiên. Không tự khóa do không thao tác. [65 lượt kiểm tra, ảnh và hướng dẫn](Admin-A01/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Chưa mở quản trị trên Vercel.
- [x] **A2 trên QA** · Dashboard tiếng Việt, lọc số liệu, xem chi tiết tài khoản và kiểm tra phiên. Đạt 55 lượt kiểm tra trên Edge, gồm 1440, 1280, 768 và 390 px. [Ảnh, hiệu năng và phạm vi thử](Admin-A2/README.md) · [Mở demo](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd).
- [x] **A2.1 · Đã đưa lên [website thật](https://lumiworld-tanh.vercel.app/topup/) tại A7** · Việt hóa trang nạp Gem và trang kết quả, đồng bộ với website. Giữ nguyên điều hướng, đăng nhập và nghiệp vụ. Đạt 14/14 kiểm thử thanh toán, 15 trường hợp bố cục ở 390, 768 và 1440 px. [Đối chiếu trước và sau](Admin-A21/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-TopupQA.cmd).
- [x] **A3 trên QA** · Tài khoản, phiên, khóa theo thời hạn, hồ sơ vi phạm, xếp hạng, hai vai trò và nhật ký. Đạt 168 kiểm thử .NET, 74 lượt kiểm tra A3 trên Edge và 55 lượt hồi quy dashboard. [Kết quả và ảnh](Admin-A3/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Chưa triển khai thật.
- [x] **A4 trên QA** · Tra đơn, đối soát ví Gem, bằng chứng VNPay, lô hàng và đổi thẻ chỉ đọc. Đạt 173/173 kiểm thử .NET, 45 lượt kiểm tra A4 và 57 lượt hồi quy trên Edge. [Kết quả và 21 ảnh](Admin-A4/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Chưa triển khai thật. Điều chỉnh Gem vẫn tắt, cần duyệt riêng.
- [x] **A5 trên QA** · 6/6 mục. Cấu hình theo nhóm, lịch sử và khôi phục, bản phát hành chỉ đọc, thông báo nháp và trạng thái API. Đạt 178/178 kiểm thử .NET, 36 lượt kiểm tra A5 và 57 lượt hồi quy trên Edge. [Kết quả và 9 ảnh](Admin-A5/README.md) · [Mở thử](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Chưa triển khai thật hoặc gửi thông báo.
- [x] **A6 · Tách ba project.** [Biên bản giai đoạn DEMO](Admin-A6/README.md) · [API](Admin-A6/API.md). Trạng thái hiện tại theo A6.5.
- [x] **A6.5 · Admin từ xa đã lên Production.** DB 028, đăng nhập chung, kênh mã hóa tự nối lại, 178 kiểm thử backend, 13 kiểm tra trình duyệt QA, 43 kiểm tra host thật. [Kết quả và cách vào quản trị](Admin-A65/README.md). Điều chỉnh Gem vẫn tắt.
- [ ] **Chủ tài khoản xác nhận giao diện và đăng xuất cá nhân.** [Log thật](Admin-A7/live-session.txt) đã ghi hai lượt chuyển phiên thành công. Kiểm tra tên, nhãn Máy chủ thật và đăng xuất quản trị trên bản mới từ [website](https://lumiworld-tanh.vercel.app/tai-khoan/).
- [x] **A7 · Nghiệm thu kỹ thuật ADM-01 đến ADM-12** · 182/182 kiểm thử API, 11 nhóm trình duyệt, 3 luồng Unity Play Mode, 43/43 kiểm tra host và diễn tập quay lui QA. Sửa trang nạp và bộ nhớ đệm xếp hạng trên máy chủ. [Biên bản và demo 5 phút](Admin-A7/README.md) · [Cách quay lui](Admin-A7/Van-hanh.md).
- [ ] **A8 · Tạm hoãn theo quyết định ngày 13/12/2026** · Khi có tên miền, gắn `admin.`, `api.`, `www.` và kiểm tra bảo vệ origin. `download.` chờ duyệt R2.

## Kết quả chạy cục bộ trước khi nối Vercel

- [x] **Đăng ký trong Play Mode.** Scene Login, tab Register, mở Server, kiểm tọa độ hàng Server tại 640×480. Bỏ trống năm sinh hoặc chưa tích điều khoản đều có lỗi đúng. Năm 2011 hiện lời nhắc. Tạo demoqa_d9699bb thành công và chuyển MainMenu.
- [x] **Watch Ad trong Play Mode.** Tạo hai buồng đang ấp làm dữ liệu thử trong bộ nhớ, gọi nút Speed Up → Watch Ad của CreationLabUI. Edge hoàn tất sau 20,28 giây. Nhấn Claim hai lần liên tiếp, DB ghi một vé Claimed cho chamber-0. Tiến độ buồng đích 70,41%, buồng đối chứng 0,41%. Mô phỏng mất kết nối bằng cổng localhost trống, video kết thúc ở Preview finished, buồng đối chứng vẫn dưới 1%.
- [x] **Tutorial online và offline.** Nút Tutorial trong MainMenu chọn /huong-dan/ khi /health thành công và chọn StreamingAssets/Tutorial/index.html khi mất kết nối. Edge tải được cả hai trang với 3 ảnh mỗi trang và video offline readyState 4.
- [x] **Build Windows x64 và thử đăng ký với server mới.** Unity 6000.5.1f1, T.Anh, Development Build, LZ4. [Bản demo](D:/LumiDemo-20261212/LumiWorld.exe) build thành công, Unity báo 2.534.226.854 byte. Đã khởi chạy bản demo. Bản QA riêng cùng mã game có thêm trình kiểm thử tự động chạy WindowsPlayer 1366×768, đi từ MainMenu → New Game → Login → Register → MainMenu với tài khoản buildqa_ffbf4e8. Server lưu năm sinh 2000 và thời điểm đồng ý điều khoản. Đã trả 5 font SDF và một file URP về trạng thái trước khi thử.
- [x] **Khoanh vùng dữ liệu thử.** Truy vấn đọc trên DB `lumi` ngày 12/12 ghi nhận 4 tài khoản cũ và 3 vé Claimed. Lượt thử mới thêm 2 tài khoản và 1 vé Claimed. Giữ tất cả để chủ dự án duyệt. Danh sách ID ở cuối trang.
- [x] **Chuẩn bị bàn giao.** Đã rà danh sách file, migration và soạn ghi chú cho nhóm bên dưới. Chủ dự án chủ động gửi và commit/push.

## Trạng thái và đầu vào còn thiếu

| Xong | Việc | Bạn cung cấp hoặc quyết định | Tôi làm tiếp |
|---|---|---|---|
| ☑ | Liên hệ hỗ trợ | nguyenbatuananh05@gmail.com, để trống fanpage | Đã dựng trang v6 và kiểm tra mailto trên /ho-tro/. Ẩn dòng fanpage. |
| ☑ | Phân phối launcher | Vercel phục vụ bộ cài và cập nhật 0.4.1. | Edge tải khớp SHA-256. R2 chỉ dùng cho dữ liệu game khi được duyệt. |
| ☐ | Sáu video giới thiệu | Kho HTTPS và quyền tải lên, hoặc URL thư mục đã chứa đủ sáu MP4 | Đã đối chiếu đủ 6 tên video trong bản Windows. Khi có kho, cấu hình `site.media.baseUrl`, thử phát từng video từ trang chủ. Để trống thì trang dùng poster, trạng thái này đã kiểm. |
| ☑ | W-TOPUP-02 | Đã mở trang chọn phương thức VNPay (Test) từ /topup/ và từ vé của game. | Đạt ngày 12/12. Report 5 v1.3 vẫn ghi kết quả cũ. |
| Hoãn | IPN VNPay sandbox | Cần đối chiếu cấu hình IPN trên tài khoản merchant với https://lumiworld-tanh.vercel.app/payments/vnpay/ipn | Thử thông báo trực tiếp từ nhà cung cấp. Đợt này DB xác nhận qua Return. |
| ☑ | Chính sách và điều khoản | Chủ dự án duyệt nội dung hiện tại ngày 12/12 | Kiểm tra liên kết từ /dang-nhap/ đến /chinh-sach/ và /dieu-khoan/, cả hai trả HTTP 200. |
| ☐ | Dữ liệu thử và phối hợp merge | Chủ dự án duyệt từng ID trước mọi thao tác xóa. | Giữ toàn bộ tài khoản và vé. Chủ dự án báo An Khang và nhóm trước khi merge. |
| ☐ | Tên miền | Đang chờ xét duyệt, tạm dùng link Vercel. | Cấu hình named tunnel, kiểm /health sau khi khởi động lại, dựng lại website với -Version 7 -SiteUrl và cập nhật URL mặc định game. |

**Lưu ý khi thuyết trình.** Web đã nhắc quay về game và bấm **Claim Reward** sau khi vé được xác nhận. Bảng xếp hạng công khai dùng tên hiển thị, nhưng tên mặc định trùng tên đăng nhập. Dùng tài khoản có tên phù hợp để chiếu. Tài khoản cũ có thể thiếu năm sinh. Với tài khoản dưới 18 tuổi, bản hiện tại hiển thị lời nhắc khi đăng ký và nạp Gem. Giới hạn giờ chơi và bổ sung năm sinh cho tài khoản cũ là các hướng mở trong plan. Đăng xuất trên web cũng thu hồi phiên game của cùng tài khoản, nên thực hiện phần đăng xuất cuối lượt demo liên thông.

**Minh chứng gốc.** [Biên bản kiểm thử website](D:/docs/website-evidence/2026-12-11/README.md) · [Report 5 v1.3](D:/docs/report5/Report5_Test_Report_v1.3.xlsx) · [Report 6 v1.3](D:/docs/report6/Report6_Software_User_Guides_LumiWorld_v1.3.pdf).

## Dữ liệu chờ duyệt, giữ nguyên toàn bộ

| Tài khoản | ID người chơi | ID vé đã nhận |
|---|---|---|
| minor_436096 | 7f127434-2ef8-4f7e-a324-6c46b1d3d29b | — |
| web5_3926 | aa331e58-8e7a-4d3b-9b2c-b222aed79ec0 | 97e17190-a062-49c7-8341-f59d06945811 |
| web5_9397 | e3cc31da-c67f-494d-a4bb-c5fc3e0fdc85 | 5d2ff5de-3f11-48aa-af78-c3eb6e44670a |
| webtest_1211 | 31bbc7f6-9c3d-48bc-af17-a8150a924fb5 | 3372dfcc-35d3-4410-a790-f96dc515faeb |
| demoqa_d9699bb | 7d2cc8f6-cdc8-4c18-9e48-052ba98ba777 | c97836c0-2b3a-4a2a-b449-bff091755b0a |
| buildqa_ffbf4e8 | 75bc0322-ccfb-46da-acfb-5a5b2f411c13 | — |
| verqa_a1f91a05 | fca21401-63ca-498a-8dda-a01a79276c6b | deeb6b80-0118-470e-85f3-c34abf52112a |

## Phạm vi kiểm tra ngày 12/12

Unity 6000.5.1f1 chạy Play Mode tự động, gửi sự kiện nút bằng code. Bộ thử thu URL tại điểm mở trình duyệt và chuyển cho Edge headless. Đã chặn tab quảng cáo ngoài, giữ nguyên thời gian chờ và xác nhận từ server localhost:8080. Ca này kiểm luồng nhận thưởng với buồng thử. Khâu mở khóa tháp qua gameplay và việc Windows chọn trình duyệt mặc định nằm ngoài phép thử. Đã gỡ mã thử Play Mode trước khi build.

[Log Play Mode](D:/docs/website-evidence/2026-12-12/play.txt) · [Kết quả Edge](D:/docs/website-evidence/2026-12-12/browser.log) · [Ảnh hoàn tất quảng cáo](D:/docs/website-evidence/2026-12-12/watched.png)

Bản Windows có đủ 37 ảnh hướng dẫn. SHA-256 của HTML offline và 6 video khớp với nguồn. Trình chụp Unity báo lỗi khi chạy ẩn nên phần đánh giá giao diện 1366×768 còn mở. Khi chạy thử mất kết nối, log ghi lỗi kết nối dự kiến. Unity cũng cảnh báo GameAudioManager còn tồn tại lúc đóng scene và bản demo ghi cảnh báo RenderTexture lúc khởi động.

[Log build demo](D:/docs/website-evidence/2026-12-12/build.log) · [Kết quả WindowsPlayer QA](D:/docs/website-evidence/2026-12-12/standalone.txt) · [Log player QA](D:/docs/website-evidence/2026-12-12/qa-player.log)

## VNPay sandbox trên máy demo

“Kênh riêng” là cách chuyển thông tin nếu người giữ khóa và người vận hành server là hai người khác nhau. Trên máy này, D:\LumiDB\.env đã có VNPAY_TMN_CODE (mã website thử) và VNPAY_HASH_SECRET (khóa bí mật để server ký và kiểm tra phản hồi). scripts/share-server.ps1 nạp chúng vào tiến trình API. Người vận hành chỉ cần kiểm trạng thái nhà cung cấp. Giữ giá trị khóa ở máy chủ, tránh đưa vào chat, mã nguồn, launcher hoặc ảnh báo cáo.

- W-TOPUP-02 kiểm tra /topup chuyển đến trang thanh toán của sandbox.vnpayment.vn. Trạng thái available chỉ cho biết server có cấu hình.
- Khi demo luồng ghi nhận Gem, tách bước quay lại /payments/vnpay/return và bước server nhận thông báo tại /payments/vnpay/ipn. Kiểm tra tên miền callback đang dùng với cấu hình VNPay trước khi trình diễn cả luồng.

### IPN sandbox

**Tạm hoãn.** Chỉ dùng hướng dẫn này khi tiếp tục kiểm thử IPN sau demo.

1. Tìm email đăng ký sandbox của VNPay, lấy mã website `vnp_TmnCode` trùng với `VNPAY_TMN_CODE` ở máy demo. Không gửi `vnp_HashSecret`, file `.env`, mật khẩu hoặc URL chứa chữ ký giao dịch.
2. Theo [tài liệu tích hợp PAY](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html), gửi địa chỉ IPN cho VNPay. Dùng email đăng ký liên hệ [hỗ trợ kỹ thuật VNPay](https://sandbox.vnpayment.vn/apis/contact/) tại `kythuatctt@vnpay.vn`. Mẫu thư dưới đây chưa gửi.
3. Địa chỉ IPN là `https://lumiworld-tanh.vercel.app/payments/vnpay/ipn`, phương thức GET qua HTTPS. Giữ nguyên địa chỉ Return `https://lumiworld-tanh.vercel.app/payments/vnpay/return` dành cho trình duyệt. Không cần nhập lại khóa trên Vercel.
4. Sau khi nhận xác nhận, bật server, đợi READY và báo lại để thử một đơn mới. Giữ server online suốt phép thử. Kiểm log request IPN, kết quả xác thực, nguồn cập nhật đơn và số bút toán. Khi giữ trình duyệt chưa về Return, IPN thành công phải đủ để ghi nhận thanh toán. Kiểm lại số dư sau khi cho trình duyệt về Return.

**Tiêu đề** — Đăng ký IPN URL cho LumiWorld trên môi trường sandbox

> Kính gửi bộ phận kỹ thuật VNPay,
>
> Nhờ anh/chị cấu hình IPN cho Cổng thanh toán PAY trên môi trường sandbox của LumiWorld, mã website `[điền vnp_TmnCode sandbox]`.
>
> IPN URL là https://lumiworld-tanh.vercel.app/payments/vnpay/ipn
>
> Nhờ anh/chị xác nhận khi cấu hình đã có hiệu lực để em thử giao dịch. Em cảm ơn.

## Bàn giao cho nhóm

- **An Khang** — CreationLabUI.cs chuyển từ callback cục bộ sang vé của server. Nút Claim Reward xuất hiện sau khi web xác nhận đủ thời gian. Game gắn thưởng vào buồng xin vé. Kiểm tra xung đột đoạn Speed Up trước khi merge.
- **Nhóm Unity** — AuthModels.cs và AuthScreen.cs bổ sung năm sinh và đồng ý điều khoản. MainMenuController.cs ưu tiên hướng dẫn online, bản offline chỉ còn nội dung hướng dẫn. Đưa cùng index.html và bốn thay đổi xóa watch-ad.html, ads.txt cùng hai .meta từ lượt trước.
- **Nhóm server** — Nguồn ở D:\Lumi gồm API Ads, Site, Admin, Auth, Config, hạ tầng, wwwroot, tools/site và test. D:\Lumi nằm ngoài Git, cần đưa thay đổi sang đúng nhánh backend. D:\LumiDB có migrations 020_site_download, 021_player_age_terms, 022_ad_tickets, 023_site_media. Chỉ đưa các file dự án dự kiến vào Git. Giữ cấu hình riêng, bản sao lưu và dữ liệu test tại máy.

## Kế hoạch launcher và tên miền trong Claude

[Thread ngày 5–7/12](https://claude.ai/epitaxy/project/chan_01RzoXmVsDVK22Lt7UFdLeQK?thread=cmsg_01RzoXmVsDVK22Lt7UFdLeQK9ZKosRnY9kXb93UaiJHywd) đặt mục tiêu tải launcher nhỏ, cho người chơi chọn thư mục, tự cài và cập nhật game, đồng thời giữ link server ổn định sau mỗi lần bật máy. Phần cuối thread chuyển sang đối chiếu sơ đồ Report 4.

1. Đề xuất đưa bộ cài launcher và dữ liệu game lên Cloudflare R2, trang tải tĩnh trên Pages để vẫn tải khi máy nhóm tắt. Phương án dự phòng là GitHub Releases. Phương án triển khai hiện tại dùng Vercel cho web tĩnh và Lumi.Api trên PC cho tài khoản.
2. Công cụ đóng gói cắt mảnh 4 MB, nén, tạo manifest, kiểm SHA-256 từng mảnh và cả file. Tải mảnh trước, manifest tiếp theo và đổi channels/stable.json cuối cùng để có thể quay lại bản trước.
3. Lộ trình gồm kho build → launcher C# cài và chạy game → tải tiếp và sửa file → cập nhật phần thay đổi → đăng nhập chung → trang tải và tự cập nhật launcher qua Velopack. Mốc demo launcher là cài trên máy sạch rồi bấm Chơi.
4. Tự host LumiServer và PostgreSQL trên PC nhóm. Dùng Cloudflare named tunnel chạy dạng dịch vụ Windows tới localhost:8080. api.lumiworld.id.vn và download.lumiworld.id.vn là ví dụ cho API và kho tải. Khi đã có DNS, kiểm URL của game, launcher, /topup, Return, IPN và SEO. Hiện share-server.ps1 vẫn tạo quick tunnel.
5. Các quyết định còn mở gồm bucket R2, tên miền, kích thước gói sau nén, cách demo và phạm vi launcher trong báo cáo SEP490.
