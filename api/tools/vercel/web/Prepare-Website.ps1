# PowerShell 7.4+. Stage the player site in a new directory without publishing it.
param(
 [Parameter(Mandatory)][string]$Output,
 [Parameter(Mandatory)][string]$ClientRoot,
 [Parameter(Mandatory)][string]$Release,
 [Parameter(Mandatory)][string]$Version,
 [Parameter(Mandatory)][datetime]$ReleaseDate,
 [string]$PreviousPortal
)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSVersion -lt [version]'7.4'){throw 'Use PowerShell 7.4+'}
if(Test-Path -LiteralPath $Output){throw 'Pick a fresh output directory.'}
$Output=[IO.Path]::GetFullPath($Output)
$launcher=Join-Path $ClientRoot 'Tools/LumiLauncher'
$utf8=[Text.UTF8Encoding]::new($false)
& "$PSScriptRoot/../../site/prepare-vercel.ps1" -Portal $Output
Copy-Item -LiteralPath "$PSScriptRoot/vercel.json" -Destination $Output
& "$launcher/Prepare-LauncherOnlySite.ps1" -Portal $Output -Release $Release -Version $Version -Date $ReleaseDate -PreviousPortal $PreviousPortal
# Every page and module already carries one asset version (?v=) from build-site-pages.ps1.
# Bilingual site: put the launcher-only wording, date and size into the vi/en dictionaries too.
& node "$PSScriptRoot/../../site/i18n-launcher.mjs" "$Output/public"
if($LASTEXITCODE){throw 'i18n-launcher failed.'}
$ignored=@('.env*','.git*','node_modules','public/updates/')
$old=Get-Content "$Output/previous-setups.json" -Raw|ConvertFrom-Json
foreach($ver in $old.PSObject.Properties.Name){
    if($ver -notmatch '^\d+\.\d+\.\d+$'){throw 'Unexpected previous version'}
    $ignored+="public/launcher/$ver/"
}
[IO.File]::WriteAllLines("$Output/.vercelignore",$ignored,$utf8)
if((Test-Path "$Output/public/admin") -or !(Select-String -Path "$Output/public/topup/index.html" -SimpleMatch 'lang="vi"') -or
    !(Select-String -Path "$Output/public/tai-khoan/index.html" -SimpleMatch 'data-admin-entry') -or
    !(Select-String -Path "$Output/public/tai-game/index.html" -SimpleMatch "launcher/$Version/LumiWorldSetup.exe")){
    throw 'Player website failed the release checks.'
}
Write-Host "Prepared $Output"
