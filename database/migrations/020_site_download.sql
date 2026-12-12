-- Thông tin bản tải PC cho trang /tai-game/ của website (GET /api/v1/site/info, công khai).
-- Admin sửa trên /admin (PUT /api/v1/admin/config). Rỗng = chưa có: thiếu url thì trang hiện "Sắp ra mắt".
--   url        : link https tới file cài (GitHub Releases, Cloudflare R2...)
--   sizeBytes  : dung lượng file, số byte
--   sha256     : 64 ký tự hex để người chơi kiểm tra file (Get-FileHash)
--   releasedAt : ngày phát hành dạng yyyy-MM-dd
--   minSpecs, changelog: chữ nhiều dòng, tối đa 4000 ký tự
insert into game_config (key, value) values
    ('site.download.version', ''),
    ('site.download.releasedAt', ''),
    ('site.download.url', ''),
    ('site.download.sizeBytes', '0'),
    ('site.download.sha256', ''),
    ('site.download.minSpecs', ''),
    ('site.download.changelog', '')
on conflict (key) do nothing;