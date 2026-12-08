-- Cột mốc đảo (Island Milestone M1..M4, cả bản đảo Wet "wet:M..") cũng hiện trong bảng Achievements: mỗi cái 1 Gem.
-- Dùng chung nguồn "achievement:<id>" và API /api/v1/gems/rewards/achievements/{id}.
insert into gem_reward_sources (source_key, gems) values
    ('achievement:M1_FIRST_HABITAT', 1),
    ('achievement:M2_NEW_SPECIES', 1),
    ('achievement:M3_RANK_UP', 1),
    ('achievement:M4_ISLAND_STORY', 1),
    ('achievement:wet:M1_FIRST_HABITAT', 1),
    ('achievement:wet:M2_NEW_SPECIES', 1),
    ('achievement:wet:M3_RANK_UP', 1),
    ('achievement:wet:M4_ISLAND_STORY', 1)
on conflict (source_key) do nothing;
