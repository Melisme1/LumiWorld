$ErrorActionPreference='Stop'
$lab='D:/LumiDeploy/AdminQA'
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}; $PSNativeCommandUseErrorActionPreference=$true;
foreach($port in 18120,18121){
    $owner=(Get-NetTCPConnection -LocalPort $port -State Listen).OwningProcess
    $listener=Get-CimInstance Win32_Process -Filter "ProcessId=$owner"
    $runner=Get-CimInstance Win32_Process -Filter "ProcessId=$($listener.ParentProcessId)"
    if($listener.Name -ne 'dotnet.exe' -or $runner.CommandLine.Replace('\','/') -notlike '*/LumiDeploy/AdminQA/run.ps1*'){throw 'Unexpected QA listener'}
}
psql -X -w -v ON_ERROR_STOP=1 -1 -f "$PSScriptRoot/seed.sql"
if($LASTEXITCODE){throw 'Seed failed'}
$env:TEST_FACTOR=(Import-Clixml "$lab/factor.xml").GetNetworkCredential().Password
$env:TEST_PASSWORD=(Import-Clixml "$lab/pwd.xml").GetNetworkCredential().Password
$env:EVIDENCE="$lab/A4/results"
[IO.Directory]::CreateDirectory($env:EVIDENCE) | Out-Null
Copy-Item "$PSScriptRoot/Browser.csproj","$PSScriptRoot/Program.cs" -Destination "$lab/A4" -Force
Push-Location "$lab/A4"
try {
    dotnet run --project "$lab/A4/Browser.csproj" -p:NuGetAudit=false | Tee-Object "$env:EVIDENCE/commerce.log"
    if($LASTEXITCODE){throw 'Test failed'}
} finally { Pop-Location }
