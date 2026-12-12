-- Thu hồi token (đăng xuất phía server) và tách phiên admin khỏi phiên game.
-- Mỗi JWT mang claim "tv" = số version lúc cấp. Server so với cột tương ứng ở mỗi request:
-- khác nhau thì token đã bị thu hồi (401 TOKEN_REVOKED).
--   token_version       : token game (kind = player, lấy từ /api/v1/auth/login). Tăng khi /auth/logout hoặc bị khóa.
--   admin_token_version : token admin (kind = admin, lấy từ /api/v1/admin/login). Tăng khi /admin/logout,
--                         bị đổi role hoặc bị khóa. Không đụng token game.
alter table players add column token_version int not null default 0;
alter table players add column admin_token_version int not null default 0;
