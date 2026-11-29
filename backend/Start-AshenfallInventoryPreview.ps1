# Explicit manual inventory preview. No grants, migrations, publication or automatic equipment changes.
param(
    [ValidateRange(1024,65535)][int]$Port = 5097,
    [switch]$NoEditor,
    [string]$GodotPath = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe',
    [string]$BuildOutputDirectory
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$psqlPath = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
$characterId = 'd9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
$expectedRelease = 'a5897962-2202-4fe1-b7bb-99a12597ab5d'
$expectedHash = 'af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e'
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port is occupied. Do not reuse or stop its unverified process."
}
if (-not $NoEditor -and -not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) {
    throw 'Godot .NET editor executable was not found.'
}
$headerToken = [Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')
if ([string]::IsNullOrWhiteSpace($headerToken) -or $headerToken.Length -lt 32 -or $headerToken.Length -gt 4096 -or $headerToken -match '[\x00-\x1f\x7f]') {
    throw 'Existing private Windows user character token is unavailable or invalid. Do not print it.'
}
$environmentKeys = @('PGOPTIONS','ASPNETCORE_ENVIRONMENT','DOTNET_ENVIRONMENT','ASPNETCORE_URLS',
    'ASHENFALL_DB_CONNECTION','ASHENFALL_CHARACTERS_ENABLED','ASHENFALL_DEV_IDENTITY_SUBJECT',
    'ASHENFALL_DEV_IDENTITY_TOKEN','ASHENFALL_CHARACTER_DEV_TOKEN','ASHENFALL_CHARACTER_API_URL',
    'ASHENFALL_CHARACTER_ID','ASHENFALL_CATALOG_API_URL')
$savedEnvironment = @{}
foreach ($key in $environmentKeys) { $savedEnvironment[$key] = [Environment]::GetEnvironmentVariable($key,'Process') }
$api = $null
$http = $null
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
   WHERE r.id='a5897962-2202-4fe1-b7bb-99a12597ab5d' AND r.status='published'
   AND m.hash_format='ASHENFALL-CATALOG-CONTENT-V2'
   AND m.content_sha256='af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e')
 AND EXISTS(SELECT 1 FROM player_characters p JOIN accounts a ON a.id=p.account_id
   WHERE p.id='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988' AND p.deleted_at IS NULL AND p.experience=100
   AND p.class_definition_id='90000000-0000-0000-0000-000000000002'
   AND a.identity_provider='local_development'
   AND a.provider_subject='manual-09c2b1-d9a62a3c-4996-4276-8ab8-2c4d6f2ec988')
 AND (SELECT count(*) FROM pg_trigger WHERE NOT tgisinternal AND tgenabled='O' AND tgname IN
 ('catalog_release_guard','character_class_catalog_guard','enemy_definition_catalog_guard',
  'item_definition_catalog_guard','class_level_rule_catalog_guard','item_modifier_catalog_guard',
  'character_mutation_guard','owned_item_mutation_guard','equipment_mutation_guard',
  'catalog_v2_manifest_guard','catalog_class_successor_guard','catalog_item_successor_guard'))=12
 AND EXISTS(SELECT 1 FROM pg_index WHERE indexrelid='public.catalog_one_published'::regclass AND indisvalid AND indisunique);
ROLLBACK;
'@
    $identityResult = & $psqlPath -X -w -q -A -t -v ON_ERROR_STOP=1 -h localhost -p 5432 `
        -U postgres -d ashenfall_09b3_test -c $preflight
    if ($LASTEXITCODE -ne 0 -or ([string]($identityResult -join '')).Trim() -cne 't') {
        throw 'Test database/cluster/catalog/manual identity preflight failed. Stop without repair.'
    }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ASPNETCORE_URLS = "http://127.0.0.1:$Port"
    # Normal runtime permissions are intentional: manual equipment commands need writes.
    # The launcher itself sends GET only, and never grants items automatically.
    $applicationTag = '09d3_manual_preview_' + [guid]::NewGuid().ToString('N')
    $env:ASHENFALL_DB_CONNECTION = 'Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Pooling=true;Options=-c default_transaction_read_only=off;Application Name=' + $applicationTag
    $env:ASHENFALL_CHARACTERS_ENABLED = '1'
    $env:ASHENFALL_DEV_IDENTITY_SUBJECT = 'manual-09c2b1-' + $characterId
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
        Start-Process -FilePath $GodotPath -ArgumentList @('--editor','--path',('"'+$projectRoot+'"')) | Out-Null
    }
    [pscustomobject]@{
        ApiPid = $api.Id
        ApiBinary = $apiDll
        ApiStartTimeUtc = $api.StartTime.ToUniversalTime()
        ApiAddress = "http://127.0.0.1:$Port"
        Scene = 'res://scenes/world/CharacterPersistencePreview.tscn'
        InventoryItems = @($view.items).Count
        CharacterRevision = $view.characterRevision
    }
} catch {
    if ($api -and -not $api.HasExited) { Stop-Process -Id $api.Id }
    throw
} finally {
    if ($http) { $http.Dispose() }
    foreach ($key in $environmentKeys) { [Environment]::SetEnvironmentVariable($key,$savedEnvironment[$key],'Process') }
    $headerToken = $null
}
