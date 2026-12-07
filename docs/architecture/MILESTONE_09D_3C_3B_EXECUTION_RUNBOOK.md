# 09D.3C.3B — guarded migration and rollback-only acceptance

**C.3B PASS after separately authorized resumption on 2026-11-29.** Forward migration, controlled rollback, reapplication, all five rollback-only live tests and independent preservation verification passed. The physical schema remains installed and the original V2 release remains active. See [actual acceptance report](MILESTONE_09D_3C_3B_LIVE_ACCEPTANCE_REPORT.md), which preserves the earlier stopped attempt. This runbook is historical/reviewable execution guidance, not an instruction to rerun a non-idempotent migration on the now-installed schema. Migration authorization is not publication authorization. C.3C remains NO-GO pending HTTP safety requirements and separate authorization; its quarantined procedure was not edited or executed. Stop on any unexpected baseline, session, role, object, digest or count; do not repair/reset data automatically.

## Scope and prerequisites

Only local `ashenfall_09b3_test`, PostgreSQL18, port5432, expected system identifier `7708337984335018212`, administrative `postgres`, private existing pgpass authentication. These are historical expectations, not newly observed facts. Build reviewed sources first. No new DB/role/cluster/dependency is needed. Runtime/publisher roles must already have the reviewed non-superuser flags and baseline privileges. All original persistence/manifest/mapping/receipt migrations and twelve guards must exist.

Owner/agent must first identify relevant API, Godot, CLI and test processes. Stop only the specifically authorized test clients normally; never kill arbitrary sessions or automatically terminate connections. Before DDL the SQL below must report no other database sessions. Repeat identity/sessions immediately before each write. Do not proceed with another user's client attached.

## 1. Private workspace and read-only identity

Future authorized PowerShell session, no transcript containing secrets:

```powershell
$ErrorActionPreference = 'Stop'
Set-Location 'C:\Propio\Proyectos\Ashenfall'
$pgBin = 'C:\Program Files\PostgreSQL\18\bin'
$psql = Join-Path $pgBin 'psql.exe'
$private = Read-Host 'New absolute private evidence directory outside the repository'
$private = [IO.Path]::GetFullPath($private)
if (-not [IO.Path]::IsPathRooted($private) -or $private.StartsWith('C:\Propio\Proyectos\Ashenfall',[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $private)) { throw 'Use a new private directory outside the repository.' }
New-Item -ItemType Directory -Path $private | Out-Null
& $psql -X -w -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -c "BEGIN READ ONLY; SELECT current_database(),current_user,inet_server_addr(),inet_server_port(),current_setting('server_version'); SELECT system_identifier FROM pg_control_system(); SELECT pid,usename,application_name,state FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid(); COMMIT;"
if ($LASTEXITCODE -ne 0) { throw 'Identity/session preflight failed.' }
```

Independently confirm the reported cluster against the local installation. Database name or an environment variable alone is insufficient. Stop if any unapproved session appears. Read-only `Invoke-AshenfallBalance status`, `history`, `parameters` and `prepare-requirements` can now inspect actual release IDs/hashes and exact definition IDs. No current source ID/modifier/character state is assumed from old reports.

## 2. Backup and baseline preservation

```powershell
$backup = Join-Path $private 'before-c3b.dump'
& (Join-Path $pgBin 'pg_dump.exe') -w -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -Fc -f $backup
if ($LASTEXITCODE -ne 0) { throw 'Backup failed; stop.' }
& (Join-Path $pgBin 'pg_restore.exe') --list $backup | Set-Content -LiteralPath (Join-Path $private 'backup-toc.txt') -Encoding UTF8
if ($LASTEXITCODE -ne 0) { throw 'Archive listing failed; stop.' }
Get-FileHash -LiteralPath $backup -Algorithm SHA256 | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $private 'backup-digest.json') -Encoding UTF8
& (Join-Path $pgBin 'pg_dump.exe') -w -h localhost -p 5432 -U postgres -d ashenfall_09b3_test --schema-only -f (Join-Path $private 'before-schema.sql')
if ($LASTEXITCODE -ne 0) { throw 'Schema capture failed.' }
. '.\backend\Initialize-AshenfallBalance.ps1'
Invoke-AshenfallBalance status | Set-Content -LiteralPath (Join-Path $private 'before-status.json') -Encoding UTF8
Invoke-AshenfallBalance history | Set-Content -LiteralPath (Join-Path $private 'before-history.json') -Encoding UTF8
```

Require a non-empty custom archive and additionally decode the entire archive into a new private file with `pg_restore --file $privateDecodedSql $backup`, checking its exit code. Keep the decoded file under the same private ACL as the backup. Successful listing and complete decoding are not a full restore rehearsal. Preserve the archive, owner/grant metadata and native command evidence privately. Do not restore automatically, create a third database or change global roles. Verify role memberships/effective grants and inspect schema objects/ACLs against reviewed SQL; a surprising inherited privilege is a stop condition, not permission to weaken global security.

Prepare a private `preparation.json` from **freshly inspected** source release/hash and exact IDs, using the specification in the C.3A report. It is only a plan input: no rows are created. Verify removal amounts exactly; if the source differs from +3/+5/+10, stop and obtain a reviewed specification rather than forcing it. The owner manual character is read-only throughout this phase.

```powershell
$spec = Join-Path $private 'preparation.json' # Must already contain the reviewed actual source specification.
Invoke-AshenfallBalance acceptance-evidence --backup $backup --spec $spec --out (Join-Path $private 'before-evidence.json')
```

This explicit command uses READ ONLY/REPEATABLE READ, returns hashes only and writes a new private evidence file. It does not create backups, run SQL migrations or publish. The file includes active release/hash, archive/spec SHA256, `PreservedFingerprint` of all original catalog/progression/modifier/mapping/account/character/inventory/equipment/receipt rows, and `DataFingerprint` including new extension/marker tables or absence markers. Also capture a separate schema digest from the private schema dump and review effective privileges (schema dump includes these). Do not print raw account or receipt rows.

## 3. Reviewed migration checkpoint

C.3B executed source byte digests (owner-reviewed input digests were verified before the authorized statistics-snapshot refresh correction):

- Forward: `1193dc1b331d29a444d38c4e548c753de58e4b459a6d4b2ead114dd72cd33676`.
- Rollback: `c4d2870a9fa5007453956a2366892428f9d2bff253cb11c1b4b5667e10314bbe`.

```powershell
$up = '.\backend\MigrationReview\PhysicalCombat09D3C2.Test.sql'
$down = '.\backend\MigrationReview\PhysicalCombat09D3C2.Test.Rollback.sql'
if ((Get-FileHash $up -Algorithm SHA256).Hash.ToLowerInvariant() -ne '1193dc1b331d29a444d38c4e548c753de58e4b459a6d4b2ead114dd72cd33676') { throw 'Forward review digest changed.' }
if ((Get-FileHash $down -Algorithm SHA256).Hash.ToLowerInvariant() -ne 'c4d2870a9fa5007453956a2366892428f9d2bff253cb11c1b4b5667e10314bbe') { throw 'Rollback review digest changed.' }
# Repeat identity and no-other-session verification immediately before proceeding.
& $psql -X -w -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -f $up
if ($LASTEXITCODE -ne 0) { throw 'Migration failed; inspect committed state, do not retry blindly.' }
```

Expected intentional changes: two physical-content tables, their guarded function/triggers, expanded V3 manifest CHECK, narrowly scoped grants and an admin-only `physical_combat_schema_review` marker (`09D.3C.2.physical.v1`, time and identity). Original EF migration history is untouched; this is an explicitly managed SQL schema extension, not an unregistered EF migration. Record approved script byte hashes privately alongside the marker and verify actual columns, constraints, FKs, functions, enabled triggers and effective ACLs. The marker alone does not attest the complete schema or SQL bytes.

Both scripts now reject every other database session, including idle clients, before and after acquiring the publication advisory lock, clearing the cached statistics snapshot before each observation. They validate the twelve guards by schema/table/function/events/timing and the exact published index expression/predicate. These are point-in-time checks, not admission control: maintain operational quiescence throughout DDL. Do not terminate sessions automatically. Effective inherited memberships and unexpected runtime/publisher/PUBLIC privileges are stop conditions; no global role repair is authorized. The dependent-content refusal test must run with no unrelated session, otherwise its rejection could be caused by the session guard instead of dependent content.

No gameplay catalog/character/receipt row should change. The new content tables must be empty; the marker must contain exactly its one expected row. App gets SELECT only; publisher DML remains draft-only; no PUBLIC function execute. Compare the post-migration preserved-data fingerprint with `before-evidence.json`; only the documented schema/marker differences are intentional.

## 4. Controlled rollback and reapplication

After verifying empty new content, no V3 manifest and quiescent clients:

```powershell
& $psql -X -w -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -f $down
if ($LASTEXITCODE -ne 0) { throw 'Rollback refused/failed; stop. Never delete content to make it pass.' }
# Independently verify original schema/grants/data fingerprint, then repeat identity/session checks.
& $psql -X -w -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -f $up
if ($LASTEXITCODE -ne 0) { throw 'Reapplication failed; stop.' }
Invoke-AshenfallBalance acceptance-evidence --backup $backup --spec $spec --out (Join-Path $private 'post-migration-evidence.json')
$pre = Get-Content -LiteralPath (Join-Path $private 'before-evidence.json') -Raw | ConvertFrom-Json
$post = Get-Content -LiteralPath (Join-Path $private 'post-migration-evidence.json') -Raw | ConvertFrom-Json
if ($pre.PreservedFingerprint -ne $post.PreservedFingerprint -or $pre.ActiveRelease -ne $post.ActiveRelease -or $pre.ActiveHash -ne $post.ActiveHash) { throw 'Existing data changed; stop.' }
```

Rollback deliberately refuses any V3 manifest or any new content row. It never destroys content, changes receipts or attempts a retired-release reactivation. Application/schema rollback and forward restoration are different operations.

## 5. Rollback-only tests — exact scope

In the future authorized test child process, clear other database opt-ins first. Set only:

```powershell
Get-ChildItem Env: | Where-Object { $_.Name -like 'ASHENFALL_*' } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
$env:ASHENFALL_09D3C3B_LIVE = '1'
$env:ASHENFALL_09D3C3B_AUTHORIZATION = 'rollback-only'
$env:ASHENFALL_09D3C3B_EVIDENCE = Join-Path $private 'post-migration-evidence.json'
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore --filter 'FullyQualifiedName~PhysicalBalanceLiveTests' --logger 'console;verbosity=normal'
if ($LASTEXITCODE -ne 0) { throw 'C.3B acceptance failed; do not publish.' }
```

Five prepared cases cover migration/rollback/reapplication/injected DDL failure; complete V3 publication/no-op/duplicate/forward restore/immutability; invalid persisted rules/timing/hash/manifest/class/item mappings and precision; publication versus command lock/read consistency; V1/V2 receipt replay and equipment/receipt rollback across an uncommitted V3 transition. Account/character/item GUIDs form an exact in-memory fixture ledger, are distinct from the manual character and exist only inside the owning transaction.

Every mutating transaction ends in `finally` rollback. Secondary command entry is explicitly rolled back; fingerprints use read-only commits only. The committed-transition test is **not** part of this filter and needs independent C.3C authorization. Do not enable broad historical live-test opt-ins: their V2/fixture assumptions have not been converted into a V3 acceptance claim.

## 6. Independent final verification and interruption handling

Fresh connections must verify identical active ID/hash, all historical V1/V2 hashes, account/character/inventory/equipment/receipt hashes, no temporary releases/definitions/fixture IDs, empty new content tables and intact guards. Export a new private evidence file and compare full `DataFingerprint` with post-migration evidence. Compare a new private schema dump: only the accepted migration differences from the original schema are allowed. The marker's application time changed intentionally during controlled reapplication; compare post-migration baselines, not the pre-reapplication marker timestamp.

Any timeout, interrupted process, wrong count/hash/privilege, unexpected session, unverified archive or failed test means **STOP / NO-GO**. PostgreSQL connection loss rolls back uncommitted tests, but independently verify rather than assuming preservation. Retain private evidence; never broaden DELETE, disable guards, rebuild the DB or automatically restore the archive. The intended final C.3B state is the migrated schema with the original V2 active catalog and all original gameplay data intact. **Stop before persistent publication.**
