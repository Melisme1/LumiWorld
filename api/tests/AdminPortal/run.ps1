param([switch]$Baseline)
$ErrorActionPreference='Stop'
$lab=$PSScriptRoot.Replace('\','/')
$pg='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGPASSWORD=(Import-Clixml "$pg/pg-qa.xml").GetNetworkCredential().Password
$env:PGDATABASE=(Get-Content "$lab/db.txt" -Raw).Trim()
if($env:PGDATABASE -notmatch '^a01_[a-f0-9]{32}$' -or (psql -X -w -At -c 'show data_directory').Replace('\','/') -ne "$pg/pg"){throw 'Not QA'}
$env:ConnectionStrings__Lumi="Host=127.0.0.1;Port=55484;Database=$env:PGDATABASE;Username=lumi_qa;Password=$env:PGPASSWORD;Options=-c role=lumi_app"
$env:Jwt__Key=(Import-Clixml "$lab/key.xml").GetNetworkCredential().Password
$env:Sessions__Enabled='true'
$env:DOTNET_ENVIRONMENT=$env:ASPNETCORE_ENVIRONMENT='Testing'
$env:Demo__Instance=''
$env:Payments__VnPay__TmnCode='TESTTMN1'
$env:Payments__VnPay__HashSecret=$env:Jwt__Key
$env:Payments__VnPay__PaymentUrl='http://127.0.0.1:9/'
$env:Payments__VnPay__ApiUrl='http://127.0.0.1:9/'
$env:Payments__PublicBaseUrl='http://localhost:18120'
$env:Payments__ReconcileSeconds='3600'
$env:RateLimit__AuthPerMinute='100'
$env:AdminPortal__Enabled='true'
$env:AdminPortal__Web='http://localhost:18120'
$env:AdminPortal__Origin='http://127.0.0.1:18121'
$env:AdminPortal__Key=(Import-Clixml "$lab/factor.xml").GetNetworkCredential().Password
$env:ASPNETCORE_URLS='http://127.0.0.1:18120;http://127.0.0.1:18121'
if ($Baseline){ $env:ASPNETCORE_URLS='http://127.0.0.1:18119';Set-Location "$lab/base" } else { Set-Location "$lab/api" }
dotnet .\Lumi.Api.dll --urls $env:ASPNETCORE_URLS
