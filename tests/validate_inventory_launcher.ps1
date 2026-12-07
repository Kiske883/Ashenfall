# Database-free launcher control-flow regression. Executes only an in-memory copy with synthetic I/O.
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$path=Join-Path $root 'backend/Start-AshenfallInventoryPreview.ps1'
$source=[IO.File]::ReadAllText($path)
$tokens=$null;$errors=$null
[void][Management.Automation.Language.Parser]::ParseFile($path,[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'Launcher syntax errors.'}
foreach($required in @("r.id='8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c'", "r.version_key='reviewed-initial-physical-v3'", "m.hash_format='ASHENFALL-CATALOG-CONTENT-V3'", "m.content_sha256='48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a'", "'catalog_combat_rules_guard','item_combat_timing_guard'))=14", "default_transaction_read_only=off", "Username=ashenfall_app", '$handler.AllowAutoRedirect = $false', '$handler.UseProxy = $false')) {
 if(-not $source.Contains($required)){throw "Required safety check missing: $required"}
}
$source=$source.Replace("'C:\Program Files\PostgreSQL\18\bin\psql.exe'","'Invoke-SyntheticPsql'")
$source=$source.Replace("[Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')","('synthetic-not-a-real-token-' + ('x'*32))")
$source=$source.Replace('$PSScriptRoot',"'$root/backend'")
$source=$source.Replace('$http = [Net.Http.HttpClient]::new($handler)','$http = New-SyntheticHttp')
if($source.Contains("GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')")){throw 'Credential seam substitution failed.'}
function Get-NetTCPConnection { param($LocalPort,$State,$ErrorAction);$script:listeners++;if($script:listeners -gt 1){[pscustomobject]@{OwningProcess=$(if($script:nativeStandins){$script:nativeApi.Id}else{12345})}} }
function Test-Path { param($LiteralPath,$PathType);return $true }
function Invoke-SyntheticPsql {
 $global:LASTEXITCODE=0;$sqlArguments=$args -join ' '
 if($sqlArguments.Contains('p.class_definition_id=')){
  $progression=$script:case -in @('advanced','advancedTraining','missingAdvanced','invalidAdvanced','advancedPolicy','acceptance','acceptanceVersion')
  if($sqlArguments.Contains('p.experience>=100') -ne $progression){throw 'XP preflight would reject legitimate advanced progression or relax legacy baseline'}
 }
 if($script:case -eq 'database'){return 'f'};return 't'
}
function dotnet {
 $global:LASTEXITCODE=0;$expected=$(if($script:case -in @('training','advancedTraining')){'1'}else{'0'})
 if($env:ASHENFALL_PREVIEW_TRAINING -cne $expected -or $env:ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS -cne $expected){throw 'Preview switches not explicitly configured'}
 if($env:ASHENFALL_READ_ONLY_ACCEPTANCE -cne '0'){throw 'Normal runtime not configured.'}
 $advanced=$script:case -in @('advanced','advancedTraining','missingAdvanced','invalidAdvanced','advancedPolicy','acceptance','acceptanceVersion')
 if($env:ASHENFALL_ADVANCED_ITEMS_ENABLED -cne $(if($advanced){'1'}else{'0'})){throw 'Advanced capability not explicitly configured'}
 if($env:ASHENFALL_REWARDS_ENABLED -cne $(if($advanced -and $script:case -ne 'advancedTraining'){'1'}else{'0'})){throw 'Training/reward isolation failed'}
 if($advanced -and $env:ASHENFALL_ADVANCED_POLICY_ID -ne $(if($script:case -like 'acceptance*'){'a4d40000-0000-0000-0000-000000000002'}else{'ee000000-0000-0000-0000-000000000099'})){throw 'Explicit policy was lost'}
 if(-not $advanced -and $env:ASHENFALL_ADVANCED_POLICY_ID){throw 'Default mode inherited a policy'}
}
function Start-Sleep {
 param($Seconds);$script:grace=$Seconds
 if($script:nativeStandins){if($script:nativeApi.HasExited){throw 'API did not survive save grace'};Microsoft.PowerShell.Utility\Start-Sleep -Seconds $Seconds}
}
function Start-Process {
    param($FilePath,$ArgumentList,$WorkingDirectory,$WindowStyle,[switch]$PassThru)
    if($script:nativeStandins){
        $seconds=if($FilePath -eq 'dotnet'){20}else{1}
        $native=Microsoft.PowerShell.Management\Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-NonInteractive','-Command',"Start-Sleep -Seconds $seconds") -WindowStyle Hidden -PassThru
        $null=$native.Handle
        if($FilePath -eq 'dotnet'){$script:nativeApi=$native}else{$script:nativeEditor=$native;$script:editors++}
        return $native
    }
    $process=[pscustomobject]@{Id=12345;Handle=1;HasExited=$false;StartTime=[datetime]::UtcNow;Polls=0;Editor=($FilePath -ne 'dotnet')}
    $process|Add-Member ScriptMethod Kill {if($this.Editor){throw 'Never kill the editor'};$script:stops++;$this.HasExited=$true}
    $process|Add-Member ScriptMethod WaitForExit {
        param($milliseconds)
        if(-not $this.Editor){return $this.HasExited}
        $this.Polls++
        if($this.Polls -lt 3){if($script:stops -ne 0){throw 'API stopped while editor remains open (F8 isolation)'};return $false}
        $this.HasExited=$true;return $true
    }
    if($FilePath -ne 'dotnet'){$script:editors++}
    return $process
}
function New-SyntheticHttp {
    $o=[pscustomobject]@{Timeout=$null;DefaultRequestHeaders=[Net.Http.Headers.HttpRequestHeaders]$null}
    # Use a real isolated header collection; no network transport is called.
    $o.DefaultRequestHeaders=([Net.Http.HttpClient]::new()).DefaultRequestHeaders
    $o|Add-Member ScriptMethod Dispose {}
    $o|Add-Member ScriptMethod GetAsync {
        param($url)
        if($url -match 'session-bootstrap'){$body=$script:session|ConvertTo-Json -Depth 20 -Compress}
        elseif($url -match 'advanced/state'){$body=@{schemaVersion=1;characterId=$script:view.characterId;bootstrap=@{catalog=$script:session.catalog};policy=@{schemaVersion=1;catalogHash=$script:session.catalog.hash;mapKey='preview';mapRevision=$(if($script:case -eq 'advancedPolicy'){2}else{1})}}|ConvertTo-Json -Depth 10 -Compress}
        else{$body=$script:view|ConvertTo-Json -Depth 10 -Compress}
        $r=[Net.Http.HttpResponseMessage]::new([Net.HttpStatusCode]::OK)
        if($script:case -eq 'http'){$r.StatusCode=[Net.HttpStatusCode]::ServiceUnavailable}
        $r.Content=[Net.Http.StringContent]::new($body)
        $await=[pscustomobject]@{Response=$r};$await|Add-Member ScriptMethod GetAwaiter {return $this};$await|Add-Member ScriptMethod GetResult {return $this.Response};return $await
    };return $o
}
Add-Type -AssemblyName System.Net.Http
$cases=@('success','release','version','hash','format','contract','ruleset','physical','physicalRules','timing','weapons','inventory','http','database','missingContract','missingCatalog','duplicateWeapons','missingTiming','noEditor','training','advanced','advancedTraining','missingAdvanced','invalidAdvanced','advancedPolicy','missingPolicy','acceptance','acceptanceVersion')
$keys=@('PGOPTIONS','ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','ASPNETCORE_URLS','ASHENFALL_DB_CONNECTION','ASHENFALL_CHARACTERS_ENABLED','ASHENFALL_DEV_IDENTITY_SUBJECT','ASHENFALL_DEV_IDENTITY_TOKEN','ASHENFALL_CHARACTER_DEV_TOKEN','ASHENFALL_CHARACTER_API_URL','ASHENFALL_CHARACTER_ID','ASHENFALL_CATALOG_API_URL','ASHENFALL_READ_ONLY_ACCEPTANCE','ASHENFALL_PREVIEW_TRAINING','ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS','ASHENFALL_ADVANCED_ITEMS_ENABLED','ASHENFALL_REWARDS_ENABLED','ASHENFALL_ADVANCED_POLICY_ID')
$saved=@{};foreach($key in $keys){$saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process')}
$passed=0
try {
 foreach($initialMode in @($null,'1')) {
  foreach($script:case in $cases){
    [Environment]::SetEnvironmentVariable('ASHENFALL_READ_ONLY_ACCEPTANCE',$initialMode,'Process')
    $before=@{};foreach($key in $keys){$before[$key]=[Environment]::GetEnvironmentVariable($key,'Process')}
    $script:listeners=0;$script:editors=0;$script:stops=0;$script:grace=-1
    $script:view=[pscustomobject]@{characterId='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988';catalogReleaseId='8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c';catalogHash='48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a';items=@();characterRevision=54}
    $script:session=@{contractVersion=2;rulesetVersion=2;character=@{id=$view.characterId};catalog=@{releaseId=$view.catalogReleaseId;version='reviewed-initial-physical-v3';hash=$view.catalogHash;hashFormat='ASHENFALL-CATALOG-CONTENT-V3'};definitions=@(@{id='synthetic-weapon';category='weapon'});physical=@{rules=@{rulesetVersion=2;mitigationK=100};unarmedTiming=@{cycleMs=1700;impactMs=940;recoveryMs=760};weapons=@(@{itemDefinitionId='synthetic-weapon';timing=@{cycleMs=2000;impactMs=1106;recoveryMs=894}});enemies=@(@{code='fallen_guardian'})}}
    if($case -like 'acceptance*'){$view.characterId='6c6b978d-bde1-4a9a-8023-ffd6d9a37155';$view.catalogReleaseId='a4d40000-0000-0000-0000-000000000001';$view.catalogHash='ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159';$session.character.id=$view.characterId;$session.catalog.releaseId=$view.catalogReleaseId;$session.catalog.hash=$view.catalogHash;$session.catalog.version=$(if($case -eq 'acceptanceVersion'){'wrong'}else{'advanced-equipment-09d4-v3-20261207'})}
    switch($case){
      release {$session.catalog.releaseId='wrong'} version {$session.catalog.version='wrong'} hash {$session.catalog.hash='wrong'} format {$session.catalog.hashFormat='ASHENFALL-CATALOG-CONTENT-V2'}
      contract {$session.contractVersion=1} ruleset {$session.rulesetVersion=1} physical {$session.physical=$null} physicalRules {$session.physical.rules.rulesetVersion=1}
      missingContract {$session.Remove('contractVersion')} missingCatalog {$session.catalog=$null} duplicateWeapons {$session.physical.weapons=@($session.physical.weapons[0],$session.physical.weapons[0])} missingTiming {$session.physical.unarmedTiming=$null}
      timing {$session.physical.unarmedTiming.recoveryMs=0} weapons {$session.physical.weapons=@()} inventory {$view.catalogReleaseId='wrong'}
    }
    if($case -in @('advanced','advancedTraining','invalidAdvanced','advancedPolicy','acceptance','acceptanceVersion')){$session.advanced=@{schemaVersion=$(if($case -eq 'invalidAdvanced'){2}else{1});instances=@();sockets=@()}}
    $launchArguments=@{NoEditor=($case -eq 'noEditor');Training=($case -in @('training','advancedTraining'));CombatDiagnostics=($case -in @('training','advancedTraining'));AdvancedEquipment=($case -in @('advanced','advancedTraining','missingAdvanced','invalidAdvanced','advancedPolicy','missingPolicy','acceptance','acceptanceVersion'))}
    if($case -like 'acceptance*'){$launchArguments.AdvancedAcceptance=$true}
    if($case -ne 'missingPolicy' -and $case -notlike 'acceptance*'){$launchArguments.AdvancedPolicyId=[guid]'ee000000-0000-0000-0000-000000000099'}
    $failed=$false;try{& ([scriptblock]::Create($source)) @launchArguments | Out-Null}catch{$failed=$true}
    if($failed -ne ($case -notin @('success','noEditor','training','advanced','advancedTraining','acceptance'))){throw "Unexpected launcher result: $case"}
    if($script:editors -ne $(if($case -in @('success','training','advanced','advancedTraining','acceptance')){1}else{0})){throw "Editor safety failure: $case"}
    if($script:stops -ne $(if($case -in @('noEditor','database','missingPolicy')){0}else{1})){throw "Owned process cleanup failure: $case"}
    if($case -in @('success','training','advanced','advancedTraining','acceptance') -and $script:grace -ne 3){throw 'Bounded save grace not respected'}
    if($case -eq 'noEditor' -and $script:grace -ne -1){throw 'NoEditor should not own a shutdown lifecycle'}
    foreach($key in $keys){if([Environment]::GetEnvironmentVariable($key,'Process') -cne $before[$key]){throw "Environment restoration failure: $key / $case"}}
    $passed++
  }
 }
} finally {foreach($key in $keys){[Environment]::SetEnvironmentVariable($key,$saved[$key],'Process')}}
"Launcher syntax PASS; synthetic control-flow: $passed passed, 0 failed. No database, process or network I/O."

# Actual harmless Windows stand-ins verify the retained-process lifecycle, not a real API/editor.
$script:nativeStandins=$true;$script:nativeApi=$null;$script:nativeEditor=$null
$script:case='success';$script:listeners=0;$script:editors=0;$script:stops=0;$script:grace=-1
# The final synthetic case above intentionally removed a timing; restore it before this independent run.
$session.physical.unarmedTiming=@{cycleMs=1700;impactMs=940;recoveryMs=760}
$view.characterId='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
$view.catalogReleaseId='8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c'
$view.catalogHash='48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a'
$session.character.id=$view.characterId
$session.catalog.releaseId=$view.catalogReleaseId
$session.catalog.hash=$view.catalogHash
$session.catalog.version='reviewed-initial-physical-v3'
$clock=[Diagnostics.Stopwatch]::StartNew()
try {
 & ([scriptblock]::Create($source)) | Out-Null
 if(-not $script:nativeApi.HasExited -or -not $script:nativeEditor.HasExited -or $script:grace -ne 3 -or $clock.Elapsed.TotalSeconds -lt 3 -or $clock.Elapsed.TotalSeconds -gt 15){throw 'Native stand-in lifecycle failed'}
 'Native stand-in lifecycle: 1 passed; editor exit observed, API alive through bounded grace, then owned API terminated.'
 $script:listeners=0;$script:editors=0;$script:nativeEditor=$null
 $independent=& ([scriptblock]::Create($source)) -NoEditor
 if($script:nativeApi.HasExited -or $independent.ApiPid -ne $script:nativeApi.Id -or $script:nativeEditor){throw 'Native NoEditor independence failed'}
 'Native NoEditor lifecycle: 1 passed; API remains available after launcher returns; test then cleans its own stand-in.'

} finally {
 foreach($child in @($script:nativeApi,$script:nativeEditor)){if($child -and -not $child.HasExited){$child.Kill();[void]$child.WaitForExit(5000)}}
 $script:nativeStandins=$false
}
