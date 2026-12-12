-- Portal enabled only on the isolated admin host. No pre-provisioned administrator.
create table admin_transfers (
 code_hash bytea primary key, source_id uuid not null references auth_sessions(id) on delete cascade,
 admin_version int not null, state_hash bytea not null, challenge text not null,
 expires_at timestamptz not null default clock_timestamp()+interval '60 seconds',
 consumed_at timestamptz
);
create index admin_transfers_source on admin_transfers(source_id) where consumed_at is null;
create table admin_factors (
 player_id uuid primary key references players(id) on delete cascade,
 salt bytea not null check (octet_length(salt)=32), last_step bigint not null default -1
);
create table admin_recovery (
 player_id uuid not null references admin_factors(player_id) on delete cascade,
 digest bytea not null, used_at timestamptz, primary key(player_id,digest)
);
alter table auth_sessions add column verified_at timestamptz;
-- Only invalidate previous administrator sessions. Leave player, game and launcher sessions intact.
update auth_sessions set revoked_at=clock_timestamp(),reason='admin_portal_upgrade'
 where channel='admin' and source_id is null and revoked_at is null;
create index admin_mfa_failures on action_log(player_id,at) where action='admin.mfa.failed';
grant select,insert,update,delete on admin_transfers to lumi_app;
grant select,update(last_step) on admin_factors to lumi_app;
grant select,update(used_at) on admin_recovery to lumi_app;
revoke all on admin_transfers,admin_factors,admin_recovery from public,lumi_report;
create function end_admin_transfer() returns trigger language plpgsql as $$
begin
 if new.channel='web' then
   update admin_transfers set consumed_at=clock_timestamp() where source_id=new.id and consumed_at is null;
   update auth_sessions set revoked_at=new.revoked_at,reason='source' where source_id=new.id and channel='admin' and revoked_at is null;
 end if;
 return null;
end $$;
create trigger end_admin_transfer after update of revoked_at on auth_sessions
for each row when (old.revoked_at is null and new.revoked_at is not null) execute function end_admin_transfer();
