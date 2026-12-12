$ErrorActionPreference='Stop'
$lab='D:/LumiDeploy/StageS1'
$env:PGHOST='127.0.0.1'
$env:PGPORT='55484'
$env:PGUSER='lumi_qa'
$env:PGDATABASE='postgres'
$env:PGPASSWORD=(Import-Clixml "$lab/pg-qa.xml").GetNetworkCredential().Password
$PSNativeCommandUseErrorActionPreference=$true
if ((psql -X -w -At -c "show data_directory").Replace('\','/') -ne "$lab/pg"){throw "wrong database"}

$pass=(Import-Clixml "$lab/dummy.xml").GetNetworkCredential().Password
$root='http://127.0.0.1:18084'
$inner='http://127.0.0.1:18085'
if((Invoke-RestMethod "$root/health" -NoProxy).instance -ne 'stage-s1-18084' -or (Invoke-RestMethod "$inner/session-lab.txt" -NoProxy).Trim() -ne 'local-s1'){throw 'Wrong endpoints'}
function Invoke-Case($Path,$Token=$null,$Body=$null,$Expect=200,$Code='',$Method='POST',$Server=$root,$Key='') {
 if($Server -notin $root,$inner){throw 'QA only'}
 $headers=@{}
 if($Token){$headers.Authorization="Bearer $Token"}
 if($Key){$headers['Idempotency-Key']=$Key}
 $payload=if($null -ne $Body){ConvertTo-Json $Body -Depth 10 -Compress}
 $v=Invoke-RestMethod "$Server/api/v1/$Path" -NoProxy -SkipHttpErrorCheck -StatusCodeVariable sc -Method $Method -Body $payload -ContentType 'application/json' -Headers $headers -MaximumRedirection 0
 if($sc -ne $Expect -or ($Code -and $Code -ne $v.code)){throw "$Path expected $Expect $Code got $sc $($v.code)"}
 return $v
}
function New-TestLogin($channel='web',$name='qaone',$label='Test'){
 $route=switch($channel){'web'{'auth/login'} 'admin'{'admin/login'} default{"auth/$channel/login"}}
 $server=if($channel -eq 'admin'){$inner}else{$root}
 (Invoke-Case $route -Body @{username=$name;password=$pass;deviceLabel=$label;role='admin';channel='game'} -Server $server).accessToken
}
function Assert-Lab($ok,$message){if(!$ok){throw $message}; Write-Host "PASS $message"}
function Read-LabSql($sql){psql -X -qAt -v ON_ERROR_STOP=1 -c $sql}
