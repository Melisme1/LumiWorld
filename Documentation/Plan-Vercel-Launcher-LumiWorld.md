# LumiWorld — Kế hoạch Vercel, server tại nhà và launcher Windows

**Quyết định 13/12/2026** · Vercel giữ website, bộ cài và cập nhật launcher. Bucket R2 `lumiworldbuild` chỉ nhận dữ liệu, manifest và kênh game. Dùng [Publish-Game.cmd](../Publish-Game.cmd) theo [hướng dẫn hiện hành](Phat-hanh-Launcher-va-R2.md). Quyết định này thay thế phần phân phối gộp và upload thủ công trong kế hoạch cũ bên dưới. Chưa phát hành game.

**Cập nhật 12/12/2026** · Mốc A đã triển khai tại [lumiworld-tanh.vercel.app](https://lumiworld-tanh.vercel.app). Trang web nằm trên Vercel. Các chức năng cần API sử dụng máy của Tuấn Anh qua Cloudflare Quick Tunnel. Chủ dự án đã đăng ký Vercel, Cloudflare và R2. Đã đóng gói nội bộ bản Development có sẵn và thử launcher trên máy dự án. Chưa build Unity mới hoặc đưa file lên R2. Chủ dự án tạm hoãn IPN.

**Ưu tiên tiếp theo** · [Quản lý phiên đăng nhập S0–S5](Plan-Quan-ly-phien-LumiWorld.md) sau mốc E và trước Admin. Hoàn tất 14 ca SES trước khi chuyển sang A0. Không tự kích hoạt giới hạn trên bản demo cũ khi client chưa hỗ trợ chuyển máy.

**Sau khi đạt S5** · [Quản trị LumiWorld, dashboard, phân quyền và checklist A0–A8](Plan-Admin-LumiWorld.md). Hai role `player` và `admin` dùng chung `/dang-nhap/`. Admin chủ động bấm **Vào trang quản trị** sau khi đăng nhập. Các địa chỉ admin/API mới ở dưới đang trong kế hoạch, chưa triển khai.

## 1. Vận hành bản demo

1. Mở `D:\LumiDeploy\Start-LumiWorld.cmd` bằng tài khoản Windows đã đăng nhập Vercel CLI. Máy cần có mạng và PostgreSQL đang chạy. Giữ cửa sổ mở và chờ dòng **READY**. Nếu đã chạy thì không cần mở lần nữa.
2. Chia sẻ [link cố định](https://lumiworld-tanh.vercel.app). Kiểm tra [tình trạng API](https://lumiworld-tanh.vercel.app/health). Khi kết nối đúng, `status` là `ok` và `instance` khớp mã phiên cuối trong `D:\LumiDeploy\server-status.log`.
3. Khi kết thúc, mở `D:\LumiDeploy\Stop-LumiWorld.cmd` và chờ **Stopped** trước khi tắt máy hoặc khởi động lại. Web tĩnh vẫn mở được. Dừng đột ngột có thể để lại đích cũ cho tới lần bật tiếp theo.
4. Nếu CLI hết phiên, chạy `vercel.cmd login` bằng đúng tài khoản rồi thử lại. Nếu báo có thay đổi tuyến chờ duyệt, kiểm tra bản nháp trên project [lumiworld-tanh](https://vercel.com/lunacys-projects/lumiworld-tanh) trước khi chạy lại. Script chủ động dừng để tránh xuất bản thay đổi của người khác.

Chế độ này chạy API tại `127.0.0.1:18080` và dùng cùng DB `lumi`. Chế độ cũ dùng cổng 8080 với tunnel riêng. Lệnh dừng chỉ quản lý phiên Vercel. Giữ riêng `.env`, `.vercel`, khóa và log. Không gửi link tunnel tạm cho người chơi.

### Khi sửa nội dung web

Chỉ cần triển khai lại sau khi sửa web. Dùng PowerShell ở tài khoản đã liên kết project.

```powershell
Set-Location D:\LumiDeploy\portal
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File D:\Lumi\tools\site\prepare-vercel.ps1
if ($LASTEXITCODE -ne 0) { throw "Không dựng được web" }
vercel.cmd deploy --prod --scope lunacys-projects
```

Trước mốc C, xác nhận bucket và URL đọc R2, phiên bản Windows x64, ghi chú phát hành và máy thử cài. Khóa ghi chỉ lưu trên máy phát hành.

## 2. Website độc lập với máy chủ game

```mermaid
flowchart LR
    User[Người chơi] --> Web[Vercel cá nhân]
    Web --> Static[Trang giới thiệu, hướng dẫn, tải launcher]
    Web -->|Đường dẫn động| Tunnel[Quick Tunnel hiện tại]
    Unity[Game Unity] -->|HTTPS cố định| Web
    Tunnel --> API[Lumi.Api localhost:18080]
    API --> DB[(PostgreSQL trên PC)]
    Static -->|Tải bộ cài| Storage[Cloudflare R2]
    Launcher[Launcher Windows] -->|Manifest, mảnh game| Storage
    Launcher -->|Kiểm tra kết nối| Web
```

- [x] Dùng nguồn hiện có ở `D:\Lumi\tools\site` và `src\Lumi.Api\wwwroot`. Tạo thư mục deploy chỉ chứa các trang công khai, trang tài khoản, trang quảng cáo, giao diện topup và asset cần thiết. Giữ mã nguồn server, thư mục Unity, backup, cấu hình riêng và giao diện admin ngoài gói deploy.
- [x] Dựng lại trang với `build-site-pages.ps1`, truyền `-Root` tới thư mục deploy, `-SiteUrl` là URL Production. Đồng bộ phiên bản CSS/JS và các dòng import. Chuyển header bảo mật của `SitePages.cs` sang cấu hình Vercel, giới hạn nguồn cùng tên miền. Bổ sung nguồn video và metadata khi có kho. Kiểm tra trang 404 và các URL có dấu gạch cuối.
- [x] Chuyển cả nút trang chủ và `/tai-game/` từ ZIP sang **Tải launcher cho Windows**. Hiện hai dung lượng riêng cho bộ cài và dữ liệu game, phiên bản, cấu hình máy, ngày phát hành, thay đổi và SHA-256 của bộ cài. Thay cả hướng dẫn giải nén cũ và lệnh kiểm hash.
- [x] Trang tải đọc snapshot ký số đi cùng website. API thông tin trang chủ chỉ dùng cho video. Admin đọc phiên bản và hash từ cùng snapshot. Sau khi phát hành lên kho cần dựng và deploy lại web để đổi snapshot.
- [x] Khi API dừng, trang chủ, hướng dẫn và trang tải vẫn mở được. Đã thử thông báo ngoại tuyến tại đăng nhập, nạp Gem và xếp hạng. Mã xử lý giữ phiên khi gặp lỗi kết nối. Mốc B đã thử với phiên đăng nhập, giả lập 503 rồi phục hồi, vẫn đọc được 20 Gem.

**Nghiệm thu** — Tắt server và dùng mạng 4G mở URL Production trong trình duyệt riêng tư. Kiểm ảnh, font, hướng dẫn, trang tải và khả năng tải file trên kho sau khi phát hành.

## 3. Tự động cập nhật link khi bật server

`D:\LumiDB\scripts\share-server.ps1 -Vercel` gọi `share-vercel.ps1`. Script kiểm tra project và team đã liên kết, khóa phiên, kiểm tra cổng, biên dịch riêng API rồi chờ kiểm tra DB và sức khỏe cục bộ. Mỗi lượt lấy URL HTTPS từ tiến trình cloudflared mới, kiểm tra mã phiên và chỉ thay đích quy tắc `LumiOrigin` sau khi kiểm tra các thay đổi chờ xuất bản. Sau khi xuất bản, script kiểm tra lại mã phiên qua Vercel, API thông tin phát hành và trang tải.

| Đường dẫn | Hành vi |
|---|---|
| `/health`, các nhóm API người chơi thuộc `/api/v1` | Chuyển qua tunnel, không cache. |
| `/topup/pay`, `/payments/vnpay/return`, `/payments/vnpay/ipn` | Đã thử vé nạp và Return trên sandbox. Còn xác nhận IPN từ VNPay. |
| `/admin`, `/api/v1/admin`, `/swagger` | Quy tắc `LumiPrivate` trả 404. API demo cũng chặn truy cập trực tiếp các đường dẫn này. |
| Trang web và tài nguyên tĩnh | Vercel phục vụ từ `D:\LumiDeploy\portal\public` kể cả khi API tắt. |

Nếu tiến trình tunnel thoát, script mở tunnel mới rồi cập nhật đích. Trong thời gian chuyển, API có thể gián đoạn ngắn. Khi chủ động dừng, tuyến động chuyển về HTTP 503. Máy mất mạng hoặc mất điện đột ngột có thể trả lỗi khác hoặc timeout. CLI cần còn quyền xuất bản tuyến để chuyển sang bảo trì.

**Còn kiểm tra** · Máy khác dùng 4G, trường hợp CLI hết phiên, giới hạn truy cập theo IP qua hai proxy và IPN trực tiếp từ VNPay. Bản demo dùng quảng cáo thử và tắt Swagger.

## 4. Kết nối Unity và VNPay

- [x] Từ 13/12/2026, `ApiClient.cs` dùng cố định `https://lumiworld-tanh.vercel.app` và bỏ qua mọi URL trong PlayerPrefs. Đã bỏ Server settings trên cả hai tab. 5/5 ca Edit Mode đạt. Play Mode đã kiểm tra giao diện và kết nối API qua Vercel.
- [x] Mở Tutorial online/offline và Watch Ad từ game. Chỉnh thông báo web thành “Quay lại LumiWorld và bấm Claim Reward”. Xác nhận chỉ tăng tốc một lần cho buồng đã xin vé.
- [x] W-TOPUP-02 đạt trên Vercel. Cả Unity và web đều mở được VNPay Test. Hủy đơn web, thanh toán đơn game và tải lại Return. Chỉ một lần cộng 20 Gem, số dư trên DB và Play Mode trùng nhau.
- [x] Mở cửa sổ nạp trong Play Mode. Đơn sandbox thứ hai tự cập nhật GemWallet và UI từ 20 lên 40. Tải lại Return giữ nguyên số dư.
- [x] Vercel chuyển GET IPN tới API. Yêu cầu không có chữ ký trả mã 97. Năm ca thử VNPay trên PostgreSQL riêng đạt, gồm xử lý IPN lặp.
- **Tạm hoãn theo yêu cầu.** Xác minh VNPay trực tiếp gửi IPN tới `https://lumiworld-tanh.vercel.app/payments/vnpay/ipn`. Hai đơn Paid hiện do Return có chữ ký xác nhận. [Hướng dẫn cấu hình IPN](Checklist-demo-website.md#ipn-sandbox).
- [ ] Tuấn Anh tự thử thiết bị thứ hai qua mạng 4G.

## 5. Launcher, cài đặt và cập nhật

**Đã thử trên máy dự án.** [Cách vận hành](../Tools/LumiLauncher/README.md) · [Kết quả và số đo](Checklist-demo-website.md). Windows 10/11 x64, C# WPF, đóng gói self-contained. Velopack phụ trách cài và cập nhật launcher. Công cụ phát hành riêng quản lý dữ liệu Unity. Dùng bản Development 2,53 GB ngày 12/12 để đo thử nội bộ, tạo bản Release trước khi phát hành cho người chơi.

### 5.1. Kho phát hành

```text
launcher/                         Bộ cài và gói cập nhật launcher
channels/stable.json              Phiên bản hiện hành, đường dẫn manifest, chữ ký
manifests/<version>.json          Danh sách file, kích thước, SHA-256 và mảnh
chunks/<prefix>/<hash>.zst        Mảnh nén, dùng lại giữa các phiên bản
```

- [x] Đóng gói toàn bộ thư mục chạy Unity, gồm EXE, DLL, thư mục Data, Mono và StreamingAssets. Loại thư mục DoNotShip, biểu tượng debug không cần thiết và log. Chia file thành mảnh 4 MiB, nén và tính hash. Đo dung lượng tải thực, dung lượng cài và vùng trống tạm cần thiết.
- [x] Ký metadata phát hành, ghim khóa công khai trong launcher. Chỉ máy phát hành giữ khóa ký. Kiểm chữ ký, đường dẫn tương đối an toàn, hash từng mảnh và file sau khi ghép. Dừng khi phát hiện sai, giữ bản đã cài chạy được.
- [ ] Script `publish.ps1` tải mảnh còn thiếu, manifest và bộ cài theo phiên bản, kiểm tra tải lại, cuối cùng mới chuyển `stable.json`. Giữ bản trước để quay lui. Cho phép cache dài với mảnh theo hash và kiểm lại kênh stable mỗi lần mở launcher.
- [ ] Dùng URL `r2.dev` trong giai đoạn thử giới hạn. Khi có tên miền, gắn host tải riêng vào R2. Nếu chưa mở được R2, có thể thử GitHub Releases với các gói nhỏ phù hợp giới hạn từng file.

### 5.2. Luồng người chơi

| Màn hình | Hành vi và điều kiện đạt |
|---|---|
| Trang tải | Bấm **Tải launcher cho Windows**, nhận file cài có phiên bản, dung lượng và hash khớp. |
| Cài launcher | Chạy bộ cài trên Windows sạch, mở launcher từ shortcut. Máy chưa cài SDK vẫn dùng được. |
| Cài game | Chọn thư mục có quyền ghi, kiểm dung lượng, hiện tốc độ, số GB còn lại, tạm dừng và tiếp tục. Tải được khi API game tắt. |
| Xác minh | Kiểm các file, thử lại mảnh lỗi. Chỉ bật **Chơi** khi bản cài hợp lệ. |
| Chơi | Mở LumiWorld.exe với đúng thư mục làm việc. Bản đầu dùng đăng nhập sẵn có trong game. Nếu API tắt, hiển thị trạng thái và nút thử lại. |
| Cập nhật | So manifest, dùng lại mảnh cũ, tải phần thay đổi. Chờ game đóng, ghép vào thư mục tạm, chuyển bản sau khi xác minh. Có thể phục hồi sau khi mất điện. |
| Sửa game | Kiểm hash rồi tải lại phần hỏng hoặc thiếu. Giữ nguyên save, cài đặt và file ngoài phạm vi launcher. |
| Gỡ cài đặt | Cho chọn gỡ launcher hoặc cả game, hiển thị thư mục và dung lượng, giữ dữ liệu người chơi theo mặc định. |

### 5.3. Sau khi đã cài và chơi được

- [x] Đăng nhập chung đã thử từ lõi launcher sang Unity Play Mode qua named pipe và API thử riêng. Vé dùng một lần có hạn 60 giây. Kiểm tra đăng nhập trực tiếp và tự chuyển về Login khi mất kênh nhận vé.
- [ ] Kiểm tra đường đi đầy đủ từ nút Chơi của launcher đến bản Windows mới qua Vercel sau khi có bản game hỗ trợ nhận vé và server đã chạy mã mới.
- [x] Tự cập nhật launcher bằng Velopack trước khi tải manifest game. Đã thử gói tải bị ngắt, tệp bị khóa và launcher thấp hơn phiên bản tối thiểu.

## 6. Thứ tự triển khai và nghiệm thu

| Mốc | Đầu ra | Phép thử quyết định |
|---|---|---|
| A — Đã triển khai | Project riêng, web tĩnh, cập nhật tuyến tự động | Đạt hai lần khởi động lại (42 và 31 giây), một lần ngắt tunnel và 10 trang Edge ở cả hai trạng thái. Còn thử từ máy khác qua 4G. |
| B — Demo online | Unity, tài khoản, Tutorial, quảng cáo, VNPay sandbox | Đạt các luồng chính trên Play Mode. IPN tạm hoãn. Tuấn Anh tự kiểm tra qua 4G. Xem [checklist](Checklist-demo-website.md). |
| C — Đạt nội bộ | Launcher 0.1.1, gói thử 0.1.0, trang tải | Cài từ trang local và mở được màn hình đăng nhập. Còn R2, máy Windows sạch và đăng nhập trong game đã cài. |
| D — Đạt nội bộ | Launcher 0.2.0, tải tiếp, sửa game, bản vá và quay lui | Giả lập ngắt ở 50,10%, tải tiếp bằng tiến trình mới, thử hỏng và thiếu tệp, cập nhật 0.1.0 → 0.1.1 rồi quay lại 0.1.0. [Checklist và log](Checklist-demo-website.md). |
| E — Đạt nội bộ | Đăng nhập chung trong Play Mode và tự cập nhật launcher Windows | Velopack 0.3.0 → 0.3.1. Còn kiểm chứng trên bản game Windows mới và Vercel. [Checklist và log](Checklist-demo-website.md). |
| S0–S5 — Ưu tiên trước Admin | Phiên web, launcher, game và quản trị độc lập. Một quyền ghi game mỗi tài khoản. | Máy B xác nhận mới thay A. Thử ghi muộn, hai tab, hai admin và thu hồi đúng phạm vi theo [14 ca SES](Plan-Quan-ly-phien-LumiWorld.md). |
| A0–A8 — Sau S5 | Đăng nhập web chung, quản trị, dashboard, hạ tầng và tên miền | [Kế hoạch Admin](Plan-Admin-LumiWorld.md) và các ca ADM-01 đến ADM-12. |

Nếu cần demo sớm, dùng mốc A–B với bản game cài sẵn. Mốc C là điều kiện để giới thiệu luồng cài từ web. Ghi kích thước gói và thời gian tải thực tế sau khi chạy trên máy thứ hai.

## 7. Đăng nhập chung và tách cổng quản trị, API trên Vercel

- [x] **QA cục bộ** · Chỉ bắt đầu nhóm Admin sau S5. Kiểm tra các máy chủ cùng dùng DB đều áp dụng quy tắc phiên. Thử cả qua URL web cũ và API mới khi có. Giữ đường quản lý phiên cá nhân tách khỏi quyền buộc đăng xuất của admin. Không mở tuyến quản trị trên host player.

- [x] **QA cục bộ** · Dùng trang đăng nhập hiện tại cho cả hai role. Giữ trang người dùng đang xem sau đăng nhập. Chỉ hiện **Vào trang quản trị** khi `/api/v1/auth/me` xác nhận admin. Không tự chuyển user sang dashboard.
- [x] **QA cục bộ** · Chuyển trong cùng tab theo mốc A1. Đăng ký địa chỉ web, admin và callback chính xác theo từng môi trường. Xác minh bước hai khi cần, không yêu cầu nhập lại mật khẩu LumiWorld nếu phiên web hợp lệ. Dùng phiên admin riêng. Không cấp quyền cho JWT game hay đưa JWT vào URL. Kiểm tra cả **Về website**, **Thoát quản trị** và đổi tài khoản.
- [ ] A6–A7 · Thử lại các luồng này sau lớp bảo vệ HTTPS trên Vercel. [Kết quả và giới hạn của A0–A1](Admin-A01/README.md).
- [x] **Trang nạp trên QA** · [A2.1](Admin-A21/README.md) đã đồng bộ giao diện `/topup/`, giữ nguyên nút, cách truy cập và tất cả tuyến thanh toán, kể cả `/topup/pay`, Return và IPN. Chưa triển khai bản này lên Vercel và API thật.

| Chức năng | Project/host trong lúc chờ tên miền | Đích sau khi có DNS |
|---|---|---|
| Website người chơi | Giữ `lumiworld-tanh.vercel.app` và đường API đang dùng trong Unity, launcher, website và VNPay | `<domain>` và `www.<domain>` |
| API cho người chơi | Đề xuất `lumiworld-api-tanh.vercel.app` chuyển tiếp theo danh sách cho phép tới API trên PC qua tunnel player | `api.<domain>` |
| Quản trị | Đề xuất `lumiworld-admin-tanh.vercel.app` trong project bảo vệ riêng. Trước khi đủ điều kiện, dùng dữ liệu mẫu trên Vercel và quản trị thật tại máy. | `admin.<domain>` |
| Bản phát hành | Giữ trang tải hiện tại, chưa đưa game lên R2 | `download.<domain>` khi duyệt phát hành |

- [ ] Tạo hai project riêng sau khi kiểm tra tên còn trống. Không cấu hình `admin.lumiworld-tanh.vercel.app` hoặc `api.lumiworld-tanh.vercel.app` theo giả định có quyền DNS ở đó.
- [ ] Mở rộng Start/Stop để cập nhật đích tunnel của website và API mới theo từng project, kiểm tra mã phiên, bảo vệ diff, phục hồi riêng khi lỗi. Duy trì quy tắc từ chối admin ở cả website lẫn API player.
- [ ] Bảo vệ toàn bộ project quản trị và kênh riêng tới dịch vụ quản trị. Không công khai cổng 8080 hoặc dùng chung tunnel player. Kiểm thử quyền, MFA, 503 và quay lui theo [mốc A6–A7 trong kế hoạch admin](Plan-Admin-LumiWorld.md).

## 8. Khi tên miền được duyệt

Trỏ DNS sang Cloudflare, tạo Named Tunnel cho Lumi.Api, gắn tên miền web vào project Vercel và tên miền tải vào R2. Đổi đích rewrite sang tunnel cố định, giữ cùng nguồn cho browser, cập nhật địa chỉ công khai trong Unity, launcher, VNPay, SEO và CSP. Kiểm thử song song link cũ và link mới trước khi ngừng cơ chế cập nhật Quick Tunnel.

## Tài liệu triển khai

- [Liên kết project Vercel](https://vercel.com/docs/cli/link) · [Quy tắc cấp project](https://vercel.com/docs/routing/project-routing-rules) · [Lệnh routes](https://vercel.com/docs/cli/routes) · [Gói Hobby](https://vercel.com/docs/plans/hobby)
- [Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/) · [Named Tunnel](https://developers.cloudflare.com/tunnel/get-started/) · [Kho R2 công khai](https://developers.cloudflare.com/r2/buckets/public-buckets/)
- [Velopack cho C# và WPF](https://docs.velopack.io/getting-started/csharp) · [Checklist demo LumiWorld](Checklist-demo-website.md)
