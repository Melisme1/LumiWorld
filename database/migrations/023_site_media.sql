-- Video giới thiệu trên trang chủ website: không để 82 MB video trong wwwroot mà đặt ở kho ngoài
-- (Cloudflare R2, GitHub Releases...). Trang chủ phát <baseUrl>/<tên file>.mp4 khi người xem bấm phát.
-- Rỗng = chưa có kho video: trang chủ chỉ hiện ảnh poster. Admin sửa trong form Website trên /admin.
-- Server thêm nguồn (scheme://host) của link này vào media-src của CSP.
insert into game_config (key, value) values
    ('site.media.baseUrl', '')
on conflict (key) do nothing;