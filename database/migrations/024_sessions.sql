-- Additive. Existing tokens and saves are left untouched.
create table auth_sessions (
    id uuid primary key,
    player_id uuid not null references players(id) on delete cascade,
    channel text not null check (channel in ('web','launcher','game','admin')),
    source_id uuid,
    device_label varchar(40) not null,
    token_version int not null,
    generation bigint not null default 0 check (generation >= 0 and (channel='game' or generation=0)),
    created_at timestamptz not null default clock_timestamp(),
    seen_at timestamptz not null default clock_timestamp(),
    expires_at timestamptz not null,
    revoked_at timestamptz,
    reason text,
    challenge uuid,
    expected_generation bigint,
    challenge_until timestamptz,
    unique(player_id,id),
    foreign key (player_id,source_id) references auth_sessions(player_id,id),
    check ((revoked_at is null) = (reason is null)),
    check (challenge is null or (channel='game' and generation=0 and expected_generation is not null and challenge_until is not null))
);
create index auth_sessions_live on auth_sessions(player_id,expires_at) where revoked_at is null;

-- The row survives logout. Never recycle a generation, even for an empty save.
create table game_slots (
    player_id uuid primary key references players(id) on delete cascade,
    session_id uuid,
    generation bigint not null default 0 check (generation >= 0),
    foreign key(player_id,session_id) references auth_sessions(player_id,id)
);
create table launcher_grants (
    ticket_hash bytea primary key,
    source_id uuid not null references auth_sessions(id) on delete cascade,
    expires_at timestamptz not null,
    consumed_at timestamptz
);
create index launcher_grants_source on launcher_grants(source_id) where consumed_at is null;
alter table ad_tickets add column session_id uuid references auth_sessions(id) on delete set null;
grant select,insert,update on auth_sessions,game_slots,launcher_grants to lumi_app;
revoke all on auth_sessions,game_slots,launcher_grants from public,lumi_report;
