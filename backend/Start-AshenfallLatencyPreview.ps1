# Explicit manual acceptance only. No fixture grants, migrations or automatic equipment mutations.
[CmdletBinding(DefaultParameterSetName='Start')]
param(
    [Parameter(ParameterSetName='Start')][ValidateRange(0,5000)][int]$LatencyMilliseconds=0,
    [Parameter(ParameterSetName='Start')][ValidateRange(1024,65535)][int]$ApiPort=5111,
    [Parameter(ParameterSetName='Start')][ValidateRange(1024,65535)][int]$ProxyPort=5112,
    [Parameter(ParameterSetName='Start')][switch]$NoEditor,
    [Parameter(ParameterSetName='Start')][string]$GodotPath='C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe',
    [Parameter(Mandatory,ParameterSetName='Stop')][switch]$Stop,
    [Parameter(Mandatory,ParameterSetName='Stop')][string]$SessionFile
)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
function Ownership($process,$path,$port) { [pscustomobject]@{pid=$process.Id;startedUtc=$process.StartTime.ToUniversalTime().ToString('O');binary=$path;sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash;port=$port} }
function Stop-OwnedLatencyProcess($owned) {
    if(-not $owned) { return }
    $process=Get-Process -Id $owned.pid -ErrorAction SilentlyContinue
    if(-not $process) { return }
    $command=(Get-CimInstance Win32_Process -Filter ('ProcessId='+$owned.pid)).CommandLine
    if($process.StartTime.ToUniversalTime().ToString('O') -cne $owned.startedUtc -or -not $command -or -not $command.Contains($owned.binary) -or
        (Get-FileHash -LiteralPath $owned.binary -Algorithm SHA256).Hash -cne $owned.sha256) { throw 'Process ownership changed; stop refused.' }
    $listeners=@(Get-NetTCPConnection -OwningProcess $owned.pid -State Listen -ErrorAction SilentlyContinue)
    if(@($listeners | Where-Object { $_.LocalAddress -cne '127.0.0.1' -or $_.LocalPort -ne $owned.port }).Count) { throw 'Unexpected owned listener; stop refused.' }
    Stop-Process -Id $process.Id
}
if($Stop) {
    $resolved=[IO.Path]::GetFullPath($SessionFile)
    $allowed=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Ashenfall\LatencyPreview')).TrimEnd('\')+'\'
    if(-not $resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolved) -cne 'session.json') { throw 'Use the private session ledger created by this launcher.' }
    $session=Get-Content -LiteralPath $SessionFile -Raw | ConvertFrom-Json
    if($session.kind -cne 'AshenfallLatencyPreview-v1') { throw 'Unexpected ownership ledger.' }
    foreach($owned in @($session.proxy,$session.api)) {
        Stop-OwnedLatencyProcess $owned
    }
    Write-Output 'Only the recorded latency proxy and API were stopped. Close the editor separately.'
    return
}
if($ApiPort -eq $ProxyPort) { throw 'API and proxy ports must differ.' }
foreach($port in @($ApiPort,$ProxyPort)) { if(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) { throw "Port $port is occupied; no existing process will be reused or stopped." } }
if(-not $NoEditor -and -not (Test-Path -LiteralPath $GodotPath)) { throw 'Godot .NET editor was not found.' }
$token=[Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')
if([string]::IsNullOrWhiteSpace($token) -or $token.Length -lt 32 -or $token.Length -gt 4096 -or $token -match '[\x00-\x1f\x7f]') { throw 'Existing private user token unavailable; do not print it.' }
$privateRoot=Join-Path $env:LOCALAPPDATA ('Ashenfall\LatencyPreview\'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $privateRoot | Out-Null
$acl=Get-Acl -LiteralPath $privateRoot;$acl.SetAccessRuleProtection($true,$false)
$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.WindowsIdentity]::GetCurrent().User,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new([Security.Principal.SecurityIdentifier]::new('S-1-5-18'),'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
Set-Acl -LiteralPath $privateRoot -AclObject $acl
$build=Join-Path $privateRoot 'build'
# Building into a new private directory avoids replacing binaries of any existing test process.
& dotnet build (Join-Path $PSScriptRoot 'Ashenfall.LatencyProxy\Ashenfall.LatencyProxy.csproj') "-p:BaseOutputPath=$build/" | Out-Host
if($LASTEXITCODE -ne 0) { throw 'Latency proxy build failed; nothing started.' }
$binary=Join-Path $build 'Debug\net8.0\Ashenfall.LatencyProxy.dll'
$keys=@('ASHENFALL_LATENCY_UPSTREAM','ASHENFALL_LATENCY_BIND','ASHENFALL_LATENCY_MS','ASHENFALL_LATENCY_METRICS','ASHENFALL_LATENCY_DELAY_FILE','ASHENFALL_CHARACTER_API_URL','ASHENFALL_CHARACTER_ID','ASHENFALL_CHARACTER_DEV_TOKEN','ASHENFALL_CATALOG_API_URL')
$saved=@{};foreach($key in $keys) { $saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process') }
$api=$null;$proxy=$null;$apiOwned=$null;$proxyOwned=$null
try {
    # Reuses the existing server/cluster/permissions/catalog/character verification and restricted API startup.
    $apiBuild=Join-Path $privateRoot 'api-build'
    $apiInfo=& (Join-Path $PSScriptRoot 'Start-AshenfallInventoryPreview.ps1') -Port $ApiPort -NoEditor -BuildOutputDirectory $apiBuild
    $api=Get-Process -Id $apiInfo.ApiPid
    $apiCommand=(Get-CimInstance Win32_Process -Filter ('ProcessId='+$api.Id)).CommandLine
    $apiBinary=Join-Path $apiBuild 'Debug\net8.0\Ashenfall.Api.dll'
    if(-not $apiCommand.Contains($apiBinary)) { throw 'Unexpected API executable.' }
    if($api.StartTime.ToUniversalTime() -ne $apiInfo.ApiStartTimeUtc) { throw 'API process identity changed.' }
    $apiOwned=Ownership $api $apiBinary $ApiPort
    $env:ASHENFALL_LATENCY_UPSTREAM="http://127.0.0.1:$ApiPort/"
    $env:ASHENFALL_LATENCY_BIND="http://127.0.0.1:$ProxyPort/"
    $env:ASHENFALL_LATENCY_MS=$LatencyMilliseconds.ToString([Globalization.CultureInfo]::InvariantCulture)
    $env:ASHENFALL_LATENCY_METRICS=Join-Path $privateRoot 'proxy-metrics.jsonl'
    $env:ASHENFALL_LATENCY_DELAY_FILE=$null
    $env:ASHENFALL_CHARACTER_DEV_TOKEN=$token
    $proxy=Start-Process -FilePath dotnet -ArgumentList @(('"'+$binary+'"')) -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru
    $proxyOwned=Ownership $proxy $binary $ProxyPort
    $ready=$false
    for($attempt=0;$attempt -lt 60;$attempt++) {
        if($proxy.HasExited) { throw 'Latency proxy exited during startup.' }
        $listeners=@(Get-NetTCPConnection -LocalPort $ProxyPort -State Listen -ErrorAction SilentlyContinue)
        if($listeners.Count) {
            if(@($listeners | Where-Object { $_.OwningProcess -ne $proxy.Id -or $_.LocalAddress -cne '127.0.0.1' }).Count) { throw 'Proxy listener ownership mismatch.' }
            $ready=$true;break
        }
        Start-Sleep -Milliseconds 200
    }
    if(-not $ready) { throw 'Proxy readiness timeout.' }
    $ledger=Join-Path $privateRoot 'session.json'
    [pscustomobject]@{kind='AshenfallLatencyPreview-v1';api=$apiOwned;proxy=$proxyOwned;latencyMilliseconds=$LatencyMilliseconds} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $ledger -Encoding UTF8
    $env:ASHENFALL_CHARACTER_API_URL="http://127.0.0.1:$ProxyPort/"
    $env:ASHENFALL_CHARACTER_ID='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
    $env:ASHENFALL_CATALOG_API_URL=$null
    if(-not $NoEditor) { Start-Process -FilePath $GodotPath -ArgumentList @('--editor','--path',('"'+$projectRoot+'"')) | Out-Null }
    [pscustomobject]@{ApiPid=$api.Id;ProxyPid=$proxy.Id;PreviewUrl=$env:ASHENFALL_CHARACTER_API_URL;RequestDelayMilliseconds=$LatencyMilliseconds;Scene='res://scenes/world/CharacterPersistencePreview.tscn';SessionFile=$ledger;StopCommand="& '$PSCommandPath' -Stop -SessionFile '$ledger'"}
} catch {
    foreach($owned in @($proxyOwned,$apiOwned)) { Stop-OwnedLatencyProcess $owned }
    throw
} finally { foreach($key in $keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') };$token=$null }
