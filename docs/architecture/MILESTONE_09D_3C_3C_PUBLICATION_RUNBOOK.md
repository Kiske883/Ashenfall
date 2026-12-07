# 09D.3C.3C — future persistent V3 publication

**NOT EXECUTED. Separate owner authorization after C.3B acceptance is mandatory.** C.3B's migration/rollback-only approval does not authorize this runbook. Stop before C.4 Godot gameplay acceptance.

**STOP — 2026-11-29 C.3B finding:** section 5 below is an obsolete, unaccepted procedure. Do not execute it. Mandatory corrections (redirect-disabled HTTP, effective read-only verification on actual API connections, and guaranteed bounded process/secret cleanup) remain incomplete after automated execution-policy review rejected the attempted documentation-edit command. No API launch was attempted. See the C.3B live acceptance report. Backup preparation must also include a non-empty archive check and complete local archive decoding as specified in the updated C.3B runbook. C.3C is NO-GO until these gates and C.3B acceptance are complete.

## 1. Fresh baseline and source inspection

Repeat the C.3B runbook's independent database/cluster/host/port/admin checks, relevant process/session review, private custom-format backup plus `pg_restore --list`, archive digest, original-data/schema fingerprints and release/manifest inventory. Use a new private directory and new filenames; never overwrite accepted evidence. Verify the C.3B schema marker, actual constraints/guards/grants and all historical hashes. Existing V1/V2 formats remain immutable.

Run these **database-read commands only after C.3C authorization**:

```powershell
. 'C:\Propio\Proyectos\Ashenfall\backend\Initialize-AshenfallBalance.ps1'
Invoke-AshenfallBalance status
Invoke-AshenfallBalance history
Invoke-AshenfallBalance parameters --filter guardian_sword
Invoke-AshenfallBalance parameters --filter training_battle_axe
Invoke-AshenfallBalance prepare-requirements
Invoke-AshenfallBalance inspect --character d9a62a3c-4996-4276-8ab8-2c4d6f2ec988
```

These are not permission to assume historical fixture IDs, damage modifiers or the manual character's current revision. Confirm actual source hash/definition IDs, progression, owned items, equipment and receipt state. Do not repair differing values automatically. Preserve Guardian authored fields and scene overrides; no enemy armor change is part of the initial specification.

## 2. Explicit structural specification and plan

Create a private JSON specification matching `V3DraftPreparation`: `SourceReleaseId`, `SourceHash`, `MitigationK=100`, complete `WeaponTimings` (`ItemDefinitionId`, `Timing.CycleMs`, `ImpactMs`), and exact `Modifiers` operations (`Action`, `ItemDefinitionId`, `StatCode`, `ModifierKind`, `Amount`). Use verified GUIDs only; the code contains no sword/axe-specific transformation logic.

Initial configuration, conditional on verified class25/25 and level2 +2:

| Item | Explicit draft operations |
| --- | --- |
| Sword | Remove fixed_damage/flat3, max_health/flat5, max_health/percent10 **only if those exact rows exist**; add min_damage/flat8 and max_damage/flat13; timing1400/774ms |
| Axe | Add min_damage/flat23 and max_damage/flat43; timing2000/1106ms |
| Shield | Add armor/flat20 |

All referenced weapon definitions need timing rows. If additional source weapons or conflicting existing rows exist, stop for a revised reviewed specification; do not invent defaults, upsert over existing rows, or remove unrelated modifiers. Ordinary later numeric balance uses `plan --set` without structural operations.

```powershell
# Requires database READ access; creates a local plan file only, no catalog rows.
Invoke-AshenfallBalance prepare-v3 --version reviewed-initial-physical-v3 --spec $privateSpec --character d9a62a3c-4996-4276-8ab8-2c4d6f2ec988 --out $privatePlan
Invoke-AshenfallBalance show-plan --plan $privatePlan # Database-free inspection.
Invoke-AshenfallBalance validate --plan $privatePlan
Get-FileHash -LiteralPath $privatePlan -Algorithm SHA256
```

Review plan schema2, active/source IDs/formats/hashes, target V3/ruleset2, complete numeric/structural differences, candidate configuration signature/hash, mapping counts and validation results. Expected current and owned-equipment projections must agree with actual inputs: unarmed27/27 at1700/940; sword35/40 at1400/774; axe50/70 at2000/1106; shield armor20; HP105; crit5%/+100%; K100. Theoretical DPS16.67647/28.125/31.50 is not measured gameplay DPS. Projections use actual owned items; missing owned gear does not authorize granting it.

**Owner must approve this exact operation/version/target hash and plan-file SHA256 before activation.** Any source change, unexpected revision or new preparation changes requires a fresh plan and review. Unsupported old plans are rejected, never silently upgraded.

## 3. Choose the publication acceptance path explicitly

### Normal publication

After exact approval and repeated fresh preflight:

```powershell
# INTENTIONAL PERSISTENT CATALOG PUBLICATION — separate exact-candidate approval required.
Invoke-AshenfallBalance apply --plan $privatePlan --apply
```

This stages the full draft and revalidates persisted data inside the existing protected transaction, then atomically retires/activates. No second publisher is used. Repeating the identical approved operation returns AlreadyApplied without reactivating historical content. Failure must leave the previous release active and no partial staged draft; independently verify actual state before retrying after transport/process interruption.

### Optional committed-transition receipt test, instead of the normal apply

This is a separate, intentionally persistent acceptance path. **Do not run it after normal activation or describe it as rollback-only.** It creates one uniquely identified synthetic character/owned weapon and a real version1 receipt, commits that fixture, publishes the exact approved plan through the same service, then replays the original receipt on a fresh connection. A private exact-ID ledger is written before its first mutation. Finally it cleans only that fixture; the approved V3 release deliberately remains active.

It requires a fresh private acceptance-evidence JSON from the C.3B format, bound to the new backup/spec/baseline. Independently verify backup readability. Set only the following in the authorized child process:

```powershell
$env:ASHENFALL_09D3C3C_COMMITTED = '1'
$env:ASHENFALL_09D3C3C_AUTHORIZATION = 'publish-approved-and-clean-own-fixture'
$env:ASHENFALL_09D3C3C_APPROVED_PLAN = $privatePlan
$env:ASHENFALL_09D3C3C_APPROVED_SHA256 = (Get-FileHash -LiteralPath $privatePlan -Algorithm SHA256).Hash.ToLowerInvariant()
$env:ASHENFALL_09D3C3C_EVIDENCE = $freshEvidence
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore --filter 'FullyQualifiedName~PhysicalCommittedReceiptLiveTests'
if ($LASTEXITCODE -ne 0) { throw 'Committed acceptance failed: inspect active state and private fixture ledger. Do not rerun blindly.' }
```

Never enable these flags during C.3B. On interrupted/unknown fixture commit, use the private ledger to identify exact account/character/item/operation IDs and independently determine what committed before cleanup. Do not delete the owner's character or broadly remove receipts. If cleanup ownership/count checks fail, stop without broadening predicates. Keep unresolved receipt history until recovery is reviewed.

## 4. Fresh independent post-publication checks

Use fresh connections and new private evidence exports. Require exactly one active release equal to the plan operation/hash, V3 manifest with verified canonical hash, previous release retired and all historical core/extension hashes unchanged. Compare original characters/owned items/equipment/receipts and identities/XP/revisions with the baseline; exclude only the explicitly recorded temporary receipt fixture while it exists, then verify its exact IDs are absent after cleanup. In normal publication no player rows change at all.

Schema/ACLs must match C.3B acceptance. New physical content and manifests are intentional differences; no old definition/content row may be rewritten. Do not compare a whole-catalog fingerprint expecting equality after an intentional publication: compare preserved historical content and player/receipt rows separately, and validate the new release against its plan.

## 5. Read-only real HTTP verification, without entering C.4

The existing `Start-AshenfallInventoryPreview.ps1` is pinned to the historical V2 release/hash. **Do not weaken or use that guard to launch V3.** The authorized C.3C agent must launch a separate current-source API with explicit test DB/process configuration and no editor, verify its listener PID and its PostgreSQL application-name session on the verified cluster, then perform GET only. If policy blocks startup, stop that operation and report it.

Use a free loopback port5093, existing pgpass and these process-local settings; no token appears in arguments or output:

```powershell
# Future authorized private session only. Build output and API lifetime are owned by this session.
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5093'
$env:PGOPTIONS = '-c default_transaction_read_only=on'
$appName = 'c3c-snapshot-' + [guid]::NewGuid().ToString('N')
$env:ASHENFALL_DB_CONNECTION = "Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Application Name=$appName"
$env:ASHENFALL_CHARACTERS_ENABLED = '1'
# Read the existing manual subject privately after the independent cluster preflight.
$subjectSql = @'
BEGIN READ ONLY;
DO $$ BEGIN
 IF current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres' OR inet_server_port()<>5432
 OR inet_server_addr() IS NULL OR inet_server_addr() NOT IN ('127.0.0.1'::inet,'::1'::inet)
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'Snapshot identity preflight failed'; END IF;
END $$;
SELECT a.provider_subject FROM public.accounts a JOIN public.player_characters p ON p.account_id=a.id
 WHERE p.id='d9a62a3c-4996-4276-8ab8-2c4d6f2ec988' AND p.deleted_at IS NULL AND a.identity_provider='local_development';
COMMIT;
'@
$subjects = @(& 'C:\Program Files\PostgreSQL\18\bin\psql.exe' -X -w -q -A -t -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -c $subjectSql)
if ($LASTEXITCODE -ne 0 -or $subjects.Count -ne 1 -or [string]::IsNullOrWhiteSpace($subjects[0])) { throw 'Manual account resolution failed.' }
$verifiedManualSubject = [string]$subjects[0]
# Never echo it or select/create another account automatically.
$env:ASHENFALL_DEV_IDENTITY_SUBJECT = $verifiedManualSubject
$secret = [Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')
if ([string]::IsNullOrWhiteSpace($secret) -or $secret.Length -lt 32 -or $secret -match '[\x00-\x1f\x7f]') { throw 'Existing private token unavailable.' }
$env:ASHENFALL_DEV_IDENTITY_TOKEN = $secret
if (Get-NetTCPConnection -LocalPort 5093 -State Listen -ErrorAction SilentlyContinue) { throw 'Port occupied; do not contact its unverified listener.' }
$build = Join-Path $private 'api-build'
dotnet build backend/Ashenfall.Api/Ashenfall.Api.csproj --no-restore --output $build
if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
$api = Start-Process -FilePath (Join-Path $build 'Ashenfall.Api.exe') -WorkingDirectory 'C:\Propio\Proyectos\Ashenfall' -WindowStyle Hidden -PassThru
# Wait boundedly; require this exact PID to own the listener before the request.
$owned = $false
for ($attempt=0; $attempt -lt 50; $attempt++) {
    if ($api.HasExited) { throw 'Owned API exited.' }
    if (Get-NetTCPConnection -LocalPort 5093 -State Listen -ErrorAction SilentlyContinue | Where-Object { $_.OwningProcess -eq $api.Id }) { $owned=$true; break }
    Start-Sleep -Milliseconds 200
}
if (-not $owned) { throw 'Owned API listener missing.' }
$snapshot = Invoke-RestMethod -Uri 'http://127.0.0.1:5093/api/v1/dev/character/gameplay-snapshot-v3' -Headers @{ 'X-Ashenfall-Dev-Token'=$secret }
$secret = $null
```

Before interpreting the response as accepted evidence, independently confirm the API's `$appName` session uses `ashenfall_app` on `ashenfall_09b3_test` at the verified cluster, using read-only `pg_stat_activity` inspection. The snapshot must be schema3/ruleset2, preserve manual identity/class/revision and match the active V3 hash and effective inputs. Verify XP separately; do not mutate equipment merely to generate a different response. Keep diagnostics/token headers private; never use `Authorization: Bearer` here. Stop only the API PID created above (verify process identity/start time if PID could have been reused), remove process-local token/config values and close the private shell afterward. No Godot/editor startup belongs to this runbook.

## 6. Restoration preparation and stop point

```powershell
# V3-to-V3 forward restoration: local plan only until separately approved.
Invoke-AshenfallBalance restore-plan --from $previousV3Release --version reviewed-forward-restoration --out $newRestorePlan
# Restoring historical V2 into V3 additionally requires an explicit compatible specification:
Invoke-AshenfallBalance restore-plan --from $historicalV2Release --spec $reviewedV2ToV3Spec --version reviewed-compatible-restoration --out $newCompatiblePlan
```

V2-to-V3 restoration without complete explicit timing/K/structural input is rejected. V1 combat transformation is not invented. Reusing old numbers inside ruleset2 does not restore old mechanics or authorize binary/schema rollback. Never reactivate a retired release or drop dependent physical tables. Review and retain the restoration plan; do not apply it automatically after tests.

Record actual release/hash, independent preservation, receipt replay and HTTP evidence. If any check fails, stop and report exact committed state; no automatic migration reversal/publication/restoration. **Stop before C.4 gameplay acceptance and await owner feedback.**
