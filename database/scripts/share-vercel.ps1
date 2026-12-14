param(
    [string]$ServerDir = 'D:\Lumi\src\Lumi.Api',
    [int]$Port = 18080,
    [switch]$Stop
)
$ErrorActionPreference='Stop'
if($Port -ne 18080 -or [IO.Path]::GetFullPath($ServerDir) -ne 'D:\Lumi\src\Lumi.Api'){throw 'Unexpected server or port.'}
$root='D:\LumiDeploy'
$site='https://lumiworld-tanh.vercel.app'
$local="http://127.0.0.1:$Port"
$node='C:\Program Files\nodejs\node.exe'
$router=Join-Path $PSScriptRoot 'routes.mjs'
$cloud=Join-Path (Split-Path $PSScriptRoot) 'tools\cloudflared.exe'
$log="$root\server-status.log"
$stopFile="$root\stop.request"
$stateFile="$root\player-session.json"
$server=$null
$tunnel=$null
$runId=[guid]::NewGuid().ToString('N')
$env:VERCEL_TELEMETRY_DISABLED='1'
function Report([string]$text) {
    $line=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')+' '+$text
    Add-Content -LiteralPath $log -Value $line -Encoding UTF8
    Write-Host $line
}
function Get-LumiLock {
    try {return [IO.File]::Open("$root\share.lock",'OpenOrCreate','ReadWrite','None')}
    catch [IO.IOException] {return $null}
}
function Set-LumiStatus([string]$name,[string]$origin) {
    $mode=if($origin){'online'}else{'offline'}
    $env:LUMI_VERIFIED_ORIGIN=$origin
    try {
        for($attempt=0;$attempt -lt 2;$attempt++){
            $reply=& $node $router $mode $name $runId
            if($LASTEXITCODE -eq 0){
                $status=if($origin){'READY'}else{'OFFLINE'}
                Report "$name $status"
                return $true
            }
            $code=if("$reply" -cmatch '^[A-Z_]+$'){"$reply"}else{'CHECK_FAILED'}
            if($code -notin 'CLI_FAILED','CHECK_FAILED','UNEXPECTED_STATUS','INSTANCE_MISMATCH'){break}
            if($attempt -eq 0){Start-Sleep 2}
        }
        Report "$name ERROR $code - check Vercel login, route diff and health."
    } catch {Report "$name ERROR - routing tool unavailable."}
    finally {$env:LUMI_VERIFIED_ORIGIN=$null}
    return $false
}
function Set-LumiOffline {
    $webOff=Set-LumiStatus 'web' ''
    $apiOff=Set-LumiStatus 'api' ''
    return ($webOff -and $apiOff)
}
function Test-LumiHealth([string]$url) {
    try {
        $r=Invoke-RestMethod "$url/health?check=$([guid]::NewGuid().ToString('N'))" -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 5
        return ($r.status -eq 'ok' -and $r.instance -ceq $runId)
    }catch{return $false}
}
function Wait-LumiHealth([string]$url) {
    for($i=0;$i -lt 12;$i++){
        if((Test-Path $stopFile) -or $server.HasExited -or ($tunnel -and $tunnel.HasExited)){break}
        if(Test-LumiHealth $url){return $true}
        Start-Sleep -Seconds 2
    }
    return $false
}
function Start-LumiApi {
    $before = [Environment]::GetEnvironmentVariables()
    try {
        . (Join-Path $PSScriptRoot '_env.ps1')
        if (!$env:LUMI_JWT_KEY -or !$env:LUMI_APP_PASSWORD) {throw 'Missing API settings in local .env.'}
        $env:ASPNETCORE_ENVIRONMENT='Production'
        $env:Urls=$local
        # Keep Play Mode and the public tunnel on one API and one session policy.
        if ($Port -eq 18080 -and !(Get-NetTCPConnection -LocalPort 8080 -State Listen -ErrorAction SilentlyContinue)) {
            $env:Urls="$local;http://localhost:8080"
        }
        $env:ConnectionStrings__Lumi="Host=$env:PGHOST;Port=$env:PGPORT;Database=lumi;Username=lumi_app;Password=$env:LUMI_APP_PASSWORD"
        $env:Jwt__Key=$env:LUMI_JWT_KEY
        $env:Payments__PublicBaseUrl=$site
        $env:Swagger__Enabled='false'
        $env:Demo__Instance=$runId
        $env:AdminPortal__Enabled='true'
        $env:AdminPortal__Mode='Player'
        # Admin writes occur in a separate process and cannot evict this process's cache.
        $env:Leaderboards__PublicCacheSeconds='0'
        $env:AdminPortal__Web='https://lumiworld-tanh.vercel.app'
        $env:AdminPortal__Origin='https://lumiworld-admin-tanh.vercel.app'
        $env:Sessions__Enabled='true'
        $env:Demo__PreviewAds='false'
        Start-Process dotnet -WorkingDirectory $ServerDir -WindowStyle Hidden -ArgumentList "$root\AdminRemote\api\Lumi.Api.dll" -PassThru -RedirectStandardOutput "$root\api.log" -RedirectStandardError "$root\api.err"
    } finally {
        # Keep the DB and API settings out of subsequent tunnel and Vercel CLI processes.
        foreach ($key in [Environment]::GetEnvironmentVariables().Keys) {
            if ($before[$key] -cne [Environment]::GetEnvironmentVariable($key)) {
                [Environment]::SetEnvironmentVariable($key, $before[$key], 'Process')
            }
        }
    }
}
function Start-LumiAdmin {
    if((Test-Path "$root\AdminRemote\disabled") -or !(Test-Path "$root\AdminRemote\supervisor.mjs")){return}
    if($script:adminWorker -and !$script:adminWorker.HasExited){return}
    $before=[Environment]::GetEnvironmentVariables()
    try {
        . (Join-Path $PSScriptRoot '_env.ps1')
        if (!$env:LUMI_APP_PASSWORD -or $env:PGHOST -notin @('localhost','127.0.0.1') -or $env:PGPORT -ne '5432'){throw 'Unexpected admin DB configuration'}
        $connection="Host=$env:PGHOST;Port=$env:PGPORT;Database=lumi;Username=lumi_app;Password=$env:LUMI_APP_PASSWORD"
    } finally {
        foreach ($key in [Environment]::GetEnvironmentVariables().Keys) {
            if ($before[$key] -cne [Environment]::GetEnvironmentVariable($key)) {
                [Environment]::SetEnvironmentVariable($key, $before[$key], 'Process')
            }
        }
    }
    try{
        $env:LUMI_ADMIN_DB=$connection
        $script:adminWorker=Start-Process $node -WorkingDirectory "$root\AdminRemote" -WindowStyle Hidden -ArgumentList "supervisor.mjs $runId" -PassThru -RedirectStandardError "$root\AdminRemote\worker.err" -RedirectStandardOutput "$root\AdminRemote\worker.out"
        Report 'Admin starting. See AdminRemote\status.log.'
    }finally{$env:LUMI_ADMIN_DB=$null}
}
function Confirm-LumiAdmin {
    try{Start-LumiAdmin}catch{Report 'Admin startup error. Player service continues.'}
}
function Save-LumiState {
    $state=@{instance=$runId;apiId=$server.Id;apiTicks=$server.StartTime.ToUniversalTime().Ticks.ToString();tunnelId=0;tunnelTicks=''}
    if($tunnel){$state.tunnelId=$tunnel.Id;$state.tunnelTicks=$tunnel.StartTime.ToUniversalTime().Ticks.ToString()}
    [IO.File]::WriteAllText("$stateFile.new",($state|ConvertTo-Json -Compress))
    if(Test-Path $stateFile){[IO.File]::Replace("$stateFile.new",$stateFile,"$stateFile.bak")}
    else{[IO.File]::Move("$stateFile.new",$stateFile)}
}
function Get-OwnedChild($number,$ticks,$kind) {
    if(!$number){return}
    $p=Get-Process -Id $number -ErrorAction SilentlyContinue
    if(!$p -or $p.StartTime.ToUniversalTime().Ticks.ToString() -ne $ticks){return}
    $cmd=(Get-CimInstance Win32_Process -Filter "ProcessId=$number").CommandLine
    if($kind -eq 'api'){
        if($p.ProcessName -ne 'dotnet' -or $cmd -notlike "*$root\AdminRemote\api\Lumi.Api.dll*"){throw 'Unexpected API owner.'}
    }elseif($p.Path -ne $cloud -or $cmd -notlike "*tunnel --url $local --no-autoupdate --logfile $root\tunnel.log*"){throw 'Unexpected tunnel owner.'}
    return $p
}
function Stop-LumiChild($p) {
    if($p -and !$p.HasExited){$p.Kill();if(!$p.WaitForExit(8000)){throw 'Child still running.'}}
}
function Get-LumiOrigin {
    $path="$root\tunnel.log"
    if(Test-Path $path){
        $match=Select-String -Path $path -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' | Select-Object -First 1
        if($match){return $match.Matches[0].Value}
    }
}
$lock=Get-LumiLock
if(!$lock){
    if(!$Stop){Write-Host 'Already running. Check server-status.log.';return}
    [IO.File]::WriteAllText($stopFile,'stop')
    for($i=0;$i -lt 240;$i++){
        Start-Sleep 1
        $lock=Get-LumiLock
        if($lock){break}
    }
    if(!$lock){throw 'Timed out. Inspect server-status.log.'}
    if((Get-Content $log -Tail 1) -match 'Stopped\.$' -and !(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)){
        $lock.Dispose();Write-Host 'Stopped.';return
    }
}
$manage=$false
$clean=$false
try{
    $listener=Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
    if(Test-Path $stateFile){
        $state=Get-Content $stateFile -Raw|ConvertFrom-Json
        $server=Get-OwnedChild $state.apiId $state.apiTicks 'api'
        $tunnel=Get-OwnedChild $state.tunnelId $state.tunnelTicks 'tunnel'
        if($server){$runId=$state.instance}
    }
    if($listener -and (!$server -or $listener.OwningProcess -ne $server.Id -or $listener.LocalAddress -ne '127.0.0.1')){throw 'Unknown listener on player port.'}
    if($server -and !$Stop -and !(Test-LumiHealth $local)){throw 'Cannot confirm API instance.'}
    $manage=$true
    if(!$Stop){
        if(Test-Path $stopFile){Remove-Item -LiteralPath $stopFile}
        if(!$server){
            if($tunnel){$null=Set-LumiOffline;Stop-LumiChild $tunnel;$tunnel=$null}
            Report "Starting player API on port $Port"
            if(!(Test-Path "$root\AdminRemote\api\Lumi.Api.dll")){throw 'Missing published server.'}
            $server=Start-LumiApi
            Save-LumiState
            if(!(Wait-LumiHealth $local)){throw 'Local API unavailable.'}
        }
        Report "API ready. PID $($server.Id)"
        Confirm-LumiAdmin
        Report 'Admin requires separate encrypted relay and Vercel Authentication.'
        $retries=0
        while(!$server.HasExited -and !(Test-Path $stopFile)){
            if(!$tunnel){
                $tunnelLog="$root\tunnel.log"
                if(Test-Path $tunnelLog){[IO.File]::WriteAllText($tunnelLog,'')}
                $tunnel=Start-Process $cloud -WindowStyle Hidden -PassThru -ArgumentList "tunnel --url $local --no-autoupdate --logfile $tunnelLog"
                Save-LumiState
            }
            $origin=$null
            for($i=0;$i -lt 45 -and !$tunnel.HasExited -and !(Test-Path $stopFile);$i++){
                $origin=Get-LumiOrigin
                if($origin){break}
                Start-Sleep 1
            }
            if(Test-Path $stopFile){break}
            if($origin -and (Wait-LumiHealth $origin)){
                Report "Tunnel verified. PID $($tunnel.Id)"
                $apiOk=Set-LumiStatus 'api' $origin
                $webOk=Set-LumiStatus 'web' $origin
                if($webOk){Report "READY $site"}else{Report 'Web ERROR. Check rules before retry.'}
                $retries=0
                $misses=0
                $retryAt=[DateTime]::UtcNow.AddMinutes(2)
                while(!$server.HasExited -and !$tunnel.HasExited -and !(Test-Path $stopFile)){
                    for($i=0;$i -lt 15 -and !$tunnel.HasExited -and !(Test-Path $stopFile);$i++){Start-Sleep 1}
                    if((Test-Path $stopFile) -or $tunnel.HasExited){break}
                    if(!(Test-LumiHealth $origin) -or (Get-LumiOrigin) -ne $origin){$misses++;if($misses -ge 3){break};continue}
                    $misses=0
                    Confirm-LumiAdmin
                    if([DateTime]::UtcNow -ge $retryAt){
                        if(!$apiOk){$apiOk=Set-LumiStatus 'api' $origin}
                        if(!$webOk){$webOk=Set-LumiStatus 'web' $origin;if($webOk){Report "READY $site"}}
                        $retryAt=[DateTime]::UtcNow.AddMinutes(2)
                    }
                }
            }
            if((Test-Path $stopFile) -or $server.HasExited){break}
            Report 'Tunnel interrupted. Switching dynamic routes to maintenance.'
            $null=Set-LumiOffline
            Stop-LumiChild $tunnel
            $tunnel=$null
            Save-LumiState
            $retries++
            $delay=[math]::Min(60,3*$retries)
            for($i=0;$i -lt $delay -and !(Test-Path $stopFile);$i++){Start-Sleep 1}
        }
    }
}finally{
    try{
        if($manage){
            Report 'Stopping dynamic routes before local processes...'
            $clean=Set-LumiOffline
            Stop-LumiChild $tunnel
            Stop-LumiChild $server
            if($clean){Report 'Stopped.'}else{Report 'Stopped locally. ERROR - verify Vercel routes before restarting.'}
        }
    }finally{$lock.Dispose()}
}
if(!$clean){exit 1}
