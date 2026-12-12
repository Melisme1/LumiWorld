$ErrorActionPreference='Stop'
$lab='D:/LumiDeploy/StageS1'
$q='D:/LumiDeploy/StageS4'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}
$dbQA=(Get-Content "$q/qa-db.txt" -Raw).Trim()
if($dbQA -notmatch '^s4_[a-f0-9]{32}$'){throw "wrong QA name"}
$env:PGDATABASE=$dbQA
if((psql -X -w -At -c "select current_database()") -ne $dbQA){throw "wrong db"}

if((psql -X -w -At -c "select count(*) from players") -ne '0'){throw "The QA suite needs a new, empty S4 test DB."}
Set-Location "$q/tests"
dotnet run -p:NuGetAudit=false
