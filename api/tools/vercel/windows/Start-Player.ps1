$ErrorActionPreference='Stop'
try{$l=[IO.File]::Open("$PSScriptRoot\share.lock",'OpenOrCreate','ReadWrite','None');$l.Dispose()}
catch [IO.IOException]{Write-Host 'Server already managed. Check the status tab.';return}
# Keep the previous start.log/start.err in logs\ (share-vercel.ps1 keeps api.log and tunnel.log the same way); never block start.
foreach($n in 'start.log','start.err'){try{$f=Get-Item "$PSScriptRoot\$n" -ErrorAction SilentlyContinue;if($f -and $f.Length){$d="$PSScriptRoot\logs";New-Item -ItemType Directory -Force $d|Out-Null;$x=[IO.Path]::GetExtension($n);$to="$d\start-$($f.LastWriteTime.ToString('yyyyMMdd-HHmmss'))$x";if(Test-Path $to){$to=$to -replace '(\.[^.]+)$',("-"+[Guid]::NewGuid().ToString('N').Substring(0,6)+'$1')};Move-Item $f.FullName $to -ErrorAction Stop}}catch{Write-Host "Log archive skipped: $n"}}
$worker=Start-Process powershell.exe -WindowStyle Hidden -PassThru -WorkingDirectory $PSScriptRoot -ArgumentList '-NoProfile -ExecutionPolicy RemoteSigned -File D:\LumiDB\scripts\share-vercel.ps1' -RedirectStandardOutput "$PSScriptRoot\start.log" -RedirectStandardError "$PSScriptRoot\start.err"
# Must match the line share-vercel.ps1 writes once web and API answer through the Vercel links
# (test-tunnel-recovery.ps1 checks this against the real output). The domain is reported on its own line.
$readyPattern='READY Vercel links \('
Write-Host "Waiting for READY. Closing this window does not stop the service. Use Stop-LumiWorld.cmd."
for($i=0;$i -lt 180;$i++){
    if($worker.HasExited){Write-Host 'Startup failed. Check start.err and server-status.log.';exit 1}
    Start-Sleep 1
    try{$text=Get-Content "$PSScriptRoot\start.log" -Tail 10 -ErrorAction Stop}catch{continue}
    if($text -match $readyPattern){Write-Host 'READY - see status tab for each project.';return}
}
Write-Host 'Still starting or degraded. Inspect the status tab.'
