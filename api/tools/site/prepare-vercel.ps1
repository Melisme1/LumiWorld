param([string]$Portal = 'D:\LumiDeploy\portal', [string]$SiteUrl = 'https://lumiworld-tanh.vercel.app')
$ErrorActionPreference='Stop'
# Canonical links and the sitemap may use only the exact public website hosts.
if($SiteUrl -cnotin @('https://lumiworld-tanh.vercel.app','https://lumiworld.id.vn')){throw 'Unexpected site URL.'}
$src = Join-Path $PSScriptRoot '..\..\src\Lumi.Api\wwwroot'
$out = Join-Path $Portal 'public'
if((Test-Path -LiteralPath "$out/launcher") -or (Test-Path -LiteralPath "$out/channels")){
    throw 'Use vercel/web/Prepare-Website.ps1 in a new directory to preserve published downloads.'
}
$null=New-Item -ItemType Directory $out -Force
foreach($folder in 'assets','topup'){
    Copy-Item -LiteralPath (Join-Path $src $folder) -Destination $out -Recurse -Force
}
foreach($file in 'favicon.ico','robots.txt','sw.js','watch-ad.html'){
    Copy-Item -LiteralPath (Join-Path $src $file) -Destination $out -Force
}
& (Join-Path $PSScriptRoot 'build-site-pages.ps1') -Version 11 -Root $out -SiteUrl $SiteUrl
$bad = Get-ChildItem $out -File -Recurse -Force | Where-Object {
    $_.Extension -notmatch '^\.(html|txt|js|css|webp|png|jpg|svg|ico|woff2|xml)$' -or $_.FullName -match '\\admin\\'
}
if($bad){throw 'Unexpected files in portal output.'}
