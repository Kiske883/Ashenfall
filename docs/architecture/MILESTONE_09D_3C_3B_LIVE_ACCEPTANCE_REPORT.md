# 09D.3C.3B — PostgreSQL live acceptance

## Current decision — resumed acceptance, 2026-11-29

**C.3B PostgreSQL acceptance: PASS. C.3C publication: NO-GO.** The owner's revised authorization explicitly separated future HTTP hardening from migration acceptance. Forward migration, controlled rollback, original-state comparison, reapplication, all five rollback-only live tests and independent final verification completed successfully. The accepted physical schema remains installed, with the original V2 catalog and all original gameplay/receipt rows intact.

The earlier interrupted-attempt evidence is preserved below under **Historical attempt**. Its stop decision describes that earlier authorization, not the current C.3B result. The quarantined C.3C HTTP procedure was neither edited nor executed in this continuation. No token was accessed and no real API was launched.

### Fresh baseline, safety and backup

Reverified branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`; preserved the pre-existing working tree and used only read-only Git inspection. Both input SQL files matched the owner's hardened digests before edits.

Fresh server-reported identity: PostgreSQL **18.7**, database **ashenfall_09b3_test**, administrative identity **postgres**, server address **::1**, port **5432**, cluster **7708337984335018212**. No other client sessions or relevant game/API/test processes were found. No session was terminated. Existing role flags/memberships, schema-CREATE restrictions, twelve exact trigger identities/events and the unique published-index expression/predicate passed the fresh read-only preflight.

New private directory with inheritance disabled and current-user/SYSTEM ACLs:

`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3B-resume-20261129-110605-e2e461dd`

New `before.dump`: **74,440 bytes**, SHA256 **7d318277d854ecc034a8c6e6cfa108f17e06e0bc78ebf2cca7340975cbec20cd**. Custom-format dump, archive listing and complete local decoding all succeeded. Schema, decoded content, input specification, fingerprints and TRX evidence remain private. No database restore was attempted; complete decoding is not a restore rehearsal. Earlier evidence/backups were retained.

Fresh `status`, `history`, `prepare-requirements`, actual item/modifier inspection and manual-character inspection verified the original V2 catalog. Exactly two weapon definitions exist. Sword fixed-damage flat 3, max-health flat 5 and max-health percent 10 match the explicit removal specification; axe/shield rows and IDs match the approved additions. The private specification was rebound and checked against fresh source ID/hash evidence. No speculative timing, item, enemy or balance values were invented.

### Corrections made before acceptance

Each migration session check now calls `pg_stat_clear_snapshot()` immediately before examining `pg_stat_activity`, including the post-advisory-lock check. This prevents an earlier statistics snapshot from retaining a closed client or hiding a newly opened client. Every other session, including idle clients, remains forbidden; no guard was relaxed. These are still point-in-time checks, so operational quiescence remains necessary.

| SQL | Owner-reviewed input SHA256 | Actually executed SHA256 |
| --- | --- | --- |
| Forward | `b6cfabe23d3635db3f25707803724d1b6798d4fad48e19782f85783d3416c2ec` | `1193dc1b331d29a444d38c4e548c753de58e4b459a6d4b2ead114dd72cd33676` |
| Rollback | `809523b45aef68b96dabe66e014ef7041823d1d796d8a152b55c219f00c747ed` | `c4d2870a9fa5007453956a2366892428f9d2bff253cb11c1b4b5667e10314bbe` |

Tests now assert exact SQLSTATE/business messages instead of accepting an unrelated exception. The actual cross-column timing CHECK is named `item_combat_timing_check`; its assertion uses the server-observed name. The migration test deliberately opens a second connection, verifies the session rejection, closes it, refreshes statistics and then reaches the intended DDL-failure point. Added live stale-plan rejection coverage inside the existing publication test. No production C# behavior, combat formula or authentication implementation changed. No live test failed; the second successful run strengthened the first run's rejection-reason coverage.

### Migration, rollback and reapplication

1. Executed the digest-checked forward SQL using explicit target/role, `psql -X -w -v ON_ERROR_STOP=1`; committed successfully.
2. Fresh independent connections validated all nine new columns, primary keys, restrictive foreign keys, numeric precision/bounds, timing/recovery checks, ruleset check, V3 manifest constraint, exact physical triggers and administrative marker. Runtime SELECT-only, publisher required DML, forbidden TRUNCATE/REFERENCES/TRIGGER/MAINTAIN, PUBLIC ACLs, function execution and marker restrictions passed the effective privilege checks. Both physical-content tables were empty. All original-data/player fingerprints and active hash matched.
3. Executed the digest-checked controlled rollback; committed successfully. Original schema export matched exactly after excluding only PostgreSQL's randomized dump restriction tokens. All original-data fingerprints matched the pre-migration baseline, including extension-absence state. No catalog content was deleted to permit rollback.
4. Reapplied the digest-checked forward SQL; committed successfully. Repeated schema/privilege/trigger checks passed. Captured a new post-migration schema/data baseline before tests. Marker application time changed intentionally during reapplication.

Private command evidence: `forward.log`, `rollback.log`, `reapply.log`, `first-schema-verification.log`, `reapplied-schema-verification.log`, `verify-physical.sql`, schema exports and before/first-migration/rollback/post-migration evidence JSON. No migration or physical schema change was applied to any other database. Existing EF migration history was not changed; the native review marker tracks this SQL extension.

### Individual live results

Final exact-assertion run: **5 passed, 0 failed, 0 skipped**, about 6.3 seconds including test startup. Initial live run also passed all five before additional assertions were added. Counts are separate runs, not ten distinct test cases. Private evidence: `live-first.trx`, `live-exact-rejections.trx`.

| PhysicalBalanceLiveTests case | Executed evidence |
| --- | --- |
| MigrationRollbackReapplyAndInjectedFailurePreserveBaseline | PASS — real second-session rejection; down/up/down/up inside outer rollback; injected division-by-zero after forward DDL; savepoint rollback removed partial extension; effective privilege checks |
| PublishRestoreNoopDuplicateAndPublishedGuardsAreRollbackOnly | PASS — actual transactional V3 publication, exactly one active release within the transaction, stale-plan rejection, duplicate replay, no-op, K change and new-release restoration, immutable published-content rejection; outer rollback |
| InvalidPersistedCandidatesAndDependentRollbackAreRejected | PASS — nine invalid persisted candidate cases; exact dependent-content rollback refusal; injected activation trigger reached after attempted retirement/activation and publisher savepoint restored previous active release plus candidate draft; outer rollback |
| PublicationSerializesWithCommandEntryAndReadersSeeOldCompleteCatalog | PASS — independent equipment command transaction blocked on publisher lock, observed through `pg_blocking_pids`; fresh read-only reader retained original V2 hash/profile; publisher and secondary command transactions rolled back |
| HistoricalAndVersionTwoReceiptsSurviveTransactionalTransitionWithoutCommits | PASS — uniquely identified synthetic actor/item, V1 original outcome/hash replay across uncommitted V3 transition, changed-payload/stale-session rejection, V2 replay and equipment/receipt atomic rollback; outer rollback |

All original fingerprint checks passed before/after each case. All mutating test transactions used `finally` rollback; the secondary command transaction explicitly rolled back. Fingerprint commits were read-only. The protected manual character was never a test mutation target. The caller-owned real publisher path was exercised; no persistent `apply` operation was run.

### Exact negative reasons observed and asserted

| Case | SQLSTATE or exact business diagnostic |
| --- | --- |
| Other database session | `P0001`: `Unexpected database session: quiescence required` |
| Injected forward-DDL and equipment/receipt failure | `22012` — division by zero, after the intended operation |
| Dependent-content rollback | `P0001`: `V3 content exists: retain schema; restore through a new reviewed release` |
| Published physical mutation | `P0001`: `Published/retired physical content immutable` |
| K precision | `23514`, `catalog_combat_rules_mitigation_k_check` |
| Timing/recovery bounds | `23514`, `item_combat_timing_check` |
| Missing timing | `Complete unique weapon timing is required.` |
| Missing rules | `Missing physical rules.` |
| Hash mismatch or missing manifest | `Candidate V2 manifest hash mismatch.` |
| Missing class mapping | `No unique active class successor.` |
| Missing item mapping | `Missing item successor.` |
| Unsupported modifier | `V3 requires explicit timing, not unsupported attack_speed modifiers.` |
| Stale publication plan | `Stale or unsupported plan; replan against the active catalog.` |
| Injected activation failure | `c3b injected activation failure` |

The dependent-content assertion passed with the exact content diagnostic, not a session failure. The second-session test and subsequent successful DDL also verify that clearing cached statistics preserves the session safeguard rather than bypassing it.

### Final independent preservation and installed state

Fresh connections repeated the physical-schema/effective-privilege verification, canonical history verification, manual inspection and acceptance-evidence export. `DataFingerprint` matches the post-reapplication baseline, including its marker. `PreservedFingerprint` and `PlayerFingerprint` match the original pre-migration baseline. Original and final history/manual inspection JSON match exactly. Post-migration/final schema exports match after excluding only randomized `\\restrict`/`\\unrestrict` tokens.

| Fingerprint | Final SHA256 |
| --- | --- |
| Full post-migration state | `c741ff170096d912418f46e4301669861fa6008ab5ae3254d00b5a2d0b687981` |
| Original preserved data | `92b0fe05c098cdf5d0b8722fa514e2957573700dc27855d952538f79e2d67c6e` |
| Original player/account/item/equipment/receipts | `39ccdcd72ae6d192ff62a4cbf67bda9729113f2018cc2df8af21472aea25e5be` |

Additional independent verification compared the original decoded backup's **15 COPY sections** against a fresh final data export, requiring identical column lists and sorted rows for every original table. All matched, including both EF-history rows, all historical catalog rows and all receipt request hashes/outcomes. Per-table counts and SHA256 are in private `original-table-preservation.json`; no raw rows were printed.

Final counts: 1 account, 1 character, 4 owned items, 1 equipment row, 23 receipts; 4 releases, 4 classes, 4 enemies, 16 item definitions, 8 progression rows, 12 modifiers, 3 V2 manifests, 6 class mappings, 24 item mappings and 2 EF-history rows. No additional persistent player/catalog fixture remains. New `catalog_combat_rules` and `item_combat_timing` tables are empty; exactly one admin-only marker `09D.3C.2.physical.v1` remains. No persistent V3 manifest exists. Existing twelve guards/index and new two physical guards are intact.

Active release remains **a5897962-2202-4fe1-b7bb-99a12597ab5d**, **critical-validation-restored-20261125**, **ASHENFALL-CATALOG-CONTENT-V2**. V1 hash remains `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9`; V2 hash remains `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`.

Manual character remains `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`, historical class `90000000-0000-0000-0000-000000000002`, XP **100**, revision **54**, level **2**, HP **105**, damage **27–27**, critical chance **5%**, critical bonus **100%**. Existing inventory/equipment/receipts were preserved, not reset to earlier historical revision 1.

### Regression and build evidence

- Full safe backend suite, all database opt-ins cleared: **312 passed, 0 failed, 24 skipped**, 336 total. The five live cases deliberately skip in this separate safe run; they passed in the explicit authorized run above. Other historical live cases and the prohibited C.3C committed-transition test remain skipped.
- Focused static migration review: **4 passed, 0 failed, 0 skipped**.
- Backend/tests, Balance CLI and Godot C# builds with existing dependencies and `--no-restore`: **0 warnings, 0 errors**.
- Database-free Godot physical harness at 60 physics ticks/s: **35 checks passed**, four synthetic HTTP requests, exit 0. Movement/dodging, cancellation, cadence, dynamic equipment, mitigation, health/offline behavior and standalone **100 HP / 25 fixed damage** passed.
- Existing headless inventory harness: PASS, including visible world/modal input, 45/85-item interactions/scroll, local equipment, retry/offline and no-free-healing, exit 0. No rendered/performance/human combat-feel certification is claimed.

### Changed files and remaining gates

This continuation changed the two reviewed SQL scripts (statistics refresh), `PhysicalBalanceLiveTests.cs` (precise rejection/session/stale-plan coverage), `PhysicalMigrationReviewTests.cs` (statistics safeguard assertion), C.3B runbook (digests/current scope), this report and `MILESTONE_STATUS.md`. Prior C.1/C.2/C.3A work remains preserved and unstaged. The quarantined C.3C instructions were not modified.

Concurrency evidence is an **uncommitted** publication versus the real shared equipment-command transaction entry plus independent readers; it is not a committed cross-connection catalog transition or external authenticated API acceptance. V1/V2 receipt replay across the transition was exercised in one caller-owned rollback transaction. The separately gated real committed-transition test remains reserved for C.3C. Backup decoding still is not a restore rehearsal. Trusted-local combat, single intended writer, lack of durable pending journal, finite retries/bounded shutdown, receipt-retention debt and outstanding human combat-feel/performance limitations remain.

**C.3B: PASS. C.3C: NO-GO pending its HTTP safety requirements and separate owner authorization.** Do not run or edit the quarantined procedure under this C.3B continuation. No protected/unauthorized database access, global-role/authentication change, persistent V3 publication, original character/item/equipment/receipt modification, persistent synthetic fixture, committed-transition test, API launch/token access, dependency installation or Git mutation occurred. Only the authorized physical schema/administrative marker remain intentionally changed. Stop after C.3B.

---

# Historical attempt — stopped before migration (preserved evidence)

## 1. Executive summary

**NO-GO for C.3C. C.3B is incomplete.** On 2026-11-29, read-only identity/catalog verification, private backup verification, SQL source hardening and safe regressions completed. No migration, rollback, reapplication, live publication test or database write was executed.

Automatic execution-policy review rejected the command attempting to edit the future C.3C HTTP procedure. That command contained proposed token-handling/API-launch instructions inside documentation replacement text. It was not an attempted live API launch; no token was read by it. The rejected operation was not retried through another tool. Since mandatory hardening remained incomplete and the owner explicitly made a security-policy restriction a stop condition, migration and live-test execution stopped. The obsolete HTTP procedure is prominently marked **do not execute**.

## 2. Repository baseline

Verified branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`. Read-only Git inspection showed the existing C.1/C.2/C.3A unstaged work. It was preserved. No index, branch, commit or other Git mutation occurred.

Read project rules, Milestone 01, the supplied authorization, C.3A report/runbooks, reviewed schema/transition SQL and actual acceptance/test/CLI sources. Historical C.1/C.2 reports remain unchanged.

## 3. Safety hardening

Both migration sources now reject every other database session, including idle connections, before and after the publication advisory lock. Identity, bounded waits and transaction boundaries remain. Session inspection is point-in-time, not prevention of new connections: operational quiescence remains mandatory.

Both sources validate twelve required guards by public schema, exact table, name, zero-argument trigger function, enabled state, row/before/event bits, absence of additional condition/column/argument restrictions and constraint identity. Expected definitions come from the initial catalog, reviewed persistence and transition SQL. The unique published index must target exactly `catalog_releases.status` with its published-only predicate, with no expression/additional indexed columns.

Role checks reject unexpected flags or memberships rather than changing global roles. Forward post-DDL checks cover effective runtime SELECT-only rights, publisher SELECT/INSERT/UPDATE/DELETE, forbidden TRUNCATE/REFERENCES/TRIGGER/MAINTAIN, table ownership, marker access, direct physical-function execution and PUBLIC ACLs. Existing grants remain narrowly scoped. These post-DDL checks have NOT been exercised live.

The strengthened pre-DDL checks were run separately inside **BEGIN READ ONLY** and passed on the actual baseline. The source was stopped before its advisory-lock/DDL execution path. Future HTTP hardening remains incomplete; do not interpret this as full Phase A acceptance.

## 4. Original and updated SQL digests

Original bytes matched owner-reviewed values before edits:

| Source | Original SHA256 | Hardened SHA256, not migrated |
| --- | --- | --- |
| Forward | `142700435a3b839ce17e3db393bdf8d9d49dbad5c5e02e807e5e25579c9208d8` | `b6cfabe23d3635db3f25707803724d1b6798d4fad48e19782f85783d3416c2ec` |
| Rollback | `4966a395494f2d167c6432041043f8774d6fda8d555b5e0ab17a6fae971b2fb3` | `809523b45aef68b96dabe66e014ef7041823d1d796d8a152b55c219f00c747ed` |

Runbook digest checks were updated. Static regression assertions now require the session/object/index/inheritance/function and forbidden-privilege safeguards. Prior C.3A report digests remain historical evidence.

## 5. Actual target identity

Server-reported read-only evidence: database `ashenfall_09b3_test`, administrative identity `postgres`, address `::1`, port `5432`, PostgreSQL **18.7**, system identifier **7708337984335018212**. Connections used explicit localhost/database/role arguments and existing pgpass; no password file or authentication configuration was modified. No connection to the protected development database or any other database occurred.

## 6. Processes and sessions

Initial process inspection found no matching Ashenfall/Godot/testhost/Balance CLI process. Initial and final independent database checks reported **zero other sessions**. No session/process termination was performed. Synthetic Godot validation later used its own disposable loopback server, not PostgreSQL.

## 7. Private backup

Private evidence directory, outside the repository:

`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3B-20261129-101917-8d549bbe`

Inheritance was disabled on that new directory, granting the current Windows identity and SYSTEM full control with child inheritance. Existing evidence was not overwritten.

`before.dump`: custom-format archive, **74,440 bytes**, SHA256 `fe839d50db88ddc827428b2eb19539a2b77e8435b34815d2a21e618f19ce2f77`. `pg_dump`, `pg_restore --list` and complete `pg_restore --file decoded.sql` all exited successfully. Listing, decoded content, schema exports and evidence remain private. This proves readable complete decoding, **not a restore rehearsal**. No restore was attempted.

## 8. Original evidence

The existing Balance CLI exported its consistent read-only evidence before and after work. No raw account subjects or receipts were printed. Independent schema exports include constraints/functions/triggers/grants. Per-table counts/SHA256 and EF-history evidence were also saved privately; those per-table files were captured after the stop, not misrepresented as an earlier baseline.

| Aggregate | Before = after SHA256 |
| --- | --- |
| All tracked data/extension absence | `5a526e03722733834faf9e062135101e4360b9f169bb8f751154caded292ca1a` |
| Preserved original data | `92b0fe05c098cdf5d0b8722fa514e2957573700dc27855d952538f79e2d67c6e` |
| Accounts/characters/items/equipment/receipts | `39ccdcd72ae6d192ff62a4cbf67bda9729113f2018cc2df8af21472aea25e5be` |

Final counts: 1 account, 1 character, 4 owned items, 1 equipment row, 23 receipts; 4 releases, 4 classes, 4 enemies, 16 item definitions, 8 progression rules, 12 modifiers, 3 manifests, 6 class links, 24 item links and 2 EF history entries. The unchanged whole-schema comparison retains EF definitions/ACLs; EF row evidence identifies the initial catalog and equipment-receipt migrations.

## 9. Actual source catalog and character

Active release: **a5897962-2202-4fe1-b7bb-99a12597ab5d**, `critical-validation-restored-20261125`, integrity **V2**, ruleset 1. V1 hash `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9`; V2 hash `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`. CLI `status`, `history`, `prepare-requirements` and `inspect` completed; history canonical validation passed.

Verified active sword `4ed135c8-e4a3-c0c3-8350-dddd4e35e456`, axe `7d603e3c-803d-29dc-3d1a-88d785b75c55`, shield `4c62b914-d2a4-3b6e-7c2d-1f172f3bcae0` and stackable item `b1128c9e-4a85-d793-390f-82d2c88d00d8`. Exactly the two expected weapon definitions exist. Sword modifiers are exactly fixed-damage flat 3, max-health flat 5 and max-health percent 10; no other active modifiers were returned. The private structural specification records only these verified IDs and approved candidate targets; it created no catalog rows or plan publication.

Manual character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`: historical class `90000000-0000-0000-0000-000000000002`, XP **100**, current revision **54**, level **2**, HP **105**, damage **27–27**, crit **5%**, crit bonus **100%**. Revision 1 was historical evidence, not the actual baseline. Existing equipped item and receipts were preserved. Before/after CLI character inspection matched byte-for-byte. Effective active-release resolution and canonical profile validation succeeded; this was CLI/reader evidence, not an HTTP call.

## 10. Forward migration

**Not executed.** No DDL or marker INSERT occurred. Mandatory future HTTP runbook correction was blocked before migration execution.

## 11. Schema and privilege verification

Actual pre-DDL identity/role/membership/schema-CREATE checks passed read-only. Baseline schema exports were preserved and compared. New physical-table grants, constraints and marker cannot be live-accepted because those objects do not exist. Their post-DDL checks remain source/test preparation only.

## 12. Trigger verification

All twelve existing trigger identities/events and the exact published index checks passed against PostgreSQL in the read-only preflight. No trigger was disabled, replaced or created in the database. The two prospective physical triggers remain unexecuted source.

## 13. Controlled rollback

**Not executed:** no migration existed to roll back. No DROP, CASCADE, cleanup DELETE or restoration was attempted.

## 14. Reapplication

**Not executed.** There is no post-migration baseline and no claim that schema installation/reapplication passed.

## 15. Five mandatory live tests

All five remained disabled and were skipped in the safe suite:

| Test | Actual C.3B result |
| --- | --- |
| MigrationRollbackReapplyAndInjectedFailurePreserveBaseline | Not executed / skipped |
| PublishRestoreNoopDuplicateAndPublishedGuardsAreRollbackOnly | Not executed / skipped |
| InvalidPersistedCandidatesAndDependentRollbackAreRejected | Not executed / skipped |
| PublicationSerializesWithCommandEntryAndReadersSeeOldCompleteCatalog | Not executed / skipped |
| HistoricalAndVersionTwoReceiptsSurviveTransactionalTransitionWithoutCommits | Not executed / skipped |

No C.3B opt-in was enabled. No broad historical database test suite was enabled.

## 16. Transaction/concurrency observations

Actual executed database work was read-only inspection/export. Source review confirms caller-owned rollback paths and secondary command rollback, but no runtime publication/concurrency behavior was observed this phase. Strengthened session guards require special care in future dependent-content tests: a rejection must not be attributed to content when caused by another open session. The committed cross-connection transition remains outside C.3B.

## 17. Receipt compatibility

Safe domain regressions passed; live receipt transition/replay/injected rollback acceptance did not run. Existing **23 receipts** remain covered by matching preservation fingerprints. The separately gated committed-transition test was not executed.

## 18. Fixtures and cleanup

No synthetic PostgreSQL fixture was inserted, so none required deletion. The private preparation specification is a local input file only. No manual character grant or equipment command was issued. Private backup/evidence were retained; no automatic restore or broad cleanup was performed.

## 19. Final independent verification

Fresh CLI connections reproduced active-release/hash, whole-data/player fingerprints and the complete manual-character profile. Fresh schema export matched the original after removing **only** PostgreSQL 18's randomized `\\restrict`/`\\unrestrict` dump tokens; no semantic SQL/ACL lines were normalized away.

Fresh SQL found zero other sessions, exactly one published release, zero V3 manifests, and absent `catalog_combat_rules`, `item_combat_timing`, `physical_combat_schema_review`. Consequently the intended migrated final state was NOT achieved; the original V2 environment is intact.

## 20. Database-free regression

**312 passed, 0 failed, 24 skipped**, 336 total. All ASHENFALL opt-ins were cleared in the child process. Skips include five C.3B tests and the prohibited committed C.3C test. Updated static migration assertions passed. Read-only `git diff --check` passed.

## 21. Builds

Backend/tests, Balance CLI and Godot C# builds succeeded with `--no-restore`, **0 warnings, 0 errors** each. No dependency was installed.

## 22. Godot regressions

Headless `PhysicalCombatValidation.tscn`, 60 physics ticks/s: **35 checks passed**, exit 0, four synthetic HTTP requests. Actual movement/cancellation, cadence, mitigation, equipment transitions, offline preservation and standalone **100 HP / 25 fixed damage** passed. Existing `InventoryUiValidation.tscn` passed visible-world/modal-input, 45/85-item scroll/interactions, local equipment and offline/no-healing checks, exit 0. No new rendered/human acceptance or performance certification is claimed.

## 23. Defects, failures and corrections

SQL source gaps were corrected as described above. Two exploratory read-only SQL invocations failed from shell quoting and an incorrectly guessed column name; both were corrected using reviewed source names and stdin SQL. Those failed read-only transactions closed without writes. They were not migration failures.

The actual blocking operation was a **documentation-edit shell command**, rejected before process creation with `rejected: blocked by policy`. It would have replaced the future HTTP example with redirect-disabled transport, explicit effective-read-only checkpoint and bounded try/finally cleanup. No successful edit or execution of that procedure is claimed. The existing HTTP section remains quarantined, not approved for use.

## 24. Files changed

- `backend/MigrationReview/PhysicalCombat09D3C2.Test.sql` and `.Test.Rollback.sql`: session/object/index/effective-privilege hardening.
- `backend/Ashenfall.Tests/PhysicalMigrationReviewTests.cs`: focused source regression assertions.
- `docs/architecture/MILESTONE_09D_3C_3B_EXECUTION_RUNBOOK.md`: new digests, backup decoding and stop status.
- `docs/architecture/MILESTONE_09D_3C_3C_PUBLICATION_RUNBOOK.md`: explicit unsafe/blocked-procedure warning only; substantive HTTP replacement did not execute.
- This report and `MILESTONE_STATUS.md`.

All source changes remain unstaged. Private backups/exports/specification/fingerprints remain outside the repository.

## 25. Limitations

No forward/rollback/reapplication, post-DDL effective privilege, five live cases, concurrent catalog transition or committed receipt acceptance has passed this phase. Schema is not V3-ready. Complete archive decoding does not establish successful restoration. Existing trusted-local/single-writer, pending-journal, retry/shutdown, receipt-retention and human combat-feel/performance limitations remain.

## 26. Required decisions / resumption

Resolve the execution-policy rejection through an authorized path; do not bypass it or execute the quarantined future HTTP example. Finish mandatory HTTP hardening, review current SQL digests and test assertions, then repeat fresh identity/session/source checks and backup/baselines before migration. Existing C.3B authorization does not authorize C.3C publication. No protected database, global-role repair, destructive recovery or additional publication decision was inferred.

## 27. Recommendation and restrictions

**NO-GO for C.3C; C.3B stopped and incomplete.** The exact stop is a mandatory safety-hardening command rejected by execution policy, not a PostgreSQL migration failure or an unattempted publication described as a failure.

Protected/unauthorized database access: **none**. Persistent V3 publication: **none**. Original catalog definitions, character, inventory/equipment, receipts and EF history mutations: **none**. Persistent synthetic fixtures: **none created**. Committed-transition test: **not executed**. Dependencies installed: **none**. Git mutations: **none**. Stop after reporting C.3B; no C.3C or C.4 execution.
