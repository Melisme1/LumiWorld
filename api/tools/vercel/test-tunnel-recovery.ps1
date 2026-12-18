param([string]$Path=(Join-Path $PSScriptRoot '..\..\..\database\scripts\share-vercel.ps1'))
# Exercise only the monitor functions, with simulated time, network and process control.
$ErrorActionPreference='Stop'
$errors=$null
$tokens=$null
$tree=[Management.Automation.Language.Parser]::ParseFile($Path,[ref]$tokens,[ref]$errors)
if($errors.Count){throw $errors[0]}
$names='Report','Watch-LumiTunnel','Invoke-LumiTunnelLoop','Set-LumiOffline','Wait-LumiHealth'
$defs=$tree.EndBlock.Statements | Where-Object {$_ -is [Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -in $names}
if($defs.Count -ne $names.Count){throw 'Missing function'}
foreach($def in $defs){
    $mocked=$def.Extent.Text.Replace('Start-Process $cloud','Start-TestTunnel $cloud').Replace('Start-Sleep ','Wait-TestTick ').Replace('[DateTime]::UtcNow','$script:now')
    . ([scriptblock]::Create($mocked))
}
$root=Join-Path $env:TEMP ('lumi-qa-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $root
$log="$root\status.log"
$stopFile="$root\stop.request"
$local='http://localhost:12345'
$cloud='fake'
$site='https://example.invalid'
$server=[pscustomobject]@{HasExited=$false;Id=10}
$script:tunnel=$null
$script:attempt=0
$script:miss=0
$script:dnsTries=0
$script:ticks=0
$script:events=@()
$script:now=[DateTime]::UtcNow
function Wait-TestTick {
    $script:ticks++
    $script:now=$script:now.AddSeconds(1)
    if($script:ticks -gt 400){$script:server.HasExited=$true;throw 'loop limit'}
}
function Start-TestTunnel {
    $script:attempt++
    if($script:attempt -eq 1){throw 'QA transient launch failure'}
    return [pscustomobject]@{HasExited=$false;Id=$script:attempt}
}
function Stop-LumiChild($p){if($p){$p.HasExited=$true}}
function Save-LumiState {}
function Confirm-LumiAdmin {}
function Get-LumiOrigin {return "https://origin-$attempt.invalid"}
function Set-LumiStatus($name,$origin){
    $script:events+="$name=$origin"
    if($attempt -eq 4 -and $name -eq 'web' -and $origin -and ($events | Where-Object {$_ -eq 'web=https://origin-4.invalid'}).Count -eq 2){[IO.File]::WriteAllText($stopFile,'stop')}
    return $true
}
function Test-LumiHealth($url){
    if($attempt -eq 4){
        if($url -eq $site){return $false}
        if($url -like '*origin-4*' -and ($script:dnsTries++) -lt 65){return $false}
    }
    if($attempt -eq 2){
        $script:miss++
        return $script:miss -eq 1
    }
    if($attempt -eq 3 -and $events -contains 'web=https://origin-3.invalid'){$script:tunnel.HasExited=$true}
    return $true
}
try{
    $handle=[IO.File]::Open($log,'CreateNew','ReadWrite','None')
    try{Report 'TEST locked'}finally{$handle.Dispose()}
    Report 'TEST unlocked'
    if([IO.File]::ReadAllText($log) -notmatch 'TEST unlocked'){throw 'logger failed'}
    Invoke-LumiTunnelLoop
    $expect='web=,api=,api=https://origin-2.invalid,web=https://origin-2.invalid,web=,api=,api=https://origin-3.invalid,web=https://origin-3.invalid,web=,api=,api=https://origin-4.invalid,web=https://origin-4.invalid,web=https://origin-4.invalid'
    if(($events -join ',') -ne $expect -or $server.HasExited -or $miss -ne 4 -or $attempt -ne 4){throw "Unexpected recovery $events"}
    Write-Host 'PASS locked log, launch failure, 3 failed probes, child exit, delayed DNS, route recovery, stop honored'
}finally{
    foreach($file in 'status.log','tunnel.log','stop.request'){
        $item=Join-Path $root $file
        if(Test-Path -LiteralPath $item){Remove-Item -LiteralPath $item}
    }
    [IO.Directory]::Delete($root,$false)
}
