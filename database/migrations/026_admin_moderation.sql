-- Lệnh khóa tạm thời tự mất hiệu lực theo giờ máy chủ. Không có tác vụ nền mở khóa.
alter table players add column suspended_until timestamptz;
create function player_locked(locked boolean, until_at timestamptz)
returns boolean language sql stable parallel safe as $$
  select locked and (until_at is null or until_at > statement_timestamp())
$$;

create table moderation_cases (
  id uuid primary key default gen_random_uuid(),
  player_id uuid not null references players(id),
  opened_by uuid not null references players(id),
  opened_at timestamptz not null default clock_timestamp(),
  reason text not null check (length(btrim(reason)) between 1 and 200),
  status text not null default 'new' check(status in ('new','review','resolved','dismissed')),
  updated_by uuid not null references players(id),
  updated_at timestamptz not null default clock_timestamp(),
  decision text check (length(btrim(decision)) between 1 and 200),
  action_id bigint references action_log(id),
  revision int not null default 1,
  check ((status in ('resolved','dismissed')) = (decision is not null)),
  check (action_id is null or status='resolved')
);
create index moderation_player on moderation_cases(player_id,updated_at desc);
create index moderation_queue on moderation_cases(status,updated_at desc);
create index admin_log_target on action_log ((details->>'playerId'), at desc) where action like 'admin.%';
create index admin_log_request on action_log ((details->>'requestId')) where action like 'admin.%';
revoke all on moderation_cases from public,lumi_report,lumi_app;
grant select, insert, update(status,updated_by,updated_at,decision,action_id,revision) on moderation_cases to lumi_app;

create or replace view leaderboard_scores as
select p.id                                    as player_id,
       coalesce(nullif(p.display_name, ''), p.username) as display_name,
       'harmony'::text                         as board,
       s.harmony                               as score,
       s.updated_at                            as reached_at
from players p
join saves s on s.player_id = p.id
where not player_locked(p.is_suspended,p.suspended_until) and not p.hide_from_leaderboard and s.harmony > 0
union all
select p.id,
       coalesce(nullif(p.display_name, ''), p.username),
       'achievements',
       count(*),
       max(g.at)
from players p
join gem_ledger g on g.player_id = p.id and g.reason = 'achievement'
where not player_locked(p.is_suspended,p.suspended_until) and not p.hide_from_leaderboard
group by p.id, p.display_name, p.username;

create or replace view report_world_now as
select count(*) as shared_worlds,
       coalesce(round(avg(w.score), 1), 0) as avg_score,
       coalesce(max(w.score), 0) as max_score
from world_snapshots w
join players p on p.id = w.player_id
where not player_locked(p.is_suspended,p.suspended_until);
