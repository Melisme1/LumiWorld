# Kiểm thử quản trị LumiWorld trên máy demo

Môi trường `D:\LumiDeploy\AdminQA` dùng PostgreSQL QA tại 127.0.0.1 cổng 55484, thư mục dữ liệu của StageS1. Cả hai địa chỉ dùng **một** tiến trình Lumi.Api trên máy này. Chế độ portal yêu cầu Sessions bật và từ chối chạy cùng Demo:Instance. Không cấu hình Quick Tunnel cho hai cổng QA. Khóa JWT và khóa TOTP của QA là hai giá trị khác nhau. Không dùng khóa, cơ sở dữ liệu hoặc tài khoản thật.

## Xem thử

Mở `D:\LumiDeploy\AdminQA\Open-AdminQA.cmd`. Đợi Edge vào trang tài khoản thử. Bấm **Vào trang quản trị**, kiểm tra mã thử được điền tự động và bấm **Tiếp tục**. Công cụ chỉ dùng tài khoản giả trong hồ sơ Edge tạm. Hãy để cửa sổ lệnh mở trong lúc dùng. Đóng Edge để kết thúc bản xem thử. Khi dùng lại mã trong cùng 30 giây, hãy chờ mã mới. Có thể chọn **Về website** để giữ phiên quản trị hoặc **Thoát quản trị** để kết thúc phiên đó.

`Preview.ps1 -Check` dùng Edge không hiện cửa sổ, vào quản trị, thoát quản trị và đăng xuất web. Chế độ tự điền chỉ có trong bộ thử Playwright. Trang web không nhận khóa TOTP.

## Chạy lại bộ kiểm tra

1. Sử dụng thư mục AdminQA của máy demo. Các tệp XML trong đó thuộc tài khoản Windows hiện tại và không đưa vào Git. Bản sao `baseline.dump` có dữ liệu giả ở migration 024. `s5-qa.dump` là bản trước khi bổ sung tình huống A0.
2. Dừng riêng tiến trình QA đang nghe cổng 18120 và 18121 trước khi đổi DB. Giữ nguyên tiến trình của server thật. Nếu muốn dựng lại mã tại worktree, chạy `dotnet publish api/src/Lumi.Api/Lumi.Api.csproj -c Release -o D:/LumiDeploy/AdminQA/api` từ thư mục backend. Đảm bảo trang trong wwwroot khớp mẫu bằng `api/tools/site/build-site-pages.ps1`.
3. Bộ thử đầy đủ thay đổi quyền và giả lập lỗi nhật ký trên **DB thử mới**. Dùng `New-TestDatabase.ps1` để tạo tên ngẫu nhiên, khôi phục baseline, áp dụng 025, đăng ký hai khóa giả và lưu tên DB vào db.txt. Không xóa DB trước. Bật API bằng `run.ps1` trong AdminQA.
4. Đặt Program.cs và Browser.csproj vào thư mục browser trong AdminQA. Chạy `dotnet build` ở đó bằng SDK 11. Dùng `Test-Admin.ps1` trong AdminQA. Bằng chứng đi vào thư mục results. Không tái sử dụng DB đã qua kiểm thử làm bản xem thử vì có ca hạ quyền và kiểm tra hạn mức OTP. Khôi phục một DB thử mới trước khi demo.
5. Khi có nhu cầu thử lại trên máy khác, tạo lại bí mật QA và dữ liệu mẫu tương ứng. Không sao chép file bí mật của máy này. Hạn chế hiện tại gồm chưa cấp phát TOTP thật và chưa thử lớp bảo vệ Vercel.

