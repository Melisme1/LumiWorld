param([switch]$Check)
$ErrorActionPreference='Stop'
$lab=$PSScriptRoot.Replace('\','/')
if ($lab -ne 'D:/LumiDeploy/AdminQA') {throw 'Run only in the dedicated AdminQA folder.'}
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
if ($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$') {throw 'Unexpected QA database.'}
if (! (Test-Path "$pg/pg/postmaster.pid")) {
    pg_ctl -D "$pg/pg" -l "$lab/pg.log" -o "-p 55484 -h 127.0.0.1" -w start
    if ($LASTEXITCODE) {throw 'Cannot start the local QA database.'}
}
if ((psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not the QA cluster.'}
if (!(Get-NetTCPConnection -LocalPort 18121 -State Listen -ErrorAction SilentlyContinue)) {
    if (Get-NetTCPConnection -LocalPort 18120 -State Listen -ErrorAction SilentlyContinue) {throw 'QA web port is busy'}
    Start-Process powershell.exe -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy RemoteSigned -File $lab/run.ps1" -RedirectStandardOutput "$lab/preview.log" -RedirectStandardError "$lab/preview.err"
    for ($i=0;$i -lt 20;$i++) {
        Start-Sleep -Seconds 1
        if (Get-NetTCPConnection -LocalPort 18121 -State Listen -ErrorAction SilentlyContinue) {break}
    }
}
$web='http://localhost:18120'
foreach ($port in 18120,18121) {
    $owner=(Get-NetTCPConnection -LocalPort $port -LocalAddress '127.0.0.1' -State Listen).OwningProcess
    $listener=Get-CimInstance Win32_Process -Filter "ProcessId=$owner"
    $runner=Get-CimInstance Win32_Process -Filter "ProcessId=$($listener.ParentProcessId)"
    if ($listener.Name -ne 'dotnet.exe' -or $runner.CommandLine.Replace('\','/') -notlike '*/LumiDeploy/AdminQA/run.ps1*') {throw 'Unexpected QA process'}
}
$entry=Invoke-RestMethod 'http://127.0.0.1:18121/api/v1/admin/entry' -TimeoutSec 5
if ($entry.web -ne $web -or $entry.callback -ne 'http://127.0.0.1:18121/admin/' -or (Invoke-RestMethod "$web/health" -TimeoutSec 5).status -ne 'ok') {throw 'QA site unavailable.'}
Set-Location "$lab/browser"
$env:TEST_PASSWORD=(Import-Clixml "$lab/pwd.xml").GetNetworkCredential().Password
$env:TEST_FACTOR=(Import-Clixml "$lab/factor.xml").GetNetworkCredential().Password
$mode=if($Check){'--check-preview'}else{'--preview'}
Write-Host 'Local QA - test accounts only. Close the demo browser when finished.'
dotnet "$lab/browser/bin/Debug/net11.0/Browser.dll" $mode
if ($LASTEXITCODE) {throw "Check the local test server and browser."}

