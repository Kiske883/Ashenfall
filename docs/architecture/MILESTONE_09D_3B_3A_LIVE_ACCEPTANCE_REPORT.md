# 09D.3B.3A — live migration and transactional acceptance

Date: 2026-11-28. **Database/TCP acceptance passed; NO-GO for complete B.3A
closure because rendered live Godot acceptance remains unexecuted.**
Implementation details and owner gameplay checklist are in
[the B.3 report](MILESTONE_09D_3B_3_DYNAMIC_EQUIPMENT_IMPLEMENTATION_REPORT.md).

## Authorized target and safety gate

Actual server: PostgreSQL 18.7, `::1:5432`, database `ashenfall_09b3_test`, system
identifier `7708337984335018212`. Explicit loopback connection strings and
server-side identity queries were used. `ashenfall_dev` was never connected to.
Existing pgpass authentication was reused; no password file was created or read
to output. Administrative credentials were used for inspection, backup, migration
and exact fixture cleanup; application operations used `ashenfall_app`.

Before the first database mutation:

- Captured all 14 existing table fingerprints, full manual-character baseline,
  active catalog identities/hashes and schema/grants fingerprint in a read-only
  REPEATABLE READ transaction.
- Verified all 12 existing named integrity triggers enabled, the one-published
  unique index valid, app SELECT on catalog tables and no catalog DML/schema
  CREATE/superuser/CREATEDB/CREATEROLE privileges.
- Verified no other sessions connected to this database at that inspection.
- Reviewed forward/rollback SQL and checked parity with the EF migration.
- Built the implementation/tests and passed focused schema/worker tests.
- Created a new complete custom-format backup outside the repository, protected
  by an ACL allowing the current Windows user and SYSTEM.

Private evidence directory:
`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09d3b3-03478f92d7354cbf8dc613f047412359`.
It contains no new password file. Do not copy its backup, decoded SQL, raw
responses, per-run projects or logs into the repository.

Backup: `before-equipment-receipts.backup`, 69,606 bytes, SHA-256
`9270510f390b72f918a436c8b717e2993c9a352fedfe46b81189d56c15324f79`.
`pg_dump -Fc` included data, ownership and grants. Native `pg_restore --list`
succeeded and the entire archive decoded to a separate private SQL file without
error. PostgreSQL 18 restore tools and existing administrator/role prerequisites
were inspected. **No restore was executed or claimed.** No backup was overwritten.

## Schema operations actually executed

In order:

1. Applied `backend/MigrationReview/EquipmentReceipts09D3B3.Test.sql` with native
   `psql -X -w -v ON_ERROR_STOP=1`, explicit localhost/5432/postgres/test database.
2. Ran guarded service and real TCP acceptance on disposable fixtures.
3. Stopped the owned API; removed only fixture receipts, equipment, owned items,
   characters and accounts. Verified zero receipts and zero other DB sessions.
4. Executed `EquipmentReceipts09D3B3.Test.Rollback.sql`.
5. Independently verified all 14 original fingerprints **and the exact original
   schema/grants fingerprint** restored.
6. Reapplied the same forward SQL. Repeated targeted live acceptance and cleanup;
   verified final original-domain fingerprints again through fresh connections.

Forward SQL SHA-256:
`29fead9bfb2b75cbad26a82f77d8f37c37182a1161782f2c4a13611b59578055`.
Rollback SQL SHA-256:
`ab547a6a0abac3b089926d202184ed7530fc444bb0d53c52d064198796fb0f1b`.

Both scripts start an explicit transaction, set a five-second lock timeout, and
check exact DB, administrator, loopback address, port and cluster identity before
DDL. No historical migration, catalog object or trigger was modified. The only
new relation is `equipment_operation_receipts`, with its composite primary
index, restrictive character FK and validation constraints. Runtime effective
permissions were independently observed as SELECT=true, INSERT=true,
UPDATE=false, DELETE=false. No global role or cluster configuration changed.

Final migration history contains exactly:

- `20261115111756_InitialRpgCatalog` (preserved).
- `20261128000100_EquipmentOperationReceipts` (intentional addition).

The final receipt table is empty. The migration remains applied for subsequent
owner testing; no test client or API was left running.

## PostgreSQL scenarios executed

Entry point:
`DynamicEquipmentLiveTests.RealReceiptsAtomicHandsReplayConcurrencyRollbackAndReadIsolation`.
It requires `ASHENFALL_09D3B3_LIVE=1`, the private evidence directory, a verified
backup manifest/checksum and fresh server-side cluster verification. Historical
write opt-ins were not enabled.

| Scenario | Actual evidence |
| --- | --- |
| Trusted fixture preparation | CharacterService account/create/save/grant paths; level 2, three existing active catalog items; no direct fixture item INSERT |
| Atomic sword/shield → axe | Full set committed; one main-hand axe, no shield; revision increments once; HP 121 → 105, damage 30 → 27 |
| Durable receipt replay | Stored outcome returned for the original sword operation after later revision advancement; no second mutation |
| Concurrent duplicates | Two independent contexts/connections submitted identical operation IDs/payloads; identical outcome and one revision change |
| Different payload, same ID | `operation_payload_conflict`; original receipt/equipment preserved |
| Stale revision | `revision_conflict` before mutation |
| Wrong catalog hash | `catalog_conflict` before mutation |
| Invalid opposing hands | Axe + shield rejected without partial assignment |
| Cross-character ownership | Attempt to assign the manual character's owned sword to the fixture rejected; manual state unchanged |
| No-op | Deterministic receipt, `changed=false`, unchanged revision |
| Injected rollback | SaveChanges interceptor failed at receipt insertion, after equipment SQL/revision work; fresh connection found original equipment/revision and no receipt |
| Concurrent bootstrap reader/writer | Actual reader paused after its account read; independent equipment command committed; reader returned the old complete state and fresh reader returned the new state |
| Read-only consistency settings | Interceptor queried PostgreSQL: `transaction_isolation=repeatable read`, `transaction_read_only=on`; every observed query retained the same snapshot |
| Publication coordination | Independent admin transaction held the existing exclusive advisory lock; equipment command remained blocked for 200 ms, then completed after release |
| Preservation | Owned IDs/definitions/quantities/item revisions, character identity/class/XP unchanged; manual bootstrap identical before/after |

No persistent catalog publication was attempted. Publication-lock interaction was
tested directly without changing catalog state. Replay after **catalog** activation
is supported by receipt-first ordering but was not live-tested by activating a
different catalog in this assignment. Revision-advance replay was live-tested.

The first live attempt failed before fixture creation because the test setup
called ActiveCatalogReader without an operation transaction. Setup was corrected
to use a short read-only REPEATABLE READ transaction; rerun passed. Integrity
assertions and application guards were not weakened.

## Real TCP HTTP evidence

A fresh isolated API build ran as a separate process, PID 11820, bound only to
`http://127.0.0.1:5109`. Listener ownership was verified before sending a token.
Both EF contexts inherited the same explicit test-only `ashenfall_app` connection;
cluster verification preceded fixture writes. The API subject selected only the
disposable fixture. The existing private Windows user token was supplied through
process environment, never command arguments or persisted token files.

Actual production routes/client were used for authenticated session bootstrap and
equipment-set PUTs. The fixture began unequipped at HP 105/damage 27; confirmed
sword/shield yielded HP 121/damage 30 via the real catalog/shared rules.

| Artificial transport delay | Local publication | Resulting confirmed revision |
| --- | --- | --- |
| 250 ms | 4.2004 ms | 7 |
| 2,000 ms | 0.1397 ms | 10 |
| 5,000 ms | 0.1993 ms | 13 |

Each sequence changed sword then shield while the first request was unresolved,
and saved the later desired state through ordered full-set commands. Reset
commands between vectors explain the revision spacing. These are test-transport
delays, not measured PostgreSQL processing times.

A test handler received a real HTTP 200 after commit, discarded that response
and raised an I/O failure. The normal client/coordinator retried operation
`f70a3a3d-f0bf-4f3e-a711-3d2ff26f4dc3` with identical payload/ID. A fresh DB query
found exactly one receipt; the retry resolved successfully. Concurrent real HTTP
duplicates also returned the same outcome. Authentication/error routing has
additional non-DB HTTP tests; not every failure code was separately exercised
over external TCP.

Raw TCP observations and receipt checks are private in `tcp-evidence.json`.
They are not mocked database responses. Full real API stop/restart with a
running Godot client was not executed.

## Rendered Godot: passed synthetic coverage and explicit live gap

The actual `CharacterPersistencePreview.tscn` was instantiated by
`InventoryUiValidation.tscn` with an isolated synthetic HTTP server. Actual
OpenGL rendering on GTX 650 passed visible world/camera, native gestures/scroll,
unpaused Guardian attacks and incoming damage, input suppression, immediate
local stats, captured attack damage, unchanged recovery, next-attack profile,
no-heal switching and defeated mutation rejection. Existing standalone checks
also passed 100/100 HP and 25 fixed damage.

Nine captures with prefix `09D3B3_SYNTHETIC_` are in `docs/architecture/images`.
The B.3 implementation report embeds gameplay before/open/after evidence.
Latest rendered measurement: 0.415 ms local update, 22.178 ms to next process
frame, 50.924 ms sampled frame delta. This is a single observation, not a frame
rate guarantee or a real-database performance claim.

The separate live Godot scene was written and compiled, **not executed**.
The private delay-proxy experiment first encountered compile error CS0433 for
an ambiguous logging extension type. The subsequent combined command to correct
that private harness, build it and launch live Godot was rejected by automatic
execution review: `Rejected ... blocked by policy`. No more detailed reason was
returned. No part of that rejected command executed. It was not retried using
another tool, shell or launcher. Independent synthetic regression and already
authorized DB cleanup/rollback work continued.

Consequently these remain unvalidated as a complete live Godot sequence:
250/2000/5000 ms rendered responsiveness, autosave, API outage/recovery, saved
equipment after session restart, and native graceful-close acknowledgement.
The component/unit, real TCP and synthetic gameplay evidence is not substituted
for that missing end-to-end execution.

## Cleanup, fingerprints and preserved baseline

Every fixture used a random `09d3b3-<uuid>` subject and exact account/character/
owned-item ledger outside the repository. Cleanup verified account/subject/
character relationships, the precise owned-item set and affected parent/item
counts inside a transaction. Dependent receipt IDs were recorded privately;
deletes were scoped to that verified fixture character. No owner record was
created, deleted or reset. Final fresh inspection found no `09d3b3-%` account,
zero receipts and no other sessions on the database.

Fixture character IDs (all removed):

- `a16b962d-5cb6-437c-a8f9-c4558b585ee2`.
- `233cc183-c6d7-4981-87ca-d46f4104bc67` (separate API/TCP fixture).
- `d3fc8264-e74f-4fdf-9289-63c5467f4f7d`.
- `082e4897-36e1-43b8-877b-18ce75033354`.
- `2587d85c-3e7c-4574-9eb1-68d0a0b47b13`.

Full before/after fingerprints are private, calculated as count plus SHA-256 of
the canonical `jsonb_agg(to_jsonb(row) ORDER BY to_jsonb(row)::text)` representation.
The table below records the original/final counts and matching hash prefixes;
full 64-character values were compared, not merely prefixes.

| Table | Before / final count | Matching SHA-256 prefix |
| --- | --- | --- |
| accounts | 1 / 1 | `233933893592` |
| player_characters | 1 / 1 | `c1c41c2a6e65` |
| owned_items | 4 / 4 | `5911b0ae8a41` |
| character_equipment | 2 / 2 | `b2452303bfdd` |
| catalog_releases | 4 / 4 | `e82cb29a80cc` |
| character_classes | 4 / 4 | `d6426bafde7f` |
| enemy_definitions | 4 / 4 | `b2126c1eba4a` |
| item_definitions | 16 / 16 | `8dae1e356b75` |
| class_level_rules | 8 / 8 | `363d139b9baf` |
| item_stat_modifiers | 12 / 12 | `811a10de250c` |
| catalog_v2_manifest | 3 / 3 | `96ce30f369ce` |
| catalog_class_successors | 6 / 6 | `0cc05f9d9e04` |
| catalog_item_successors | 24 / 24 | `7fed0a974da0` |

All original **13/13 domain fingerprints matched**. Rollback additionally restored
the original migration-history fingerprint and original schema/grants fingerprint
`c3e3d41755075b7943b280e1047cf3b16df28d5ebc87b29c6de4a8afe80f57a9`.
After reapply, intentional differences are the empty receipt relation/index/
constraints/grants and history entry. History count is 1 → 2; final history hash
`3e1413f39b8861780f34b320cd8974c874e29fcd878034280f6c9343d2e7385b`.
Final schema/grants hash:
`07c8d36cb9900c9d0557958e85d741abbebcfddf35cdca0673fc4aab13459141`.

Preserved active release:

- ID `a5897962-2202-4fe1-b7bb-99a12597ab5d`.
- Version `critical-validation-restored-20261125`.
- V1 `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9`.
- V2 `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`.

Preserved manual character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`: original class
`90000000-0000-0000-0000-000000000002`, XP 100, revision 31, level 2, allocations
zero, four original owned entries/total six units, item revisions 1, original
sword main hand/shield off hand. Actual shared bootstrap reads before/after
confirmed HP 121, damage 30–30, critical chance 5%, critical bonus 100%, with
the entire bootstrap identical. Historical 105/27 values are the unequipped
profile, not the preserved equipped manual baseline.

## Commands, test results and recovery

Executed migration invocation pattern (credentials remain in existing pgpass):

```powershell
& 'C:\Program Files\PostgreSQL\18\bin\psql.exe' -X -w -v ON_ERROR_STOP=1 -h localhost -p 5432 -U postgres -d ashenfall_09b3_test -f backend/MigrationReview/EquipmentReceipts09D3B3.Test.sql
```

Rollback used the corresponding `.Test.Rollback.sql` only after the documented
quiescence/empty-receipt gate. Do not execute it now merely to repeat this report.
Never automatically restore the backup. Retained real receipts need a separate
retention/retry decision before any future rollback.

Reproducible opt-in test invocation, **only after a fresh identity/backup review**:

```powershell
$env:ASHENFALL_09D3B3_LIVE='1'
# Set ASHENFALL_ACCEPTANCE_DIRECTORY to a new verified private evidence directory.
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B3/" --filter FullyQualifiedName~DynamicEquipmentLiveTests
```

Final non-DB suite: **229 passed, 0 failed, 18 skipped**. Separate live scenario
test: **1 passed, 0 failed, 0 skipped** on successful reruns; these counts are
reported separately, not combined into a misleading unique-test total.
Backend/test, Balance CLI and Godot builds succeeded with zero warnings/errors.
Ten standalone/headless regressions and rendered synthetic inventory validation
passed. No Git write, persistent catalog publication or development DB access
occurred. Read-only Git inspection and a private-artifact filename scan were used.

Owner manual steps are in the B.3 report. The environment is migrated and clean,
but **NO-GO for complete B.3/B.3A closure** until the missing rendered live
sequence can be run through an authorized method and accepted. 09D.3C was not
started.
