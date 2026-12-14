# Lưu đảo và giao dịch ngày 13/12/2026

API trên PC đã cập nhật từ nhánh backend, commit `9ea78ea10`. Unity trên T.Anh cần được build lại để người chơi có cơ chế mới. Không thay đổi schema 028. Bộ cài launcher vẫn là 0.4.1.

## Kiểm tra khi chơi

- Đăng nhập bằng tài khoản, mở đảo của mình và đặt một công trình. Unity ghi file cục bộ khi hệ thống đánh dấu thay đổi. Khi phiên hợp lệ, yêu cầu đầu gửi ở lượt cập nhật kế tiếp. Các thay đổi liên tiếp được gom, tối đa một lượt tự động mỗi giây và luôn chỉ một yêu cầu đang gửi. Có thể gửi sớm hơn khi đồng bộ hộp thư, xem xếp hạng hoặc thoát.
- Chỉ tính đã lưu lên server sau khi nhận đúng revision. Xem Unity Console với từ khóa `[LumiWorld Save]` hoặc tab log server với `PUT /api/v1/saves/me` và HTTP 200. Thời gian xác nhận phụ thuộc kích thước đảo, mạng và máy chủ. Mục `saveUploadSeconds` cũ trong cấu hình không điều khiển lịch gửi của Unity mới.
- Khi mất mạng, theo dõi bản chờ trên máy. Game thử lại khi phiên được kiểm tra thành công. Nếu mất phản hồi sau khi server ghi xong, game kiểm tra mã lần ghi trước khi gửi thay đổi tiếp. Phiên bị thay thế không tự ghi đè bản mới của máy khác.
- Khi thoát bình thường, bản Windows chờ tối đa 12 giây cho lần ghi cuối và hỏi lại nếu chưa xác nhận. Tắt nguồn, ép dừng tiến trình hoặc chọn thoát khi chưa xác nhận có thể để lại thay đổi chỉ trên máy. Đừng chuyển máy trong khi còn bản lưu chờ.
- Đảo riêng vẫn riêng. Đảo đã Share tự cập nhật trong cùng giao dịch lưu. Chỉ dùng trường được phép hiển thị cho người thăm. Remove và New Game ngừng chia sẻ. Khi bản công khai vượt 300 KiB hoặc không hợp lệ, game cảnh báo trong log và giữ bản chia sẻ hợp lệ trước đó, vẫn lưu riêng. Khi đang thăm, người chơi được báo có thay đổi và có thể bấm **Refresh island** để nạp lại mà không bị cắt ngang thao tác.
- SignalR qua Long Polling trên website cố định báo khi có thay đổi. Client chỉ nhận tín hiệu và đọc dữ liệu lại qua API có kiểm tra phiên. Hộp thư xác nhận nhận hàng sau khi có revision tương ứng. Đang thăm đảo khác thì vật phẩm chờ đến khi về đảo mình. Nếu đường truyền thông báo gián đoạn, Unity kết nối lại và vẫn kiểm tra định kỳ.

## Nghiệm thu

- [x] 183/183 bài kiểm thử API trên PostgreSQL thử riêng. Có kiểm tra không công khai dữ liệu riêng, Remove rồi lưu lại, xung đột revision và New Game.
- [x] Hai tài khoản thử, SignalR gửi thông báo đổi thẻ, nhận thẻ, đăng bán và tiền bán hàng. Khách, phiên web và phiên đã thu hồi bị từ chối. Có thể chạy lại `node api/tests/SessionLab/realtime.mjs` trên backend với môi trường thử riêng tại 18084 và 18085.
- [x] Unity Play Mode trong bản sao S2QA với launcher qua pipe. Thử thay đổi mỗi 80 ms trong 3,2 giây, mất mạng, nối lại, mất phản hồi sau commit, nhận đề nghị từ người chơi thứ hai, lưu trước thoát và chuyển quyền chơi. Có ngoại lệ từ UnityEditor.Search.SearchDatabase đã xuất hiện ở log A7 cũ, không gây thất bại các bài kiểm tra.
- [x] 43/43 kiểm tra host thật, 7/7 kiểm tra định tuyến mô phỏng. Yêu cầu không có token tới SignalR qua website trả 401. Không tạo tài khoản thử trên DB thật.
- [ ] Kiểm thử trên hai máy với bản game Windows cuối qua mạng ngoài, gồm thoát ứng dụng từ Windows và đăng nhập lại trên máy khác. Đo độ trễ thực tại mạng demo.

Mã SHA-256 Lumi.Api.dll đang chạy là `D7A9D90E779E67358038B0A83135AC2F9017CC6BEAC13AC04C57D3555B15F417`. Log thử và bản sao các file server trước cập nhật nằm ở `D:\LumiDeploy\Realtime-20261213` trên PC. Nếu phải quay lui, dừng máy chủ rồi khôi phục đúng các tệp trong `before` theo `files.txt`. Giữ nguyên cơ sở dữ liệu. Bật lại bằng Start-LumiWorld.cmd rồi kiểm tra các trạng thái.
