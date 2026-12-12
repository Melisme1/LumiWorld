# Default is local verification only.
param([Parameter(Mandatory)][string]$Output,[switch]$Upload,[string]$WebRoot='D:\Lumi\src\Lumi.Api\wwwroot')
$ErrorActionPreference='Stop'
$Output=(Resolve-Path -LiteralPath $Output).Path
$configFile="$Output/config/feed.json"
$config=Get-Content -LiteralPath $configFile -Raw | ConvertFrom-Json
if($Upload -and $config.preview){throw 'Preview cannot be uploaded.'}
$op=if($Upload){'publish'}else{'check'}
& "$Output/publisher/Release.exe" $op "$Output/feed" $configFile
if($LASTEXITCODE){throw 'Release check failed'}
if(!$Upload){return}
$channel=Get-Content "$Output/feed/channels/stable.json" -Raw | ConvertFrom-Json
$snapshot=@{config=$config;envelope=$channel}|ConvertTo-Json -Compress -Depth 6
[IO.File]::WriteAllText("$WebRoot/assets/js/release-config.js","export const snapshot = $snapshot;")
Write-Host 'Signed snapshot ready. Rebuild the static portal and deploy Vercel after checking the release.'
