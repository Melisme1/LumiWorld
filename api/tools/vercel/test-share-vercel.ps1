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
}finally{Remove-Item -LiteralPath $dir -Recurse -Force}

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
Check ($text -match "\`$site -cnotin \`$siteHosts") 'site validated case-sensitively'
Check (([regex]::Matches($text,'\$env:CLOUDFLARE_TUNNEL_TOKEN=\$null')).Count -eq 2) 'token removed from API and admin child env'
if($fail){"FAILED $fail";exit 1}else{'ALL PASS'}
