-- Đàn thú hoang đang chiếm cụm trên đảo của từng người chơi, đọc thẳng từ saves.world -> 'wild' (không thêm bảng).
-- Client ghi phần này từ bản cập nhật lưu thú hoang; bản lưu cũ không có 'wild' thì không có dòng.
create view wild_incidents as
select s.player_id,
       p.username,
       inc ->> 'incidentId'                                  as incident_id,
       inc ->> 'hostClusterId'                               as host_cluster_id,
       inc ->> 'alphaCardId'                                 as alpha_card_id,
       (inc ->> 'alphaRank')::int                            as alpha_rank,
       jsonb_array_length(coalesce(inc -> 'satelliteClusterIds', '[]'::jsonb)) as satellite_clusters,
       s.updated_at
from saves s
join players p on p.id = s.player_id
cross join lateral jsonb_array_elements(coalesce(s.world -> 'wild' -> 'incidents', '[]'::jsonb)) inc;

grant select on wild_incidents to lumi_report;
