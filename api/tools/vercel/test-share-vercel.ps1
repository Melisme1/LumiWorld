param([string]$Script)
$ErrorActionPreference='Stop'
$fail=0
function Check($ok,$name){ if($ok){"PASS $name"}else{"FAIL $name";$script:fail++} }

$tokens=$null;$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile($Script,[ref]$tokens,[ref]$errors)
Check ($errors.Count -eq 0) 'share-vercel.ps1 parses'
$fn=@{}
foreach($f in $ast.FindAll({$args[0] -is [Management.Automation.Language.FunctionDefinitionAst]},$true)){$fn[$f.Name]=$f.Extent.Text}
foreach($n in 'Read-LumiSetting','Test-LumiTunnelMode','Start-LumiTunnel','Get-OwnedChild','Get-LumiOrigin'){Check $fn.ContainsKey($n) "function $n exists"}

# Read-LumiSetting reads one key from a fake .env (test values only).
$dir=Join-Path $env:TEMP ("lumi-share-test-"+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory $dir
try{
    $envFile=Join-Path $dir '.env'
    [IO.File]::WriteAllText($envFile,"LUMI_JWT_KEY=test-jwt`nCLOUDFLARE_TUNNEL_TOKEN = fake-token-123 `n# LUMI_PUBLIC_SITE=https://evil.example`nLUMI_PUBLIC_SITE=https://lumiworld.id.vn`n")
    Invoke-Expression $fn['Read-LumiSetting']
    Check ((Read-LumiSetting 'CLOUDFLARE_TUNNEL_TOKEN') -ceq 'fake-token-123') 'token key read and trimmed'
    Check ((Read-LumiSetting 'LUMI_PUBLIC_SITE') -ceq 'https://lumiworld.id.vn') 'commented line ignored'
    Check ((Read-LumiSetting 'MISSING') -eq '') 'missing key is empty'
    Check ((Read-LumiSetting 'LUMI.JWT_KEY') -eq '') 'key name is matched literally'
    $unlocked=$true; try{$s=[IO.File]::Open($envFile,'Open','ReadWrite','None');$s.Dispose()}catch{$unlocked=$false}
    Check $unlocked '.env is not left locked after reads'
    $envFile=Join-Path $dir 'none.env'
    Check ((Read-LumiSetting 'CLOUDFLARE_TUNNEL_TOKEN') -eq '') 'no .env means quick tunnel'
    # Origin secret: required format, read on demand only.
    Invoke-Expression $fn['Get-LumiOriginSecret']
    $envFile=Join-Path $dir 'secret.env'
    foreach($case in @(@('',$false),@('short',$false),@(('a'*31+' $x'),$false),@(('Ab9_-'*7),$true))){
        [IO.File]::WriteAllText($envFile,"LUMI_ORIGIN_SECRET=$($case[0])`n")
        $ok=$true; try{$v=Get-LumiOriginSecret; $ok=($v -ceq $case[0])}catch{$ok=$false}
        Check ($ok -eq $case[1]) "origin secret format check ($($case[0].Length) chars -> $($case[1]))"
    }
    # Start-up refuses an incomplete or wrong .env; -Stop never depends on it (fake test values only).
    Invoke-Expression $fn['Resolve-LumiConfig']
    $siteHosts=@('https://lumiworld-tanh.vercel.app','https://lumiworld.id.vn')
    $goodSecret='Ab9_-'*7
    $configCases=@(
        @('no .env', $null, $true, $siteHosts[0], $false),
        @('quick tunnel, domain site', "LUMI_PUBLIC_SITE=https://lumiworld.id.vn`n", $true, $siteHosts[1], $false),
        @('named tunnel with secret', "CLOUDFLARE_TUNNEL_TOKEN=fake`nLUMI_ORIGIN_SECRET=$goodSecret`n", $true, $siteHosts[0], $true),
        @('token without secret', "CLOUDFLARE_TUNNEL_TOKEN=fake`n", $false, $null, $null),
        @('token with short secret', "CLOUDFLARE_TUNNEL_TOKEN=fake`nLUMI_ORIGIN_SECRET=short`n", $false, $null, $null),
        @('site with trailing slash', "LUMI_PUBLIC_SITE=https://lumiworld.id.vn/`n", $false, $null, $null),
        @('unknown site', "LUMI_PUBLIC_SITE=https://evil.example`n", $false, $null, $null)
    )
    foreach($case in $configCases){
        $envFile=Join-Path $dir 'config.env'
        if(Test-Path -LiteralPath $envFile){Remove-Item -LiteralPath $envFile}
        if($null -ne $case[1]){[IO.File]::WriteAllText($envFile,$case[1])}
        $started=$null; try{$started=Resolve-LumiConfig}catch{}
        $startOk=($null -ne $started) -eq $case[2] -and (!$case[2] -or ($started.site -ceq $case[3] -and $started.named -eq $case[4]))
        Check $startOk "start config: $($case[0]) -> $(if($case[2]){'accepted'}else{'refused'})"
        $stopped=$null; try{$stopped=Resolve-LumiConfig -ForStop}catch{}
        Check ($null -ne $stopped -and $stopped.site -cin $siteHosts) "stop config never blocks: $($case[0])"
    }
    # An unreadable .env (held open by an editor or sync tool) blocks start-up but not -Stop.
    [IO.File]::WriteAllText($envFile,"CLOUDFLARE_TUNNEL_TOKEN=fake`n")
    $held=[IO.File]::Open($envFile,'Open','ReadWrite','None')
    try{
        $refused=$false; try{$null=Resolve-LumiConfig}catch{$refused=$true}
        Check $refused 'start config: unreadable .env -> refused'
        $stopped=$null; try{$stopped=Resolve-LumiConfig -ForStop}catch{}
        Check ($null -ne $stopped -and !$stopped.named) 'stop config never blocks: unreadable .env'
    }finally{$held.Dispose()}

    # The custom domain is READY only after its own health check, reported once per change.
    Invoke-Expression $fn['Update-LumiDomainStatus']
    $domainCheck='https://lumiworld.id.vn'
    $script:reports=@(); $script:probed=@(); $script:domainUp=$false; $script:domainReady=$null
    function Report([string]$text){$script:reports+=$text}
    function Test-LumiHealth([string]$url){$script:probed+=$url; return $script:domainUp}
    Update-LumiDomainStatus; Update-LumiDomainStatus
    $script:domainUp=$true; Update-LumiDomainStatus; Update-LumiDomainStatus
    $script:domainUp=$false; Update-LumiDomainStatus
    Check (($probed | Select-Object -Unique) -ceq $domainCheck -and $probed.Count -eq 5) 'domain status probes only the domain health URL'
    Check ($reports.Count -eq 3 -and $reports[0] -match 'not verified' -and $reports[1] -ceq "READY domain $domainCheck (health verified)" -and $reports[2] -match 'Vercel links stay online') 'domain READY only after health, failures reported on change'
    Check ($fn['Watch-LumiTunnel'] -match 'Report "READY Vercel links' -and $fn['Watch-LumiTunnel'] -notmatch 'READY \$site') 'Vercel READY no longer claims the configured site'
    Check ($fn['Update-LumiDomainStatus'] -notmatch 'Set-Lumi(Status|Offline)') 'domain failure never changes Vercel routes'
}finally{Remove-Item -LiteralPath $dir -Recurse -Force}
Check ([IO.File]::ReadAllText($Script) -match '\$config=Resolve-LumiConfig -ForStop:\$Stop') 'script resolves settings through Resolve-LumiConfig'
foreach($n in 'Get-LumiOriginSecret','Test-LumiOriginGuard'){Check $fn.ContainsKey($n) "function $n exists"}
Check ($fn['Test-LumiHealth'] -match "if\(\`$url -ceq \`$namedOrigin\)\{\`$headers\['X-Lumi-Origin'\]") 'health adds secret only for the named host'
Check ($fn['Set-LumiStatus'] -match "if\(\`$origin -ceq \`$namedOrigin\)\{\`$env:LUMI_ORIGIN_SECRET=" -and $fn['Set-LumiStatus'] -match 'finally \{[^}]*\$env:LUMI_ORIGIN_SECRET=\$null') 'routing tool gets secret only for named host and it is cleared'
Check ($fn['Set-LumiApiEnv'] -match "if\(\`$namedTunnel\)\{\s*\`$env:OriginGuard__Host='origin\.lumiworld\.id\.vn'") 'API guard enabled only with named tunnel'
Check ($fn['Test-LumiOriginGuard'] -match "-ne 404" -and $fn['Test-LumiOriginGuard'] -match "-ne 200") 'guard self-test requires 404 without and 200 with secret'

# Owner patterns: both tunnel kinds are recognised, nothing else.
$root='D:\LumiDeploy';$local='http://127.0.0.1:18080'
$quickArgs="tunnel --url $local --no-autoupdate --logfile $root\tunnel.log"
$namedArgs="tunnel --no-autoupdate --logfile $root\tunnel.log run"
$exe='"D:\LumiDB\tools\cloudflared.exe" '
$owned={param($cmd) !($cmd -notlike "*$quickArgs*" -and $cmd -notlike "*$namedArgs")}
Check (& $owned ($exe+$quickArgs)) 'quick tunnel owned'
Check (& $owned ($exe+$namedArgs)) 'named tunnel owned'
Check (!(& $owned ($exe+'tunnel --url http://127.0.0.1:18082 --no-autoupdate'))) 'admin quick tunnel not owned'
Check (!(& $owned ($exe+$namedArgs+' --token x'))) 'token on command line not owned'
Check (!(& $owned ($exe+'tunnel run'))) 'other named tunnel not owned'
Check ($namedArgs -notmatch 'token') 'named arguments carry no token'
Check ($fn['Start-LumiTunnel'] -match '\$env:TUNNEL_TOKEN=\$token' -and $fn['Start-LumiTunnel'] -match 'finally\{\s*\$env:TUNNEL_TOKEN=\$null') 'token passed by env var and cleared'
Check ($fn['Start-LumiTunnel'] -notmatch 'Report|Write-Host|Add-Content') 'token path never logs'
$text=[IO.File]::ReadAllText($Script)
Check ($text -match "siteHosts=@\('https://lumiworld-tanh\.vercel\.app','https://lumiworld\.id\.vn'\)") 'exact site host list'
Check ($text -match "if\(\`$s -cnotin \`$siteHosts\)\{throw") 'site validated case-sensitively'
Check (([regex]::Matches($text,'\$env:CLOUDFLARE_TUNNEL_TOKEN=\$null')).Count -eq 2) 'token removed from API and admin child env'
Check (([regex]::Matches($text,'\$env:LUMI_ORIGIN_SECRET=\$null')).Count -ge 3) 'origin secret removed from child env'
Check ($text -match "if\(\`$namedTunnel -and !\(Test-LumiOriginGuard\)\)") 'named tunnel refuses an unguarded API'
# Adopting a running API: settings fingerprint is a salted keyed hash, stable, value-free, and ignores per-run keys.
foreach($n in 'Restore-LumiEnv','Get-LumiEnvPrint','Get-LumiApiPrint','Set-LumiApiEnv'){Check $fn.ContainsKey($n) "function $n exists"}
function Get-LumiConfigRoots {@('AllowedHosts','Logging')}
Invoke-Expression $fn['Restore-LumiEnv'];Invoke-Expression $fn['Get-LumiEnvPrint'];Invoke-Expression $fn['Get-LumiApiPrint']
$fake=@{LUMI_TEST_SITE='https://lumiworld.id.vn';LUMI_TEST_GUARD='fake-guard-value-0123456789';Demo__Instance='run1';Urls='http://127.0.0.1:1'}
function Set-LumiApiEnv { foreach($k in $fake.Keys){[Environment]::SetEnvironmentVariable($k,$fake[$k],'Process')} }
$salt=[Convert]::ToBase64String((1..32|%{[byte]$_}));$salt2=[Convert]::ToBase64String((32..63|%{[byte]$_}))
$p1=Get-LumiApiPrint $salt
Check ([string]::IsNullOrEmpty($env:LUMI_TEST_SITE) -and [string]::IsNullOrEmpty($env:Demo__Instance)) 'fingerprint leaves no API setting in this process'
Check ($p1 -ceq (Get-LumiApiPrint $salt)) 'same settings give the same fingerprint'
Check ($p1 -cne (Get-LumiApiPrint $salt2)) 'fingerprint depends on the salt'
Check ($p1 -notmatch 'lumiworld|fake-guard' -and $p1 -match '^[A-Za-z0-9+/]{43}=$') 'fingerprint holds no setting value'
$fake.Demo__Instance='run2';$fake.Urls='http://127.0.0.1:1;http://localhost:8080'
Check ($p1 -ceq (Get-LumiApiPrint $salt)) 'run id and listen URLs do not count'
$fake.LUMI_TEST_SITE='https://lumiworld-tanh.vercel.app'
Check ($p1 -cne (Get-LumiApiPrint $salt)) 'changed public site changes the fingerprint'
$fake.LUMI_TEST_SITE='https://lumiworld.id.vn';$fake.LUMI_TEST_GUARD='fake-guard-value-0123456780'
Check ($p1 -cne (Get-LumiApiPrint $salt)) 'changed guard setting changes the fingerprint'
$fake.Remove('LUMI_TEST_GUARD')
Check ($p1 -cne (Get-LumiApiPrint $salt)) 'removed setting changes the fingerprint'
Check ($fn['Save-LumiState'] -match 'apiSalt=\$apiSalt;apiPrint=\$apiPrint') 'state file keeps salt and fingerprint'
$env:LumiTest__Inherited='a'
$p2=Get-LumiApiPrint $salt;$env:LumiTest__Inherited='b'
Check ($p2 -cne (Get-LumiApiPrint $salt)) 'inherited API configuration (section__key) counts'
$env:LumiTest__Inherited=$null;$env:LUMITESTPLAIN='a';$p3=Get-LumiApiPrint $salt;$env:LUMITESTPLAIN='b'
Check ($p3 -ceq (Get-LumiApiPrint $salt)) 'other inherited variables (PATH, TEMP...) do not count'
$env:LUMITESTPLAIN=$null
foreach($k in 'RateLimit:PublicPerMinute','AllowedHosts'){
    [Environment]::SetEnvironmentVariable($k,'1','Process');$p4=Get-LumiApiPrint $salt
    [Environment]::SetEnvironmentVariable($k,'2','Process')
    Check ($p4 -cne (Get-LumiApiPrint $salt)) "inherited $k counts"
    [Environment]::SetEnvironmentVariable($k,$null,'Process')
}
Check ($fn['Get-LumiConfigRoots'] -match 'Join-Path \$ServerDir' -and $fn['Get-LumiConfigRoots'] -match "'appsettings\.json'" -and $fn['Get-LumiConfigRoots'] -match 'appsettings\.Production\.json') 'top-level keys come from the appsettings files of the API folder'
Check ($fn['Get-LumiConfigRoots'] -match '-ErrorAction Stop' -and $fn['Get-LumiConfigRoots'] -notmatch 'catch') 'unreadable appsettings.json fails the check instead of shortening it'
$T=Join-Path $env:TEMP ('lumi-roots-'+[guid]::NewGuid().ToString('N'))
$root="$T\deploy";$ServerDir="$T\server";Invoke-Expression $fn['Get-LumiConfigRoots']
$null=New-Item -ItemType Directory "$root\AdminRemote\api",$ServerDir -Force
# The published copy beside the DLL is not what the API reads; it must be ignored.
[IO.File]::WriteAllText("$root\AdminRemote\api\appsettings.json",'{"PublishedOnly":1}')
$failed=$false;try{$null=Get-LumiConfigRoots}catch{$failed=$true}
Check $failed 'missing appsettings.json in the API folder throws'
foreach($body in '{}','','   ','null','[]'){
    [IO.File]::WriteAllText("$ServerDir\appsettings.json",$body)
    $failed=$false;try{$null=Get-LumiConfigRoots}catch{$failed=$true}
    Check $failed "appsettings.json '$body' throws"
}
[IO.File]::WriteAllText("$ServerDir\appsettings.json",'{"AllowedHosts":"*","Jwt":{}}')
$got=@(Get-LumiConfigRoots)
Check (($got -join ',') -eq 'AllowedHosts,Jwt') 'top-level names come from the folder the API runs in, not the published copy'
[IO.File]::WriteAllText("$ServerDir\appsettings.Production.json",'{"Sessions":{},"Jwt":{}}')
$got=@(Get-LumiConfigRoots)
Check (($got -join ',') -eq 'AllowedHosts,Jwt,Sessions') 'appsettings.Production.json names are added once'
foreach($body in '','   ','null','[]'){
    [IO.File]::WriteAllText("$ServerDir\appsettings.Production.json",$body)
    $failed=$false;try{$null=Get-LumiConfigRoots}catch{$failed=$true}
    Check $failed "appsettings.Production.json '$body' throws"
}
[IO.File]::WriteAllText("$ServerDir\appsettings.Production.json",'{}')
Check ((@(Get-LumiConfigRoots) -join ',') -eq 'AllowedHosts,Jwt') 'empty Production object is accepted'
[IO.File]::WriteAllText("$ServerDir\appsettings.Production.json",'{not json')
$failed=$false;try{$null=Get-LumiConfigRoots}catch{$failed=$true}
Check $failed 'unreadable appsettings.Production.json throws'
Remove-Item -LiteralPath $T -Recurse -Force
function Get-LumiConfigRoots {@('AllowedHosts','Logging')}
# VNPay settings read straight from the environment (VnPay.cs) count even when inherited.
$env:VNPAY_TMN_CODE='a';$p5=Get-LumiApiPrint $salt;$env:VNPAY_TMN_CODE='b'
Check ($p5 -cne (Get-LumiApiPrint $salt)) 'inherited VNPAY_ settings count'
$env:VNPAY_TMN_CODE=$null
# A JWT key the API would refuse stops the check before a running API is replaced.
$jwtEnv=$fn['Set-LumiApiEnv'].Replace(". (Join-Path `$PSScriptRoot '_env.ps1')",'')
Check ($jwtEnv -cne $fn['Set-LumiApiEnv'] -and $jwtEnv -match 'LUMI_JWT_KEY\.Length -lt 32') 'Set-LumiApiEnv checks the JWT key length'
$Port=1;$namedTunnel=$false;$local='http://127.0.0.1:1';$site='https://lumiworld.id.vn';$siteAliases=@();$runId='0'
foreach($n in 31,32){
    $before=[Environment]::GetEnvironmentVariables()
    $env:LUMI_JWT_KEY='k'*$n;$env:LUMI_APP_PASSWORD='fake';$failed=$false
    try{Invoke-Expression $jwtEnv;Set-LumiApiEnv}catch{$failed=$true}finally{Restore-LumiEnv $before}
    Check ($failed -eq ($n -lt 32)) "JWT key of $n characters $(if($n -lt 32){'refused'}else{'accepted'})"
}
Check ([string]::IsNullOrEmpty($env:LUMI_JWT_KEY)) 'JWT test leaves no key in this process'
function Set-LumiApiEnv { foreach($k in $fake.Keys){[Environment]::SetEnvironmentVariable($k,$fake[$k],'Process')} }
function Get-LumiConfigRoots {@('AllowedHosts','Logging')}
$take=$text.IndexOf('$manage=$true');$read=$text.IndexOf('$print=Get-LumiApiPrint')
Check ($read -gt 0 -and $read -lt $take) '.env is read before the running API is taken over'
Check ($text -match "if\(\`$same\)\{" -and $text -match "Report 'API settings changed since it started\. Restarting the API\.'") 'adopt only an API with the same settings'
Check ($text -match '\$salt -match .\^\[A-Za-z0-9\+/\]\{43\}=\$.') 'old state without fingerprint restarts once'
if($fail){"FAILED $fail";exit 1}else{'ALL PASS'}
