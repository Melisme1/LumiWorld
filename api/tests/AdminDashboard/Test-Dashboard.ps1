$ErrorActionPreference='Stop'
$lab=$PSScriptRoot.Replace('\','/')
if ($lab -ne 'D:/LumiDeploy/AdminQA') {throw 'AdminQA only'}
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}; $PSNativeCommandUseErrorActionPreference=$true;
$env:TEST_FACTOR=(Import-Clixml "$lab/factor.xml").GetNetworkCredential().Password
$env:TEST_PASSWORD=(Import-Clixml "$lab/pwd.xml").GetNetworkCredential().Password
$env:EVIDENCE="$lab/A2/results"
[IO.Directory]::CreateDirectory($env:EVIDENCE) | Out-Null
Set-Location "$lab/A2"
dotnet "$lab/A2/bin/Debug/net11.0/Browser.dll" |Tee-Object "$lab/A2/results/checks.txt"
if ($LASTEXITCODE -ne 0) {throw 'Admin test failed.'}
