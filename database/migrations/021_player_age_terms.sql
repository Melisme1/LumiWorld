-- Đăng ký có năm sinh và xác nhận đồng ý Điều khoản sử dụng + Chính sách bảo mật (website, game).
-- Tài khoản tạo trước migration này để null, không bắt buộc bổ sung.
--   birth_year        : năm sinh người chơi tự khai, chỉ lưu (không chặn đăng ký theo tuổi).
--                       /api/v1/auth/me tính isMinor (dưới 18 theo năm hiện tại) từ cột này.
--   terms_accepted_at : lúc người chơi tick ô đồng ý khi đăng ký.
alter table players add column birth_year smallint null
    check (birth_year is null or birth_year between 1900 and 2100);
alter table players add column terms_accepted_at timestamptz null;