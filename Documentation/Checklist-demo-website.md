# Checklist trước demo website LumiWorld

Đối chiếu ngày 12/12/2026 với ghi chú sau các bước 1–5, tin nhắn chốt của Claude sau bước 5 và minh chứng ngày 11/12. Dấu ☐ chỉ việc còn chờ thực hiện hoặc xác nhận.

**Mốc đã đạt.** Ở lượt kiểm cục bộ, website chạy cùng Lumi.Api. Lượt kiểm ngày 11/12 đạt 166/166 test server, 29/29 ca trình duyệt và Unity biên dịch 0 lỗi. Report 5 v1.3, sheet WEB-01, ghi 31/32 đạt, 1 Pending (VNPay sandbox). Font tự host và bản hướng dẫn offline đã hoàn tất. Form lưu thông tin bản tải đã thử bằng dữ liệu mẫu rồi trả về trạng thái “Sắp ra mắt”.

## Mốc A · Link cố định ngày 12/12/2026

- [x] [Website LumiWorld](https://lumiworld-tanh.vercel.app) chạy trên project riêng `lumiworld-tanh`. Mở `D:\LumiDeploy\Start-LumiWorld.cmd`, đợi **READY**. Khi xong, mở `D:\LumiDeploy\Stop-LumiWorld.cmd` và đợi **Stopped**. [Hướng dẫn vận hành](Plan-Vercel-Launcher-LumiWorld.md).
- [x] Sau hai lần khởi động lại, mã phiên [API công khai](https://lumiworld-tanh.vercel.app/health) khớp API localhost cổng 18080. Thời gian tới READY lần lượt 42 và 31 giây. Thử ngắt riêng tunnel, tự kết nối lại sau 45 giây. [Nhật ký trên máy](/D:/LumiDeploy/server-status.log).
- [x] Edge mở đủ 10 trang khi API chạy và khi dừng. Khi dừng, API trả 503, đăng nhập, nạp Gem và xếp hạng báo ngoại tuyến. Trang tải hiển thị “Sắp ra mắt”. API công khai trả 200 cho bảng xếp hạng, thông tin phát hành, gói Gem và nhà cung cấp thanh toán. Trang admin, API admin và Swagger trả 404 trên Vercel.
Việc thử mạng ngoài được ghi ở mốc B. Bản Windows đã dựng trước đó dùng cấu hình cũ. Chưa build game mới, chưa phát hành launcher hay tải file lên R2.

## Mốc B · Unity Play Mode qua Vercel ngày 12/12/2026

- [x] **Kết nối Unity.** Mặc định `https://lumiworld-tanh.vercel.app`. Play Mode đã thử cấu hình trống, localhost:8080 cũ, Quick Tunnel cũ, host tùy chỉnh và chọn lại tunnel bằng tay. Bản cũ tự ghi cả localhost khi đăng nhập, nên lần đầu sẽ chuyển localhost:8080 và URL Quick Tunnel gốc sang Vercel. Nếu muốn dùng lại, nhập ở ô Server. Lần sau giữ lựa chọn đó.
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
- [ ] **Tuấn Anh tự thử trên thiết bị thứ hai qua 4G.** Mở link Vercel, kiểm tra /health, đăng nhập và chọn Continue để kiểm tra đảo đã lưu. Kiểm tra giao diện và Tutorial. Nếu dùng bản Windows cũ, nhập `https://lumiworld-tanh.vercel.app` ở ô Server trước khi đăng nhập.

**Phạm vi thử.** Unity Editor 6000.5.1f1, Play Mode 640×480. Bộ thử tạm bấm nút trong scene, đưa URL từ lệnh mở trình duyệt cho Edge chạy ẩn. Tạo bảng nạp và hai buồng ấp thử trong bộ nhớ. Đã gỡ mã điều khiển Play Mode. Giữ tài khoản QA, save (revision 2 sau lượt nạp cuối), vé thưởng, 3 đơn (2 Paid, 1 Cancelled) và 2 bút toán, tổng số dư 40 Gem thử. Chờ chủ dự án duyệt trước khi xóa. Không build game hay tải lên R2 ở mốc này.

[Play Mode lượt đầu](/D:/docs/website-evidence/2026-12-12/vercel-play/play-first.txt) · [Kiểm lại Tutorial và Gem](/D:/docs/website-evidence/2026-12-12/vercel-play/retest.txt) · [Claim Reward](/D:/docs/website-evidence/2026-12-12/vercel-play/watched.png) · [VNPay Test](/D:/docs/website-evidence/2026-12-12/vercel-play/sandbox.png) · [Đã hủy](/D:/docs/website-evidence/2026-12-12/vercel-play/web-cancelled.png) · [Thanh toán thành công](/D:/docs/website-evidence/2026-12-12/vercel-play/game-paid.png)

## Mốc C · Tải và cài trên máy demo ngày 12/12/2026

- [x] **Đóng gói nội bộ.** Dùng bản Windows Development có sẵn ở `D:\LumiDemo-20261212`, giữ nguyên bản gốc. Không build Unity mới. Đã loại thư mục DoNotShip, PDB và log. 239 file, 813 mảnh Zstandard, tối đa 4 MiB mỗi mảnh.
- [x] **Trang tải.** [Vercel](https://lumiworld-tanh.vercel.app/tai-game/) hiển thị Sắp ra mắt. [Trang thử trên máy demo](http://127.0.0.1:18421/tai-game/) có file cài, dung lượng tải và sau cài riêng, SHA-256 và hướng dẫn cài. Edge kiểm tra trang chủ và trang tải tại chiều rộng 390 px, tải được file đúng hash, chặn metadata sai chữ ký. [Thử nội bộ](/D:/LumiDeploy/StageC/webcheck.txt) · [Thử Vercel](/D:/LumiDeploy/StageC/livecheck.txt).
- [x] **Bộ cài đã thử.** WPF Windows x64 self-contained, Velopack, launcher 0.1.1 và gói game thử 0.1.0. Cài lần đầu và cài bản launcher mới trên cùng máy qua Setup. Shortcut **LumiWorld Preview** trên Desktop và Start Menu. [Ảnh launcher](/D:/LumiDeploy/StageC/launcher.png).
- [x] **Cài game.** Đã tạm dừng khi ghép, tiếp tục bằng mảnh có sẵn, kiểm hash và vào trạng thái Chơi. Đã kiểm thêm khi tắt kho tải, mở lại launcher dùng metadata đã ký còn lưu trên máy. [18 kiểm tra tự động](/D:/LumiDeploy/StageC/tests.log) đạt, gồm tải lại mảnh, sai chữ ký, sai mã file, giữ bản cũ và chặn file bị sửa.
- [x] **Mở game.** Đã xác nhận đúng đường dẫn bản cài, [MainMenu](/D:/LumiDeploy/StageC/game.png) và màn hình Log In. Bản cũ dùng cấu hình trước mốc B. Nhấn **Sao chép link server** ở launcher, **Chơi → Log In → Server settings**, dán `https://lumiworld-tanh.vercel.app` trước khi đăng nhập.
- [x] **Công cụ phát hành.** Đã biên dịch và kiểm tra cục bộ 815 đối tượng cùng chữ ký kênh. Giao diện admin được sửa để đọc metadata, vẫn cho sửa thư mục video. Chưa thử admin bằng phiên quản trị. [Hướng dẫn và mã nguồn](../Tools/LumiLauncher/README.md).
- [ ] **Phát hành công khai** chờ duyệt bản Release, thông tin bucket R2, host HTTPS và phương án ký nhà phát hành Windows. Chưa upload R2. Chưa kiểm thử việc ghi và tải lại qua R2.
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
| ☐ | Phân phối launcher | Đã đăng ký R2. Chờ bản Windows được duyệt và thông tin bucket trước khi phát hành. | Đã cài thử nội bộ. Nút tải công khai chờ bản Release và kho R2. |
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
