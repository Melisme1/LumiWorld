-- Independent immutable per-key snapshots. Restoring always appends a change.
create table admin_config_changes (
    id uuid primary key,
    key text not null references game_config(key),
    prior_value text not null,
    new_value text not null,
    prior_version text not null,
    new_version text not null,
    restored_from uuid references admin_config_changes(id),
    actor uuid not null references players(id),
    reason text not null check (length(reason)<=200),
    changed_at timestamptz not null default clock_timestamp()
);
create index admin_config_history on admin_config_changes(key,changed_at desc,id);
create table admin_notice_drafts (
    id uuid primary key,
    title text not null check(length(title) between 1 and 120),
    body text not null check(length(body) between 1 and 2000),
    channel text not null check(channel in ('web','launcher','game')),
    starts_at timestamptz not null,
    ends_at timestamptz not null check(ends_at>starts_at),
    actor uuid not null references players(id),
    updated_at timestamptz not null default clock_timestamp()
);
create index admin_notice_recent on admin_notice_drafts(updated_at desc,id);
revoke all on admin_config_changes,admin_notice_drafts from public,lumi_report,lumi_app;
grant select,insert on admin_config_changes to lumi_app;
grant select,insert,update on admin_notice_drafts to lumi_app;
