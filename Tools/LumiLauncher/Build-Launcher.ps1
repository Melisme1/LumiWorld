# PowerShell 7. Operates on an existing Windows player only.
param(
    [Parameter(Mandatory)][string]$GameDir,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][string]$Notes,
    [Parameter(Mandatory)][string]$Output,
    [string]$LauncherVersion=$Version,
    [switch]$SupportsLauncherLogin,
    [string]$PublicOrigin
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($PSVersionTable.PSVersion -lt [version]'7.4'){throw 'Requires PowerShell 7.4+'}
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path
$Notes=(Resolve-Path -LiteralPath $Notes).Path
$Output=[IO.Path]::GetFullPath($Output)
if(!(Test-Path "$GameDir/LumiWorld.exe") -or !(Test-Path "$GameDir/LumiWorld_Data/boot.config")){throw 'Select a Windows player.'}
$channel='preview'
$package='LumiWorld.Preview.Launcher'
$title='LumiWorld Preview'
if($PublicOrigin){
    if($PublicOrigin -notmatch '^https://[A-Za-z0-9.-]+/?$'){throw 'Specify an HTTPS origin.'}
    if((Get-Content "$GameDir/LumiWorld_Data/boot.config") -match '^(player-connection-mode=Listen|wait-for-managed-debugger=1)'){
        throw 'Development player detected. Keep this build in preview.'
    }
    $channel='release'
    $package='LumiWorld.Launcher'
    $title='LumiWorld Launcher'
}else{$PublicOrigin='http://127.0.0.1:18421/'}
if(Test-Path "$Output/feed/channels/stable.json"){throw 'Use a new output directory.'}
Push-Location $PSScriptRoot
try {
    $null=New-Item -ItemType Directory -Path $Output -Force
    $tool="$Output/publisher/Release.exe"
    dotnet build Release -c Release -o "$Output/publisher"
    & $tool config "$Output/config" $PublicOrigin $channel $package
    & $tool pack "$Output/feed" $Version $GameDir
    $config="$Output/config/feed.json"
    dotnet publish Launcher -c Release --self-contained -r win-x64 "-p:Version=$LauncherVersion" "-p:PinnedConfig=$config" -o "$Output/app"
    if(!(Test-Path "$Output/tools/vpk.exe")){
        dotnet tool install vpk --version 1.2.161 --tool-path "$Output/tools"
    }
    & "$Output/tools/vpk.exe" pack --packId $package --packTitle $title --packAuthors LumiWorld --packVersion $LauncherVersion --packDir "$Output/app" --mainExe LumiWorld.Launcher.exe --outputDir "$Output/setup" --delta None --runtime win-x64
    & $tool update "$Output/feed" $LauncherVersion $config "$Output/setup/$package-$LauncherVersion-full.nupkg" $LauncherVersion
    $capability=if($SupportsLauncherLogin){'login'}else{'manual'}
    & $tool seal "$Output/feed" $Version $config "$Output/setup/$package-win-Setup.exe" $Notes $LauncherVersion $capability
    & $tool check "$Output/feed" $config
} finally { Pop-Location }
