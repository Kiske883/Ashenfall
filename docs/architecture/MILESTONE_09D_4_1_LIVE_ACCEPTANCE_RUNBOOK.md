# 09D.4.1 — live acceptance runbook (PREPARED, NOT EXECUTED)

**Execution update 2026-12-07:** consolidated owner authorization superseded the
separate intermediate approvals below. The recorded procedure has now been
executed through technical acceptance; see [actual results and playable startup](MILESTONE_09D_4_LIVE_ACCEPTANCE_REPORT.md).
Original prerequisites remain historical review evidence. Do not rerun them
blindly against the now-installed, populated schema and successor catalog.

2026-12-06. **No step in this document is currently authorized for execution.** Obtain separate owner authorization for each gate. Never connect to the protected development database. Use only `ashenfall_09b3_test`, loopback port 5432, PostgreSQL 18, cluster `7708337984335018212`. Historical IDs/hashes are expectations, not fresh database observations.

## Gate 1 — read-only identity and baseline

Stop API/editor/test clients cleanly; do not terminate an unexpected session automatically. Use an unrecorded private PowerShell window and existing pgpass authentication. Do not read `.env.local` into output, pass passwords/tokens as arguments, or override execution policy.

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
$psql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
& $psql -X -w -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5432 -U postgres -d ashenfall_09b3_test -c "BEGIN READ ONLY; SELECT current_database(),current_user,session_user,inet_server_addr(),inet_server_port(),current_setting('server_version_num'); SELECT system_identifier FROM pg_control_system(); SELECT pid,usename,application_name FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid(); SELECT r.id,r.version_key,r.status,m.hash_format,m.content_sha256 FROM catalog_releases r JOIN catalog_v2_manifest m ON m.release_id=r.id WHERE r.status='published'; COMMIT;"
if ($LASTEXITCODE -ne 0) { throw 'Read-only preflight failed. Stop.' }
```

Inspect the exact migration markers with a here-string that preserves the quoted SQL identifier:

```powershell
@'
BEGIN READ ONLY;
SELECT * FROM public."__EFMigrationsHistory" ORDER BY "MigrationId";
COMMIT;
'@ | & $psql -X -w -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5432 -U postgres -d ashenfall_09b3_test -f -
if ($LASTEXITCODE -ne 0) { throw 'Marker preflight failed.' }
```

Expected original active release: `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c`, version `reviewed-initial-physical-v3`, V3 hash `48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a`. Expected original EF marker set: InitialRpgCatalog and EquipmentOperationReceipts, exactly two rows. Physical review marker must be `09D.3C.2.physical.v1`. **Stop on any difference; obtain a new review, do not edit the database to match this document.** Recompute actual canonical V3 content with existing catalog reader/Balance inspection, not by hashing PostgreSQL JSON text.

Independently verify table/index definitions, all 14 original trigger relation/function/event identities, `pg_get_functiondef` body fingerprints, owner/ACLs and runtime role flags/memberships. Migration additionally checks trigger predicates/arguments/security, publication-index identity and marker prerequisites under locks. Administrative function/role changes by an uncoordinated DBA remain outside cooperative advisory locking; quiescence and independent before/after DDL/ACL fingerprints are required.

Capture the actual manual character, inventory/equipment and all catalog rows privately. Preserve its actual XP/revision/IDs, rather than assuming old acceptance values. No mutation test may select the manual character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`.

## Gate 2 — verified private backup and evidence

Approve a new private directory outside the repository, restricted to the owner, with no reparse-point redirection. Choose a nonexistent archive path. This contains personal/test data: do not upload, print contents or commit it.

```powershell
$backupPath = Read-Host 'New absolute private backup archive path outside the repository'
if (-not [IO.Path]::IsPathRooted($backupPath) -or (Test-Path -LiteralPath $backupPath)) { throw 'New absolute backup path required.' }
$backupPath = [IO.Path]::GetFullPath($backupPath)
$repoPrefix = [IO.Path]::GetFullPath((Get-Location).Path).TrimEnd('\') + '\'
if ($backupPath.StartsWith($repoPrefix,[StringComparison]::OrdinalIgnoreCase)) { throw 'Backup must be private and outside the repository.' }
# Repeat server/cluster verification immediately before this read-only dump.
& 'C:\Program Files\PostgreSQL\18\bin\pg_dump.exe' -w -h 127.0.0.1 -p 5432 -U postgres -d ashenfall_09b3_test -Fc -f $backupPath
if ($LASTEXITCODE -ne 0) { throw 'Backup failed.' }
& 'C:\Program Files\PostgreSQL\18\bin\pg_restore.exe' --list $backupPath
if ($LASTEXITCODE -ne 0) { throw 'Archive listing failed.' }
$backupSha256 = (Get-FileHash -LiteralPath $backupPath -Algorithm SHA256).Hash.ToLowerInvariant()
```

Archive listing/hash do not prove a successful restore. Do not automatically restore or create another database. Preserve ACL/owner/schema fingerprints separately. Recovery is an owner-reviewed operation, never an exception-handler action.

The opt-in test evidence file is private JSON, camelCase, with exactly these typed fields (placeholders below are **not executable fixture data**):

```json
{
  "schemaVersion": 1,
  "database": "ashenfall_09b3_test",
  "cluster": "7708337984335018212",
  "backupPath": "<private absolute custom-format archive path>",
  "backupHash": "<actual archive SHA-256>",
  "baselineHash": "<fresh AdvancedEquipmentLiveTests fingerprint SHA-256>",
  "policyId": "<approved published deterministic acceptance policy UUID>",
  "policyHash": "<actual canonical policy SHA-256>",
  "defeat": {
    "characterId": "<dedicated disposable fixture UUID>",
    "subject": "acceptance-09d4-<unique namespace>-defeat",
    "runId": "<current live registered run UUID>",
    "spawnKey": "guardian",
    "hostId": "<equipped generated progression host UUID>",
    "looseGemId": "00000000-0000-0000-0000-000000000000",
    "socketedGemId": "00000000-0000-0000-0000-000000000000",
    "dropId": "00000000-0000-0000-0000-000000000000"
  },
  "pickup": {
    "characterId": "<different disposable fixture UUID>",
    "subject": "acceptance-09d4-<same namespace>-pickup",
    "runId": "<current completed Guardian run UUID>",
    "spawnKey": "guardian",
    "hostId": "<unequipped generated host, at least two sockets>",
    "looseGemId": "<compatible loose owned gem UUID>",
    "socketedGemId": "<different compatible gem in host socket 1>",
    "dropId": "<unclaimed current run generated drop UUID>"
  }
}
```

Socket 0 must be empty; the pickup host must be unequipped so the occupied-host deletion probe exercises the new protection. Drop source definitions must still be active for raw negative probes. All item IDs are verified against their fixture owner before any test mutation. Both subjects/characters must be distinct, active and absent from owner data. Pre-schema/read-only evidence uses empty UUID fixtures; those phases never dereference them. Backup digest/magic and evidence paths are checked before any connection. The owner must independently verify private-directory permissions.

To obtain a **read-only fingerprint candidate** after backup, use a temporary evidence `baselineHash` of 64 zeroes and phase `read-only`. The method prints only a digest for owner review; it does not accept or persist a baseline automatically:

```powershell
# Only after explicit read-only test authorization. Use a disposable child/session.
Get-ChildItem Env: | Where-Object Name -like 'ASHENFALL_*' |
    ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
$env:ASHENFALL_09D4_LIVE = '1'
$env:ASHENFALL_09D4_AUTHORIZATION = 'rollback-only'
$env:ASHENFALL_09D4_PHASE = 'read-only'
$env:ASHENFALL_09D4_EVIDENCE = Read-Host 'Existing private evidence JSON path'
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore --filter 'FullyQualifiedName~ReadOnlyBaselineCandidateForOwnerReview' --logger 'console;verbosity=detailed'
if ($LASTEXITCODE -ne 0) { throw 'Read-only baseline review failed.' }
```

The fingerprint covers 24 fixed whitelisted tables, including all six advanced tables when installed, plus public-table ACL/owner/constraint definitions and trigger/function definitions. Rows are ordered and hashed inside a read-only REPEATABLE READ transaction; plaintext rows are not logged. PostgreSQL text is used consistently for before/after preservation fingerprints, **not gameplay/policy canonical hashes**. Capture independent column/index/function/role metadata in addition: this test digest is not a full cluster backup, role/configuration audit or proof of absent external side effects.

## Gate 3 — migration rollback acceptance, then separately approved installation

After quiescence and owner approval of backup/evidence/baseline:

```powershell
$env:ASHENFALL_09D4_PHASE = 'migration'
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore --filter 'FullyQualifiedName~ForwardFailureAndEmptyRollbackPreserveExactBaseline' --logger 'console;verbosity=normal'
if ($LASTEXITCODE -ne 0) { throw 'Migration acceptance failed; do not install.' }
```

This test strips only psql directives and outer BEGIN/COMMIT and runs the actual forward/reverse artifacts in an outer transaction. It injects failure after forward DDL, rolls back a savepoint, tests empty reverse/reapply and finally rolls back everything. Fresh connections must reproduce the original fingerprint. No second connection is open during the migration's quiescence check.

Only with a **separate persistent migration authorization**, repeat preflight and execute:

```powershell
& $psql -X -w -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5432 -U postgres -d ashenfall_09b3_test -f backend/MigrationReview/AdvancedEquipment09D4.Test.sql
if ($LASTEXITCODE -ne 0) { throw 'Migration stopped; inspect exact committed state, do not retry blindly.' }
```

The entire artifact is transactional, with 8-second lock and 30-second statement timeouts. Lock order: identity-only check → exclusive publication advisory lock → deterministic ACCESS EXCLUSIVE existing-table locks → baseline/schema/guard/privilege/quiescence checks → additive DDL. It neither drops/rebuilds a database nor edits a catalog release. Unexpected/missing objects or concurrent startup fail closed. No FORCE/termination or guard disabling is permitted.

## Gate 4 — schema, permissions and immutable-policy verification

Independently inspect all new CHECKs, indexes, composite ownership FKs, deferred trigger identities, old/new guards, exact migration marker and grants. App: policy SELECT only; instances/runs/drops SELECT/INSERT/UPDATE; socket SELECT/INSERT/DELETE; receipt SELECT/INSERT. No app schema CREATE, policy/catalog DML, broad advanced DELETE, role/cluster changes or PUBLIC table/function grants. Check `pg_control_system` verification works under the restricted app's existing permissions; stop rather than granting cluster-wide privileges automatically.

Compute a new private fingerprint after the intended schema delta and compare every original table/guard/owner/ACL against Gate 1. Do not merely compare row counts.

## Gate 5 — separately approved catalog/policy/fixture provisioning

Approve real target IDs, any minimal catalog additions and exact policy values first. `tests/fixtures/advanced-equipment-acceptance.synthetic-v1.json` is **synthetic proposed data**, not a live seed. Its `ee...` IDs and repeated `a` catalog marker are not real verified catalog provenance. Keep the original synthetic regression policy unchanged.

Existing axe/sword archetypes must resolve through actual explicit catalog relationships. Verify whether shield/chest/three compatible nonstackable gems exist. If absent, stop for separate catalog-content/publication approval; never insert definitions into a published release. A new approved release needs normal validator, real V3 hash and historical mappings, plus a renewed baseline/backup review. Do not alter the forward script's original baseline to force an already changed environment through without review.

Controlled policy entry points are `AdvancedPolicyProvisioner.Validate`, `PublishAsync` and `PublishInTransactionAsync`. They are **not routes, startup hooks or automatic test fixtures**. A separately authorized administration driver must supply an explicit policy UUID, reviewed JSON and a pinned test-only admin DbContext. The path verifies actual target identity, takes the existing exclusive publication lock, loads/verifies the active V3 catalog, strictly decodes and validates the policy, computes the C# canonical SHA-256, inserts a draft, reloads/revalidates its persisted typed JSON and publishes it in one transaction. Duplicate exact published identity/content is a no-op; conflicting ID/version/draft fails. Runtime role cannot publish. Do not replace this with raw SQL `UPDATE published=true` or `sha256(jsonb::text)`.

Provision two **dedicated disposable characters** through existing services. Generate their equipment/gems through the approved deterministic acceptance policies, registered encounters, defeat/pickup operations and ordinary socket/equipment commands. No fake claimed drop or direct generated-item grant. Complete/claim each preparatory encounter before explicit advancement. Record exact IDs/revisions/policy hashes in a private ledger. Then leave the defeat fixture on a live Guardian with eligible equipped items and the pickup fixture in the state specified above. The two fixtures may use the same compatible deterministic policy for their current runs; evidence policy hash must match both. The ordinary random policy is a separate manual/gameplay choice.

Deterministic fixture policies each use one Guardian and one permitted rarity/archetype, with 100% fixture drop probability. They are separate policies, not a forced-rarity runtime switch. The engine is unchanged. For ordinary gameplay use the separate mixed equipment/gem probabilistic policy. A fixture provisioning driver and exact real-ID inputs must be reviewed in the newly authorized phase; none was executed here.

Published policies and run/drop/receipt history cannot be purged row-by-row. **Provisioning these fixtures is an intentional persistent ledger delta requiring explicit approval.** Do not promise zero persistent changes for provisioning. The rollback-only installed tests below preserve the entire post-provisioning baseline, including these fixture rows. After testing, optionally deactivate only ledger fixture characters via existing soft-delete services under separate approval; retain immutable policy/run/drop history. Do not mutate or delete the owner's character. Never broaden cleanup or use CASCADE/TRUNCATE.

## Gate 6 — live rollback-only tests and separately controlled HTTP/restart acceptance

Record/review a fresh post-provisioning baseline in the private evidence. Disable all unrelated write opt-ins. These installed tests use caller-owned transactions and fresh-connection before/after fingerprints; independent connection concurrency is genuine PostgreSQL blocking observed with `pg_blocking_pids`:

```powershell
$env:ASHENFALL_09D4_PHASE = 'installed'
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore --filter 'FullyQualifiedName~AdvancedEquipmentLiveTests' --logger 'console;verbosity=normal'
if ($LASTEXITCODE -ne 0) { throw 'Live acceptance failed; preserve evidence and stop.' }
```

The prepared matrix covers malformed/missing/null/zero/duplicate generation IDs, claim without ownership, stored hash mismatch, owned-only revision drift, quantity, metadata removal/downgrade, policy immutability/draft-run/hash checks, socket ownership/index/duplicate/equip/host-removal protection, actual reward/receipt replay and XP atomicity, five SaveChanges failure points, legitimate later owned-item removal preserving claimed history, policy draft/publish/readback/no-op rollback, and actual pending-drop successor publication success/rejection under rollback. Concurrent defeat/pickup/insert/extract uses two app connections: A holds its character lock, B waits, A rolls back, B executes and rolls back. **This proves serialization and rollback, not a committed winner/replay across connections.** Do not misreport it as committed duplicate acceptance.

Real TCP committed-receipt/lost-ack/API-restart acceptance is a **separate persistent fixture-only authorization gate**. It cannot run inside a transaction invisible to the external API, and it cannot use the existing read-only native acceptance profile for POST. Do not weaken that profile or bypass a process policy rejection. The present live test class intentionally does not auto-start a writable API or commit advanced history.

Use the normal restricted-application API startup mechanism in a newly reviewed fixture-specific process, with explicit test DB/cluster, unique `acceptance-09d4-...` subject, Development gate, advanced policy UUID, advanced/reward flags, and an ephemeral private token in process environment only. The existing inventory launcher pins the **manual** character/subject: **do not use it to run mutation tests on that character**. Review a fixture-specific launcher/owned-process driver before this gate; this task has not added or executed one. Confirm owned listener PID/start identity and actual database connection before sending a header. Use `X-Ashenfall-Dev-Token`; never Bearer, redirects, proxy forwarding or token-bearing arguments/logs.

Required exact HTTP protocol after that driver is approved:

1. `GET /api/v1/dev/character/advanced/state`; verify fixture identity, canonical policy/catalog hashes, run ID and baseline revisions/XP.
2. Save an immutable schema-1 command to `AdvancedJournal`; POST `/api/v1/dev/character/advanced/commands` with a unique ledger operation ID. Use a controlled client disconnect after the server commits; the server must not accept client-supplied generation/XP values.
3. Stop only the retained owned API process, allow bounded persistence completion, restart it against the same DB/subject/endpoint/policy with newly configured private authentication. Replay the **identical command**. Assert identical operation/receipt/outcome/hash and no extra XP/drop/item/socket mutation; compare fresh SQL fingerprints/expected fixture deltas.
4. Perform concurrent committed duplicates only under this explicit fixture-only gate, then confirm one logical winner and one durable receipt. Record expected persistent history; never delete receipts to make preservation checks pass.
5. Recover the journal using the real Godot client/preview. Verify client state adopts the latest baseline rather than old receipt revisions; preserve current HP and captured attack profiles. Then test training with rewards disabled and customization allowed. Training must neither replay normal reward journals nor create reward receipts.

External writable HTTP process/restart/lost-ack automation remains **prepared as this explicit acceptance protocol, not an implemented or executed native test runner**. Existing synthetic client/journal tests remain supporting offline evidence only. This is a declared next-phase tooling/manual gate, not a claim of a blocked or passed operation.

## Gate 7 — owner manual acceptance and closure decision

Use only a newly approved dedicated fixture preview configuration until the owner explicitly approves their character. Inspect all four rarities without relying on random farming, sword/axe cadence, shield/armor, generation bounds, item XP/levels/potential, independent equip requirements, numerical enchantments and compatible recoverable gems. Strength/vitality are supported attribute modifiers but do not imply unapproved derived damage/HP formulas; critical chance is an existing combat input. Test name/reset, extraction/reuse, no duplicate pickup/reward after F6/F8/restart, explicit encounter advancement, API loss, no-free-healing, mobile retreat/interruption and training isolation. Check actual rendered UI/placement. Do not close 09D.4 from headless/SQL results alone.

## Failure, interruption and rollback

On identity/catalog/marker/role/guard/hash/ownership/fingerprint mismatch: stop before further writes. Do not rewrite evidence automatically, kill unknown sessions, weaken assertions or restore a historical state blindly. On failed tests, outer transactions roll back; a process/connection crash also rolls back uncommitted changes, but independently inspect fresh state and any intentional provisioning/HTTP ledger commits. Quarantine pending command files; never discard an unknown outcome without server reconciliation.

Empty-only schema rollback is separately authorized and locks every new table before testing emptiness. It refuses populated state and unexpected migration markers. Once policies/items/runs/receipts exist, disable writes and retain additive schema/history. Characters with advanced metadata fail closed when advanced support is disabled; they must not silently revert to catalog-only stats. No XP subtraction, item/receipt deletion, CASCADE or restore-over-later-data compensation is part of this runbook.

All live test results remain **UNEXECUTED** until authorization, exact fixtures/evidence and the required process/tooling gates exist. Stop here for owner review.
