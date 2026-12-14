# Hợp đồng API quản trị · A6

**Phạm vi ngày 13/12/2026**. Các đường dẫn admin dưới đây chạy trong QA ở hai cổng loopback 18120 và 18121. Project Admin trên Vercel là bản mẫu tĩnh, không chứa hàm chuyển tiếp hoặc API quản trị. Project API người chơi và website đều chặn nhóm admin. Giữ hai role `player` và `admin`.

## Đăng nhập chung trên QA

1. Đăng nhập tại `/dang-nhap/` trên website. `POST /api/v1/auth/web/login` tạo phiên cho tab. `GET /api/v1/auth/me` trả vai trò và đích chuyển nếu có. Chỉ hiện nút khi có quyền quản trị. Không chuyển tự động sau đăng nhập.
2. Admin chủ động chuyển cổng. `GET /api/v1/admin/entry` khai báo đích cố định. Website xác nhận qua `POST /api/v1/auth/admin-transfer`. Mã chuyển dùng một lần, có hạn 60 giây và ràng buộc với phiên web, callback, state và thử thách của tab.
3. Trên nguồn admin, `POST /api/v1/admin/exchange` kiểm tra bằng chứng. Nếu trả `{"needsProof":true}`, nhập OTP hoặc mã khôi phục tại cổng QA. Chỉ mở dashboard sau khi `GET /api/v1/admin/me` thành công. `POST /api/v1/admin/verify` xác minh lại trước hành động nhạy cảm nếu quá 5 phút. `POST /api/v1/admin/logout` thoát cổng và giữ phiên web.
4. Cookie, mã xác minh, mã chuyển, bí mật, mật khẩu, dữ liệu người dùng thật và chuỗi kết nối không thuộc tài liệu hoặc gói demo. Lớp Vercel Authentication độc lập với phiên LumiWorld.

## Truy vấn mẫu

Tiền tố cho bảng là `/api/v1/admin`. Các ngày lọc theo giờ Việt Nam, từ ngày đầu đến hết ngày cuối. Giới hạn tối đa 90 ngày cho báo cáo và khoảng lọc giao dịch. Số trang bắt đầu từ 1.

| Tuyến | Phân trang, bộ lọc và ý nghĩa |
|---|---|
| `GET /dashboard/{section}` | accounts, payments, queue, orders hoặc history. Truyền from, to. Mặc định 15 dòng, size 1–50, page tối đa 1.000.000. Nhật ký lọc theo tác nhân, đối tượng, kết quả, mã log hoặc mã yêu cầu. |
| `GET /stats/daily` | Báo cáo theo ngày. Số người hoạt động đếm duy nhất trong ngày. |
| `GET /players/` | search, role, suspended, from, to, playerId, page, pageSize mặc định 20, tối đa 50. sort nhận username, oldest, login. Mặc định mới tạo trước. |
| `GET /players/cases`, `GET /players/{id}/sessions` | Hồ sơ 20 dòng/trang. Chỉ đọc phiên của tài khoản đang xem. |
| `GET /commerce/{section}` | orders, wallets, market, trades. size 1–50, mặc định 20. page tối đa 1.000.000. Đơn lọc theo provider, environment, dateField created hoặc paid. Ví không lọc theo ngày. Chi tiết qua `/{id}`. |
| `GET /config`, `GET /config/history?key=world.maxTiles&page=1` | Lịch sử mới nhất trước, 10 dòng/trang, more cho biết còn trang sau. Chỉ liệt kê khóa được duyệt. |
| `GET /releases/status` | Đối chiếu bản tải, không cho thay đổi. Giới hạn đọc metadata 128 KiB, tối đa 6 giây mỗi yêu cầu ngoài. |
| `GET /notices?page=1`, `PUT /notices` | 10 bản nháp/trang, cập nhật mới nhất trước. Kênh web, game hoặc launcher. Không có thao tác gửi. |

Các tuyến ngoài danh sách sort dùng thứ tự server quy định. Không nhận biểu thức SQL. Số tiền thanh toán là VND nguyên, Gem và Coins là hai đơn vị trong game. Đơn `live`, `sandbox` và `unknown` tách riêng. Không cộng số liệu mẫu hoặc chưa phân loại vào doanh thu thật.

Ví dụ rút gọn cho `GET /players/?role=player&page=1&pageSize=20&sort=username` trên bộ dữ liệu trống

```json
{"items":[],"page":1,"pageSize":20,"hasMore":false,"total":0}
```

Ví dụ giả lập cho `PUT /config` sau khi đọc đúng phiên bản của khóa

```json
{"key":"world.maxTiles","value":"501","version":"1200","reason":"Thử giới hạn trong QA"}
```

Kết quả minh họa

```json
{"key":"world.maxTiles","value":"501","version":"1201","previousValue":"500","changeId":"00000000-0000-0000-0000-000000000001"}
```

Khôi phục qua `POST /config/restore`. Truyền key, changeId, version hiện tại và reason. Server tự lấy giá trị cũ từ lịch sử rồi tạo bản mới. Khóa `site.download.*` bị chặn cho cả hai thao tác.

## Xử lý lỗi và gửi lặp

- 400 cho dữ liệu không hợp lệ, 401 cho phiên thiếu hoặc hết hiệu lực, 403 cho sai quyền hoặc STEP_UP. Trường hợp STEP_UP xác minh lại trước khi tiếp tục.
- 404 nếu tuyến không thuộc host, 405 nếu sai phương thức ở backend. 409 ADMIN_CONFLICT yêu cầu tải lại, 428 VERSION_REQUIRED yêu cầu phiên bản hiện tại. 429 khi bị giới hạn. 503 khi tạm dừng tuyến động.
- Mất phản hồi sau thao tác ghi thì xem lại dữ liệu và nhật ký, không tự gửi lại. Không tạo bản nháp lần hai khi chưa biết kết quả. Mã chuyển đã dùng không được đổi lần nữa.
- Không có API cộng trừ Gem thủ công. Chưa xác nhận hai người độc lập, chưa mở luồng duyệt. Không dùng hai tài khoản QA làm bằng chứng xác nhận hai người.
