param([string]$Output='D:\LumiDeploy\StageC',[string]$SiteTools='D:\Lumi\tools\site')
$ErrorActionPreference='Stop'
$Output=(Resolve-Path -LiteralPath $Output).Path
$config=Get-Content "$Output/config/feed.json" -Raw|ConvertFrom-Json
if(!$config.preview -or $config.origin -ne 'http://127.0.0.1:18421/'){throw 'Expected the local preview config.'}
& "$PSScriptRoot/publish.ps1" -Output $Output
$feed=Join-Path $Output 'feed'
$portal=Join-Path $Output 'local-site'
& "$SiteTools/prepare-vercel.ps1" -Portal $portal -SiteUrl 'http://127.0.0.1:18421'
Copy-Item "$portal/public/*" $feed -Force -Recurse
$channel=Get-Content "$feed/channels/stable.json" -Raw|ConvertFrom-Json
$meta=@{config=$config;envelope=$channel}|ConvertTo-Json -Depth 6 -Compress
[IO.File]::WriteAllText("$feed/assets/js/release-config.js","export const snapshot = $meta;")
