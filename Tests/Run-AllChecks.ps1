param(
    [string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.5.1f1/Editor'
)
$ErrorActionPreference = 'Stop'

$suites = @(
    @{ Name = 'World';        Script = 'Tests\World\Run-WorldChecks.ps1' },
    @{ Name = 'Islands';      Script = 'Tests\Islands\Run-IslandChecks.ps1' },
    @{ Name = 'Disasters';    Script = 'Tests\Disasters\Run-DisasterChecks.ps1' },
    @{ Name = 'OnlineClient'; Script = 'Tests\OnlineClient\Run-OnlineClientChecks.ps1' },
    @{ Name = 'Care';         Script = 'Tests\Care\Run-CareChecks.ps1' },
    @{ Name = 'Illness';      Script = 'Tests\Illness\Run-IllnessChecks.ps1' },
    @{ Name = 'Crafting';     Script = 'Tests\Crafting\Run-CraftingChecks.ps1' },
    @{ Name = 'Time';         Script = 'Tests\Time\Run-TimeChecks.ps1' }
)

$failures = 0
foreach ($s in $suites) {
    Write-Host ""
    Write-Host "================ RUNNING SUITE: $($s.Name) ================" -ForegroundColor Cyan
    try {
        powershell -NoProfile -ExecutionPolicy Bypass -File $s.Script -UnityEditorPath $UnityEditorPath
        if ($LASTEXITCODE -ne 0) { $failures++ }
    } catch {
        $failures++
        Write-Host "[ERROR] Suite $($s.Name) failed: $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host ""
if ($failures -gt 0) {
    Write-Host "ALL CHECKS RESULT: $failures suite(s) failed." -ForegroundColor Red
    exit 1
}
Write-Host "ALL CLIENT CHECK SUITES PASSED CLEANLY." -ForegroundColor Green
