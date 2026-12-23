param([ValidateSet('Open','Status','API')][string]$View = 'Open')
$ErrorActionPreference = 'Stop'
$window = 'LumiWorldLogs'
$mutexPrefix = 'Local\LumiWorld.Logs.'

if ($View -eq 'Open') {
    # Use one named Terminal window. A second launch only replaces missing tabs.
    $tabs = @()
    foreach ($name in 'Status','API') {
        $existing = $null
        if ([Threading.Mutex]::TryOpenExisting($mutexPrefix + $name, [ref]$existing)) {
            $existing.Dispose()
        } else {
            $tabs += $name
        }
    }
    if (!$tabs.Count) { return }
    $ps = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
    $options = @('-w', $window)
    foreach ($name in $tabs) {
        if ($options.Count -gt 2) { $options += ';' }
        $options += @('new-tab','--title',"LumiWorld - $name",'--suppressApplicationTitle',
            '-d',$PSScriptRoot,$ps,'-NoLogo','-NoProfile','-ExecutionPolicy','RemoteSigned',
            '-File',$PSCommandPath,'-View',$name)
    }
    try {
        & wt.exe @options
        if ($LASTEXITCODE -eq 0) { return }
    } catch { Write-Warning $_.Exception.Message }
    # Fallback on machines without Windows Terminal.
    foreach ($name in $tabs) {
        Start-Process -FilePath $ps -WindowStyle Normal -WorkingDirectory $PSScriptRoot -ArgumentList (
            '-NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "{0}" -View {1}' -f $PSCommandPath,$name)
    }
    return
}

function Read-LumiHealth([string]$url) {
    try {
        $reply = Invoke-RestMethod -Uri "$url/health" -UseBasicParsing -TimeoutSec 4
        if ($reply.status -eq 'ok' -and $reply.instance) { return $reply.instance }
    } catch { }
}

function Show-LumiStatus {
    $localId = Read-LumiHealth 'http://127.0.0.1:18080'
    $localText = 'OFFLINE'
    $publicText = 'NOT CHECKED'
    $color = 'Yellow'
    if ($localId) {
        $localText = 'OK'
        $publicId = Read-LumiHealth 'https://lumiworld-tanh.vercel.app'
        if (!$publicId) { $publicText = 'UNAVAILABLE' }
        elseif ($publicId -ne $localId) { $publicText = 'DIFFERENT INSTANCE' }
        else { $publicText = 'OK'; $color = 'Green' }
    }
    # The domain is informational until DNS moves; the Vercel link above stays the readiness check.
    $domainText='NOT CHECKED'
    if($localId){
        $domainId=Read-LumiHealth 'https://lumiworld.id.vn'
        if(!$domainId){$domainText='UNAVAILABLE'}elseif($domainId -ne $localId){$domainText='DIFFERENT INSTANCE'}else{$domainText='OK'}
    }
    $apiText='OFFLINE'
    if($localId){
        $apiId=Read-LumiHealth 'https://lumiworld-api-tanh.vercel.app'
        if($apiId -eq $localId){$apiText='READY'}elseif($apiId){$apiText='ERROR'}
    }
    $admin='ERROR'
    try{
        $sso=& curl.exe --max-time 5 -s -D - -o NUL 'https://lumiworld-admin-tanh.vercel.app/admin/'
        if($sso -match '^location: https://vercel.com/(sso|login)'){
            $admin='OFFLINE'
            $file="$PSScriptRoot\AdminRemote\state.json"
            if($localId -and (Test-Path $file)){
                $state=Get-Content $file -Raw | ConvertFrom-Json
                if($state.instance -eq $localId -and ([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()-$state.at) -lt 95000){$admin=$state.state}
            }
        }
    }catch{}
    Write-Host "[$(Get-Date -Format HH:mm:ss)] Local: $localText | Web: $publicText | Domain: $domainText | API: $apiText | Admin: $admin" -ForegroundColor $color
}

$created = $false
$guard = [Threading.Mutex]::new($false, $mutexPrefix + $View, [ref]$created)
if (!$created) { $guard.Dispose(); return }
try {
    $Host.UI.RawUI.WindowTitle = "LumiWorld - $View"
    if ($View -eq 'Status') { $file = 'server-status.log'; $tail = 20 }
    else { $file = 'api.log'; $tail = 50 }
    $path = Join-Path $PSScriptRoot $file
    Write-Host "Following $file | Ctrl+C stops this viewer only." -ForegroundColor Cyan
    Write-Host "Last $tail lines may include a previous run. Waiting for new entries..." -ForegroundColor DarkGray
    $nextCheck = [datetime]::MinValue
    $offset = 0L
    $prefix = ''
    $pending = ''
    $first = $true
    while ($true) {
        # Open briefly with sharing. The API truncates api.log on every start.
        try {
            $stream = [IO.File]::Open($path,'Open','Read','ReadWrite,Delete')
            try {
                $bytes = New-Object byte[] 64
                $count = $stream.Read($bytes,0,$bytes.Length)
                $start = [BitConverter]::ToString($bytes,0,$count)
                if ($stream.Length -lt $offset -or !$start.StartsWith($prefix)) {
                    $offset = 0L
                    $pending = ''
                    Write-Host "--- $file restarted ---" -ForegroundColor Cyan
                }
                $prefix = $start
                $text = ''
                if ($stream.Length -gt $offset) {
                    if ($first) { $offset = [Math]::Max(0L,$stream.Length - 65536L) }
                    $stream.Position = $offset
                    $reader = [IO.StreamReader]::new($stream,[Text.Encoding]::UTF8,$true,4096,$true)
                    try { $text = $reader.ReadToEnd(); $offset = $stream.Position }
                    finally { $reader.Dispose() }
                }
            } finally { $stream.Dispose() }
            if ($text) {
                $lines = ($pending + $text) -split '\r?\n'
                $pending = $lines[-1]
                $from = 0
                if ($first) { $from = [Math]::Max(0,$lines.Count - 1 - $tail) }
                for ($i = $from; $i -lt $lines.Count - 1; $i++) { Write-Host $lines[$i] }
                if ($first) { Write-Host '--- LIVE ---' -ForegroundColor Cyan }
                $first = $false
            }
        } catch [IO.FileNotFoundException] {
            $offset = 0L
            $prefix = $pending = ''
        } catch [IO.IOException] { } # Writer is replacing the log. Retry next tick.
        if ($View -eq 'Status' -and [datetime]::UtcNow -ge $nextCheck) {
            $nextCheck = [datetime]::UtcNow.AddSeconds(20)
            Show-LumiStatus
        }
        Start-Sleep -Milliseconds 500
    }
} finally { $guard.Dispose() }
