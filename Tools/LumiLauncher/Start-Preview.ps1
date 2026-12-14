param([string]$Output='D:/LumiDeploy/StageC',[switch]$NoBrowser)
$ErrorActionPreference='Stop'
$Output=(Resolve-Path -LiteralPath $Output).Path
$cfg=Get-Content "$Output/config/feed.json" -Raw | ConvertFrom-Json
$port=([uri]$cfg.origin).Port
if(!$cfg.preview -or $port -notin 18421,18422,18423 -or $cfg.origin -ne "http://127.0.0.1:$port/"){throw 'Preview configuration required.'}
if(!(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)){
    $arg='serve "' + (Join-Path $Output 'feed') + '"'
    if($port -ne 18421){$arg+=" $port"}
    Start-Process "$Output/publisher/Release.exe" -WorkingDirectory $Output -WindowStyle Hidden -ArgumentList $arg -RedirectStandardOutput "$Output/preview.log" -RedirectStandardError "$Output/preview.err"
    Start-Sleep -Seconds 2
}
$res=Invoke-RestMethod "http://127.0.0.1:$port/channels/stable.json" -UseBasicParsing -TimeoutSec 5
if($res.signature -ne (Get-Content "$Output/feed/channels/stable.json" -Raw|ConvertFrom-Json).signature){throw 'Another store is active on this port.'}
if(!$NoBrowser -and (Test-Path "$Output/feed/tai-game/index.html")){Start-Process "http://127.0.0.1:$port/tai-game/"}
