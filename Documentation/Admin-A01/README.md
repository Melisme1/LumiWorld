# LumiWorld · Nghiệm thu A0 và A1 trên máy thử

Ngày 13/12/2026. Phạm vi gồm đăng nhập chung, chuyển sang quản trị và phân quyền. Chưa đưa A1 lên website công khai. Giao diện quản trị đầy đủ và trang nạp thuộc A2 và A2.1.

## Xem thử trên máy Windows hiện tại

1. Mở [Open-AdminQA.cmd](D:/LumiDeploy/AdminQA/Open-AdminQA.cmd). Để cửa sổ lệnh mở. Edge sử dụng hồ sơ tạm, đăng nhập tài khoản giả `demoAdminA` trên trang chung và dừng ở trang tài khoản.
2. Bấm **Vào trang quản trị**. Công cụ QA điền mã thử ngay trong tab này. Bấm **Tiếp tục**. Nếu vừa dùng mã đó, chờ chu kỳ 30 giây kế tiếp và xóa nội dung cũ để công cụ điền lại.
3. Chọn **Về website** để giữ cả hai phiên. Chọn **Thoát quản trị** để chỉ còn phiên web. Đăng xuất ở website sẽ thu hồi phiên quản trị liên kết. Đóng cửa sổ Edge thử để kết thúc phiên xem trước. API QA vẫn chạy riêng trên máy.
4. Chỉ dùng tài khoản giả trên trang thử. Không dùng thông tin đăng nhập thật. Muốn thử với player, hãy đăng ký một tài khoản thử khác ở [trang đăng nhập cục bộ](http://localhost:18120/dang-nhap/).

## A0 · Hiện trạng và dữ liệu thử

- [Bản ghi đối chiếu](A0.txt). Nguồn trên ổ D có thay đổi sau commit `6005ea0e9`. Đã đối chiếu và đồng bộ nguồn cần thiết vào [worktree backend](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld). Chưa commit hoặc push. Thư mục vận hành và nhánh Git chưa tự đồng bộ.
- Cổng 8080 và 18080 thuộc cùng API thật. Cả hai và Vercel đều trả 200 cho `/health` và 404 cho `/admin/`. Trang web Vercel đang dùng nguồn phân phối `D:/LumiDeploy/portal/public`. Không chuyển hướng từ web thật tới bản thử.
- Đã sao lưu và khôi phục riêng S5 trên PostgreSQL QA cổng 55484. Bản mốc A0 có 32 tài khoản giả, 11 save và đủ Pending, Paid, Failed, Cancelled, Expired. Hai admin kiểm thử dùng cùng role, có player mới, bị khóa, bị ẩn và đã lưu game. Trạng thái sandbox dựa vào môi trường, không suy ra từ tên nhà cung cấp. API thử có khóa và log riêng, URL thanh toán giả. Không chạy tác vụ thứ hai trên DB thật.
- Ảnh trước thay đổi gồm [Overview](before-overview.png), [Players](before-players.png), [Leaderboard](before-leaderboard.png) và [Settings](before-config.png).
- Đã áp dụng migration 025 trong DB thử mới khôi phục. Bốn phiên quản trị kiểu cũ trên bản sao được thu hồi. Không chạy migration 025 trên DB thật. [Hướng dẫn chạy lại](C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tests/AdminPortal/README.md).

## A1 · Đăng nhập và phân quyền

- Website tại `http://localhost:18120`, cổng quản trị tại `http://127.0.0.1:18121/admin/`. Cả hai dùng một tiến trình Lumi.Api chỉ lắng nghe trên máy này. API tách theo host và cổng. Chế độ này từ chối chạy cùng cấu hình tunnel public.
- Đăng nhập chung, quay về đường dẫn nội bộ. Chỉ hiện nút sau khi `/api/v1/auth/me` xác nhận quyền admin. Ảnh [máy tính](account-admin.png), [di động](account-mobile.png), [xác minh](mfa.png) và [trang quản trị](overview.png).
- Chuyển trong cùng tab với mã một lần 60 giây, PKCE S256, state và callback cố định. Mã chỉ nằm trong fragment tạm trước khi được xóa khỏi thanh địa chỉ. Phiên đích gắn đúng tài khoản, phiên web nguồn và phiên bản thu hồi. Cookie quản trị riêng HttpOnly, Secure, Strict. Yêu cầu thay đổi kiểm tra Origin và mã chống CSRF.
- Giữ đúng hai role. Không tự khóa do không hoạt động theo quyết định ngày 13/12. Phiên quản trị tối đa 8 giờ và kết thúc sớm nếu phiên nguồn hết hiệu lực. Đổi quyền và cấu hình cần lần xác minh trong 5 phút gần nhất. Giới hạn OTP theo tài khoản, tách khỏi hạn mức đăng nhập. Mã khôi phục lưu dạng băm và chỉ dùng một lần.
- **65 lần kiểm tra đạt, 52 nội dung khác nhau.** [Biên bản đã lọc](A1.txt) và [kiểm tra riêng 3 loại token](Channels.txt). Đã thử hai admin trong hai tab Edge, thao tác lặp 200/409, hạ quyền đồng thời, lỗi ghi lịch sử làm hủy thay đổi, thời hạn và thu hồi. HTTP 500 duy nhất trong ca cố ý làm lỗi ghi nhật ký là kết quả mong đợi. Kiểm tra chiều rộng trang tài khoản ở 1440, 1280, 768 và 390 px. Chưa thử thiết bị di động thật.
- Đã thử riêng công cụ xem trước qua chế độ `-Check`, xác minh vào dashboard, thoát quản trị và đăng xuất web. Sau khi thử còn 0 phiên quản trị hoạt động. Chế độ tự điền OTP chỉ có trong công cụ Playwright dành cho QA.

## Trước khi mở quản trị thật

- [ ] Chốt quy trình cấp admin đầu tiên, đăng ký ứng dụng xác thực với chủ tài khoản, cấp lại sau khi xác minh danh tính và kiểm tra lưu vết. Chưa cấp mã hay thay đổi quyền của người dùng thật.
- [ ] Ở A6–A7, cấu hình host HTTPS và lớp bảo vệ riêng, thử chuyển hướng qua Vercel, sao lưu, duyệt chuyển đổi và xác nhận thu hồi trước khi chạy migration 025 thật. Bản cục bộ hiện giới hạn ở loopback. Không mở tunnel trực tiếp vào cổng QA.

