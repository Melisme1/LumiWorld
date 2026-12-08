-- Gem thưởng từ thành tựu: ngoài nạp tiền, mỗi thành tựu (ACH_* trong AchievementManager phía client) cho thêm Gem.
-- Mỗi tài khoản nhận mỗi nguồn đúng một lần (chỉ mục duy nhất player_id + source_key trên gem_ledger).
-- Admin chỉnh số Gem hoặc tắt nguồn ở bảng gem_reward_sources.

create table gem_reward_sources (
    source_key text primary key,                 -- 'achievement:<ACH_ID>'
    gems       int not null check (gems > 0),
    active     boolean not null default true,
    updated_at timestamptz not null default now()
);

insert into gem_reward_sources (source_key, gems) values
    ('achievement:ACH_FIRST_NATURE', 1),
    ('achievement:ACH_HABITAT_3', 1),
    ('achievement:ACH_HABITAT_6', 1),
    ('achievement:ACH_FIRST_CREATURE', 1),
    ('achievement:ACH_CONNECTION_DANCE', 1),
    ('achievement:ACH_FIRST_CARE', 1),
    ('achievement:ACH_HARVEST_10', 1)
on conflict (source_key) do nothing;

alter table gem_ledger add column source_key text;
alter table gem_ledger drop constraint gem_ledger_reason_check;
alter table gem_ledger add constraint gem_ledger_reason_check
    check (reason in ('topup', 'spend', 'admin', 'achievement'));
create unique index gem_ledger_player_source on gem_ledger (player_id, source_key) where source_key is not null;
