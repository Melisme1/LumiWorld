-- Quảng cáo có thưởng do server xác nhận (thay luồng cũ: trang web gọi 127.0.0.1 trên máy người chơi).
-- Luồng: game xin vé (POST /api/v1/ads/tickets) → mở /xem-quang-cao/#t=<vé> trên trình duyệt
--        → web báo bắt đầu (start) và sau ads.watchSeconds giây báo xong (complete)
--        → game thấy Completed thì nhận thưởng (claim) đúng một lần.
-- Vé gốc chỉ trả cho game một lần; bảng lưu SHA-256 của vé, không lưu vé gốc.
-- Link quảng cáo trực tiếp (Monetag) không báo lại server, nên server chỉ chắc thời gian chờ và số lượt:
-- phần thưởng chỉ là tăng tốc buồng lai tạo, không tặng Gem.
create table ad_tickets (
    id            uuid primary key,
    player_id     uuid not null references players (id) on delete cascade,
    ticket_hash   bytea not null unique check (length(ticket_hash) = 32),
    purpose       text not null check (purpose in ('lab_speedup')),
    context_id    text null check (context_id is null or length(context_id) <= 64),  -- buồng lai tạo
    status        text not null default 'Issued'
                  check (status in ('Issued', 'Started', 'Completed', 'Claimed', 'Expired')),
    created_at    timestamptz not null default now(),
    started_at    timestamptz null,
    completed_at  timestamptz null,
    claimed_at    timestamptz null,
    expires_at    timestamptz not null
);

-- Đếm lượt trong ngày của một người chơi
create index ad_tickets_player_created on ad_tickets (player_id, created_at);

-- ads.enabled       : true/false, admin tắt khi demo (quảng cáo thật có thể không hợp người dưới 18)
-- ads.dailyLimit    : số lượt mỗi người mỗi ngày (giờ Việt Nam), tính vé đã nhận thưởng + vé còn hạn chưa nhận
-- ads.watchSeconds  : số giây phải chờ từ lúc web báo bắt đầu tới lúc được báo xong
-- ads.ticketMinutes : vé sống bao nhiêu phút
-- ads.directLinkUrl : link quảng cáo mở trong tab mới (https); rỗng = chế độ thử, web chiếu giới thiệu LumiWorld
insert into game_config (key, value) values
    ('ads.enabled', 'true'),
    ('ads.dailyLimit', '5'),
    ('ads.watchSeconds', '20'),
    ('ads.ticketMinutes', '10'),
    ('ads.directLinkUrl', 'https://uplcm.com/4/12443860')
on conflict (key) do nothing;

-- Dashboard: vé cấp, xem xong, nhận thưởng và số người nhận thưởng mỗi ngày (giờ Việt Nam)
create view report_ads_daily as
with issued as (
    select (created_at at time zone 'Asia/Ho_Chi_Minh')::date as day, count(*) as issued
    from ad_tickets group by 1
), completed as (
    select (completed_at at time zone 'Asia/Ho_Chi_Minh')::date as day, count(*) as completed
    from ad_tickets where completed_at is not null group by 1
), claimed as (
    select (claimed_at at time zone 'Asia/Ho_Chi_Minh')::date as day, count(*) as claimed,
           count(distinct player_id) as players
    from ad_tickets where claimed_at is not null group by 1
), days as (
    select day from issued union select day from completed union select day from claimed
)
select d.day,
       coalesce(i.issued, 0) as issued,
       coalesce(c.completed, 0) as completed,
       coalesce(l.claimed, 0) as claimed,
       coalesce(l.players, 0) as players
from days d
left join issued i on i.day = d.day
left join completed c on c.day = d.day
left join claimed l on l.day = d.day;

grant select on report_ads_daily to lumi_report;
