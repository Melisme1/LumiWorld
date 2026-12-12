# A7 · Biên bản nghiệm thu LumiWorld

Ngày 13/12/2026, múi giờ Việt Nam. Phạm vi gồm 12 nhóm ADM-01 đến ADM-12. Theo quyết định A6.5, Vercel Authentication vẫn bắt buộc. LumiWorld dùng phiên web chung, xác nhận mật khẩu cho đổi quyền, lưu và phục hồi cấu hình khi lần xác minh gần nhất quá 5 phút. Không dùng OTP LumiWorld trên cổng từ xa.

**Bản đã kiểm tra.** [Website](https://lumiworld-tanh.vercel.app/) `dpl_Ea6jP29GKCuK9ruZzwWQWoZ2Kzeg`, [admin](https://lumiworld-admin-tanh.vercel.app/admin/) `dpl_42W9GbRaLdWvoP4z4kVuaKreUZLF` tại thời điểm nghiệm thu. Vercel có thể đổi ID admin ở lần bật kế tiếp. SHA-256 của Lumi.Api.dll trên QA và máy chủ cùng là `B4029E844BE7964E293F397F806C5BD93BBA75050B749F2255F0A4F32EFB52DC`. DB thật giữ ở 028. Không tạo người dùng, khóa tài khoản, sửa số dư hay phục hồi DB trên hệ thống thật trong A7.

**Môi trường và dữ liệu.** Edge, Windows, Unity 6000.5.1f1 Play Mode trong bản sao S2QA và bộ kiểm tra launcher trên nhánh T.Anh. Kiểm thử API dùng CSDL PostgreSQL mới. Trình duyệt dùng bản sao DB thử trên 127.0.0.1 cổng 55484, tài khoản demoAdminA, demoAdminB và player thử, ba đơn sandbox tổng 170.000 đồng. Chỉ các kiểm tra đọc, triển khai, kiểm tra cổng Vercel và dừng/bật dịch vụ dùng máy chủ thật. Cổng web và admin QA dùng hai origin riêng, qua cùng mã gateway và relay với cấu hình QA.

## Kết quả

[182/182 kiểm thử .NET](api.txt) · [11 nhóm Edge, launcher và vé đăng nhập](qa.txt) · [43/43 kiểm tra host](hosts.txt) · [7 kiểm tra quy tắc](routes.txt) · [Trạng thái và bảo vệ Vercel](status.txt). Thời điểm của từng nhóm thử ghi trong qa.txt. [Lần chạy lại 11/11](repeat.txt) đạt sau khi sửa bộ thử để kiểm tra URL và nội dung trang đích thay vì chờ một sự kiện điều hướng có thể đã kết thúc. Cảnh báo nullable CS8631 ở LeaderboardTests.cs vẫn còn.

| Ca | Tiêu chí | Kết quả thực tế và bằng chứng |
|---|---|---|
| ADM-01 | Đăng nhập chung, nút đúng role, không tự chuyển | Đạt trên Edge. [Player](player-phone.png) không thấy nút, [admin](admin-phone.png) có nút. Tải lại vẫn ở web. Mở thẳng cổng bằng phiên player quay về web. |
| ADM-02 | Chuyển, hủy, hết hạn, đổi tài khoản và đăng xuất | Đạt. Callback sai bị 403, mã hết hạn hoặc đã dùng trả 409. Quay lại bằng nút hủy, đổi admin trong cùng tab không lẫn tên. Đăng xuất quản trị giữ web. Thu hồi phiên nguồn chặn admin. Xem session, boundary và demo trong [log](qa.txt). |
| ADM-03 | Phân quyền và xung đột | Đạt. Cấp quyền thu hồi phiên cũ. Hạ quyền thu hồi phiên quản trị. Hai yêu cầu hạ quyền chéo chỉ có một thành công, còn một admin trong cặp. [Nhật ký](audit.png). |
| ADM-04 | Khóa có hạn, mở khóa, ẩn và hiện bảng xếp hạng | Đạt sau sửa. [Khóa tạm thời](suspend.png), đăng nhập lại sau mở khóa và [ẩn, hiện](leaderboard.png) phản ánh ở API công khai ngay sau thao tác. |
| ADM-05 | Bộ lọc, phân trang và ngày Việt Nam | Đạt. Trang 1 và 2 không trùng, tổng player khớp [tổng quan](dashboard.png). Ngày không dữ liệu có số 0. Hai đăng ký cách nhau 1 ms tại 16:59:59.999 và 17:00:00 UTC thuộc hai ngày khác nhau ở cả daily và dashboard. |
| ADM-06 | Đơn Paid, lỗi đối soát, mất kết nối | Đạt. Phân biệt [Return](payment.png), IPN, QueryDR, [thiếu bút toán](missing.png), sai số Gem. Hai admin đọc lại và thử lại sau 503, hash dữ liệu tài chính và game giữ nguyên. Không có điều chỉnh Gem thủ công. |
| ADM-07 | Xung đột cấu hình, khôi phục, chữ ký | Đạt. [Hai admin](compare.png) không ghi đè bản cũ, bắt buộc lý do, từ chối giá trị sai. [Khôi phục](history.png) tạo phiên bản mới gắn log. [Thông tin phát hành](releases.png) chỉ đọc, launcher từ chối chữ ký và hash sai. |
| ADM-08 | Quyền, CSRF, nhật ký và dữ liệu bí mật | Đạt trong phạm vi đã thử. Thiếu CSRF bị 403. Phiên game của admin không cấp quyền quản trị. Khi giả lập ghi log thất bại, DB không khóa player và token cũ vẫn dùng được. [Kiểm tra log](log-review.txt) và [mã hóa, phát lại](channel.txt). |
| ADM-09 | Bàn phím, di động, mất kết nối, hết quyền | Đạt với kích thước mô phỏng. [Dashboard](dashboard-phone.png), [lịch sử](history-mobile.png), [đơn](orders-390.png), [nạp](after-selected-390.png) không tràn ngang. Kiểm tra Enter, Space, Esc, mất mạng khóa thao tác ghi, khôi phục sau tải lại và thu hồi quyền. |
| ADM-10 | Cách ly host và chuyển phiên thật | Đạt về kỹ thuật. [Log thật đã lọc](live-session.txt) ghi hai cặp cấp mã → exchange 200, sau đó /me và dashboard 200 trên bản A6.5. Sau lần khởi động mới, xác minh [web, API, admin](hosts.txt) và [Preview, Production](status.txt). Không dùng mật khẩu cá nhân để phát lại phiên thật. |
| ADM-11 | Dừng, bật, đổi đích, lỗi project, quay lui | Đạt. [Khi dừng](maintenance.txt), web tĩnh và trang nạp trả 200, health trả 503. [Khi bật lại](status.txt), các host cùng máy chủ, admin đổi deployment. Lỗi diff, hết phiên CLI và lỗi tuyến thử bằng mock. [Diễn tập quay lui ứng dụng](rollback.txt) trên QA. |
| ADM-12 | Hồi quy client và thanh toán | Đạt ở phạm vi thử. Unity Play Mode [hủy](cancel.txt), [xác nhận](confirm.txt), [xác nhận cũ](stale.txt) với launcher thật qua pipe. Save revision 1 không bị máy cũ ghi đè. 40 kiểm tra launcher và 7 kiểm tra vé. Edge đọc 3 ảnh mỗi trang hướng dẫn online/offline, giải mã video offline. API thử quảng cáo, nạp, chữ ký VNPay, gọi lặp, IPN và Return với fixture. [Trang thật cho khách](live-guest.png) và [đối chiếu trước/sau](../Admin-A21/README.md). |

**Ngoài phạm vi tự động.** Chủ tài khoản tự xác nhận giao diện sau đăng nhập và đăng xuất cá nhân trên bản mới. Chưa thử thiết bị vật lý qua 4G, giao dịch qua hệ thống VNPay bên ngoài hay IPN thật. Không phát hành game Windows mới và không tải gì lên R2. Log được đối chiếu với mật khẩu thử cùng mẫu JWT, khóa JSON nhạy cảm và query URL, không phải chứng nhận kiểm toán bảo mật toàn diện.

## Hai lỗi đã sửa

- **Trang nạp trên Vercel còn tiếng Anh.** Bước dựng web đã bỏ sót thư mục topup của A2.1. Đã đưa đủ sáu tệp lên website và đối chiếu SHA-256 phản hồi HTTP với bản QA. Không thêm nút điều hướng mới hoặc thay đổi logic thanh toán.
- **Ẩn người chơi nhưng tên còn trong bảng xếp hạng.** Cache RAM 60 giây nằm ở API player trong khi thao tác ẩn chạy bên API admin. Đã cấu hình `Leaderboards__PublicCacheSeconds=0` cho tiến trình player chạy tách riêng. Kết quả phản ánh ngay sau khi ẩn và hiện. Đổi lại, lượt mở bảng công khai truy vấn DB thường xuyên hơn. Chưa đo tải lớn.

## Kịch bản demo 5 phút

| Mốc | Thao tác |
|---|---|
| 0:00–0:45 | Mở website QA bằng tài khoản admin, chọn **Vào trang quản trị**. Kiểm tra đúng tên, môi trường Sandbox và số liệu. |
| 0:45–1:45 | Tìm player thử, mở [hồ sơ](cases.png), ghi lý do và tạo yêu cầu kiểm tra. Không dùng dữ liệu người chơi thật cho thao tác minh họa. |
| 1:45–2:30 | Bấm liên kết biên nhận để kiểm tra [nhật ký](case-receipt.png), thời điểm, người thao tác và lý do. |
| 2:30–3:40 | Lọc đơn QA-LIME-01, so sánh Return có chữ ký với trạng thái IPN, kiểm tra bút toán và số Gem. |
| 3:40–4:30 | Chuyển sang cửa sổ player. Kiểm tra không có nút quản trị và không thể mở thẳng dashboard. |
| 4:30–5:00 | Thoát admin, kiểm tra web vẫn đăng nhập đúng tài khoản. |

Đã chạy tự động chuỗi này bằng ca demo. [Hướng dẫn chạy lại, xử lý sự cố và quay lui](Van-hanh.md).
