. "$PSScriptRoot/helpers.ps1"
function Get-PlayerRevision($username,$id){
 $page=Invoke-Case "admin/players?search=$username" $admin -Method GET -Server $inner
 $revision=($page.items | Where-Object { $_.playerId -eq $id }).version
 if(!$revision){throw 'Missing player version'}
 return $revision
}
function Get-State($token){Invoke-Case auth/game/status $token -Method GET}
function Get-Challenge($token){(Invoke-Case auth/game/start $token $null 409 GAME_SESSION_ACTIVE)}
function Get-Mine($token){(Invoke-Case auth/sessions $token -Method GET).items}
function Close-Session($token){$null=Invoke-Case auth/logout-current $token $null 204}
function Start-Fresh($name){
 $w=New-TestLogin web $name
 $null=Invoke-Case auth/logout-all $w @{password=$pass} 204
}
function Send-AsyncCase($server,$path,$token,$body,$method='POST',$key=''){
 if($server -notin $root,$inner){throw 'QA only'}
 $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method),"$server/api/v1/$path")
 $request.Headers.Authorization=[Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$token)
 if($key){$request.Headers.Add('Idempotency-Key',$key)}
 $request.Content=[Net.Http.StringContent]::new(($body|ConvertTo-Json -Compress -Depth 10),[Text.Encoding]::UTF8,'application/json')
 $client.SendAsync($request)
}
function Read-AsyncCase($task){
 $response=$task.GetAwaiter().GetResult()
 $result=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult()|ConvertFrom-Json
 @{status=[int]$response.StatusCode;result=$result}
}
$handler=[Net.Http.HttpClientHandler]::new()
$handler.UseProxy=$false
$handler.AllowAutoRedirect=$false
$client=[Net.Http.HttpClient]::new($handler)
$proof=@{password=$pass}
$save=@{world=@{version=1};economy=@{};baseRevision=0}
$game='auth/game/start'
$confirm='auth/game/confirm'
$beat='auth/game/heartbeat'
$ticket='auth/launcher/ticket'
$exchange='auth/launcher/exchange'
Start-Fresh qaone
Start-Fresh qatwo
$web=New-TestLogin
$web2=New-TestLogin
$other=New-TestLogin web qatwo
$launcher=New-TestLogin launcher
$pending=New-TestLogin game qaone 'PC-A'
$otherPending=New-TestLogin game qatwo
$null=Invoke-Case 'saves/me' $pending $null 403 SESSION_SCOPE GET
$null=Invoke-Case 'saves/me' $web $save 403 SESSION_SCOPE PUT
$null=Invoke-Case $game $launcher $null 403 SESSION_SCOPE
$null=Invoke-Case $ticket $web $null 403 SESSION_SCOPE
$null=Invoke-Case admin/stats $web $null 403 '' GET $inner
Assert-Lab ((Get-State $pending).state -eq 'pending') 'pending, web and launcher fenced, spoofed fields ignored'
$A=(Invoke-Case $game $pending).accessToken
$D=(Invoke-Case $game $otherPending).accessToken
$null=Invoke-Case $beat $A
$null=Invoke-Case $beat $D
$rev=[long](Read-LabSql "select coalesce(max(revision),0) from saves s join players p on p.id=s.player_id where p.username='qaone'")
$save.baseRevision=$rev
$x=Send-AsyncCase $root saves/me $A $save PUT
$y=Send-AsyncCase $inner saves/me $A $save PUT
$pair=@((Read-AsyncCase $x),(Read-AsyncCase $y))
Assert-Lab ((($pair.status|Sort-Object) -join ',') -eq '200,409' -and $pair.result.code -contains 'SAVE_CONFLICT') "two API writes at baseRevision $rev, one commit"
$save.baseRevision++
$null=Invoke-Case saves/me $D $null 404 SAVE_NOT_FOUND GET
Assert-Lab ((Invoke-Case saves/me $A -Method GET).revision -eq $save.baseRevision) 'two accounts same IP and separate saves'
$null=Invoke-Case worlds/me $A @{version=1;tiles=@(@{x=1});placements=@()} 200 '' PUT
$null=Invoke-Case inbox/ack $A @{ids=@([guid]::NewGuid().ToString())}
$null=Invoke-Case worlds/me $A $null 204 '' DELETE
Assert-Lab $true 'world publish, inbox ack, unpublish on active game'
$webSid=((Get-Mine $web)|Where-Object current).id
$otherSid=((Get-Mine $other)|Where-Object current).id
$null=Invoke-Case "auth/sessions/$otherSid/revoke" $web $proof 404
$null=Invoke-Case "auth/sessions/$webSid/revoke" $web2 @{password='wrong'} 403 REAUTH_REQUIRED
$null=Invoke-Case "auth/sessions/$webSid/revoke" $web2 $proof 204
$null=Invoke-Case auth/me $web $null 401 TOKEN_REVOKED GET
$null=Invoke-Case auth/me $web2 -Method GET
$null=Invoke-Case auth/me $other -Method GET
Assert-Lab (((Get-Mine $web2)|ConvertTo-Json) -notmatch 'password|challenge|ticket|token|hash') 'ownership, sensitive reauth, scoped revoke and list redaction'
$waiting=New-TestLogin game
$ask=Get-Challenge $waiting
$null=Invoke-Case $confirm $waiting @{challengeId=[guid]::NewGuid()} 409 GAME_CONFIRM_STALE
Read-LabSql "update auth_sessions set challenge_until=clock_timestamp()-interval '1 second' where challenge='$($ask.challengeId)'"
$null=Invoke-Case $confirm $waiting @{challengeId=$ask.challengeId} 409 GAME_CONFIRM_STALE
Close-Session $waiting
$null=Invoke-Case $beat $A
Read-LabSql "update auth_sessions set seen_at=clock_timestamp()-interval '121 seconds' where id=(select session_id from game_slots g join players p on p.id=g.player_id where p.username='qaone')"
$grant=(Invoke-Case $ticket $launcher).ticket
$B=(Invoke-Case $exchange -Body @{ticket=$grant} -Server $inner).accessToken
$null=Invoke-Case $exchange $null @{ticket=$grant} 401 LAUNCH_TICKET_INVALID
$unused=(Invoke-Case $ticket $launcher).ticket
Close-Session $launcher
$null=Invoke-Case $exchange $null @{ticket=$unused} 401 LAUNCH_TICKET_INVALID
$askB=Get-Challenge $B
Assert-Lab ($askB.stale -and $askB.deviceLabel -eq 'PC-A' -and $askB.lastSyncAt) 'cancel, expiry, 121s stale still requires confirm, launcher cross-instance single use and scoped logout'
$C=New-TestLogin game
$askC=Get-Challenge $C
$null=Invoke-Case $confirm $C @{challengeId=$askB.challengeId} 409 GAME_CONFIRM_STALE
$ad=Invoke-Case ads/tickets $A @{purpose='lab_speedup'}
$adBody=@{ticket=($ad.watchUrl -split '#t=')[1]}
$null=Invoke-Case ads/tickets/start $null $adBody
$x=Send-AsyncCase $root $confirm $B @{challengeId=$askB.challengeId}
$y=Send-AsyncCase $inner $confirm $C @{challengeId=$askC.challengeId}
$rx=Read-AsyncCase $x
$ry=Read-AsyncCase $y
$pair=@($rx,$ry)
Assert-Lab ((($pair.status|Sort-Object) -join ',') -eq '200,409' -and $pair.result.code -contains 'GAME_CONFIRM_STALE') 'concurrent confirms on different API processes, exactly one winner'
if($rx.status -eq 200){$win=$B;$used=$askB}else{$win=$C;$used=$askC}
$null=Invoke-Case $confirm $win @{challengeId=$used.challengeId} 409 GAME_CONFIRM_STALE
$recovered=Get-State $win
$new=$recovered.accessToken
Assert-Lab ($recovered.state -eq 'active' -and (Invoke-Case saves/me $new -Method GET).revision -eq $save.baseRevision) 'lost response recovery via status, latest revision retained'
$null=Invoke-Case $beat $A $null 401 GAME_SESSION_REPLACED
$null=Invoke-Case saves/me $A $save 401 GAME_SESSION_REPLACED PUT
$null=Invoke-Case ads/tickets/complete $null $adBody 401 GAME_SESSION_REPLACED
$null=Invoke-Case "ads/tickets/$($ad.ticketId)/claim" $new $null 404
foreach($path in 'market/listings','trades/','gems/spend','gems/rewards/achievements/test','ads/tickets','inbox/ack','payments/orders/',"worlds/$([guid]::NewGuid())/obstacles"){
 $null=Invoke-Case $path $A @{} 401 GAME_SESSION_REPLACED
}
Assert-Lab $true 'old JWT and ad link fenced across mutation endpoints'

function Lock-LabRow($table){
 if($table -notin 'saves','game_slots','gem_wallets'){throw 'not QA table'}
 $psi=[Diagnostics.ProcessStartInfo]::new((Get-Command psql.exe).Source,'-X -w -qAt -v ON_ERROR_STOP=1')
 $psi.CreateNoWindow=$true
 $psi.UseShellExecute=$false
 $psi.RedirectStandardInput=$true
 $psi.RedirectStandardOutput=$true
 $p=[Diagnostics.Process]::Start($psi)
 $p.StandardInput.WriteLine("begin; set local idle_in_transaction_session_timeout='12s'; select 'locked' from $table where player_id=(select id from players where username='qaone') for update;")
 if($p.StandardOutput.ReadLine() -ne 'locked'){throw 'failed to acquire'}
 return $p
}
function Wait-Blocked($num){
 for($i=0;$i -lt 40;$i++){
  $n=Read-LabSql "select count(*) from pg_stat_activity where datname=current_database() and wait_event_type='Lock'"
  if([int]$n -ge $num){return}
  Start-Sleep -Milliseconds 50
 }
 throw "missing queued operation $num"
}
function Unlock-LabRow($proc){
 $proc.StandardInput.WriteLine('rollback;')
 $proc.StandardInput.Close()
 $proc.WaitForExit()
 $proc.Dispose()
}
$qaId=Read-LabSql "select id from players where username='qaone'"
Read-LabSql "insert into gem_wallets(player_id,balance) values('$qaId',1000) on conflict do nothing"
$balance=(Invoke-Case gems/me $new -Method GET).balance
$spendKey=[guid]::NewGuid().ToString()
$spend=@{amount=7;reason='sessionQA'}
foreach($table in 'saves','gem_wallets','game_slots'){
 $next=New-TestLogin game
 $approve=@{challengeId=(Get-Challenge $next).challengeId}
 $block=Lock-LabRow $table
 try{
  if($table -eq 'game_slots'){
   $transfer=Send-AsyncCase $inner $confirm $next $approve
   Wait-Blocked 1
   $write=Send-AsyncCase $root saves/me $new $save PUT
  }else{
   if($table -eq 'saves'){$write=Send-AsyncCase $root saves/me $new $save PUT}
   else{$write=Send-AsyncCase $root gems/spend $new $spend POST $spendKey}
   Wait-Blocked 1
   $transfer=Send-AsyncCase $inner $confirm $next $approve
  }
  Wait-Blocked 2
 }finally{Unlock-LabRow $block}
 $wr=Read-AsyncCase $write
 $tr=Read-AsyncCase $transfer
 Assert-Lab ($tr.status -eq 200) "$table transfer completed"
 $new=$tr.result.accessToken
 if($table -eq 'game_slots'){
  Assert-Lab ($wr.status -eq 401 -and $wr.result.code -eq 'GAME_SESSION_REPLACED') 'old write queued behind transfer rejected INSIDE write transaction'
 }else{
  Assert-Lab ($wr.status -eq 200) "$table write before transfer committed"
  if($table -eq 'saves'){$save.baseRevision++}
  else{
   $balance-=7
   $again=Invoke-Case gems/spend $new $spend 200 '' POST $inner $spendKey
   $wallet=Invoke-Case gems/me $new -Method GET
   $count=Read-LabSql "select count(*) from gem_ledger where player_id='$qaId' and source_key='spend:sessionQA:$spendKey'"
   Assert-Lab ($again.balance -eq $balance -and $wallet.balance -eq $balance -and $count -eq '1') 'cross-device retry same key = one ledger entry'
  }
 }
 Assert-Lab ((Invoke-Case saves/me $new -Method GET).revision -eq $save.baseRevision) "$table next owner reads expected revision $($save.baseRevision)"
}
Read-LabSql "update auth_sessions set expires_at=clock_timestamp()-interval '1 second' where id=(select session_id from game_slots where player_id='$qaId')"
$afterExpiry=New-TestLogin game
$fresh=(Invoke-Case $game $afterExpiry).accessToken
$null=Invoke-Case $beat $new $null 401 TOKEN_REVOKED
Assert-Lab ((Invoke-Case saves/me $fresh -Method GET).revision -eq $save.baseRevision) 'real expiry releases slot, save retained'
Close-Session $web2
$null=Invoke-Case $beat $fresh
Close-Session $fresh
$null=Invoke-Case $beat $fresh $null 401 TOKEN_REVOKED
$null=Invoke-Case $beat $D
Assert-Lab $true 'web logout does not end game, game logout does not end another player'
$admin=New-TestLogin admin qaadm1
$admin2=New-TestLogin admin qaadm2
$adminAlt=New-TestLogin admin qaadm2
$playing=(Invoke-Case $game (New-TestLogin game qaadm2)).accessToken
$adminId=(Invoke-Case auth/me $admin2 -Method GET -Server $inner).playerId
$null=Invoke-Case admin/logout $adminAlt $null 204 '' POST $inner
$null=Invoke-Case auth/me $adminAlt $null 401 TOKEN_REVOKED GET $inner
$null=Invoke-Case auth/me $admin2 -Method GET -Server $inner
$null=Invoke-Case $beat $playing
Assert-Lab $true 'admin current logout preserves independent admin and game'
$null=Invoke-Case "admin/players/$adminId/role" $admin @{role='player';reason='sessionQA';version=(Get-PlayerRevision qaadm2 $adminId)} 200 '' POST $inner
try{
 $null=Invoke-Case auth/me $admin2 $null 401 TOKEN_REVOKED GET $inner
 $null=Invoke-Case $beat $playing
}finally{$null=Invoke-Case "admin/players/$adminId/role" $admin @{role='admin';reason='sessionQA';version=(Get-PlayerRevision qaadm2 $adminId)} 200 '' POST $inner}
$null=Invoke-Case auth/me $admin2 $null 401 TOKEN_REVOKED GET $inner
Assert-Lab $true 'demotion affects admin only, role restoration cannot resurrect session'
$admin2=New-TestLogin admin qaadm2
$adminWeb=New-TestLogin web qaadm2
$null=Invoke-Case auth/logout $adminWeb $null 204
$null=Invoke-Case $beat $playing $null 401 TOKEN_REVOKED
$null=Invoke-Case auth/me $admin2 -Method GET -Server $inner
Assert-Lab $true 'legacy logout invalidates player tokens only'
$adminWeb=New-TestLogin web qaadm2
$adminLaunch=New-TestLogin launcher qaadm2
$grant=(Invoke-Case $ticket $adminLaunch).ticket
$package=(Invoke-Case gems/packages -Method GET).items[0].id
$order=Invoke-Case payments/orders/ $adminWeb @{provider='sepay';packageId=$package} 201 '' POST $inner ([guid]::NewGuid().ToString())
$null=Invoke-Case auth/logout-all $adminWeb $proof 204
$null=Invoke-Case auth/me $admin2 $null 401 TOKEN_REVOKED GET $inner
$null=Invoke-Case $exchange $null @{ticket=$grant} 401 LAUNCH_TICKET_INVALID
Assert-Lab ((Read-LabSql "select count(*) from payment_orders where id='$($order.id)' and pay_ticket_hash is null and status='Pending'") -eq 1) 'logout-all invalidates unused payment link without changing order status'
Assert-Lab $true 'all logout covers admin and pending launcher ticket'
$target=(Invoke-Case auth/me $other -Method GET).playerId
$null=Invoke-Case "admin/players/$target/suspend" $admin @{reason='sessionQA';version=(Get-PlayerRevision qatwo $target)} 200 '' POST $inner
try{
 $null=Invoke-Case $beat $D $null 403 ACCOUNT_SUSPENDED
}finally{$null=Invoke-Case "admin/players/$target/unsuspend" $admin @{reason='sessionQA';version=(Get-PlayerRevision qatwo $target)} 200 '' POST $inner}
$null=Invoke-Case $beat $D $null 401 TOKEN_REVOKED
$null=Invoke-Case auth/me $other $null 401 TOKEN_REVOKED GET
Assert-Lab $true 'suspend and unsuspend cannot resurrect older credentials'
$name='test'+[guid]::NewGuid().ToString('N').Substring(0,9)
$webReg=Invoke-Case auth/register -Body @{username=$name;password=$pass;confirmPassword=$pass;birthYear=1999;acceptTerms=$true}
$null=Invoke-Case saves/me $webReg.accessToken $save 403 SESSION_SCOPE PUT
$first=New-TestLogin game $name
$second=New-TestLogin game $name
$x=Send-AsyncCase $root $game $first @{}
$y=Send-AsyncCase $inner $game $second @{}
$pair=@((Read-AsyncCase $x),(Read-AsyncCase $y))
Assert-Lab ((($pair.status|Sort-Object) -join ',') -eq '200,409' -and $pair.result.code -contains 'GAME_SESSION_ACTIVE') 'two simultaneous first starts with no existing save'
$initial=($pair | Where-Object status -eq 200).result.accessToken
$save.baseRevision=0
$x=Send-AsyncCase $root saves/me $initial $save PUT
$y=Send-AsyncCase $inner saves/me $initial $save PUT
$pair=@((Read-AsyncCase $x),(Read-AsyncCase $y))
Assert-Lab ((($pair.status|Sort-Object) -join ',') -eq '200,409' -and $pair.result.code -contains 'SAVE_CONFLICT') 'concurrent initial save creates one revision'
$client.Dispose()
