# Milestone 09D.2B — transactional acceptance and final closure

Date: 2026-11-27. **GO to close 09D.2 and prepare owner-authorized 09D.3 work.**
09D.3 was not started. The completed evidence includes actual PostgreSQL writes
only to new synthetic fixtures, authenticated HTTP equipment operations,
observed aggregate transaction settings, deterministic blocking, rollback-only
catalog experiments and independent final preservation checks.

No production code required correction. No protected database access, new
database, rebuild, migration, schema/role/grant change, persistent catalog
publication/restoration, existing-player mutation or Git operation occurred.
The backup was never restored.

## Identity, baseline and guards

Before backup/mutations and again after acceptance, fresh guarded connections
confirmed `localhost:5432/ashenfall_09b3_test`, server address `::1`, PostgreSQL
**18.7**, administrative identity `postgres`, system identifier
**7708337984335018212**. Runtime contexts used only `ashenfall_app`; connection
interceptors checked host, port, database and user before opening, then checked
server-side identity and correlated the actual backend PID to the independently
verified cluster. Both test-host EF contexts were explicitly replaced with the
isolated configuration. The external API received the same explicit isolated
connection through its process environment.

Accepted baseline before/after:

| Field | Verified value |
| --- | --- |
| Active release | `a5897962-2202-4fe1-b7bb-99a12597ab5d` |
| Version | `critical-validation-restored-20261125` |
| Canonical V2 hash | `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e` |
| Canonical V1 hash | `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9` |
| Manual character | `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` |
| Historical class | `90000000-0000-0000-0000-000000000002` |
| XP / revision / level | `100 / 1 / 2` |
| Maximum HP / damage range | `105 / 27–27` |
| Critical chance / bonus | `5% / 100%` |
| Existing owned/equipped items | `0 / 0`, inspected rather than assumed |

The existing read-only Balance inspection and canonical hash implementations
verified the active catalog. Four releases remain: one published and three
retired. Full fingerprints preserved historical definitions, mappings and
manifests. No baseline drift was repaired.

Before mutation, actual schema/grant capture matched the accepted 09D.2A
capture (`7e1db2987282bb57a9e56c59134b9e7e4a637ea62321650e8a0ed45caa502849`).
That includes the 12 enabled trigger associations, nine reviewed function
bodies, 175 validated constraints (including PostgreSQL 18 NOT NULL entries),
27 indexes and the valid unique partial `catalog_one_published`. No trigger
was disabled or replaced. Runtime preflight checked SELECT on all 13 domain
tables, schema USAGE, no schema CREATE/elevated role flags, required persistence
write permissions and no catalog-release UPDATE. Existing ACLs were preserved.

Initial independent preflight found no unexpected sessions. Before fixture
setup and subsequent mutations, the harness rejected unexpected writers,
excluding only its own verified control backends and uniquely tagged runtime
connections. It never terminated unrelated sessions or processes.

## Native backup — completed before any database mutation
- Private archive: `C:\Users\lalsi\AppData\Local\Ashenfall\PrivateBackups\09d2b-80ce10f279e54840840b6eb2579b8ff6\ashenfall_09b3_test_20261127_162818.dump`.
- Size: **69203 bytes**.
- SHA-256: `b8238798e316b2f125149780dd7c92521451e7c90141e05c4ec563243aa43af1`.
- Tool: `pg_dump (PostgreSQL) 18.7`, custom format, original owners/ACLs retained.
- The newly created backup directory has protected filesystem ACLs granting
  access only to the current owner and SYSTEM. No account SID is reproduced here.
- `pg_dump` exit 0; `pg_restore --list` exit 0; full archive decoding with
  `pg_restore --file NUL` exit 0. No restore connection or SQL execution occurred.
- SHA-256 was checked by each live fixture setup and independently after all tests.
- Archive, metadata, list, fixture ledgers and TRX evidence remain outside Git.

The initial filesystem ACL command used an incorrect numeric-SID spelling and
failed before any dump or database write. It was corrected to native icacls
`*SID` syntax, and the private ACL was verified before creating the backup.
This was a command-syntax error, not an execution-policy rejection.

Readability and complete archive decoding are verified. A restore rehearsal or
semantic round-trip into another database was neither authorized nor performed.

Reproducible native operations, with existing private pgpass authentication:

```powershell
# Only after identity/baseline/ACL preflight; $backupPath is new and private.
$env:PGOPTIONS = '-c default_transaction_read_only=on'
& 'C:\Program Files\PostgreSQL\18\bin\pg_dump.exe' -w -h localhost -p 5432 `
    -U postgres -d ashenfall_09b3_test -Fc -f $backupPath
# Check LASTEXITCODE after each operation; stop on failure.
& 'C:\Program Files\PostgreSQL\18\bin\pg_restore.exe' --list $backupPath
& 'C:\Program Files\PostgreSQL\18\bin\pg_restore.exe' --file NUL $backupPath
Get-FileHash -LiteralPath $backupPath -Algorithm SHA256
```

## Synthetic fixtures and authorization boundaries

Each test execution uses a fresh `09d2b-<UUID>` run, two new accounts/characters
and five owned items: primary character sword/axe/off-hand/stack plus a secondary
character's sword. Classes/items come from the existing active catalog. Characters
start with XP 100 and revision 1; no existing account or character is reused.

An exact private ledger is written before committed setup, containing account,
character, item and definition IDs, unique subjects and allowed equipment keys.
All service/HTTP mutations target those ledger IDs. Ownership is checked before
mutation; database constraints, expected revisions and slot rules remain active.
A synthetic per-run development token is generated only in memory and supplied
through process configuration/HTTP headers. It is not stored or printed. No
public item-grant endpoint or runtime debug override was introduced.

Setup and permitted fixture commands commit so independent contexts/HTTP can
observe them. Catalog candidates, manifest changes, retirement and activation
exist only inside explicit caller-owned transactions ending in ROLLBACK.
Published or retired definitions are never edited in place. No committed catalog
transition was needed or attempted.

## Executed transactional and HTTP acceptance

Two opt-in tests were added in `CharacterAcceptance09D2BLiveTests.cs`; old opt-ins
remain off. The tests reuse actual CharacterService/endpoint code, catalog
reader/calculations, Balance planning and V2 publication infrastructure.

### Equipment, inventory, allocations and failure rollback

- Real PostgreSQL, authenticated ASP.NET in-process HTTP: inventory-view, stats
  and V2 snapshot agree on character, revision, definitions and effective values.
- Sword equip: revision 1 -> 2, HP **105 -> 121**, damage **27 -> 30**; HTTP 204.
  Unequip returns **105/27** and increments revision. Existing modifiers supply
  those values; no test override changes gameplay formulas.
- Wrong owner and wrong slot return 400; stale revision returns 409; off-hand
  equip conflicts with the two-handed main hand. Rejected operations preserve
  complete fingerprints, not just displayed statistics.
- Quantity update commits with the expected item revision. Stale revision,
  quantity zero and authored maximum-stack overflow reject. Effective progression
  rejects an unearned allocation, accepts the unchanged zero allocation and
  increments only the synthetic character revision on successful save.
- A test-only DbTransactionInterceptor throws after SaveChanges, immediately
  before commit. The test proves that point was reached and all table/schema
  fingerprints remain identical after disposal/rollback.
- Persisted definition IDs and all existing player/catalog rows remain unchanged.

### Actual aggregate transaction isolation and concurrent equipment

An interceptor registered only in the isolated test host observes the actual
HTTP reader's `SET TRANSACTION READ ONLY`, then queries PostgreSQL settings on
that same connection and transaction. Final run: backend **28504** verified
`transaction_read_only=on`, `transaction_isolation=repeatable read`, database
`ashenfall_09b3_test`, runtime identity `ashenfall_app`.

The reader pauses deterministically after its character query. An independent
service transaction commits unequip. Releasing the reader returns the complete
old equipped revision with **121 HP / 30 damage**; a fresh HTTP aggregate returns
the next complete revision with **105 HP / 27 damage**. This closes 09D.2A's
actual-transaction observability gap. Instrumentation is not registered by the
normal API, Godot or startup scripts.

### Command concurrency and publication coordination

- An explicitly held synthetic character row causes two authenticated equip
  operations to wait. PostgreSQL reports both waiters through its real blocking
  graph. After release, exactly one returns **204** and one **409**, with one
  character revision increment. A command on the other synthetic character
  completes while both remain blocked.
- Final row-lock evidence: blocker **27136**, two observed waiters through
  direct/transitive lock paths. Assertions use `pg_blocking_pids`, not elapsed
  time alone.
- A command pauses after acquiring the real shared catalog advisory lock.
  The actual Balance publication path waits on the same exclusive key. Final
  observation: shared holder **27536**, publisher waiter **27508**, wait event
  **advisory**. Once the command commits, the old plan is rejected because the
  expected fixture revision changed. A fresh plan then passes inside a new
  rollback-only publication transaction.
- An exclusive holder subsequently blocks a shared command; PostgreSQL returns
  **55P03**, using the existing **8-second lock_timeout**. The test observes the
  wait, asserts completion within 14 seconds and compares full fingerprints
  before/after the failure. Final holder PID **5688**.

### Historical catalog and candidate integrity

A fresh valid candidate changes only the synthetic candidate's sword flat damage
modifier **+3 -> +8** and level-two attribute-point budget **0 -> 2**. The existing
publisher validates and activates it within a caller-owned transaction.

The actual ActiveCatalogReader loads its persisted manifest, definitions,
progression and successor mappings on that transaction. Newly historical fixture
class/item IDs resolve explicitly into the candidate; original persisted IDs
remain unchanged. Inventory-view and V2 report **121 HP / 35 damage** and show
modifier +8. Effective progression accepts two points and rejects three.
The outer transaction then rolls back, restoring the original published release.

Additional draft candidates have valid recalculated V1/V2 hashes but deliberately
lack class mapping, lack an owned-item mapping, or have an incompatible stack
maximum. The real publisher rejects each at the intended compatibility check;
assertions check the diagnostic, verify the previous active release and roll
back all draft data. No DDL-based fault injection was used.

Test-only reflection reuses the existing private Balance draft insertion helper
for these malformed candidates. It neither changes access control nor bypasses
SQL triggers or publication validation. A future helper rename will require a
small test maintenance update; production APIs were not expanded for testing.

### Separate-process loopback TCP coverage

A fresh API **PID 27252**, port **60639**, was started solely for the final HTTP
fixture. OS listener ownership was checked before sending its in-memory token.
Both contexts use the explicit test connection; tagged runtime sessions were
observed from the independently verified cluster. No existing listener was reused.

Actual external transport checks:

- **11 authenticated GET requests: HTTP 200**, comparing inventory-view, stats,
  V2, legacy inventory and equipment with the real fixture state.
- **1 missing-token GET: HTTP 401**.
- **2 authenticated mutations: unequip/equip, HTTP 204**, with revision changes,
  recalculation **105/27 -> 121/30** and unchanged historical definition IDs.
- AllowAutoRedirect=false; no external services contacted.

The API was stopped in finally and its output streams disposed. Independent
post-check: PID absent and port 60639 has zero listeners. In-process hosts,
HTTP clients and database connections were disposed. No token was written to
source, reports, arguments, ledgers or logs.

## Test executions and corrections

| Execution | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Initial non-database suite, new opt-ins disabled | 150 | 0 | 17 |
| Initial selected HTTP/aggregate acceptance | 0 | 1 | 0 |
| Corrected selected HTTP/aggregate acceptance | 1 | 0 | 0 |
| Selected catalog/publication acceptance | 1 | 0 | 0 |
| Combined acceptance including external TCP | 2 | 0 | 0 |
| Final strengthened preservation acceptance | **2** | **0** | **0** |
| Final complete non-database regression | **150** | **0** | **17** |

The first live failure was the harness's direct-blocker-only observation timing
out on a PostgreSQL row-lock chain. Cleanup still completed and every fingerprint
matched. The observer was corrected to traverse recursive blocking paths, while
retaining the requirement to observe both actual waiters. Pending requests are
drained before fixture cleanup. No production behavior or assertion was weakened.
Initial harness authoring also required syntax/import fixes before live execution;
final builds are clean.

Following the successful TCP run, additional complete-fingerprint assertions
were added around rejected equipment, inventory/allocation and timeout operations;
the final combined run above executed that strengthened version successfully.

Final build checks: backend/tests, Balance CLI and Godot all built with **zero
warnings/errors**. Actual standalone headless validation initialized **100/100 HP,
25 fixed damage**, without a catalog endpoint. Godot persistence/catalog client
variables were unset for that run. Existing TCP redirect protection and V1/API
compatibility regressions remain in the passing non-database suite. No gameplay
source, scene, health formula or combat formula changed.

## Review of all 15 existing skipped live tests

None of the old opt-ins was enabled; new coverage supersedes the relevant scope
without silently changing historical fixtures or assertions.

| Existing test | Decision for 09D.2B |
| --- | --- |
| CatalogPublicationDatabaseTests.PublishedSnapshotIsConsistentAndRepeatIsNoOp | Outside scope: original approved publisher targets the protected development environment. |
| CatalogPublicationDatabaseTests.ConcurrentReplaysAreSerializedAndIdempotent | Outside scope: same protected publisher target. |
| CatalogPublicationDatabaseTests.InvalidDraftWriteIsRolledBack | Outside scope: same target; rollback acceptance now has isolated focused coverage. |
| CatalogPublicationDatabaseTests.PublishedReleaseCannotBeReopened | Outside scope: no mutation experiments on existing releases authorized. |
| CharacterConcurrencyLiveTests.Published_snapshot_and_concurrent_unequip_are_consistent | Superseded by active aggregate/V2 and actual HTTP transaction coverage; old fixture versions obsolete. |
| CharacterConcurrencyLiveTests.Http_same_slot_and_opposing_hands_use_actual_endpoint_and_row_lock | Superseded by focused owner/slot/two-hand, same-character and external TCP acceptance. |
| CharacterConcurrencyLiveTests.Service_equip_races_quantity_and_delete_with_real_contexts | Relevant quantity/revision/rollback scope superseded; legacy equip-vs-delete race not rerun. |
| CharacterConcurrencyLiveTests.Different_characters_do_not_share_the_same_lock | Superseded by observed two-waiter plus independent-character completion. |
| CharacterConcurrencyLiveTests.Snapshot_reader_sees_consistent_character_when_soft_delete_commits_concurrently | Superseded for this milestone by actual aggregate/equipment concurrency; old V1 soft-delete scenario not rerun. |
| V2CatalogPublicationLiveTests.SuccessfulPublicationIsVisibleInsideTransactionAndFullyRollsBack | Superseded by real candidate activation, shared reader and complete rollback fingerprints. |
| V2CatalogPublicationLiveTests.InvalidCandidatesAndActivationFailureRestoreThePreviousRelease | Mapping/stack checks superseded; its DDL activation-failure injection is outside authorized scope. |
| V2CatalogPublicationLiveTests.OwningTransactionEntryPointRollsBackRejectedPublication | Outside current scope: committed draft setup and owning publication entry point not needed. |
| V2CatalogPublicationLiveTests.ConcurrentPublicationAttemptsSerializeAndDoNotUseStaleState | Prior publisher-vs-publisher scope not rerun; new command-vs-publisher/stale-plan acceptance executed instead. |
| BalanceManagementLiveTests.RealApplyRestoreDuplicateAndNoOpPreserveCharacterAndRollbackAllCatalogWrites | Prior 09C.4 restoration/idempotency acceptance retained; no restoration workflow rerun. |
| BalanceManagementLiveTests.RealConcurrentAttemptsWaitForPublicationLockAndRejectedPlanLeavesNoDraft | Prior publisher serialization retained; new shared-command/exclusive-publisher coverage executed. |

The final non-database run skips these 15 plus the 2 new explicit opt-in tests.
A skipped test is never counted as passed. No legacy database test maintenance
or broad opt-in activation was performed.

## Cleanup, interruption handling and preservation

Each execution committed exactly-ledger-owned cleanup in dependency order:
equipment, five owned items, two characters, two accounts. Ownership and expected
affected counts were checked before deletion. No broad DELETE/TRUNCATE, schema
cleanup or backup restoration occurred. Seven fixture executions (including the
initial failed observation) each have a ledger, before/after capture and successful
cleanup/preservation evidence. Overall 14 synthetic accounts, 14 characters and
35 owned items were created and removed across those executions; none remain.

Private evidence is retained alongside the backup. Run ledger directories:
- `09d2b-b052947f48104aa1b978e45593320bb4`: cleanup and final preservation confirmed.
- `09d2b-c346c5a78f674c8494d1958d57f3ddd6`: cleanup and final preservation confirmed.
- `09d2b-ee23d57287974cc9b11350487ccc34fb`: cleanup and final preservation confirmed.
- `09d2b-ac6d731c98d649149766ae66f050e6d9`: cleanup and final preservation confirmed.
- `09d2b-8f19fd3af3f54b34917aff3351217603`: cleanup and final preservation confirmed.
- `09d2b-8e73ef18d668417fabc6713e4035b133`: cleanup and final preservation confirmed.
- `09d2b-9ff99ecc61934e9787a20a55c499e91a`: cleanup and final preservation confirmed.

Every candidate operation ended in explicit rollback; no candidate release,
definition, progression, modifier, manifest or mapping remained. A separate
read-only verifier then opened fresh connections, recomputed active canonical
integrity, rechecked manual state and compared all final table fingerprints with
all seven fixture baselines. The original four releases and player data remain.

Before/after table fingerprints (identical for every execution and the independent
final verification). Values are SHA-256 of UTF-8 canonical PostgreSQL jsonb row
arrays ordered by their text, plus row counts; these are logical preservation
fingerprints, not catalog canonical hashes.

| Table | Rows before = after | SHA-256 before = after |
| --- | ---: | --- |
| accounts | 1 | `233933893592570b41eaa228ae8095454533546b0da49f3e892a87cc82ab2521` |
| player_characters | 1 | `ce94c10933b66dc900234007bce5300e57e0ed40da3c5f9f8b3ec0a4de9caaeb` |
| owned_items | 0 | `4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945` |
| character_equipment | 0 | `4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945` |
| catalog_releases | 4 | `e82cb29a80cc3587be0cc985931272fa89dcfcfa1c9d29f509785856757665a6` |
| character_classes | 4 | `d6426bafde7f13a5aaec339032a31baaa19e8705ea34c74ad46b9e50b52c7cf2` |
| enemy_definitions | 4 | `b2126c1eba4aa1fd72339f6f01b1fed778cce1e2c7dd1953d77e11ffe13a4612` |
| item_definitions | 16 | `8dae1e356b75f67d9b793d47d43f4b9c061dde0f93646edfd368056114e55a6d` |
| class_level_rules | 8 | `363d139b9bafad6e3414103092ad4bed41c972ad9df61090c1bf1c3cd36e6662` |
| item_stat_modifiers | 12 | `811a10de250cee5497ecc41f297926fe55eae51ccdad421aabdf113d2bc4d348` |
| catalog_v2_manifest | 3 | `96ce30f369ce63741f4cebe3abe8466a62e7342bafd9424a4824cd31deaf0fee` |
| catalog_class_successors | 6 | `0cc05f9d9e04b541bd5f1e870fefb66420358e7b5da5ae3317dcc39e26c576a6` |
| catalog_item_successors | 24 | `7fed0a974da0c9c7f680b66ed681a207dc844cf1e4ad9d9de095a90c2c611d7c` |
| __EFMigrationsHistory | 1 | `3b6a6500c1b540dad9a7d5b30f6d186819757f29a163965701fd80dacf9db15c` |

The acceptance harness additionally fingerprinted columns, relation owners/ACLs,
constraints, indexes, actual trigger definitions, function bodies/ACLs,
database/schema/default ACLs, memberships and role flags. Its identical
before/after schema/grant hash is
`c3e3d41755075b7943b280e1047cf3b16df28d5ebc87b29c6de4a8afe80f57a9`.

The independently captured 09D.2A-format schema/grant hash remains
`7e1db2987282bb57a9e56c59134b9e7e4a637ea62321650e8a0ed45caa502849`.
Those two schema hashes use slightly different JSON envelopes; equality is checked
within each method, not across formats. Native archive checksum also remains
unchanged. No existing manual-character, catalog, inventory or equipment state
needed repair.

Logical equality does not prove absence of transient writes, WAL, PostgreSQL
statistics, connection/log activity or filesystem effects. Authorized fixture
commits and rolled-back catalog writes did occur. No such environmental claim
is made. A failed cleanup would have stopped further mutations without widening
scope or restoring the backup; no cleanup failed in this execution.

## Commands, files and remaining boundaries

Selected live execution, only after backup/identity/ownership preflight:

```powershell
'ASHENFALL_RUN_DB_TESTS','ASHENFALL_09B5_LIVE',
'ASHENFALL_09C3_PUBLISHER_LIVE','ASHENFALL_09C4_WRITE_TESTS' | ForEach-Object {
    Remove-Item ('Env:'+$_) -ErrorAction SilentlyContinue
}
$env:ASHENFALL_09D2B_ACCEPTANCE = '1'
# Absolute private path recorded above; contains backup evidence, no credentials.
$env:ASHENFALL_09D2B_BACKUP_EVIDENCE = '<private backup directory>\backup-evidence.json'
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore `
    "-p:BaseOutputPath=$env:TEMP\Ashenfall09D2B\" -p:UseAppHost=false `
    --filter 'FullyQualifiedName~CharacterAcceptance09D2BLiveTests'
```

The commands are reproducible but are not authorization to rerun later against
a drifted baseline. Native exit codes, backup SHA-256 and guards must pass first.
The actual TRX executions are preserved in the private `results` directory.
Opt-in/configuration changes were local to short-lived command/child processes;
no persistent environment, user secret or credential file was modified.

Changed repository files for 09D.2B:

- Created `backend/Ashenfall.Tests/CharacterAcceptance09D2BLiveTests.cs`.
- Created this final acceptance report.
- Added closure links to `MILESTONE_09D_2_IMPLEMENTATION_REPORT.md` and
  `MILESTONE_09D_2A_ACCEPTANCE_REPORT.md`; original stage evidence remains.

No production service, Godot, migration, seed or publisher implementation change
was necessary. New instrumentation and fault injection exist only in the opt-in
xUnit test assembly. Build outputs remain ordinary isolated local artifacts;
private native backup and diagnostic evidence are deliberately retained.

Remaining limits: catalog transition evidence is rollback-only and visible on
the caller's connection. This is not a committed-new-release external HTTP test.
No committed catalog transition was essential for the requested acceptance, so
none was attempted. Positive effective point-budget changes were verified in
that candidate view, while committed Save validation used the real active budget.
No new visual inventory exists yet, and no new manual Godot visual acceptance is
claimed. These boundaries do not block closure of the scoped 09D.2 requirements.

**Final recommendation: GO — close 09D.2. The implementation is ready for the
owner to authorize 09D.3 Visual Inventory & Equipment. Do not start 09D.3 as part
of this task.** Preserve the backup and accepted database state.
