param([switch]$Enabled,[int]$Port=18084)
$ErrorActionPreference='Stop'
$lab=$PSScriptRoot.Replace('\','/')
if ($lab -ne 'D:/LumiDeploy/StageS1' -or $Port -notin 18084,18085) {throw 'Unexpected lab'}
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}
Set-Location "$lab/api"
$env:ASPNETCORE_ENVIRONMENT='Testing'
$env:DOTNET_ENVIRONMENT='Testing'
$env:ConnectionStrings__Lumi="Host=127.0.0.1;Port=55484;Database=postgres;Username=lumi_qa;Password=$env:PGPASSWORD;Options=-c role=lumi_app"
$env:Jwt__Key=(Import-Clixml "$lab/key.xml").GetNetworkCredential().Password
$env:Sessions__Enabled=$Enabled.IsPresent.ToString()
$env:RateLimit__AuthPerMinute="500"
$env:RateLimit__LauncherPerMinute="500"
$env:Demo__Instance=if($Port -eq 18084){"stage-s1-$Port"}else{""}
$env:Demo__PreviewAds='true'
dotnet "$lab/api/Lumi.Api.dll" --urls "http://127.0.0.1:$Port"
