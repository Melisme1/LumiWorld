param(
    [string]$ServerDir = 'D:\Lumi\src\Lumi.Api',
    [int]$Port = 18080,
    [switch]$Stop
)
$ErrorActionPreference='Stop'
if($Port -ne 18080 -or [IO.Path]::GetFullPath($ServerDir) -ne 'D:\Lumi\src\Lumi.Api'){throw 'Unexpected server or port.'}
$root='D:\LumiDeploy'
$envFile=Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
function Read-LumiSetting([string]$name) {
    # Read one key only. Never load, print or log the other local secrets here.
    if(!(Test-Path -LiteralPath $envFile)){return ''}
    # ReadAllLines closes the file at once; a long-running monitor must never keep .env locked.
    foreach($line in [IO.File]::ReadAllLines($envFile)){
        if($line -match "^\s*$([regex]::Escape($name))\s*=\s*(.*?)\s*$"){return $Matches[1]}
    }
    return ''
}
# Exact public website hosts. Both stay valid while players move from the Vercel link to the domain.
$siteHosts=@('https://lumiworld-tanh.vercel.app','https://lumiworld.id.vn')
$site=Read-LumiSetting 'LUMI_PUBLIC_SITE'
if(!$site){$site=$siteHosts[0]}
if($site -cnotin $siteHosts){throw 'Unexpected public site.'}
$siteAliases=@($siteHosts | Where-Object {$_ -cne $site})
# Route checks always use the Vercel alias, which keeps working before and after the DNS move.
$webCheck='https://lumiworld-tanh.vercel.app'
$apiCheck='https://lumiworld-api-tanh.vercel.app'
$local="http://127.0.0.1:$Port"
# A named tunnel runs only when the local .env provides its token; otherwise keep the Quick Tunnel.
$namedTunnel=[bool](Read-LumiSetting 'CLOUDFLARE_TUNNEL_TOKEN')
$namedOrigin='https://origin.lumiworld.id.vn'
$quickArgs="tunnel --url $local --no-autoupdate --logfile $root\tunnel.log"
$namedArgs="tunnel --no-autoupdate --logfile $root\tunnel.log run"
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
    # Logging must never stop the tunnel monitor or interrupt recovery.
    for($attempt=0;$attempt -lt 3;$attempt++){
        try{
            [IO.File]::AppendAllText($log, $line + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
            break
        }catch{
            if($attempt -eq 2){Write-Warning "Cannot append server-status.log. See start.log." -WarningAction Continue}
            else{Start-Sleep -Milliseconds 100}
        }
    }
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
    # A new Quick Tunnel name may still be negatively cached after registration.
    $remote=$url -ne $local
    $seconds=if($remote){150}else{30}
    $deadline=[DateTime]::UtcNow.AddSeconds($seconds)
    $nextNotice=[DateTime]::UtcNow.AddSeconds(20)
    while([DateTime]::UtcNow -lt $deadline){
        if((Test-Path $stopFile) -or $server.HasExited -or ($tunnel -and $tunnel.HasExited)){break}
        if(Test-LumiHealth $url){return $true}
        if($remote -and [DateTime]::UtcNow -ge $nextNotice){
            Report 'Waiting for tunnel DNS and verified API health.'
            $nextNotice=[DateTime]::UtcNow.AddSeconds(30)
        }
        Start-Sleep -Seconds 2
    }
    return $false
}
function Start-LumiApi {
    $before = [Environment]::GetEnvironmentVariables()
    try {
        . (Join-Path $PSScriptRoot '_env.ps1')
        $env:CLOUDFLARE_TUNNEL_TOKEN=$null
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
        $env:AdminPortal__Web=$site
        $env:AdminPortal__WebAliases=($siteAliases -join ',')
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
        $env:CLOUDFLARE_TUNNEL_TOKEN=$null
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
    # Windows can reuse the saved PID after reboot, including for a protected service.
    # Never adopt or stop a process whose start time cannot be verified.
    if(!$p){return}
    $started=$p.StartTime
    if($null -eq $started -or $started.ToUniversalTime().Ticks.ToString() -ne $ticks){return}
    $cmd=(Get-CimInstance Win32_Process -Filter "ProcessId=$number").CommandLine
    if($kind -eq 'api'){
        if($p.ProcessName -ne 'dotnet' -or $cmd -notlike "*$root\AdminRemote\api\Lumi.Api.dll*"){throw 'Unexpected API owner.'}
    }elseif($p.Path -ne $cloud -or ($cmd -notlike "*$quickArgs*" -and $cmd -notlike "*$namedArgs")){throw 'Unexpected tunnel owner.'}
    return $p
}
function Test-LumiTunnelMode($p) {
    # A tunnel adopted from an earlier run must match the current mode (named or quick).
    $cmd=(Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)").CommandLine
    return (($cmd -like "*$namedArgs") -eq $namedTunnel)
}
function Start-LumiTunnel {
    [IO.File]::WriteAllText("$root\tunnel.log",'')
    if(!$namedTunnel){
        return Start-Process $cloud -WindowStyle Hidden -PassThru -ArgumentList $quickArgs
    }
    # cloudflared reads TUNNEL_TOKEN itself; keep the token off the command line and out of every log.
    $token=Read-LumiSetting 'CLOUDFLARE_TUNNEL_TOKEN'
    if(!$token){throw 'Named tunnel token missing.'}
    try{
        $env:TUNNEL_TOKEN=$token
        return Start-Process $cloud -WindowStyle Hidden -PassThru -ArgumentList $namedArgs
    }finally{
        $env:TUNNEL_TOKEN=$null
        $token=$null
    }
}
function Stop-LumiChild($p) {
    if($p -and !$p.HasExited){$p.Kill();if(!$p.WaitForExit(8000)){throw 'Child still running.'}}
}
function Get-LumiOrigin {
    # The named tunnel has a fixed hostname; Wait-LumiHealth still proves it reaches this instance.
    if($namedTunnel){return $namedOrigin}
    $path="$root\tunnel.log"
    if(Test-Path $path){
        $match=Select-String -LiteralPath $path -ErrorAction SilentlyContinue -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' | Select-Object -First 1
        if($match){return $match.Matches[0].Value}
    }
}
function Watch-LumiTunnel([string]$origin) {
    $apiOk=$false
    $webOk=$false
    $ready=$false
    $misses=0
    $retryAt=[DateTime]::MinValue
    while(!$server.HasExited -and !$tunnel.HasExited -and !(Test-Path $stopFile)){
        if([DateTime]::UtcNow -ge $retryAt){
            # A working tunnel alone does not guarantee that Vercel left maintenance.
            if(!$apiOk -or !(Test-LumiHealth $apiCheck)){
                $apiOk=Set-LumiStatus 'api' $origin
            }
            if((Test-Path $stopFile) -or $server.HasExited -or $tunnel.HasExited){return}
            if(!$webOk -or !(Test-LumiHealth $webCheck)){
                $webOk=Set-LumiStatus 'web' $origin
            }
            if($apiOk -and $webOk -and !$ready){Report "READY $site"}
            $ready=$apiOk -and $webOk
            $retryAt=[DateTime]::UtcNow.AddMinutes(2)
        }
        for($i=0;$i -lt 15 -and !$tunnel.HasExited -and !$server.HasExited -and !(Test-Path $stopFile);$i++){Start-Sleep 1}
        if((Test-Path $stopFile) -or $server.HasExited -or $tunnel.HasExited){return}
        # Probe the verified instance, independent of log rotation or file locks.
        if(!(Test-LumiHealth $origin)){
            $misses++
            if($misses -ge 3){return}
            continue
        }
        $misses=0
        Confirm-LumiAdmin
    }
}
function Invoke-LumiTunnelLoop {
    $retries=0
    while(!$server.HasExited -and !(Test-Path $stopFile)){
        try {
            if($tunnel -and !(Test-LumiTunnelMode $tunnel)){
                Report 'Tunnel mode changed. Restarting tunnel.'
                $null=Set-LumiOffline
                Stop-LumiChild $tunnel
                $script:tunnel=$null
                Save-LumiState
            }
            if(!$tunnel){
                $script:tunnel=Start-LumiTunnel
                Save-LumiState
            }
            $origin=$null
            for($i=0;$i -lt 45 -and !$tunnel.HasExited -and !(Test-Path $stopFile);$i++){
                $origin=Get-LumiOrigin
                if($origin){break}
                Start-Sleep 1
            }
            if($origin -and (Wait-LumiHealth $origin)){
                Report "Tunnel verified. PID $($tunnel.Id)"
                $retries=0
                Watch-LumiTunnel $origin
            }
        }catch{
            Report "Tunnel error ($($_.Exception.GetType().Name)). Retrying."
        }
        if((Test-Path $stopFile) -or $server.HasExited){break}
        Report 'Tunnel interrupted. Switching dynamic routes to maintenance.'
        $null=Set-LumiOffline
        try{
            Stop-LumiChild $tunnel
            $script:tunnel=$null
            Save-LumiState
        }catch{
            Report 'Could not finish tunnel cleanup. Will retry without starting a duplicate.'
        }
        $retries++
        $delay=[math]::Min(60,3*$retries)
        Report "Retrying tunnel in $delay seconds."
        for($i=0;$i -lt $delay -and !(Test-Path $stopFile);$i++){Start-Sleep 1}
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
        Invoke-LumiTunnelLoop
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
