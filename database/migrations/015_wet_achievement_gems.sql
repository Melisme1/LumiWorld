-- Thành tựu của đảo Wet (bản sao 7 thành tựu gốc, id "wet:ACH_...", nhánh Chitan11): mỗi thành tựu cũng 1 Gem.
insert into gem_reward_sources (source_key, gems) values
    ('achievement:wet:ACH_FIRST_NATURE', 1),
    ('achievement:wet:ACH_HABITAT_3', 1),
    ('achievement:wet:ACH_HABITAT_6', 1),
    ('achievement:wet:ACH_FIRST_CREATURE', 1),
    ('achievement:wet:ACH_CONNECTION_DANCE', 1),
    ('achievement:wet:ACH_FIRST_CARE', 1),
    ('achievement:wet:ACH_HARVEST_10', 1)
on conflict (source_key) do nothing;

-- Tiêu Gem (tăng tốc Creation Lab...) do server trừ: chỉ những lý do này được tiêu, admin thêm sau khi có tính năng mới
create table gem_spend_reasons (
    reason     text primary key,
    max_amount int not null check (max_amount > 0),   -- trần mỗi lần tiêu, chặn client gửi số lạ
    active     boolean not null default true
);

insert into gem_spend_reasons (reason, max_amount) values
    ('lab_speedup', 50)
on conflict (reason) do nothing;
