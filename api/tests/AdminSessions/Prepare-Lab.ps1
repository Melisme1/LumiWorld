# Isolated local QA only. Run in a dedicated pwsh process. No existing database is reset.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$lab='D:/LumiDeploy/StageS1'
$q='D:/LumiDeploy/StageS4'
$mig='D:/LumiDB/migrations'
$api='D:/Lumi/src/Lumi.Api'
Set-Location $api
if((Get-Item "$q").Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){ throw "Check QA path" }
if(Test-Path "$lab/pg/postmaster.pid"){throw "QA already started"}
if((Get-Item "$lab/pg").Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or !(Test-Path "$lab/pg-qa.xml") -or (Get-NetTCPConnection -State Listen -LocalPort 55484,18084,18085 -EA SilentlyContinue)){throw 'QA not ready'}
pg_ctl start -D "$lab/pg" -l "$q/pg.log" -o "-h 127.0.0.1 -p 55484" -w
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}
$dbQA='s4_'+[guid]::NewGuid().ToString('N')
createdb -w $dbQA
$env:PGDATABASE=$dbQA
psql -X -w -q -v ON_ERROR_STOP=1 -c "alter default privileges grant select,insert,update,delete on tables to lumi_app; alter default privileges grant usage,select on sequences to lumi_app; grant usage on schema public to lumi_app,lumi_report; create table schema_migrations(version text primary key,applied_at timestamptz not null default now())"
foreach($m in (Get-ChildItem "$mig/*.sql" |Sort-Object Name)){
  if ($m.BaseName -notmatch '^\d+_[A-Za-z0-9_]+$'){throw "migration name"}
  psql -X -w -q -1 -v ON_ERROR_STOP=1 -f $m.FullName -c "insert into schema_migrations(version) values ('$($m.BaseName)')" *> "$q/migration.log"
}
$dbQA|Set-Content "$q/qa-db.txt"
psql -X -w -At -c "select count(*) from schema_migrations; select count(*) from players;select column_name from information_schema.columns where table_name='action_log';"

Copy-Item -LiteralPath "$PSScriptRoot/run.ps1" -Destination "$q/run.ps1" -Force
Copy-Item -LiteralPath "$PSScriptRoot/Program.cs","$PSScriptRoot/Browser.csproj" -Destination "$q/tests" -Force
$PSNativeCommandUseErrorActionPreference=$true
New-Item "$q/src" -ItemType Directory -Force | Out-Null
Copy-Item -Path Features,Infrastructure,Program.cs,Lumi.Api.csproj,appsettings.json -Destination "$q/src" -Recurse -Force
Set-Location "$q/src"
dotnet build -c Release -o "$q/api" -v:q -p:NuGetAudit=false
Copy-Item -Path "$api/wwwroot" -Destination "$q/api" -Recurse -Force
'local-s4'|Set-Content "$q/api/wwwroot/session-lab.txt"

Write-Host 'Ready. Use two local terminals for run.ps1 -Port 18084 and -Port 18085. Stop both before stopping QA PostgreSQL.'
