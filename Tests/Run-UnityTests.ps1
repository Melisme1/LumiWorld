param(
    [string]$UnityExe = 'C:/Program Files/Unity/Hub/Editor/6000.5.1f1/Editor/Unity.exe',
    [ValidateSet('EditMode', 'PlayMode', 'All')]
    [string]$Platform = 'All'
)
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $UnityExe)) {
    throw "Unity Editor not found at: $UnityExe"
}

$running = Get-Process -Name 'Unity' -ErrorAction SilentlyContinue
if ($running) {
    throw "Unity Editor is currently open (PID $($running.Id -join ', ')). Close Unity Editor to run batchmode tests, or run directly inside Unity via Window -> General -> Test Runner."
}

$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$outDir = Join-Path $projectRoot 'Temp/UnityTestResults'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

# PlayModeWorkflowTests uses EnterPlayMode/ExitPlayMode inside Assets/Tests/Editor, so EditMode runs both suites.
$platforms = if ($Platform -eq 'All') { @('EditMode') } else { @($Platform) }
$failures = 0

foreach ($p in $platforms) {
    $xml = Join-Path $outDir "$p.xml"
    $log = Join-Path $outDir "$p.log"
    Write-Host "Running Unity $p tests..." -ForegroundColor Cyan
    $proc = Start-Process -FilePath $UnityExe -ArgumentList @(
        '-batchmode', '-nographics', '-projectPath', $projectRoot,
        '-runTests', '-testPlatform', $p, '-testResults', $xml, '-logFile', $log
    ) -Wait -PassThru
    $exitCode = $proc.ExitCode
    if ($exitCode -ne 0) {
        $failures++
        Write-Host "[FAIL] Unity $p tests failed (exit $exitCode). See $log" -ForegroundColor Red
    } else {
        Write-Host "[PASS] Unity $p tests passed. Results: $xml" -ForegroundColor Green
    }
}

if ($failures -gt 0) { exit 1 }
Write-Host "ALL UNITY TEST RUNS PASSED." -ForegroundColor Green
