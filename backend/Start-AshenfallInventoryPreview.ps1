# Explicit manual inventory preview. No grants, migrations, publication or automatic equipment changes.
param(
    [ValidateRange(1024,65535)][int]$Port = 5097,
    [switch]$NoEditor,
    [switch]$Training,
    [switch]$CombatDiagnostics,
    [switch]$AdvancedEquipment,
    [switch]$AdvancedAcceptance,
    [switch]$InventoryAcceptance,
    [switch]$ProgressionAcceptance,
    [switch]$OrdinaryLoot,
    [guid]$AdvancedPolicyId = [guid]::Empty,
    [ValidateRange(0,10)][int]$ShutdownGraceSeconds = 3,
    [string]$GodotPath = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe',
    [string]$BuildOutputDirectory
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$psqlPath = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
$characterId = 'd9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
$expectedRelease = '8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c'
$expectedVersion = 'reviewed-initial-physical-v3'
$expectedHash = '48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a'
$identitySubject = 'manual-09c2b1-' + $characterId
if ($ProgressionAcceptance) { if($OrdinaryLoot){throw '-ProgressionAcceptance uses its guaranteed level-up fixture.'}; $InventoryAcceptance=$true }
if ($InventoryAcceptance) { $AdvancedAcceptance=$true; $AdvancedEquipment=$true }
if ($AdvancedAcceptance) {
    if (-not $AdvancedEquipment) { throw 'Advanced acceptance requires -AdvancedEquipment.' }
    $characterId = '6c6b978d-bde1-4a9a-8023-ffd6d9a37155'
    $identitySubject = 'acceptance-09d4-20261207-play'
    $expectedRelease = 'a4d40000-0000-0000-0000-000000000001'
    $expectedVersion = 'advanced-equipment-09d4-v3-20261207'
    $expectedHash = 'ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159'
    if ($AdvancedPolicyId -eq [guid]::Empty) { $AdvancedPolicyId = [guid]'a4d40000-0000-0000-0000-000000000002' }
    if ($AdvancedPolicyId -ne [guid]'a4d40000-0000-0000-0000-000000000002') { throw 'The playable acceptance fixture requires its ordinary randomized policy.' }
}
if ($InventoryAcceptance) {
    $expectedRelease='a4d44000-0000-0000-0000-000000000001'
    $expectedVersion='character-progression-20-09d4-v3-20261207'
    $expectedHash='972a7f780ce07d1518ada5e335588f4c877da693018c013943cb59a68f027c36'
    $characterId = $(if($OrdinaryLoot){'6198f860-aeb5-4dd7-b24a-02166e1dbef0'}else{'8874c5f8-277a-4da1-9546-8aaa208f1275'})
    $identitySubject = $(if($OrdinaryLoot){'acceptance-09d4-3-ordinary-v1'}else{'acceptance-09d4-3-ux-v1'})
    $AdvancedPolicyId = $(if($OrdinaryLoot){[guid]'a4d43000-0000-0000-0000-000000000001'}else{[guid]'a4d43000-0000-0000-0000-000000000002'})
}
if ($ProgressionAcceptance) {
    $expectedRelease='a4d44000-0000-0000-0000-000000000001'
    $expectedVersion='character-progression-20-09d4-v3-20261207'
    $expectedHash='972a7f780ce07d1518ada5e335588f4c877da693018c013943cb59a68f027c36'
    $characterId='cfa2026f-1657-468f-8534-137baf8f6a1f'
    $identitySubject='acceptance-09d4-4-level-up'
    $AdvancedPolicyId=[guid]'a4d44000-0000-0000-0000-000000000003'
}
$expectedPolicyCatalogHash = $(if($InventoryAcceptance -and -not $ProgressionAcceptance){'ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159'}else{$expectedHash})
if ($OrdinaryLoot -and -not $InventoryAcceptance) { throw '-OrdinaryLoot requires -InventoryAcceptance.' }
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port is occupied. Do not reuse or stop its unverified process."
}
if (-not $NoEditor -and -not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) {
    throw 'Godot .NET editor executable was not found.'
}
if ($AdvancedEquipment -and $AdvancedPolicyId -eq [guid]::Empty) { throw 'Advanced equipment requires an explicitly provisioned policy UUID; no policies or migrations are created by this launcher.' }
if ($AdvancedAcceptance) {
    # Private per-launch authentication; inherited by this API/editor only, never persisted or printed.
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $headerToken = [Convert]::ToBase64String($bytes)
} else {
    $headerToken = [Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')
}
if ([string]::IsNullOrWhiteSpace($headerToken) -or $headerToken.Length -lt 32 -or $headerToken.Length -gt 4096 -or $headerToken -match '[\x00-\x1f\x7f]') {
    throw 'Existing private Windows user character token is unavailable or invalid. Do not print it.'
}
$environmentKeys = @('PGOPTIONS','ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','ASPNETCORE_URLS',
    'ASHENFALL_DB_CONNECTION','ASHENFALL_CHARACTERS_ENABLED','ASHENFALL_DEV_IDENTITY_SUBJECT',
    'ASHENFALL_DEV_IDENTITY_TOKEN','ASHENFALL_CHARACTER_DEV_TOKEN','ASHENFALL_CHARACTER_API_URL',
    'ASHENFALL_CHARACTER_ID','ASHENFALL_CATALOG_API_URL','ASHENFALL_READ_ONLY_ACCEPTANCE','ASHENFALL_PREVIEW_TRAINING','ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS','ASHENFALL_ADVANCED_ITEMS_ENABLED','ASHENFALL_REWARDS_ENABLED','ASHENFALL_ADVANCED_POLICY_ID')
$savedEnvironment = @{}
foreach ($key in $environmentKeys) { $savedEnvironment[$key] = [Environment]::GetEnvironmentVariable($key,'Process') }
$api = $null
$http = $null
$editor = $null
try {
    $env:PGOPTIONS = '-c default_transaction_read_only=on'
    $preflight = @'
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres'
 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432
 AND current_setting('server_version_num')::int BETWEEN 180000 AND 189999
 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'
 AND (SELECT count(*) FROM catalog_releases WHERE status='published')=1
 AND NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='ashenfall_app'
   AND (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls))
 AND has_schema_privilege('ashenfall_app','public','USAGE')
 AND NOT has_schema_privilege('ashenfall_app','public','CREATE')
 AND has_table_privilege('ashenfall_app','character_equipment','INSERT')
 AND has_table_privilege('ashenfall_app','character_equipment','UPDATE')
 AND has_table_privilege('ashenfall_app','character_equipment','DELETE')
 AND EXISTS(SELECT 1 FROM catalog_releases r JOIN catalog_v2_manifest m ON m.release_id=r.id
   WHERE r.id='8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c' AND r.status='published'
   AND r.version_key='reviewed-initial-physical-v3'
   AND m.hash_format='ASHENFALL-CATALOG-CONTENT-V3'
   AND m.content_sha256='48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a')
 AND EXISTS(SELECT 1 FROM player_characters p JOIN accounts a ON a.id=p.account_id
   WHERE p.id='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988' AND p.deleted_at IS NULL AND p.experience=100
   AND p.class_definition_id='90000000-0000-0000-0000-000000000002'
   AND a.identity_provider='local_development'
   AND a.provider_subject='manual-09c2b1-d9a62a3c-4996-4276-8ab8-2c4d6f2ec988')
 AND (SELECT count(*) FROM pg_trigger WHERE NOT tgisinternal AND tgenabled='O' AND tgname IN
 ('catalog_release_guard','character_class_catalog_guard','enemy_definition_catalog_guard',
  'item_definition_catalog_guard','class_level_rule_catalog_guard','item_modifier_catalog_guard',
  'character_mutation_guard','owned_item_mutation_guard','equipment_mutation_guard',
  'catalog_v2_manifest_guard','catalog_class_successor_guard','catalog_item_successor_guard',
  'catalog_combat_rules_guard','item_combat_timing_guard'))=14
 AND EXISTS(SELECT 1 FROM pg_index WHERE indexrelid='public.catalog_one_published'::regclass AND indisvalid AND indisunique);
ROLLBACK;
'@
    if ($AdvancedAcceptance) {
        # Substitute only fixed reviewed test identities; retain every database/role/guard check.
        $preflight = $preflight.Replace('8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c',$expectedRelease).
            Replace('reviewed-initial-physical-v3',$expectedVersion).
            Replace('48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a',$expectedHash).
            Replace('manual-09c2b1-d9a62a3c-4996-4276-8ab8-2c4d6f2ec988',$identitySubject).
            Replace('d9a62a3c-4996-4276-8ab8-2c4d6f2ec988',$characterId).
            Replace('p.experience=100','p.experience>=0').
            Replace("p.class_definition_id='90000000-0000-0000-0000-000000000002'", "EXISTS(SELECT 1 FROM character_classes pc WHERE pc.id=p.class_definition_id AND (pc.catalog_release_id='$expectedRelease' OR EXISTS(SELECT 1 FROM catalog_class_successors cs JOIN character_classes target ON target.id=cs.target_class_id WHERE cs.source_class_id=pc.id AND target.catalog_release_id='$expectedRelease')))")
    }
    # Reward-enabled characters legitimately advance XP. Retain the original exact baseline in legacy mode.
    if ($AdvancedEquipment) { $preflight = $preflight.Replace('p.experience=100','p.experience>=100') }
    $identityResult = & $psqlPath -X -w -q -A -t -v ON_ERROR_STOP=1 -h localhost -p 5432 `
        -U postgres -d ashenfall_09b3_test -c $preflight
    if ($LASTEXITCODE -ne 0 -or ([string]($identityResult -join '')).Trim() -cne 't') {
        throw 'Test database/cluster/catalog/manual identity preflight failed. Stop without repair.'
    }
    $env:ASHENFALL_READ_ONLY_ACCEPTANCE = '0'
    $env:ASHENFALL_ADVANCED_ITEMS_ENABLED = $(if ($AdvancedEquipment) { '1' } else { '0' })
    $env:ASHENFALL_REWARDS_ENABLED = $(if ($AdvancedEquipment -and -not $Training) { '1' } else { '0' })
    if ($AdvancedEquipment) { $env:ASHENFALL_ADVANCED_POLICY_ID = $AdvancedPolicyId.ToString('D') }
    else { Remove-Item Env:ASHENFALL_ADVANCED_POLICY_ID -ErrorAction SilentlyContinue }
    $env:ASHENFALL_PREVIEW_TRAINING = $(if ($Training) { '1' } else { '0' })
    $env:ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS = $(if ($CombatDiagnostics) { '1' } else { '0' })
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = "http://127.0.0.1:$Port"
    # Normal runtime permissions are intentional: manual equipment commands need writes.
    # The launcher itself sends GET only, and never grants items automatically.
    $applicationTag = '09d3_manual_preview_' + [guid]::NewGuid().ToString('N')
    $env:ASHENFALL_DB_CONNECTION = 'Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=true;Options=-c default_transaction_read_only=off;Application Name=' + $applicationTag
    $env:ASHENFALL_CHARACTERS_ENABLED = '1'
    $env:ASHENFALL_DEV_IDENTITY_SUBJECT = $identitySubject
    $env:ASHENFALL_DEV_IDENTITY_TOKEN = $headerToken
    $env:ASHENFALL_CHARACTER_DEV_TOKEN = $headerToken
    $env:ASHENFALL_CHARACTER_API_URL = "http://127.0.0.1:$Port/"
    $env:ASHENFALL_CHARACTER_ID = $characterId
    Remove-Item Env:ASHENFALL_CATALOG_API_URL -ErrorAction SilentlyContinue
    $buildRoot = Join-Path ([IO.Path]::GetTempPath()) 'Ashenfall09D3ManualApi'
    if($BuildOutputDirectory) {
        if(-not [IO.Path]::IsPathRooted($BuildOutputDirectory) -or (Test-Path -LiteralPath $BuildOutputDirectory)) { throw 'Explicit isolated build output must be a new absolute directory.' }
        $buildRoot=[IO.Path]::GetFullPath($BuildOutputDirectory)
    }
    & dotnet build (Join-Path $PSScriptRoot 'Ashenfall.Api\Ashenfall.Api.csproj') --no-restore `
        "-p:BaseOutputPath=$buildRoot/" -p:UseAppHost=false | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Isolated API build failed.' }
    $apiDll = Join-Path $buildRoot 'Debug\net8.0\Ashenfall.Api.dll'
    $api = Start-Process -FilePath dotnet -ArgumentList @(('"' + $apiDll + '"')) `
        -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru
    # Retain the native process handle; shutdown must never target a recycled PID.
    $null = $api.Handle
    $owned = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($api.HasExited) { throw 'The isolated API exited during startup.' }
        $listeners = @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)
        if ($listeners.Count) {
            if (@($listeners | Where-Object { $_.OwningProcess -ne $api.Id }).Count) {
                throw 'Listener ownership mismatch; no token was sent.'
            }
            $owned = $true
            break
        }
        Start-Sleep -Milliseconds 200
    }
    if (-not $owned) { throw 'API readiness timeout.' }
    Add-Type -AssemblyName System.Net.Http
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $handler.UseProxy = $false
    $http = [Net.Http.HttpClient]::new($handler)
    $http.Timeout = [TimeSpan]::FromSeconds(10)
    $http.DefaultRequestHeaders.Add('X-Ashenfall-Dev-Token',$headerToken)
    $response = $http.GetAsync("http://127.0.0.1:$Port/api/v1/dev/character/inventory-view").GetAwaiter().GetResult()
    try {
        if ([int]$response.StatusCode -ne 200) { throw "Inventory verification returned HTTP $([int]$response.StatusCode)." }
        $view = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    } finally { $response.Dispose() }
    if ($view.characterId -cne $characterId -or $view.catalogReleaseId -cne $expectedRelease -or $view.catalogHash -cne $expectedHash) {
        throw 'Authenticated inventory identity/catalog verification failed.'
    }
    $response = $http.GetAsync("http://127.0.0.1:$Port/api/v1/dev/character/session-bootstrap?contractVersion=2").GetAwaiter().GetResult()
    try {
        if ([int]$response.StatusCode -ne 200) { throw "Session verification returned HTTP $([int]$response.StatusCode)." }
        $session = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    } finally { $response.Dispose() }
    if ($session.contractVersion -cne 2 -or $session.rulesetVersion -cne 2 -or
        $session.character.id -cne $characterId -or
        $session.catalog.releaseId -cne $expectedRelease -or $session.catalog.version -cne $expectedVersion -or
        $session.catalog.hash -cne $expectedHash -or $session.catalog.hashFormat -cne 'ASHENFALL-CATALOG-CONTENT-V3' -or
        $null -eq $session.physical -or $session.physical.rules.rulesetVersion -cne 2 -or
        $session.physical.rules.mitigationK -cne 100) {
        throw 'Authenticated V3 session identity/contract/physical rules verification failed.'
    }
    # Validate timing inputs before opening the editor; the Godot domain boundary also validates the complete bootstrap.
    $weaponIds = @($session.physical.weapons | ForEach-Object { $_.itemDefinitionId })
    $weapons = @($session.definitions | Where-Object { $_.category -ceq 'weapon' })
    if ($weaponIds.Count -ne @($weaponIds | Select-Object -Unique).Count -or
        $weaponIds.Count -ne $weapons.Count -or
        @($weapons | Where-Object { $_.id -cnotin $weaponIds }).Count -or
        @($session.physical.enemies | Where-Object { $_.code -ceq 'fallen_guardian' }).Count -ne 1) {
        throw 'Authenticated physical definition verification failed.'
    }
    $timings = @($session.physical.unarmedTiming) + @($session.physical.weapons | ForEach-Object { $_.timing })
    foreach ($timing in $timings) {
        if ($null -eq $timing -or $timing.cycleMs -isnot [int] -or $timing.impactMs -isnot [int] -or
            $timing.recoveryMs -isnot [int] -or $timing.cycleMs -lt 170 -or $timing.cycleMs -gt 17000 -or
            $timing.impactMs -lt 94 -or $timing.impactMs -gt 9400 -or
            $timing.recoveryMs -lt 76 -or $timing.recoveryMs -gt 7600 -or
            $timing.recoveryMs -ne ($timing.cycleMs - $timing.impactMs)) {
            throw 'Authenticated physical timing verification failed.'
        }
    }
    if ($AdvancedEquipment -and ($session.advanced.schemaVersion -ne 1 -or $null -eq $session.advanced.instances -or $null -eq $session.advanced.sockets)) {
        throw 'Advanced equipment bootstrap capability is unavailable; stop without migrating or provisioning.'
    }
    if ($AdvancedEquipment) {
        $response = $http.GetAsync("http://127.0.0.1:$Port/api/v1/dev/character/advanced/state").GetAwaiter().GetResult()
        try {
            if ([int]$response.StatusCode -ne 200) { throw 'Reviewed advanced policy/state is unavailable; nothing was provisioned.' }
            $advancedState = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        } finally { $response.Dispose() }
        if ($advancedState.schemaVersion -cne 1 -or $advancedState.characterId -cne $characterId -or
            $advancedState.bootstrap.catalog.hash -cne $expectedHash -or $advancedState.policy.schemaVersion -cne 1 -or
            $advancedState.policy.catalogHash -cne $expectedPolicyCatalogHash -or $advancedState.policy.mapKey -cne 'preview' -or
            $advancedState.policy.mapRevision -cne 1) {
            throw 'Authenticated advanced policy/map/catalog verification failed.'
        }
        if ($InventoryAcceptance) {
            $expectedPolicyVersion = $(if($ProgressionAcceptance){'09d4.4-guaranteed-v1'}elseif($OrdinaryLoot){'09d4.3-ordinary-v1'}else{'09d4.3-guaranteed-v1'})
            $expectedDropChance = $(if($OrdinaryLoot){3000}else{10000})
            if ($advancedState.policy.version -cne $expectedPolicyVersion -or @($advancedState.policy.rewards).Count -ne 1 -or $advancedState.policy.rewards[0].dropBasisPoints -ne $expectedDropChance) {
                throw 'The character encounter policy does not match the selected loot mode. Stop without changing its history.'
            }
        }
    }
    $runtimeCheck = @"
BEGIN READ ONLY;
SELECT current_database()='ashenfall_09b3_test' AND current_user='postgres'
 AND inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet) AND inet_server_port()=5432
 AND (SELECT system_identifier::text FROM pg_control_system())='7708337984335018212'
 AND EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database()
   AND usename='ashenfall_app' AND application_name='$applicationTag');
ROLLBACK;
"@
    $runtimeResult = & $psqlPath -X -w -q -A -t -v ON_ERROR_STOP=1 -h localhost -p 5432 `
        -U postgres -d ashenfall_09b3_test -c $runtimeCheck
    if ($LASTEXITCODE -ne 0 -or ([string]($runtimeResult -join '')).Trim() -cne 't') {
        throw 'The API runtime session was not found on the verified test cluster.'
    }
    if (-not $NoEditor) {
        # A visible editor is required for the owner's interactive F6 acceptance.
        $editor = Start-Process -FilePath $GodotPath -ArgumentList @('--editor','--path',('"'+$projectRoot+'"')) -PassThru
        $null = $editor.Handle
    }
    [pscustomobject]@{
        EditorPid = $(if ($editor) { $editor.Id } else { $null })
        ApiPid = $api.Id
        ApiBinary = $apiDll
        ApiStartTimeUtc = $api.StartTime.ToUniversalTime()
        ApiAddress = "http://127.0.0.1:$Port"
        Scene = 'res://scenes/world/CharacterPersistencePreview.tscn'
        InventoryItems = @($view.items).Count
        CharacterRevision = $view.characterRevision
    }
    if ($editor) {
        Write-Host 'API stays available across F8. Close the launched Godot editor to stop its owned API. Keep this PowerShell window open.'
        while (-not $editor.WaitForExit(250)) {
            if ($api.HasExited) { throw 'The owned API exited while the editor was open.' }
        }
    }
} catch {
    if ($api -and -not $api.HasExited) { $api.Kill() }
    throw
} finally {
    try {
        if ($editor -and $api -and -not $api.HasExited) {
            # The preview bounds its final save at two seconds. Keep the API available a little longer.
            Start-Sleep -Seconds $ShutdownGraceSeconds
            if (-not $api.HasExited) { $api.Kill() }
            if (-not $api.WaitForExit(5000)) { Write-Warning 'Owned API shutdown was not confirmed; inspect the retained process.' }
        }
    } finally {
      try { if ($http) { $http.Dispose() } }
      finally {
        foreach ($key in $environmentKeys) { [Environment]::SetEnvironmentVariable($key,$savedEnvironment[$key],'Process') }
        $headerToken = $null
      }
    }
}
