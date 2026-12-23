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
Check ($fn['Start-LumiApi'] -match "if\(\`$namedTunnel\)\{\s*\`$env:OriginGuard__Host='origin\.lumiworld\.id\.vn'") 'API guard enabled only with named tunnel'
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
if($fail){"FAILED $fail";exit 1}else{'ALL PASS'}
