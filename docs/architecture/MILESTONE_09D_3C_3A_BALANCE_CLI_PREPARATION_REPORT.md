# 09D.3C.3A — Balance CLI and Catalog V3 preparation

Date: 2026-11-29. **Implementation/preparation completed without database access.**

## 1. Executive summary

Extended the existing Balance CLI/service/planner/publisher path for Catalog V3, Session Contract2, Ruleset2 and Snapshot3. Added explicit finite structural preparation, format-aware loading/cloning/hashing/plans/projections, weapon timing/K parameters, structural differences, forward restoration and guarded future acceptance tests. No second publisher or arbitrary SQL editor was introduced.

**GO for separately authorized C.3B acceptance.** This recommendation concerns database-free implementation and static preparation, not proven PostgreSQL migration/publication success. No live operation has been performed, and C.3B/C.3C require independent authorization.

## 2. Verified repository baseline

Branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`. Initial read-only status matched the accumulated unstaged/untracked C.1/C.2 work. Read project rules, milestone index, C.1/C.2 and B.3 closure evidence, prior balance implementation/final review/CLI guide and actual current code. Preserved all earlier work. No staging, commit, branch change, reset or other Git mutation occurred.

## 3. Existing CLI audit

The audit found V2 assumptions in:

| Location | Previous assumption | Correction |
| --- | --- | --- |
| `BalanceModels.cs` | V2-only hash, no physical rows, old snapshot/plan model | Explicit integrity format, physical content, schema2 plan metadata and physical result |
| `BalanceParameters` | Existing numeric rows only; dormant attack_speed advertised like other modifiers | Timing/K discovery, derived/noneditable recovery, support labels and structural requirements |
| `BalancePlanner.cs` | Clone omitted physical rows; signatures/diffs/plans/projections lacked new fields | Physical remapping, structural operations, semantic signatures, format-aware predictions/restoration |
| `BalanceManagementService.cs` | Fixed manifest format, fixed inserts and table collections | V1/V2/V3 reads, physical inserts/locks, marker checks, account/receipt preservation |
| `BalanceCli/Program.cs` | Fixed categories/snapshot summary, no structural command | New preparation/offline inspection/evidence commands; V3-aware lifecycle output |
| C.2 migration | No schema review marker; incomplete explicit privilege cleanup | Tracking, broader prerequisites and restricted PUBLIC/direct grants |

Lifecycle remains `status -> parameters/prepare-requirements -> inspect -> plan/prepare-v3 -> validate -> diff -> apply -> history -> restore-plan`. No database-backed command was run during this audit/implementation.

## 4. Implemented V3 management architecture

`BalanceCatalog` carries an explicit integrity format and optional physical content. V1 uses the original core digest for historical inspection; V2 uses the unchanged V2 computation; V3 uses the unchanged C.2 V3 computation. Unknown/incomplete combinations fail. Historical V1 core inspection does not fabricate combat/progression inputs for planning.

The loader reads rules/timing in the same transaction as the existing catalog/character state, checks partial schema states, requires the physical schema marker where present and binds physical rows by release/definition identity. Cloning creates deterministic fresh class/item/enemy IDs and remaps timing and all supported successor links. Physical inputs remain detached draft data; no live session is mutated.

## 5. Supported parameter matrix

| Parameter | Management |
| --- | --- |
| Weapon endpoint contributions | Existing `modifier/<code>/min_damage/flat/amount` and `max_damage/flat/amount` |
| Existing supported flat/percent modifiers | Existing registry; absent rows require explicit preparation |
| Shield/armor-piece armor | `modifier/<code>/armor/<kind>/amount` |
| Weapon cycle/impact | `weapon/<code>/cycle_ms`, `weapon/<code>/impact_ms` |
| Recovery | `weapon/<code>/recovery_ms`, derived/read-only |
| Mitigation K | `rules/mitigation_k` |
| Enemy armor and existing enemy parameters | Existing `enemy/<code>/base_armor`, damage/range/timing/etc. |
| Class HP/base endpoints/crit/progression | Existing class/level registry |
| Class fixed damage | Explicit compatibility statistic; not added again to min/max |
| Attributes | Reference/legacy classification where no combat formula consumes them |
| attack_speed | Unsupported/read-only, never presented as functioning weapon timing |
| Integrity/ruleset IDs | Compatibility metadata, not editable numerical parameters |

`prepare-requirements` identifies definitions needing structural rows rather than inventing editable values. There is no weapon-name-specific logic in production transformation; reference item codes appear only in fixtures/documentation and operator-selected discovery examples.

## 6. Units and validation

Damage/armor use existing modifier units and composition; critical chance/bonus use percentage points. Timing is integer milliseconds: cycle170..17000, impact94..9400 and derived recovery76..7600. K is1..1000000 with at most four fractional places. Registry checks individual bounds and complete candidate validation checks cross-field timing, effective ranges/armor and overflow.

Invariant serialization/hashing is retained. Configuration signatures normalize decimal representations (`100` versus `100.0000`) so equivalent K values are no-ops. This does not alter V1/V2 catalog canonical bytes. Negative effective armor, incompatible references, malformed structural operations and unsupported V3 modifiers reject rather than clamp.

## 7. Structural draft preparation

New `V3DraftPreparation` binds exact source release/hash, explicit K, complete weapon timing rows and finite modifier operations. `add` requires no existing row; `remove` requires the exact existing amount. Supported structural modifier fields are endpoint damage, fixed damage, max health and armor on equipment; an existing dormant attack_speed row can only be explicitly removed at its exact amount, never added or reinterpreted. Duplicate targets, unknown references/actions and ambiguous definitions reject. It cannot create items/classes, perform arbitrary SQL, update historical rows or silently upsert.

The planner clones a verified source into private in-memory draft data, applies the specification, then clones/remaps the candidate to fresh deterministic identities, computes its hash and validates it. No draft row is persisted by planning. Input ordering is normalized; same operation/source/specification produces the same serialized plan and candidate hash. Every actual insertion occurs only during explicit future apply under the existing publication transaction.

## 8. Initial V3 configuration specification

The future source must be freshly inspected. Conditional reference specification:

| Configuration | Effective range | Cycle / impact | Armor |
| --- | --- | --- | ---: |
| Unarmed | 27–27 |1700 /940ms |0 |
| Sword |35–40 |1400 /774ms |0 |
| Sword+shield |35–40 |1400 /774ms |20 |
| Axe |50–70 |2000 /1106ms |0 |

HP105, chance5%, bonus+100%, K100. Add sword endpoint flats8/13, axe23/43, shield armor20. Remove sword fixed_damage/flat3, max_health/flat5 and max_health/percent10 only after verifying those exact rows. Preserve class/level math and existing Guardian values. Additional/missing/conflicting source definitions mean stop for a reviewed specification, not fabricated defaults.

The synthetic tests own all three items and produce the four expected profiles with DPS16.67647/28.125/31.50 and12% axe advantage. CLI projections use actual owned equipment; they do not grant it to the manual character.

## 9. Plan format and compatibility

V2 plans remain schema1. V3 plans use schema2 and include active/source integrity formats and hashes, target V3/ruleset2, explicit structural specification, candidate signature, predicted hash, differences, mapping counts, validation results and optional Snapshot3/owned-equipment projections. Source/operation/version identities remain explicit.

Materialization regenerates and compares all meaningful V3 metadata/projections/differences. Unknown versions, mismatched format/ruleset, stale active/source state or tampering reject. Old schema1 JSON without new optional metadata/difference fields remains materializable where supported; it cannot authorize V3 publication. There is no automatic old-plan upgrade. Exclusive plan-file creation is preserved.

## 10. Inspection and differences

Status/history display format/ruleset and correctly distinguish core, V2 and V3 hashes. Published/retired history is verified. Inspect returns the matching snapshot capability and, for V3, explicitly hypothetical owned-equipment configurations with derived timing/armor/DPS. V1 core data remains inspectable without a fabricated V2 snapshot.

Numeric differences identify Added/Removed/Modified; structural differences separately show integrity/rules and timing-row additions/removals. Derived recovery differences are visible but cannot be edited. Timing-only and K-only changes alter signatures/hash and are not no-ops. Existing basic diff commands remain supported.

## 11. Publication safety

The single existing `V2CatalogPublication.PublishInTransactionAsync` remains activation authority for V2/V3. The balance service preserves exact isolated targeting, explicit apply, stale-plan checks, advisory lock and existing table-lock order, adding physical tables afterward. It inserts the complete draft, then the publisher reloads and validates persisted rows inside that same protected transaction before retire/activate. V3 requires the review marker and enabled new guards. Exactly-one-active and rollback checks remain.

Account/character/inventory/equipment/receipt fingerprints protect player state. Duplicate application validates the original operation's content/format/signature and never reactivates a retired release. No-op inserts nothing. Staging is a caller-owned transaction helper shared by apply/prepared tests, not a second publication path.

**Unverified live:** new SQL queries, V3 transaction rollback/concurrency and guard enforcement have not run against PostgreSQL. They are explicitly C.3B acceptance gates, not claimed passes.

## 12. Restoration behavior

V3-to-V3 restoration clones a historical configuration into a new release with fresh mappings/hash. V2-to-V3 restoration requires an explicit complete structural transformation, including K/timing and exact modifier changes; otherwise it rejects. Historical V1 lacks authored versioned combat inputs and is not silently converted. Downgrade to V2 mechanics is not a numerical restore.

Restoration planning does not publish. Never reactivate retired data or conflate new-format numbers with binary/schema rollback. Existing identities/owned references/receipt hashes remain unchanged.

## 13. Static migration review

Reviewed both complete C.2 forward/rollback sources against original catalog, transition, persistence and receipt definitions, EF mappings and publisher queries. Guards pin the exact test DB/admin, loopback address/port, historical cluster identifier and PostgreSQL18. Transactions use bounded waits and the matching publication advisory lock. FK restrictions, numeric constraints and new draft guards remain additive.

Forward now requires receipt schema, twelve existing guards, the valid one-published index and appropriate runtime/publisher role flags. New physical rows and admin-only migration metadata have explicit privileges; K uses unconstrained numeric plus precision CHECK, avoiding silent numeric(p,s) rounding. Existing manifest rows are not relabeled or backfilled.

## 14. SQL defects/corrections

C.2 source lacked explicit schema-extension tracking, revoked new function permissions only implicitly through no direct calls, and did not clear possible direct default grants to runtime/publisher roles. Corrected with:

- Admin-only `physical_combat_schema_review` marker, key `09D.3C.2.physical.v1`.
- Explicit PUBLIC/app/publisher revocations before narrow grants; trigger function PUBLIC execution revoked.
- Pinned function search path; broader baseline/version prerequisites; waits before preflight/DDL and effective runtime privilege checks before commit.
- Rollback marker verification and removal only when no V3 manifest/content exists; no CASCADE/content deletion.

These are static source corrections only. Actual effective inherited privileges must be verified in C.3B; an unexpected membership is a stop condition, not authority to change global roles.

Approved source byte SHA256 at this review:

- Forward `142700435a3b839ce17e3db393bdf8d9d49dbad5c5e02e807e5e25579c9208d8`.
- Rollback `4966a395494f2d167c6432041043f8774d6fda8d555b5e0ab17a6fae971b2fb3`.

Any byte/line-ending change requires fresh digest review before execution.

## 15. EF and schema tracking

The two physical entities retain C.2 EF mappings and restrictive FKs. The new administrative marker is not a gameplay EF entity. This extension uses explicit reviewed SQL, not startup `Database.Migrate` or an unregistered EF history entry. Original `__EFMigrationsHistory` stays intact.

Future execution records marker/version/time/admin plus approved SQL digests in private evidence. Verify actual schema/constraints/functions/ACLs against source and compare private schema fingerprints; a marker alone is not a checksum of schema objects. Rollback removes the marker with the empty extension, and reapplication records a new time. Dependent content requires retaining schema/forward restoration, not deleting evidence or data to force rollback.

## 16. Prepared PostgreSQL tests

**Compiled, disabled and not executed.** Five `PhysicalBalanceLiveTests` require both C.3B opt-ins and private validated backup/spec/baseline evidence. They pin server identity before writes and verify fresh all-table hashes afterward:

1. Forward/down/reapply and injected DDL failure, permissions and complete outer rollback.
2. Real V3 apply/no-op/duplicate/new-release restore, one active and immutability.
3. Persisted missing timing/rules/manifest, invalid class/item mappings, hash mismatch, unsupported modifiers, bad precision/timing, dependent rollback refusal and an added rejecting trigger that injects activation failure without disabling existing guards.
4. Publication versus shared command entry lock, observed PostgreSQL blocking and old complete catalog visibility before rollback.
5. Synthetic own-character V1 receipt -> uncommitted V3 transition -> replay/stale rejection -> V2 operation/replay and injected equipment/receipt rollback.

All mutation paths are caller-owned and finally rollback. Added `EquipmentSetService.ApplyInTransactionAsync` to make real receipt paths testable without hidden commits; the ordinary endpoint still owns/commits its transaction, freezes the request before awaiting, and preserves original authorization/locking/replay behavior. No formula or movement code changed.

One **separate C.3C committed test** requires different dual flags, exact approved plan SHA256 and fresh private evidence. It intentionally commits a synthetic receipt fixture and approved catalog transition, checks replay through a fresh connection, cleans only exact owned ledger IDs and leaves V3 active. It is not in C.3B's filter. A private ledger is written before first mutation for interrupted/unknown-outcome recovery. This is prepared code, not evidence of a real committed transition.

## 17. C.3B execution runbook

See [guarded migration/rollback acceptance](MILESTONE_09D_3C_3B_EXECUTION_RUNBOOK.md): fresh target/session/process checks; private verified backup; release/schema/row fingerprints; reviewed digest checks; forward migration; schema/grant checks; controlled empty rollback/reapply; five rollback-only tests; exact fixture verification and fresh final fingerprints. Stop before persistent publication.

Added explicit read-only `acceptance-evidence` export so the future runbook can produce exactly the guarded test evidence format. It captures one RR/read-only view, uses compiled table identifiers, emits no raw account/receipt data, records archive/spec hashes and all/preserved/player fingerprints, requires private absolute paths and exclusive output, rejects linked writer paths and checks a custom archive header. Archive readability still requires native `pg_restore --list`; this is not a backup or restore tool. It was not run against a database in C.3A.

## 18. C.3C publication runbook

See [future persistent publication](MILESTONE_09D_3C_3C_PUBLICATION_RUNBOOK.md): fresh backup/baseline, actual source inspection, explicit structural plan and reference projections, exact owner candidate/hash approval, one transactional activation path, independent historical/player/receipt verification and restoration planning. It distinguishes optional committed receipt testing from rollback-only testing and stops before C.4.

The old inventory API launcher is intentionally pinned to historical V2. The runbook does not weaken it; it supplies a separate guarded read-only API launch/GET procedure for future authorized V3 HTTP verification, using the existing private Windows token and correct header, without editor/gameplay startup.

## 19. Automated results

Complete safe suite: **312 passed, 0 failed, 24 skipped**, 336 total. The focused balance/structural/migration-source suite passed **48/48** (includes existing V2 balance regressions). Coverage includes reference profiles, structural purity/determinism, units/bounds, K precision, derived recovery, clone/remapping, additions/removals, signatures/no-op, scaled-decimal equivalence, stale/tampered/unknown plans, old JSON compatibility, explicit restoration and safe evidence-path rejection before connection opening.

Skipped: the original18 database-dependent cases plus five new C.3B tests and one new C.3C committed-transition test. No live opt-in was enabled. Existing C.2/historical receipt/security/redirect regressions are included. Prepared integration tests are not passing live tests.

An initial new assertion expected a single timing difference; actual output correctly also showed derived recovery. Corrected the test to assert both expected fields/counts. This was a test expectation correction, not removal of validation.

## 20. Build and CLI results

Backend/test, Balance CLI and Godot C# builds succeeded with **0 warnings, 0 errors**, using existing dependencies and `--no-restore`. Executed CLI `help` and offline `show-plan` on a synthetic temporary schema1 plan; the latter returned `DatabaseVerified=false`. No database-backed CLI command was executed. All12 PowerShell code blocks in the two runbooks parsed without errors; none were executed. PowerShell initializer behavior and explicit apply/overwrite guards remain intact.

## 21. Godot regression results

Database-free `PhysicalCombatValidation.tscn`: **35 checks passed at60 physics ticks/s**, exit0, including actual WASD/click displacement, Guardian avoidance, same-tick cancellation, immutable offense, independent cadence, armor both directions, health/death/offline preservation and standalone100HP/25fixed. Four synthetic HTTP requests; no DB calls.

Existing `InventoryUiValidation.tscn` passed visible-world/modal controls,45/85-item interactions/scroll, dynamic local equipment, offline/retry and no-free-healing. No Godot mechanics, scene or animation source was changed in C.3A. No new rendered acceptance/performance certification is claimed. C.2's prior30/120 and rendered evidence remains historical rather than rerun evidence for this phase.

## 22. Created/modified files

New files:

- `backend/Ashenfall.CatalogPublisher/Balance/BalancePhysicalPreparation.cs`, `BalanceAcceptanceEvidence.cs`.
- `backend/Ashenfall.Tests/BalancePhysicalTests.cs`, `PhysicalMigrationReviewTests.cs`, `PhysicalBalanceLiveTests.cs`, `PhysicalCommittedReceiptLiveTests.cs`.
- This report and the C.3B/C.3C runbooks.

Modified for this phase:

- `backend/Ashenfall.CatalogPublisher/Balance/BalanceModels.cs`, `BalancePlanner.cs`, `BalanceManagementService.cs`.
- `backend/Ashenfall.CatalogPublisher/V2CatalogPublication.cs` (schema-marker prerequisite).
- `backend/Ashenfall.BalanceCli/Program.cs`.
- `backend/Ashenfall.Api/Characters/EquipmentSetService.cs` (caller-owned entry point; existing endpoint semantics preserved).
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj` (review SQL test resources).
- C.2 forward/rollback review SQL sources.
- `docs/architecture/CATALOG_BALANCE_CLI_GUIDE.md`, `MILESTONE_STATUS.md`.

Earlier C.1/C.2 working-tree files remain present and unstaged; this list describes C.3A changes rather than claiming the whole tree belongs to this phase.

## 23. Limitations

No SQL syntax/guard/grant/transaction/committed-replay acceptance was executed on PostgreSQL. Native backup, actual source modifiers, environment identity and owner data have not been newly observed. Prepared SQL/tests/runbooks still need guarded live acceptance; source compilation is not a database test.

Preserve accepted trusted-local/single-writer assumptions, no durable pending journal, finite retries, bounded shutdown, receipt-retention debt, unbankable speculative conflicts,85-item contention limitation and incomplete graphical performance certification. Human combat-feel acceptance remains outstanding. Evidence hashing is administrative work over the development dataset, not a per-hit operation or a scalability/performance certification.

## 24. Required owner decisions

Authorize C.3B only after reviewing source changes, SQL digests, private backup/evidence requirements and exact test scope. C.3B approval must explicitly exclude persistent publication. After successful C.3B, separately approve C.3C and its exact source specification/candidate/hash, including whether to run the intentionally committed receipt acceptance path. Any actual source mismatch requires a revised reviewed specification, not automatic restoration or invented values.

No approved formula, weapon target, mobility or crit decision is reopened.

## 25. Recommendation and stop point

**GO for C.3B upon explicit owner authorization.** Database-free lifecycle/compatibility tests and builds pass; review SQL, guarded tests and distinct runbooks are prepared. Live acceptance and persistent activation remain unexecuted gates. Overall09D.3C is not closed.

No database was accessed; no migration executed; no live catalog release, persisted character or receipt modified; no dependency installed; no Git mutation performed. Stop after C.3A and await authorization.
