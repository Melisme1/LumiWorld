# Default is local verification only.
param([Parameter(Mandatory)][string]$Output,[switch]$Upload,[string]$WebRoot='D:\Lumi\src\Lumi.Api\wwwroot')
$ErrorActionPreference='Stop'
$Output=(Resolve-Path -LiteralPath $Output).Path
$configFile="$Output/config/feed.json"
if($Upload){throw 'Combined uploads are retired. Use Publish-Game.cmd for game data only.'}
& "$Output/publisher/Release.exe" check "$Output/feed" $configFile
if($LASTEXITCODE){throw 'Release check failed'}
