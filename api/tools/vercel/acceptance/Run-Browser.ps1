param([ValidateSet('all','demo','session','network','boundary','flows','roles','duel','commerce','settings','topup','public')][string]$Case='all',
      [string]$UnityProject='C:\Users\nguye\Documents\GitHub\LumiWorld')
$ErrorActionPreference='Stop'
$root='D:/LumiDeploy'
$lab="$root/AdminQA"
$q="$lab/A7"
$pg="$root/StageS1"
if(!(Test-Path "$q/start.ps1") -or !(Test-Path "$q/db.txt")){throw 'Prepare the isolated QA snapshot first.'}
if(Get-NetTCPConnection -State Listen -LocalPort 18130,18131,18132,18133 -ErrorAction SilentlyContinue){throw 'QA already running.'}
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE=(Get-Content "$q/db.txt" -Raw).Trim()
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
if($env:PGDATABASE -notmatch '^a7_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not the QA cluster'}
if((psql -X -w -At -c "select count(*) from players where username in ('demoAdminA','demoAdminB','demoNew','demoHidden')") -ne '4'){throw 'Missing test fixture'}
$env:PGPASSWORD=$null
$env:UNITY_PROJECT=$UnityProject
$run="$q/repeat-"+(Get-Date -Format 'yyyyMMdd-HHmmss')
[IO.Directory]::CreateDirectory($run)|Out-Null
Copy-Item "$PSScriptRoot/Browser.csproj","$PSScriptRoot/Program.cs" $run
dotnet build "$run/Browser.csproj" -p:NuGetAudit=false -v quiet
if($LASTEXITCODE){throw 'Browser suite build failed'}
$cases=if($Case -eq 'all'){@('session','network','boundary','topup','flows','roles','duel','commerce','settings','public','demo')}else{@($Case)}
try{
    & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$q/start.ps1" -Local
    if($LASTEXITCODE){throw 'QA startup failed'}
    Start-Sleep 2
    $env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
    $env:TEST_PASSWORD=(Import-Clixml "$lab/pwd.xml").GetNetworkCredential().Password
    foreach($key in $cases){
        $env:EVIDENCE="$run/$key"
        [IO.Directory]::CreateDirectory($env:EVIDENCE)|Out-Null
        dotnet "$run/bin/Debug/net11.0/Browser.dll" $key |Tee-Object "$run/$key.log"
        if($LASTEXITCODE -or !(Select-String -Path "$run/$key.log" -SimpleMatch "PASS COMPLETE $key")){throw "Failed $key"}
    }
}finally{
    $env:PGPASSWORD=$env:TEST_PASSWORD=$null
    & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$q/start.ps1" -Stop
}
Write-Host "QA evidence: $run"
