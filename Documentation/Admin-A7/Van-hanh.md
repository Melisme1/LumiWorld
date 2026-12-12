# Vận hành và quay lui

## Lệnh và bằng chứng

- Bật và tắt bằng [Start-LumiWorld.cmd](D:/LumiDeploy/Start-LumiWorld.cmd) và [Stop-LumiWorld.cmd](D:/LumiDeploy/Stop-LumiWorld.cmd). Đợi Web OK, API READY và Admin READY. Sau khi thay kênh, dùng **Vào trang quản trị** trên website để cấp phiên mới. Nếu tab cũ đã mất phiên, tải lại trước khi thử lại.
- Xem log bằng `Get-Content D:\LumiDeploy\AdminRemote\status.log -Tail 20 -Wait`. Đây là log UTC, còn log .NET và trình giám sát dùng giờ máy. Không sao chép khóa môi trường, nội dung cookie, mã đăng nhập hay file dump vào tài liệu bàn giao.
- [Lệnh chạy trình duyệt](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tools/vercel/acceptance/Run-Browser.ps1) dùng thư mục QA đã chuẩn bị tại `D:\LumiDeploy\AdminQA\A7`, PostgreSQL riêng cổng 55484, Edge và .NET SDK đã cài. Hai cổng 18130 và 18131 phục vụ web và admin, 18132 và 18133 dành riêng cho API quản trị và relay. Chỉ chạy khi bốn cổng QA trống.
- Mở PowerShell trên máy này, chạy lệnh dưới để xem lại kịch bản demo tự động. Đổi `demo` thành `all` để chạy 11 nhóm. Trình duyệt chạy ẩn, ghi ảnh và log theo thư mục `repeat-...`. Tất cả thao tác ghi của kịch bản nhằm vào DB thử. Nhóm public đọc trang thật và file hướng dẫn offline. Nhóm settings đọc metadata công khai của launcher. Khi cần diễn tập, mở ảnh theo thứ tự trong [kịch bản](README.md).

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "C:\Users\nguye\.codex\worktrees\admin-a01\LumiWorld\api\tools\vercel\acceptance\Run-Browser.ps1" -Case demo
```

**Giới hạn của bộ thử.** Ảnh và mật khẩu fixture chỉ dùng trong môi trường QA. Không chạy trực tiếp bộ .NET vào DB đang dùng. LumiApiFactory khởi tạo lại schema. Lần nghiệm thu cấp một database mới từ template0, kiểm tra thư mục dữ liệu StageS1/pg, cổng 55484 và tên riêng trước khi chạy. Hồ sơ QA hiện có dùng các tài khoản thử cùng hai admin. Cổng nạp trên QA trỏ đến máy cục bộ, bộ thử không gửi yêu cầu thanh toán thật.

## Khi phát hiện sai quyền, lộ dữ liệu, mất admin cuối hoặc sai số dư

1. Dừng thao tác ghi và giữ lại mã yêu cầu, thời gian, trạng thái trước và sau. Không gửi lại thao tác khi chưa rõ kết quả. Tạo file trống `D:\LumiDeploy\AdminRemote\disabled` để supervisor đóng kênh riêng. Kiểm tra trạng thái OFFLINE và không còn listener 18081, 18082. Nếu không thể xác nhận cổng đã đóng, dùng Stop-LumiWorld.cmd. Giữ Vercel Authentication bật.
2. Từ website, vào quản lý thiết bị và đăng xuất phiên nguồn bị ảnh hưởng. Đăng xuất toàn bộ phiên của chính tài khoản nếu không thể nhận diện thiết bị. Máy chủ liên kết và thu hồi phiên quản trị phụ thuộc. Nếu có dấu hiệu lộ khóa, giữ kênh đóng và thay khóa liên quan qua kho bí mật trước khi bật lại. Không tạo admin thứ hai để bỏ qua kiểm tra. Không tự sửa số dư hoặc xóa log.
3. Lưu log gốc tại máy, tạo bản sao DB trước khi khắc phục. Đối chiếu nhật ký quản trị, trạng thái quyền và bút toán. Lưu riêng bản đã lọc để chia sẻ. Khôi phục dump vào database khác khi cần đối chiếu, giữ nguyên DB đang chạy.
4. Tái hiện ca lỗi trên bản sao, sửa và chạy lại nhóm liên quan cùng hồi quy. Khi đã đạt, đổi tên file disabled và bật lại dịch vụ. Xác minh đủ ba trạng thái, đăng nhập từ web, quyền player và nhật ký. Nếu lỗi trở lại, đóng kênh và giữ nguyên bằng chứng.

## Điểm quay lui

- Trước A7, website dùng `dpl_7FzocsoBjEfEjH86iJvXka2hDX2R`. Vào Deployments của lumiworld-tanh, đối chiếu ID và chọn Promote to Production nếu phải lùi riêng website. Bản đó dùng trang nạp tiếng Anh. Khi đồng bộ nguồn cục bộ, dùng bản sao [topup trước A7](D:/LumiDeploy/AdminQA/A7/before/topup) cho đúng phiên bản. Các tệp launcher không đổi.
- Script trước A7 và bản sao quy tắc nằm tại [before](D:/LumiDeploy/AdminQA/A7/before). Khi phải lùi cấu hình, dừng bằng Stop-LumiWorld trước, đối chiếu và phục hồi đúng `share-vercel.ps1` rồi khởi động lại. Bản đó có giới hạn cache bảng xếp hạng 60 giây. Không tái dùng URL tunnel tạm, biến môi trường cũ hoặc deployment admin cũ chứa đích hết hạn. Triển khai lại nguồn ổn định bằng supervisor để tạo khóa mới.
- A7 không thay schema. Điểm quay lui trước A6.5 và bản sao DB nằm trong [biên bản A6.5](../Admin-A65/README.md). Không phục hồi đè DB để quay lui giao diện. Nếu cần quay về giao diện DEMO của A6, giữ cổng ghi đóng khi chuyển.
- Diễn tập A7 đã đổi bản nạp và cấu hình cache trên QA theo thứ tự mới → cũ → mới, kiểm tra health và cổng admin Sandbox ở mỗi lượt. Lần đầu chạy gộp gặp lỗi chờ tiến trình PowerShell. Chạy lại tách từng lượt đã đạt [3/3](rollback.txt). Trên Production chỉ thực hiện nâng bản và dừng/bật có kiểm soát. Chưa thực hiện hạ deployment đang phục vụ người dùng hoặc khôi phục DB thật.
