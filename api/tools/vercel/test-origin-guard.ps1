param([string]$Dll,[string]$Script)
$ErrorActionPreference='Stop'
$port=18190
if(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue){throw "port $port busy"}
$runId=[guid]::NewGuid().ToString('N')
# Test-only values generated for this run.
$secret=[Convert]::ToBase64String($($b=New-Object byte[] 32;[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b);$b)).TrimEnd('=').Replace('+','-').Replace('/','_')
$envs=@{ASPNETCORE_ENVIRONMENT='Testing';Urls="http://127.0.0.1:$port";ConnectionStrings__Lumi='Host=localhost;Port=5432;Database=lumi_test;Username=lumi_app;Password=1234';
  Jwt__Key='test-only-key-0123456789abcdef0123456789';Demo__Instance=$runId;OriginGuard__Host='origin.lumiworld.id.vn';OriginGuard__Secret=$secret}
foreach($k in $envs.Keys){[Environment]::SetEnvironmentVariable($k,$envs[$k],'Process')}
$p=Start-Process dotnet -ArgumentList "`"$Dll`"" -WorkingDirectory (Split-Path $Dll) -PassThru -WindowStyle Hidden -RedirectStandardOutput "$env:TEMP\e2e-guard.out" -RedirectStandardError "$env:TEMP\e2e-guard.err"
foreach($k in $envs.Keys){[Environment]::SetEnvironmentVariable($k,$null,'Process')}
$fail=0
function Check($ok,$name){ if($ok){"PASS $name"}else{"FAIL $name";$script:fail++} }
try{
  for($i=0;$i -lt 60;$i++){try{$h=Invoke-RestMethod "http://127.0.0.1:$port/health" -TimeoutSec 2;if($h.status -eq 'ok'){break}}catch{};Start-Sleep -Milliseconds 500}
  Check ($h.instance -ceq $runId) 'API up on test port, localhost works without secret'
  # Load the real script functions.
  $ast=[Management.Automation.Language.Parser]::ParseFile($Script,[ref]$null,[ref]$null)
  foreach($f in $ast.FindAll({$args[0] -is [Management.Automation.Language.FunctionDefinitionAst]},$true)){ if($f.Name -in 'Test-LumiOriginGuard'){ . ([scriptblock]::Create($f.Extent.Text)) } }
  $local="http://127.0.0.1:$port"
  function Get-LumiOriginSecret { $script:secretForTest }
  $script:secretForTest=$secret
  Check (Test-LumiOriginGuard) 'script self-test passes against guarded API (404 without, 200 with secret)'
  $script:secretForTest='x'*43
  Check (!(Test-LumiOriginGuard)) 'script self-test fails with a wrong secret'
  # Raw HTTP with forged forwarding headers on the named host.
  Add-Type -AssemblyName System.Net.Http
  $c=[Net.Http.HttpClient]::new()
  $r=[Net.Http.HttpRequestMessage]::new('GET',"$local/api/v1/site/info"); $r.Headers.Host='origin.lumiworld.id.vn'
  $null=$r.Headers.TryAddWithoutValidation('X-Forwarded-For','127.0.0.1'); $null=$r.Headers.TryAddWithoutValidation('CF-Connecting-IP','127.0.0.1')
  Check ([int]$c.SendAsync($r).Result.StatusCode -eq 404) 'named host with forged forwarding headers and no secret -> 404'
  $r=[Net.Http.HttpRequestMessage]::new('GET',"$local/api/v1/site/info"); $r.Headers.Host='origin.lumiworld.id.vn'; $null=$r.Headers.TryAddWithoutValidation('X-Lumi-Origin',$secret)
  Check ([int]$c.SendAsync($r).Result.StatusCode -eq 200) 'named host with secret reaches player API'
  $r=[Net.Http.HttpRequestMessage]::new('GET',"$local/api/v1/worlds/regions"); $r.Headers.Host='origin.lumiworld.id.vn'; $null=$r.Headers.TryAddWithoutValidation('X-Lumi-Origin',$secret)
  Check ([int]$c.SendAsync($r).Result.StatusCode -in 401,404) 'regions not served (no route; 401 is the auth gate of the group)'
  $c.Dispose()
  $log=(Get-Content "$env:TEMP\e2e-guard.out","$env:TEMP\e2e-guard.err" -Raw -ErrorAction SilentlyContinue) -join ''
  Check ($log -notmatch [regex]::Escape($secret)) 'secret never appears in server output'
}finally{
  if(!$p.HasExited){$p.Kill();$null=$p.WaitForExit(8000)}
  Remove-Item "$env:TEMP\e2e-guard.out","$env:TEMP\e2e-guard.err" -ErrorAction SilentlyContinue
}
if($fail){"FAILED $fail";exit 1}else{'ALL PASS'}
