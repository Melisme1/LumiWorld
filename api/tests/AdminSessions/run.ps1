param([int]$Port)
$lab='D:/LumiDeploy/StageS1'
$q=$PSScriptRoot.Replace('\','/')
if ($q -ne 'D:/LumiDeploy/StageS4' -or $Port -notin 18084,18085) {throw 'Not QA'}
$ErrorActionPreference='Stop'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}
$dbQA=(Get-Content "$q/qa-db.txt" -Raw).Trim()
if($dbQA -notmatch '^s4_[a-f0-9]{32}$'){throw "wrong QA name"}
$env:PGDATABASE=$dbQA
if((psql -X -w -At -c "select current_database()") -ne $dbQA){throw "wrong db"}
Set-Location "$q/api"
$env:ASPNETCORE_ENVIRONMENT='Testing'
$env:DOTNET_ENVIRONMENT='Testing'
$env:ConnectionStrings__Lumi="Host=127.0.0.1;Port=55484;Database=$dbQA;Username=lumi_qa;Password=$env:PGPASSWORD;Options=-c role=lumi_app"
$env:Jwt__Key=(Import-Clixml "$lab/key.xml").GetNetworkCredential().Password
$env:Sessions__Enabled='true'
$env:RateLimit__AuthPerMinute="500"
$env:RateLimit__LauncherPerMinute="500"
$env:Demo__Instance=if($Port -eq 18084){"stage-s4-$Port"}else{""}
$env:Demo__PreviewAds='true'
$env:Payments__VnPay__TmnCode='TESTTMN1'
$env:Payments__VnPay__HashSecret='TESTSECRETTESTSECRETTESTSECRET12'
$env:Payments__VnPay__PaymentUrl='http://localhost:18085/mock-checkout'
$env:Payments__VnPay__ApiUrl='http://127.0.0.1:9/'
$env:Payments__ReconcileSeconds='3600'
$env:Payments__PublicBaseUrl='http://localhost:18085'
dotnet "$q/api/Lumi.Api.dll" --urls "http://127.0.0.1:$Port"
