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
# Route checks always use the Vercel alias, which keeps working before and after the DNS move.
$webCheck='https://lumiworld-tanh.vercel.app'
$apiCheck='https://lumiworld-api-tanh.vercel.app'
# The custom domain is verified on its own; its state never changes the Vercel routes.
$domainCheck='https://lumiworld.id.vn'
$local="http://127.0.0.1:$Port"
$namedOrigin='https://origin.lumiworld.id.vn'
$quickArgs="tunnel --url $local --no-autoupdate --logfile $root\tunnel.log"
$namedArgs="tunnel --no-autoupdate --logfile $root\tunnel.log run"
# The named host is public: Vercel sends this secret header and the API refuses calls without it.
function Get-LumiOriginSecret {
    $value=Read-LumiSetting 'LUMI_ORIGIN_SECRET'
    if($value -cnotmatch '^[A-Za-z0-9_-]{32,256}$'){throw 'Named tunnel needs LUMI_ORIGIN_SECRET (32+ URL-safe characters) in .env.'}
    return $value
}
function Resolve-LumiConfig([switch]$ForStop) {
    # Starting requires a complete, valid .env. Stopping must work while .env is being edited,
    # incomplete or unreadable: it only sets maintenance routes, which never carry the secret.
    try{
        $s=Read-LumiSetting 'LUMI_PUBLIC_SITE'
        if(!$s){$s=$siteHosts[0]}
        if($s -cnotin $siteHosts){throw 'Unexpected public site.'}
        # A named tunnel runs only when the local .env provides its token; otherwise keep the Quick Tunnel.
        $named=[bool](Read-LumiSetting 'CLOUDFLARE_TUNNEL_TOKEN')
        if($named){$null=Get-LumiOriginSecret}
        return @{site=$s;named=$named}
    }catch{
        if(!$ForStop){throw}
        return @{site=$siteHosts[0];named=$false}
    }
}
$config=Resolve-LumiConfig -ForStop:$Stop
$site=$config.site
$namedTunnel=$config.named
$siteAliases=@($siteHosts | Where-Object {$_ -cne $site})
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
        # Only the routing tool receives the secret, only for the named host, only for this call.
        if($origin -ceq $namedOrigin){$env:LUMI_ORIGIN_SECRET=Get-LumiOriginSecret}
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
    finally {$env:LUMI_VERIFIED_ORIGIN=$null;$env:LUMI_ORIGIN_SECRET=$null}
    return $false
}
function Set-LumiOffline {
    $webOff=Set-LumiStatus 'web' ''
    $apiOff=Set-LumiStatus 'api' ''
    return ($webOff -and $apiOff)
}
function Test-LumiHealth([string]$url) {
    try {
        $headers=@{}
        if($url -ceq $namedOrigin){$headers['X-Lumi-Origin']=Get-LumiOriginSecret}
        $r=Invoke-RestMethod "$url/health?check=$([guid]::NewGuid().ToString('N'))" -Headers $headers -UseBasicParsing -MaximumRedirection 0 -TimeoutSec 5
        return ($r.status -eq 'ok' -and $r.instance -ceq $runId)
    }catch{return $false}
}
function Test-LumiOriginGuard {
    # Proves locally, before the fixed host goes public, that this API refuses the named host without the secret.
    Add-Type -AssemblyName System.Net.Http
    $client=[Net.Http.HttpClient]::new()
    $client.Timeout=[TimeSpan]::FromSeconds(5)
    try{
        $send={param($secret)
            $req=[Net.Http.HttpRequestMessage]::new('GET',"$local/health?check=$([guid]::NewGuid().ToString('N'))")
            $req.Headers.Host='origin.lumiworld.id.vn'
            if($secret){$null=$req.Headers.TryAddWithoutValidation('X-Lumi-Origin',$secret)}
            $client.SendAsync($req).GetAwaiter().GetResult()
        }
        $denied=& $send ''
        if([int]$denied.StatusCode -ne 404){return $false}
        $allowed=& $send (Get-LumiOriginSecret)
        if([int]$allowed.StatusCode -ne 200){return $false}
        $body=$allowed.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
        return ($body.status -eq 'ok' -and $body.instance -ceq $runId)
    }catch{return $false}
    finally{$client.Dispose()}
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
function Set-LumiApiEnv {
        . (Join-Path $PSScriptRoot '_env.ps1')
        $env:CLOUDFLARE_TUNNEL_TOKEN=$null
        $env:LUMI_ORIGIN_SECRET=$null
        if (!$env:LUMI_JWT_KEY -or !$env:LUMI_APP_PASSWORD) {throw 'Missing API settings in local .env.'}
        # The API refuses shorter keys at startup (Program.cs); refuse here, before a running API is replaced.
        if ($env:LUMI_JWT_KEY.Length -lt 32) {throw 'LUMI_JWT_KEY in local .env must be at least 32 characters.'}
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
        # Guard the fixed public host only when the named tunnel runs; Quick Tunnel and localhost stay as before.
        $env:LUMI_ORIGIN_SECRET=$null
        if($namedTunnel){
            $env:OriginGuard__Host='origin.lumiworld.id.vn'
            $env:OriginGuard__Secret=Get-LumiOriginSecret
        }
        $env:Sessions__Enabled='true'
        $env:Demo__PreviewAds='false'
}
function Restore-LumiEnv($before) {
    # Keep the DB and API settings out of subsequent tunnel and Vercel CLI processes.
    foreach ($key in [Environment]::GetEnvironmentVariables().Keys) {
        if ($before[$key] -cne [Environment]::GetEnvironmentVariable($key)) {
            [Environment]::SetEnvironmentVariable($key, $before[$key], 'Process')
        }
    }
}
# Fingerprint of the settings an API gets from .env and this script: a keyed hash with a random salt,
# so the state file never holds a value. The run id and the listen URLs change on every start and are left out.
# Counted: every variable .env or this script sets, and every inherited variable the API reads as configuration
# (sections with "__" or ":", ASPNETCORE_, DOTNET_, LUMI_ and VNPAY_ names, top-level keys of the API's appsettings files
# such as AllowedHosts). Other inherited variables (PATH, TEMP...) are not.
# A file that cannot be read stops the check (before the running API is taken over), never a silent shorter list.
function Get-LumiConfigRoots {
    # The API runs in $ServerDir and reads its configuration there (content root), Production included.
    # Each file must hold one JSON object; anything else stops the check instead of giving a shorter list.
    $read={param($name)
        $json=Get-Content -LiteralPath (Join-Path $ServerDir $name) -Raw -ErrorAction Stop | ConvertFrom-Json
        if($json -isnot [Management.Automation.PSCustomObject]){throw "Cannot read API $name."}
        return @($json.PSObject.Properties.Name | Where-Object {![string]::IsNullOrWhiteSpace($_)})
    }
    $names=@(& $read 'appsettings.json')
    if(!$names.Count){throw 'Cannot read API appsettings.json.'}
    if(Test-Path -LiteralPath (Join-Path $ServerDir 'appsettings.Production.json')){$names+=@(& $read 'appsettings.Production.json')}
    return @($names | Sort-Object -Unique)
}
function Get-LumiEnvPrint($before, [string]$salt) {
    $after=[Environment]::GetEnvironmentVariables()
    $names=@($after.Keys) + @($before.Keys) | ForEach-Object {[string]$_} | Sort-Object -Unique
    $roots=@(Get-LumiConfigRoots)
    $config={param($key) $key.Contains('__') -or $key.Contains(':') -or $key -match '^(ASPNETCORE_|DOTNET_|LUMI_|VNPAY_)' -or $key -in $roots}
    $lines=foreach($key in ($names | Where-Object {$_ -cnotin 'Demo__Instance','Urls' -and ($after[$_] -cne $before[$_] -or (& $config $_))} | Sort-Object -CaseSensitive)){
        "$key=$($after[$key])"
    }
    $hmac=[Security.Cryptography.HMACSHA256]::new([Convert]::FromBase64String($salt))
    try{return [Convert]::ToBase64String($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))))}
    finally{$hmac.Dispose()}
}
function Get-LumiApiPrint([string]$salt) {
    $before=[Environment]::GetEnvironmentVariables()
    try{Set-LumiApiEnv;return Get-LumiEnvPrint $before $salt}
    finally{Restore-LumiEnv $before}
}
function Save-LumiLog([string]$name) {
    # Keep the previous run's log: api.log and tunnel.log are rewritten on every start, so move a non-empty one
    # to logs\<name>-<time>.log first. A failure here must never stop the server from starting.
    try {
        $path=Join-Path $root $name
        $file=Get-Item $path -ErrorAction SilentlyContinue
        if(!$file -or $file.Length -eq 0){return}
        $dir=Join-Path $root 'logs'
        New-Item -ItemType Directory -Force $dir | Out-Null
        $stamp=$file.LastWriteTime.ToString('yyyyMMdd-HHmmss')
        $target=Join-Path $dir ("{0}-{1}{2}" -f [IO.Path]::GetFileNameWithoutExtension($name),$stamp,[IO.Path]::GetExtension($name))
        if(Test-Path $target){$target=$target -replace '(\.[^.]+)$',("-"+[Guid]::NewGuid().ToString('N').Substring(0,6)+'$1')}
        Move-Item $path $target -ErrorAction Stop
    } catch { Report "log archive skipped for $name" }
    try {
        # Keep 30 days; only the files this archive names (api-, api.err, tunnel-, start- with a timestamp).
        Get-ChildItem (Join-Path $root 'logs') -File -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^(api|tunnel|start)-\d{8}-\d{6}(-[0-9a-f]{6})?\.(log|err)$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-30) } |
            Remove-Item -Force -ErrorAction SilentlyContinue
    } catch {}
}
function Start-LumiApi {
    $before = [Environment]::GetEnvironmentVariables()
    try {
        Set-LumiApiEnv
        $salt=New-Object byte[] 32
        $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
        try{$rng.GetBytes($salt)}finally{$rng.Dispose()}
        $script:apiSalt=[Convert]::ToBase64String($salt)
        $script:apiPrint=Get-LumiEnvPrint $before $apiSalt
        Save-LumiLog 'api.log'; Save-LumiLog 'api.err'
        Start-Process dotnet -WorkingDirectory $ServerDir -WindowStyle Hidden -ArgumentList "$root\AdminRemote\api\Lumi.Api.dll" -PassThru -RedirectStandardOutput "$root\api.log" -RedirectStandardError "$root\api.err"
    } finally {
        Restore-LumiEnv $before
    }
}
function Start-LumiAdmin {
    if((Test-Path "$root\AdminRemote\disabled") -or !(Test-Path "$root\AdminRemote\supervisor.mjs")){return}
    if($script:adminWorker -and !$script:adminWorker.HasExited){return}
    $before=[Environment]::GetEnvironmentVariables()
    try {
        . (Join-Path $PSScriptRoot '_env.ps1')
        $env:CLOUDFLARE_TUNNEL_TOKEN=$null
        $env:LUMI_ORIGIN_SECRET=$null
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
    $state=@{instance=$runId;apiId=$server.Id;apiTicks=$server.StartTime.ToUniversalTime().Ticks.ToString();tunnelId=0;tunnelTicks='';apiSalt=$apiSalt;apiPrint=$apiPrint}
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
    Save-LumiLog 'tunnel.log'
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
function Update-LumiDomainStatus {
    # READY for the domain only after its own /health answers with this instance. A failing domain
    # is reported when its state changes and never sends the Vercel links to maintenance.
    $ok=Test-LumiHealth $domainCheck
    if($ok -eq $script:domainReady){return}
    $script:domainReady=$ok
    if($ok){Report "READY domain $domainCheck (health verified)"}
    else{Report "Domain $domainCheck not verified (DNS, certificate or route). Vercel links stay online."}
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
            # These checks go through the Vercel links only; the custom domain is reported separately.
            if($apiOk -and $webOk -and !$ready){Report "READY Vercel links ($webCheck, $apiCheck)"}
            $ready=$apiOk -and $webOk
            if($ready){Update-LumiDomainStatus}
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
    $same=$false
    if($server -and !$Stop){
        # Read .env before taking charge: settings that cannot be read stop here and leave the running API alone.
        # An API left from an earlier run is adopted only if .env and this script would give it the same settings
        # now; an older state file without a fingerprint restarts it once.
        $salt=[string]$state.apiSalt
        $known=$salt -match '^[A-Za-z0-9+/]{43}=$'
        $print=Get-LumiApiPrint $(if($known){$salt}else{[Convert]::ToBase64String((New-Object byte[] 32))})
        $same=$known -and ([string]$state.apiPrint -ceq $print)
    }
    $manage=$true
    if(!$Stop){
        if(Test-Path $stopFile){Remove-Item -LiteralPath $stopFile}
        if($server){
            if($same){$script:apiSalt=$salt;$script:apiPrint=[string]$state.apiPrint}
            else{
                Report 'API settings changed since it started. Restarting the API.'
                if($tunnel){$null=Set-LumiOffline;Stop-LumiChild $tunnel;$tunnel=$null}
                Stop-LumiChild $server
                $server=$null
                $runId=[guid]::NewGuid().ToString('N')
            }
        }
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
        if($namedTunnel -and !(Test-LumiOriginGuard)){
            # An API adopted from a Quick Tunnel run has no guard. Never expose it on the fixed host.
            Report 'ERROR origin guard inactive. Stop and start LumiWorld again.'
            throw 'Origin guard inactive. Stop and start LumiWorld again.'
        }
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
