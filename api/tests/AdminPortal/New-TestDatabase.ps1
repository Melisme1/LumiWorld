$ErrorActionPreference='Stop'
$lab=$PSScriptRoot.Replace('\','/')
if ($lab -ne 'D:/LumiDeploy/AdminQA') {throw 'AdminQA only'}
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
$b='C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld'
if (Get-NetTCPConnection -LocalPort 18120,18121 -State Listen -ErrorAction SilentlyContinue) {throw 'Stop only AdminQA first.'}
function Confirm-Command {if($LASTEXITCODE -ne 0){throw 'QA setup failed. Previous DB was kept.'}}
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}; $PSNativeCommandUseErrorActionPreference=$true;
$previous=$env:PGDATABASE; $env:PGDATABASE='postgres'
$name="a01_"+[guid]::NewGuid().ToString("N")
createdb -w -T template0 $name
Confirm-Command
pg_restore -w -e -d $name "$lab/baseline.dump"
Confirm-Command
$env:PGDATABASE=$name
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}; $PSNativeCommandUseErrorActionPreference=$true;psql -X -w -v ON_ERROR_STOP=1 -1 -f "$b/database/migrations/025_admin_portal.sql" -c "insert into schema_migrations(version) values('025_admin_portal');insert into admin_factors(player_id,salt) select id,uuid_send(gen_random_uuid())||uuid_send(gen_random_uuid()) from players where username in ('demoAdminA','demoAdminB');"
Confirm-Command
psql -X -w -v ON_ERROR_STOP=1 -1 -f "$b/database/migrations/026_admin_moderation.sql" -c "insert into schema_migrations(version) values('026_admin_moderation');"
Confirm-Command
psql -X -w -v ON_ERROR_STOP=1 -1 -f "$b/database/migrations/027_commerce_audit.sql" -c "insert into schema_migrations(version) values('027_commerce_audit');"
Confirm-Command
psql -X -w -v ON_ERROR_STOP=1 -1 -f "$b/database/migrations/028_admin_config.sql" -c "insert into schema_migrations(version) values('028_admin_config');"
Confirm-Command
$previous |Add-Content "$lab/qa-history.txt"
Set-Content "$lab/db.txt" $name
