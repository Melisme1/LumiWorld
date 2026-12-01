param([string]$UnityEditorPath = 'C:/Program Files/Unity/Hub/Editor/6000.5.1f1/Editor')
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$outputPath = Join-Path $projectRoot 'Temp/CraftingChecks'
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$dotnetPath = Join-Path $UnityEditorPath 'Data/DotNetSdk/dotnet.exe'
$sdkBase = Join-Path $UnityEditorPath 'Data/DotNetSdk/sdk'
$packBase = Join-Path $UnityEditorPath 'Data/DotNetSdk/packs/Microsoft.NETCore.App.Ref'
if (-not (Test-Path $dotnetPath) -or -not (Test-Path $packBase)) {
    $dotnetPath = (Get-Command dotnet -ErrorAction Stop).Source
    $dotnetRoot = Split-Path $dotnetPath -Parent
    $sdkBase = Join-Path $dotnetRoot 'sdk'
    $packBase = Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref'
}
$sdkPath = Get-ChildItem $sdkBase -Directory | Where-Object { $_.Name -like '8.*' } | Sort-Object Name -Descending | Select-Object -First 1
if (-not $sdkPath) { $sdkPath = Get-ChildItem $sdkBase -Directory | Sort-Object Name -Descending | Select-Object -First 1 }
$referenceVersion = Get-ChildItem $packBase -Directory | Where-Object { $_.Name -like '8.*' } | Sort-Object Name -Descending | Select-Object -First 1
if (-not $referenceVersion) { $referenceVersion = Get-ChildItem $packBase -Directory | Sort-Object Name -Descending | Select-Object -First 1 }
$references = Get-ChildItem (Join-Path $referenceVersion.FullName 'ref/net8.0') -Filter '*.dll'

$sourceFiles = @(Get-ChildItem (Join-Path $projectRoot 'Assets/Acs/Scripts/Time/Core') -Filter '*.cs' | ForEach-Object FullName)
$sourceFiles += @(
    (Join-Path $PSScriptRoot 'CraftingTestTypes.cs'),
    (Join-Path $projectRoot 'Assets/Acs/Scripts/Time/Runtime/GameTimeRuntime.cs'),
    (Join-Path $projectRoot 'Assets/Acs/Scripts/Islands/IslandAccessService.cs'),
    (Join-Path $projectRoot 'Assets/Project/Script/Economy/PendingMarketOp.cs'),
    (Join-Path $projectRoot 'Assets/Project/Script/Economy/PendingTradeOp.cs'),
    (Join-Path $projectRoot 'Assets/Project/Script/Economy/EconomySaveData.cs'),
    (Join-Path $projectRoot 'Assets/Project/Script/Economy/ResourceCatalog.cs'),
    (Join-Path $projectRoot 'Assets/Project/Script/Economy/ResourceInventory.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Data/CraftingCategory.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Data/CraftingRecipeData.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Data/CraftingCatalog.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Core/ActiveCraftingJob.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Core/CraftingCalculator.cs'),
    (Join-Path $projectRoot 'Assets/VinhWorkSpace/Scripts/Crafting/Core/CraftingQueueSystem.cs'),
    (Join-Path $PSScriptRoot 'CraftingChecks.cs')
)

$response = @('/nologo','/target:exe','/langversion:latest',('/out:"' + (Join-Path $outputPath 'CraftingChecks.dll') + '"'))
$response += $references | ForEach-Object { '/reference:"' + $_.FullName + '"' }
$response += $sourceFiles | ForEach-Object { '"' + $_ + '"' }
$responsePath = Join-Path $outputPath 'crafting.rsp'
[IO.File]::WriteAllLines($responsePath, $response)
$tfmMajor = ($referenceVersion.Name -split '\.')[0]
[IO.File]::WriteAllText((Join-Path $outputPath 'CraftingChecks.runtimeconfig.json'), '{"runtimeOptions":{"tfm":"net' + $tfmMajor + '.0","framework":{"name":"Microsoft.NETCore.App","version":"' + $referenceVersion.Name + '"}}}')

& $dotnetPath (Join-Path $sdkPath.FullName 'Roslyn/bincore/csc.dll') ('@' + $responsePath)
if ($LASTEXITCODE -ne 0) { throw 'Crafting checks compilation failed.' }
& $dotnetPath (Join-Path $outputPath 'CraftingChecks.dll')
if ($LASTEXITCODE -ne 0) { throw 'Crafting checks failed.' }
