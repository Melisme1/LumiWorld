-- Bảng xếp hạng (bước 1): hai bảng "mọi thời đại", gộp chung mọi loại đảo.
--   harmony      : totalHarmony trong save hiện tại (một số chung cho cả đảo Starter và Wet; New Game đưa về mức đầu).
--   achievements : số thành tựu và cột mốc đã nhận (cả bản đảo Wet). Đếm trong gem_ledger do server ghi,
--                  nên không sửa được từ client và vẫn giữ sau New Game.
-- Không reset theo tuần, không thưởng top, không giới hạn điểm.

-- Admin ẩn một người chơi khỏi bảng xếp hạng (tài khoản bị khóa cũng tự bị ẩn)
alter table players add column hide_from_leaderboard boolean not null default false;

-- Harmony tách ra cột riêng (tự tính từ economy) để sắp xếp có index
alter table saves add column harmony bigint generated always as (
    case when jsonb_typeof(economy -> 'totalHarmony') = 'number'
         then greatest(0, floor((economy ->> 'totalHarmony')::numeric))::bigint
         else 0 end
) stored;
create index saves_harmony on saves (harmony desc);

create index gem_ledger_achievement_player on gem_ledger (player_id) where reason = 'achievement';

-- Điểm từng người chơi đang hiện trên bảng xếp hạng. reached_at: lúc đạt số điểm đó (để hai người bằng điểm thì
-- ai đạt trước đứng trên): harmony lấy lúc lưu save gần nhất, achievements lấy lúc nhận thành tựu gần nhất.
create view leaderboard_scores as
select p.id                                    as player_id,
       coalesce(nullif(p.display_name, ''), p.username) as display_name,
       'harmony'::text                         as board,
       s.harmony                               as score,
       s.updated_at                            as reached_at
from players p
join saves s on s.player_id = p.id
where not p.is_suspended and not p.hide_from_leaderboard and s.harmony > 0
union all
select p.id,
       coalesce(nullif(p.display_name, ''), p.username),
       'achievements',
       count(*),
       max(g.at)
from players p
join gem_ledger g on g.player_id = p.id and g.reason = 'achievement'
where not p.is_suspended and not p.hide_from_leaderboard
group by p.id, p.display_name, p.username;

grant select on leaderboard_scores to lumi_report;
