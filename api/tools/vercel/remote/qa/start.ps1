param([switch]$Stop,[switch]$Local)
$ErrorActionPreference='Stop'
$qa='D:/LumiDeploy/AdminQA/Remote'
$code='C:/Users/nguye/.codex/worktrees/admin-a01/LumiWorld/api/tools/vercel/remote'
$node='C:/Program Files/nodejs/node.exe'
$pidfile="$qa/children.txt"
if(Test-Path $pidfile){
 foreach($p in Get-Content $pidfile){
  $id,$ticks=$p.Split(':')
  $proc=Get-Process -Id $id -ErrorAction SilentlyContinue
  if($proc -and $proc.StartTime.ToUniversalTime().Ticks -eq [long]$ticks){$proc.Kill();$proc.WaitForExit()}
 }
}
if($Stop){return}
[IO.File]::WriteAllText($pidfile,'')
function Launch($app,$arguments,$file){
 $pr=Start-Process -WindowStyle Hidden -PassThru -FilePath $app -ArgumentList $arguments -WorkingDirectory "$qa/api" -RedirectStandardOutput "$qa/$file.out" -RedirectStandardError "$qa/$file.err"
 Add-Content $pidfile "$($pr.Id):$($pr.StartTime.ToUniversalTime().Ticks)"
}
function New-Key([int]$size,[switch]$Hex){
 $bytes=New-Object byte[] $size
 [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
 if($Hex){return [BitConverter]::ToString($bytes).Replace('-','').ToLowerInvariant()}
 return [Convert]::ToBase64String($bytes)
}
$bridge=New-Key 32
$target='http://127.0.0.1:18133'
if(!$Local){
 $log="$qa/qa-$([guid]::NewGuid().ToString('N')).log"
 Launch 'D:/LumiDB/tools/cloudflared.exe' "tunnel --url $target --no-autoupdate --logfile $log" tunnel
 for($i=0;$i -lt 55;$i++){
  Start-Sleep 1
  if((Test-Path $log) -and (Get-Content -Raw $log -ErrorAction SilentlyContinue) -match 'https://[a-z0-9-]+\.trycloudflare\.com'){$target=$Matches[0];break}
 }
 if($target -notlike 'https://*'){throw 'QA tunnel failed'}
}
$env:LUMI_ADMIN_LINK=@{target=$target;key=New-Key 32 -Hex;id=New-Key 16 -Hex;until=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()+3600000}|ConvertTo-Json -Compress
$env:LUMI_LOCAL_BRIDGE=$bridge
Launch $node "$code/relay.mjs --qa" relay
$env:LUMI_LOCAL_BRIDGE=$null
Launch $node "$code/qa-server.mjs" portal
$env:LUMI_ADMIN_LINK=$null
$lab='D:/LumiDeploy/AdminQA'
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}; $PSNativeCommandUseErrorActionPreference=$true;
$env:ConnectionStrings__Lumi="Host=127.0.0.1;Port=55484;Database=$env:PGDATABASE;Username=lumi_qa;Password=$env:PGPASSWORD;Options=-c role=lumi_app"
$env:PGPASSWORD=$null
$env:Sessions__Enabled='true'
$env:DOTNET_ENVIRONMENT=$env:ASPNETCORE_ENVIRONMENT='Testing'
$env:Demo__Instance=''
$env:Payments__VnPay__TmnCode='TESTTMN1'
$env:Payments__VnPay__HashSecret=New-Key 32
$env:Payments__VnPay__PaymentUrl='http://127.0.0.1:9/'
$env:Payments__VnPay__ApiUrl='http://127.0.0.1:9/'
$env:Payments__PublicBaseUrl='http://localhost:18130'
$env:Payments__ReconcileSeconds='3600'
$env:RateLimit__AuthPerMinute='100'
$env:AdminPortal__Enabled='true'
$env:AdminPortal__Web='http://localhost:18130'
$env:AdminPortal__Origin='http://127.0.0.1:18131'
$env:AdminPortal__Mode='Admin'
$env:Jwt__Key=New-Key 32
$env:AdminPortal__Key=New-Key 32
$env:AdminPortal__Bridge=$bridge
Launch dotnet 'Lumi.Api.dll --urls http://127.0.0.1:18132' admin
$env:AdminPortal__Key=$env:AdminPortal__Bridge=$null
$env:AdminPortal__Mode='Player'
$env:Jwt__Key=(Import-Clixml "$lab/key.xml").GetNetworkCredential().Password
$env:ASPNETCORE_WEBROOT='D:/LumiDeploy/AdminRemote/web/public'
Launch dotnet 'Lumi.Api.dll --urls http://127.0.0.1:18130' web
Start-Sleep 2
Get-NetTCPConnection -State Listen -LocalPort 18130,18131,18132,18133 -ErrorAction SilentlyContinue|Select-Object LocalAddress,LocalPort
