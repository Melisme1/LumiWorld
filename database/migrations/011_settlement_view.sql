-- Làng (thẻ công trình Settlement) trên đảo của từng người chơi, đọc thẳng từ saves.world (không thêm bảng).
-- Mỗi ô làng là một placement cardID = 'Medieval_Village'. Hình làng client tự tính lại từ tọa độ và cụm,
-- nên save chỉ cần vị trí và thứ tự đặt. Cấp làng (Hamlet/Town/...) theo cụm do API /api/v1/settlements/me tính.
create view settlement_tiles as
select s.player_id,
       p.username,
       (pl ->> 'q')::int              as q,
       (pl ->> 'r')::int              as r,
       pl ->> 'cardID'                as card_id,
       (pl ->> 'clusterId')::int      as cluster_id,
       (pl ->> 'displayedScore')::int as displayed_score,
       s.updated_at
from saves s
join players p on p.id = s.player_id
cross join lateral jsonb_array_elements(coalesce(s.world -> 'placements', '[]'::jsonb)) pl
where pl ->> 'cardID' in ('Medieval_Village');

grant select on settlement_tiles to lumi_report;
