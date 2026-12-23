param([string]$Path=(Join-Path $PSScriptRoot '..\..\..\database\scripts\share-vercel.ps1'))
# Runs the real share-vercel.ps1 -Stop against stand-in processes in a temporary folder.
# Nothing touches D:\LumiDeploy, the player port, Vercel or Cloudflare: the copy is pointed at the
# temporary folder, a free port and a fake routing tool. All .env values are fake test values.
$ErrorActionPreference='Stop'
$fail=0
function Check($ok,$name){ if($ok){"PASS $name"}else{"FAIL $name";$script:fail++} }
$utf8=[Text.UTF8Encoding]::new($false)
$T=Join-Path $env:TEMP ('lumi-stop-test-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$root="$T\deploy"
$port=18999
$script:started=@()
$job=$null
try{
    $null=New-Item -ItemType Directory "$T\scripts","$T\tools","$root\AdminRemote\api","$T\sleeper"
    # A stand-in for the API and the tunnel: a program that only waits until it is stopped.
    [IO.File]::WriteAllText("$T\sleeper\sleeper.csproj",'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net9.0</TargetFramework><RollForward>Major</RollForward></PropertyGroup></Project>')
    [IO.File]::WriteAllText("$T\sleeper\Program.cs",'System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);')
    # Build from the temporary folder so a global.json of the calling folder cannot pick another SDK.
    Push-Location $T
    $ErrorActionPreference='Continue'
    try{$build=& dotnet build "$T\sleeper" -o "$T\sleeper\out" --nologo -v q 2>&1;$code=$LASTEXITCODE}
    finally{$ErrorActionPreference='Stop';Pop-Location}
    if($code){throw "sleeper build failed: $build"}
    foreach($f in 'sleeper.exe','sleeper.dll','sleeper.runtimeconfig.json'){Copy-Item "$T\sleeper\out\$f" "$T\tools\"}
    Rename-Item "$T\tools\sleeper.exe" 'cloudflared.exe'
    Copy-Item "$T\sleeper\out\sleeper.dll" "$root\AdminRemote\api\Lumi.Api.dll"
    Copy-Item "$T\sleeper\out\sleeper.runtimeconfig.json" "$root\AdminRemote\api\Lumi.Api.runtimeconfig.json"
    # Fake routing tool: records each call and only whether an origin secret was present, never its value.
    [IO.File]::WriteAllText("$T\fake-node.cmd","@echo off`r`nif defined LUMI_ORIGIN_SECRET (echo %2 %3 secret=yes>>`"$T\routes.txt`") else (echo %2 %3 secret=no>>`"$T\routes.txt`")`r`nexit /b 0`r`n")

    $src=[IO.File]::ReadAllText((Resolve-Path $Path))
    $copy=$src.Replace("if(`$Port -ne 18080 -or [IO.Path]::GetFullPath(`$ServerDir) -ne 'D:\Lumi\src\Lumi.Api'){throw 'Unexpected server or port.'}",'').
        Replace("`$root='D:\LumiDeploy'","`$root='$root'").
        Replace("`$node='C:\Program Files\nodejs\node.exe'","`$node='$T\fake-node.cmd'")
    # Never run the copy unless it is fully isolated: a missed replacement would stop the real server.
    $isolated=$copy -notmatch 'D:\\LumiDeploy' -and $copy -notmatch 'nodejs\\node\.exe' -and $copy -notmatch '18080 -or' -and
        $copy.Contains("`$root='$root'") -and $copy.Contains("`$node='$T\fake-node.cmd'")
    Check $isolated 'test copy points only at the temporary folder'
    if(!$isolated){throw 'Test copy is not isolated. Nothing was run.'}
    [IO.File]::WriteAllText("$T\scripts\share-vercel.ps1",$copy,$utf8)

    function Start-StandIns {
        # Record each stand-in as soon as it starts, so cleanup stops it even if the next start fails.
        $api=Start-Process dotnet -ArgumentList "$root\AdminRemote\api\Lumi.Api.dll" -WindowStyle Hidden -PassThru
        $script:started+=$api
        $quick="tunnel --url http://127.0.0.1:$port --no-autoupdate --logfile $root\tunnel.log"
        $tun=Start-Process "$T\tools\cloudflared.exe" -ArgumentList $quick -WindowStyle Hidden -PassThru
        $script:started+=$tun
        Start-Sleep -Milliseconds 800
        $state=@{instance='0123456789abcdef0123456789abcdef';apiId=$api.Id;apiTicks=$api.StartTime.ToUniversalTime().Ticks.ToString();
            tunnelId=$tun.Id;tunnelTicks=$tun.StartTime.ToUniversalTime().Ticks.ToString()}
        [IO.File]::WriteAllText("$root\player-session.json",($state|ConvertTo-Json -Compress))
        return @($api,$tun)
    }
    function Invoke-Share([string[]]$extra,[int]$waitMs=120000) {
        $psi=[Diagnostics.ProcessStartInfo]::new('powershell.exe',"-NoProfile -ExecutionPolicy Bypass -File `"$T\scripts\share-vercel.ps1`" -Port $port $($extra -join ' ')")
        $psi.UseShellExecute=$false;$psi.RedirectStandardOutput=$true;$psi.RedirectStandardError=$true;$psi.CreateNoWindow=$true
        $p=[Diagnostics.Process]::Start($psi)
        $o=$p.StandardOutput.ReadToEndAsync();$e=$p.StandardError.ReadToEndAsync()
        if(!$p.WaitForExit($waitMs)){$p.Kill();throw 'share-vercel.ps1 did not finish'}
        return [pscustomobject]@{code=$p.ExitCode;text=$o.Result+$e.Result}
    }
    function Set-FakeEnv([string]$text){
        if(Test-Path "$T\.env"){Remove-Item "$T\.env"}
        if($text){[IO.File]::WriteAllText("$T\.env",$text)}
        if(Test-Path "$T\routes.txt"){Remove-Item "$T\routes.txt"}
    }

    # 1. Main window gone, .env half-edited (token, no secret): -Stop still stops both processes.
    $cases=@(
        @('token without secret',"CLOUDFLARE_TUNNEL_TOKEN=fake-token`n"),
        @('short secret',"CLOUDFLARE_TUNNEL_TOKEN=fake-token`nLUMI_ORIGIN_SECRET=short`n"),
        @('wrong site',"LUMI_PUBLIC_SITE=https://lumiworld.id.vn/`n")
    )
    foreach($case in $cases){
        Set-FakeEnv $case[1]
        $kids=Start-StandIns
        $r=Invoke-Share @('-Stop')
        $kids|ForEach-Object{$_.Refresh()}
        $routes=if(Test-Path "$T\routes.txt"){[IO.File]::ReadAllLines("$T\routes.txt")}else{@()}
        Check ($r.code -eq 0 -and $kids[0].HasExited -and $kids[1].HasExited) "-Stop with $($case[0]): API and tunnel stopped (exit $($r.code))"
        Check (($routes -join '|') -ceq 'offline web secret=no|offline api secret=no') "-Stop with $($case[0]): routes set to maintenance without secret"
        Check ((Get-Content "$root\server-status.log" -Tail 1) -match 'Stopped\.$') "-Stop with $($case[0]): log ends with Stopped."
    }

    # 2. Unreadable .env (held open exclusively): -Stop still works.
    Set-FakeEnv "CLOUDFLARE_TUNNEL_TOKEN=fake-token`n"
    $kids=Start-StandIns
    $held=[IO.File]::Open("$T\.env",'Open','ReadWrite','None')
    try{$r=Invoke-Share @('-Stop')}finally{$held.Dispose()}
    $kids|ForEach-Object{$_.Refresh()}
    Check ($r.code -eq 0 -and $kids[0].HasExited -and $kids[1].HasExited) '-Stop with unreadable .env: API and tunnel stopped'

    # 3. Starting with the same incomplete .env is still refused before anything starts or changes.
    Set-FakeEnv "CLOUDFLARE_TUNNEL_TOKEN=fake-token`n"
    $r=Invoke-Share @()
    Check ($r.code -ne 0 -and $r.text -match 'Named tunnel needs LUMI_ORIGIN_SECRET' -and !(Test-Path "$T\routes.txt")) 'start with token but no secret is refused, routes untouched'
    Set-FakeEnv "LUMI_PUBLIC_SITE=https://evil.example`n"
    $r=Invoke-Share @()
    Check ($r.code -ne 0 -and $r.text -match 'Unexpected public site' -and !(Test-Path "$T\routes.txt")) 'start with unknown site is refused, routes untouched'

    # 4. Main window still running (holds the lock): -Stop asks it to stop and waits, even with a bad .env.
    Set-FakeEnv "CLOUDFLARE_TUNNEL_TOKEN=fake-token`n"
    if(Test-Path "$root\stop.request"){Remove-Item "$root\stop.request"}
    $lock=[IO.File]::Open("$root\share.lock",'OpenOrCreate','ReadWrite','None')
    $job=Start-Job -ScriptBlock {param($T,$port) & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$T\scripts\share-vercel.ps1" -Port $port -Stop 2>&1 | ForEach-Object {"$_"}} -ArgumentList $T,$port
    try{
        $asked=$false
        for($i=0;$i -lt 60 -and !$asked;$i++){Start-Sleep -Milliseconds 500;$asked=Test-Path "$root\stop.request"}
        Check $asked '-Stop with bad .env asks the running window to stop'
        # Simulated main window: finishes its own shutdown and releases the lock.
        [IO.File]::AppendAllText("$root\server-status.log","2026-01-01 00:00:00 Stopped.`r`n")
    }finally{$lock.Dispose()}
    $out=(Wait-Job $job -Timeout 60 | Receive-Job) -join "`n"
    Remove-Job $job -Force
    Check ($out -match 'Stopped\.') '-Stop waits for the running window and reports Stopped.'
}finally{
    # Only the processes this test started, through the handles it holds (no lookup by name or PID).
    foreach($p in $script:started){try{if($p -and !$p.HasExited){$p.Kill();$null=$p.WaitForExit(5000)}}catch{}}
    if($job){Stop-Job $job -ErrorAction SilentlyContinue;Remove-Job $job -Force -ErrorAction SilentlyContinue}
    Start-Sleep -Milliseconds 300
    Remove-Item -LiteralPath $T -Recurse -Force -ErrorAction SilentlyContinue
}
if($fail){"FAILED $fail";exit 1}else{'ALL PASS'}
