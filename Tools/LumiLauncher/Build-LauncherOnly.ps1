# PowerShell 7.4+. Builds only the public Windows launcher and the signed launcher channel on Vercel.
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$LauncherVersion,
    [Parameter(Mandatory)][string]$Output,
    [string]$Vpk
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($PSVersionTable.PSVersion -lt [version]'7.4'){throw 'Requires PowerShell 7.4+'}
$Output=[IO.Path]::GetFullPath($Output)
if(Test-Path "$Output/setup"){throw 'Use a fresh output folder.'}
$package='LumiWorld.Launcher'
Push-Location $PSScriptRoot
try {
    $null=New-Item -ItemType Directory -Path $Output -Force
    $tool="$Output/publisher/Release.exe"
    dotnet build Release -c Release -o "$Output/publisher" -p:NuGetAudit=false
    $null=New-Item -ItemType Directory -Path "$Output/config" -Force
    Copy-Item "$PSScriptRoot/distribution.json" "$Output/config/feed.json"
    $config="$Output/config/feed.json"
    dotnet publish Launcher -c Release --self-contained -r win-x64 "-p:Version=$LauncherVersion" "-p:PinnedConfig=$config" -o "$Output/app" -p:NuGetAudit=false
    if(!$Vpk){
        dotnet tool install vpk --version 1.2.161 --tool-path "$Output/tools"
        $Vpk="$Output/tools/vpk.exe"
    }
    & $Vpk pack --packId $package --packTitle 'LumiWorld Launcher' --packAuthors LumiWorld --packVersion $LauncherVersion --packDir "$Output/app" --mainExe LumiWorld.Launcher.exe --outputDir "$Output/setup" --delta None --runtime win-x64
    & $tool update "$Output/feed" $LauncherVersion $config "$Output/setup/$package-$LauncherVersion-full.nupkg" $LauncherVersion normal
    $dir=New-Item -ItemType Directory -Path "$Output/public/launcher/$LauncherVersion" -Force
    Copy-Item "$Output/setup/$package-win-Setup.exe" "$dir/LumiWorldSetup.exe"
    Copy-Item "$Output/feed/channels" "$Output/public" -Recurse
    Copy-Item "$Output/feed/updates" "$Output/public" -Recurse
    Get-FileHash "$dir/LumiWorldSetup.exe" -Algorithm SHA256 | Format-List
} finally { Pop-Location }
