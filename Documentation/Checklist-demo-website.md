# Checklist trước demo website LumiWorld

Đối chiếu ngày 12/12/2026 với ghi chú sau các bước 1–5, tin nhắn chốt của Claude sau bước 5 và minh chứng ngày 11/12. Dấu ☐ chỉ việc còn chờ thực hiện hoặc xác nhận.

**Mốc đã đạt.** Website chạy cùng Lumi.Api. Lượt kiểm ngày 11/12 đạt 166/166 test server, 29/29 ca trình duyệt và Unity biên dịch 0 lỗi. Report 5 v1.3, sheet WEB-01, ghi 31/32 đạt, 1 Pending (VNPay sandbox). Font tự host và bản hướng dẫn offline đã hoàn tất. Form lưu thông tin bản tải đã thử bằng dữ liệu mẫu rồi trả về trạng thái “Sắp ra mắt”.

## Kết quả chạy trên máy dự án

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
| ☐ | Phân phối launcher | Chốt demo dùng bản dựng sẵn hay cài qua launcher, phạm vi Windows, kho R2 và quyền phát hành. | Thực hiện lộ trình launcher bên dưới sau khi chốt. Nút tải công khai hiện chờ file cài. |
| ☐ | Sáu video giới thiệu | Kho HTTPS và quyền tải lên, hoặc URL thư mục đã chứa đủ sáu MP4 | Đã đối chiếu đủ 6 tên video trong bản Windows. Khi có kho, cấu hình `site.media.baseUrl`, thử phát từng video từ trang chủ. Để trống thì trang dùng poster, trạng thái này đã kiểm. |
| ☐ | VNPay sandbox | Máy đã có cả hai biến cấu hình merchant và API báo available=true ngày 12/12. | Cần xác nhận chuyển trang thực tế tới sandbox để đóng W-TOPUP-02. Lịch sử 25/11 xác nhận chuyển trang sandbox ở bản trước. Report 5 của web ngày 11/12 vẫn đánh dấu Pending. |
| ☑ | Chính sách và điều khoản | Chủ dự án duyệt nội dung hiện tại ngày 12/12 | Kiểm tra liên kết từ /dang-nhap/ đến /chinh-sach/ và /dieu-khoan/, cả hai trả HTTP 200. |
| ☐ | Dữ liệu thử và phối hợp merge | Chủ dự án duyệt từng ID trước mọi thao tác xóa. | Giữ toàn bộ tài khoản và vé. Chủ dự án báo An Khang và nhóm trước khi merge. |
| ☐ | Tên miền | Xác nhận tên miền và quyền quản trị DNS. | Cấu hình named tunnel, kiểm /health sau khi khởi động lại, dựng lại website với -Version 6 -SiteUrl và cập nhật URL mặc định game. |

**Lưu ý khi thuyết trình.** Web hiện thông báo tự nhận tăng tốc. Thực tế cần quay về game và bấm **Claim Reward** sau khi vé được xác nhận.  Bảng xếp hạng công khai dùng tên hiển thị, nhưng tên mặc định trùng tên đăng nhập. Dùng tài khoản có tên phù hợp để chiếu. Tài khoản cũ có thể thiếu năm sinh. Với tài khoản dưới 18 tuổi, bản hiện tại hiển thị lời nhắc khi đăng ký và nạp Gem. Giới hạn giờ chơi và bổ sung năm sinh cho tài khoản cũ là các hướng mở trong plan. Đăng xuất trên web cũng thu hồi phiên game của cùng tài khoản, nên thực hiện phần đăng xuất cuối lượt demo liên thông.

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

## Phạm vi kiểm tra ngày 12/12

Unity 6000.5.1f1 chạy Play Mode tự động, gửi sự kiện nút bằng code. Bộ thử thu URL tại điểm mở trình duyệt và chuyển cho Edge headless. Đã chặn tab quảng cáo ngoài, giữ nguyên thời gian chờ và xác nhận từ server localhost:8080. Ca này kiểm luồng nhận thưởng với buồng thử. Khâu mở khóa tháp qua gameplay và việc Windows chọn trình duyệt mặc định nằm ngoài phép thử. Đã gỡ mã thử Play Mode trước khi build.

[Log Play Mode](D:/docs/website-evidence/2026-12-12/play.txt) · [Kết quả Edge](D:/docs/website-evidence/2026-12-12/browser.log) · [Ảnh hoàn tất quảng cáo](D:/docs/website-evidence/2026-12-12/watched.png)

Bản Windows có đủ 37 ảnh hướng dẫn. SHA-256 của HTML offline và 6 video khớp với nguồn. Trình chụp Unity báo lỗi khi chạy ẩn nên phần đánh giá giao diện 1366×768 còn mở. Khi chạy thử mất kết nối, log ghi lỗi kết nối dự kiến. Unity cũng cảnh báo GameAudioManager còn tồn tại lúc đóng scene và bản demo ghi cảnh báo RenderTexture lúc khởi động.

[Log build demo](D:/docs/website-evidence/2026-12-12/build.log) · [Kết quả WindowsPlayer QA](D:/docs/website-evidence/2026-12-12/standalone.txt) · [Log player QA](D:/docs/website-evidence/2026-12-12/qa-player.log)

## VNPay sandbox trên máy demo

“Kênh riêng” là cách chuyển thông tin nếu người giữ khóa và người vận hành server là hai người khác nhau. Trên máy này, D:\LumiDB\.env đã có VNPAY_TMN_CODE (mã website thử) và VNPAY_HASH_SECRET (khóa bí mật để server ký và kiểm tra phản hồi). scripts/share-server.ps1 nạp chúng vào tiến trình API. Người vận hành chỉ cần kiểm trạng thái nhà cung cấp. Giữ giá trị khóa ở máy chủ, tránh đưa vào chat, mã nguồn, launcher hoặc ảnh báo cáo.

- W-TOPUP-02 kiểm tra /topup chuyển đến trang thanh toán của sandbox.vnpayment.vn. Trạng thái available chỉ cho biết server có cấu hình.
- Khi demo luồng ghi nhận Gem, tách bước quay lại /payments/vnpay/return và bước server nhận thông báo tại /payments/vnpay/ipn. Kiểm tra tên miền callback đang dùng với cấu hình VNPay trước khi trình diễn cả luồng.

## Bàn giao cho nhóm

- **An Khang** — CreationLabUI.cs chuyển từ callback cục bộ sang vé của server. Nút Claim Reward xuất hiện sau khi web xác nhận đủ thời gian. Game gắn thưởng vào buồng xin vé. Kiểm tra xung đột đoạn Speed Up trước khi merge.
- **Nhóm Unity** — AuthModels.cs và AuthScreen.cs bổ sung năm sinh và đồng ý điều khoản. MainMenuController.cs ưu tiên hướng dẫn online, bản offline chỉ còn nội dung hướng dẫn. Đưa cùng index.html và bốn thay đổi xóa watch-ad.html, ads.txt cùng hai .meta từ lượt trước.
- **Nhóm server** — Nguồn ở D:\Lumi gồm API Ads, Site, Admin, Auth, Config, hạ tầng, wwwroot, tools/site và test. D:\Lumi nằm ngoài Git, cần đưa thay đổi sang đúng nhánh backend. D:\LumiDB có migrations 020_site_download, 021_player_age_terms, 022_ad_tickets, 023_site_media. Chỉ đưa các file dự án dự kiến vào Git. Giữ cấu hình riêng, bản sao lưu và dữ liệu test tại máy.

## Kế hoạch launcher và tên miền trong Claude

[Thread ngày 5–7/12](https://claude.ai/epitaxy/project/chan_01RzoXmVsDVK22Lt7UFdLeQK?thread=cmsg_01RzoXmVsDVK22Lt7UFdLeQK9ZKosRnY9kXb93UaiJHywd) đặt mục tiêu tải launcher nhỏ, cho người chơi chọn thư mục, tự cài và cập nhật game, đồng thời giữ link server ổn định sau mỗi lần bật máy. Phần cuối thread chuyển sang đối chiếu sơ đồ Report 4.

1. Đề xuất đưa bộ cài launcher và dữ liệu game lên Cloudflare R2, trang tải tĩnh trên Pages để vẫn tải khi máy nhóm tắt. Phương án dự phòng là GitHub Releases. Website tài khoản hiện chạy cùng Lumi.Api.
2. Công cụ đóng gói cắt mảnh 4 MB, nén, tạo manifest, kiểm SHA-256 từng mảnh và cả file. Tải mảnh trước, manifest tiếp theo và đổi channels/stable.json cuối cùng để có thể quay lại bản trước.
3. Lộ trình gồm kho build → launcher C# cài và chạy game → tải tiếp và sửa file → cập nhật phần thay đổi → đăng nhập chung → trang tải và tự cập nhật launcher qua Velopack. Mốc demo launcher là cài trên máy sạch rồi bấm Chơi.
4. Tự host LumiServer và PostgreSQL trên PC nhóm. Dùng Cloudflare named tunnel chạy dạng dịch vụ Windows tới localhost:8080. api.lumiworld.id.vn và download.lumiworld.id.vn là ví dụ cho API và kho tải. Khi đã có DNS, kiểm URL của game, launcher, /topup, Return, IPN và SEO. Hiện share-server.ps1 vẫn tạo quick tunnel.
5. Các quyết định còn mở gồm nền tảng đích, tài khoản R2, tên miền, kích thước gói sau nén, cách demo và phạm vi launcher trong báo cáo SEP490.
