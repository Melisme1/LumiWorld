# PowerShell 7. Run only with the dedicated local QA cluster, never a project DB.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$api='D:/Lumi/src/Lumi.Api'
$lab='D:/LumiDeploy/StageS1'
if ((Get-Item "$lab/pg").Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
    !(Test-Path "$lab/pg-qa.xml") -or !(Test-Path "$lab/key.xml") -or !(Test-Path "$lab/dummy.xml") -or
    (Test-Path "$lab/pg/postmaster.pid")) { throw 'Requires the stopped, isolated StageS1 lab.' }
if (Get-NetTCPConnection -State Listen -LocalPort 55484,18084,18085 -ErrorAction SilentlyContinue) {throw 'QA ports in use'}
function Start-SessionLab([int]$Port,[string]$Mode){
if(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue){throw 'port busy'}
Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList "-NoProfile -File $lab/run.ps1 -Port $Port $Mode" -WindowStyle Hidden -RedirectStandardOutput "$lab/out$Port.txt" -RedirectStandardError "$lab/err$Port.txt"
Start-Sleep -Seconds 3
Get-Content "$lab/err$Port.txt" -Tail 4
(Invoke-RestMethod "http://127.0.0.1:$Port/health" -NoProxy).instance
}

Push-Location $api
try {
$PSNativeCommandUseErrorActionPreference=$true
New-Item "$lab/src" -ItemType Directory -Force | Out-Null
Copy-Item -Path Features,Infrastructure,Program.cs,Lumi.Api.csproj,appsettings.json -Destination "$lab/src" -Recurse -Force
Set-Location "$lab/src"
dotnet build -c Release -o "$lab/api" -v:q -p:NuGetAudit=false

Copy-Item -LiteralPath "$PSScriptRoot/run.ps1" -Destination "$lab/run.ps1"
Copy-Item -LiteralPath "$PSScriptRoot/Program.cs","$PSScriptRoot/Browser.csproj" -Destination "$lab/browser"
$p=Start-Process -FilePath (Get-Command pg_ctl.exe).Source -WindowStyle Hidden -ArgumentList "start -D $lab/pg -l $lab/pg.log -o `"-h 127.0.0.1 -p 55484`" -w" -PassThru
Start-Sleep -Seconds 3

$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}

if ((psql -X -w -At -c "select count(*) from schema_migrations where version='024_sessions'") -ne '1') {throw 'Need S1 lab schema'}
Start-SessionLab 18084 '-Enabled'
Start-SessionLab 18085 '-Enabled'
& "$PSScriptRoot/check.ps1" 6>&1 | Tee-Object -FilePath "$lab/results.txt"
$env:DUMMY_PASSWORD=(Import-Clixml "$lab/dummy.xml").GetNetworkCredential().Password
Set-Location "$lab/browser"; dotnet run -p:NuGetAudit=false -- sessions
} finally {
    try {
foreach($port in 18084,18085){
$l=Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue
if(!$l){continue}
$proc=Get-CimInstance Win32_Process -Filter "ProcessId=$($l.OwningProcess)"
if($proc.Name -ne 'dotnet.exe' -or !$proc.CommandLine.Replace('\','/').Contains("$lab/api/Lumi.Api.dll") -or !$proc.CommandLine.Contains("127.0.0.1:$port")){throw "Wrong API $port"}
Stop-Process -Id $proc.ProcessId; "Stopped QA $port"
}

        if(Test-Path "$lab/pg/postmaster.pid"){
$state=Get-Content -LiteralPath "$lab/pg/postmaster.pid" -First 6
if ($state[1].Replace('\','/') -ne "$lab/pg" -or $state[3] -ne '55484' -or $state[5] -ne '127.0.0.1') {throw 'Wrong PG lab'}
pg_ctl stop -D "$lab/pg" -m fast -w

        }
    } finally { Pop-Location }
}
