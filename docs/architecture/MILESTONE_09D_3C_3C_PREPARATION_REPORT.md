# 09D.3C.3C — safe publication preparation

Date: 2026-11-29. **Preparation only. No database mutation or publication.**

## 1. Executive summary

Prepared and read-only validated one exact local Catalog V3 plan against the accepted PostgreSQL baseline. All approved reference projections match. Fresh backup, schema, all eighteen table contents, player/receipt fingerprints and historical catalogs were preserved. Publication remains **NOT AUTHORIZED**.

HTTP safety preparation is **PARTIAL**: an explicit isolated read-only API mode and additional real-TCP synthetic transport tests are implemented. The OS-backed launcher/listener adapter and private-token lifetime still require permitted implementation/review, and real API-to-PostgreSQL verification is unexecuted. The previously rejected operation was not retried and its quarantined procedure was not edited or used.

## 2. Verified repository baseline

Read-only Git inspection confirmed branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`, and accumulated unstaged C.1/C.2/C.3 work. Read project rules, Milestone 01, milestone index, C.1/C.2/C.3A/C.3B evidence, both execution runbooks, B.3 closure limitations and actual relevant API/client/planner/publisher/test sources. Preserved existing work and historical reports; no Git mutation occurred.

## 3. HTTP safety review

The normal API already requires the restricted application role, uses existing development authentication/ownership gates and has no automatic startup migration. Normal startup was not newly pinned to a particular database: only the explicit acceptance mode is test-only. Existing authenticated client requests validate HTTP loopback URLs, use bounded requests/responses, reject redirects and validate typed contracts.

Added `ASHENFALL_READ_ONLY_ACCEPTANCE=1` for explicit Development-only verification, requiring character enablement, a nonempty N-format run GUID and exactly `http://127.0.0.1:5093`. It rejects additional Kestrel endpoint configuration and binds Kestrel directly to IPv4 loopback. It rejects wrong/missing database, host, port, role, secret-bearing or unknown connection options, unsafe reset/multiplexing options and contradictory startup options. It supplies no alternate target, administrative connection or automatic migration.

Normal gameplay mode remains unchanged when this key is absent or `0`. Normal persistence writes are not globally disabled. In acceptance mode, middleware rejects non-GET/HEAD requests before endpoint work. Database startup explicitly requests `default_transaction_read_only=on`; actual observations, rather than that option alone, decide acceptance.

## 4. Execution-policy status

The prior rejection concerned a documentation-edit shell command containing future real-token handling and API-launch instructions. This phase did not retry it, split it, reproduce it through another tool, change execution policy, access a real token or execute the quarantined procedure. No new execution-policy rejection occurred.

The new authorized work used source-level guards, synthetic database observations, a lifecycle abstraction and synthetic loopback HTTP. Their successful execution does **not** establish that the previous policy restriction is resolved. No executable replacement for the private-token/API-launch procedure is approved. Owner/security review of a permitted concrete process adapter and secret lifetime is still required; the old procedure remains unusable.

## 5. Implemented and tested HTTP safeguards

| Safeguard | Evidence and boundary |
| --- | --- |
| Explicit isolated configuration / role / loopback binding | Database-free rejection tests; source registration reviewed; actual Kestrel startup not executed |
| Connection identity/read-only guard | Both EF contexts share connection/transaction interceptors. Real probe code exercised with synthetic DbConnection/DbTransaction readers, including mismatch/provider failure and close-on-failure |
| No pooling leakage | Acceptance mode disables pooling and verifies every logical open and transaction; synthetic repeated-open test rejects changed settings. Normal pooling is unchanged |
| Redirect rejection | 15 new real-TCP V3 cases: 301/302/303/307/308 × relative/same-origin/cross-origin. Destination receives no follow-up request/header; positive unauthenticated destination probe proves listener is alive |
| Direct local transport | Existing factory additionally disables proxy routing; URL validation and redirect-disabled handler remain intact |
| Success, timeout, unexpected response | Real synthetic V3 success, bounded no-response TCP timeout/cleanup, malformed/204/401/503 rejection. No accepted snapshot on failure |
| Ownership/lifetime | Injected child/listener adapters verify PID plus start identity, exact loopback port/owner, independent startup/shutdown deadlines, cleanup after success/failure and no stop after identity change. No native OS adapter or real process was exercised |

Existing V1/V2/security/receipt/combat tests also passed in the safe suite. No real token was used; all test credentials are synthetic.

## 6. Remaining real HTTP requirements and future procedure

The following is a **non-executable review protocol**, not a replacement launch script and not permission to use the quarantined runbook:

1. Obtain separate authorization for the exact publication plan, one publication path and real authenticated HTTP verification. Repeat fresh backup/identity/schema/session checks immediately beforehand.
2. Review a concrete OS adapter for `IAcceptanceChild`: it must retain the actual launched process handle/identity, verify executable/start identity and native listener ownership, cooperate with cancellation and stop only that retained child. It must never substitute a pre-existing listener or look up an unrelated process to stop.
3. Review private-token acquisition and cleanup through a permitted mechanism, with no token arguments/logging/repository persistence. No such acquisition or launch code was added/executed in this phase. Process-local secret cleanup must occur in an outer finally even if child shutdown fails; managed strings are not a secure-memory erasure guarantee.
4. Configure the new explicit mode with `ASHENFALL_READ_ONLY_ACCEPTANCE=1`, a fresh N-format `ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID`, Development environment, character enablement, exact loopback URL and password-free isolated application-role database configuration. No administrative API connection is permitted.
5. Use bounded startup/listener verification through the reviewed native adapter; only then request the V3 snapshot with the existing development authentication header and existing redirect-/proxy-disabled typed transport. Do not follow any redirect. Keep all diagnostics private and sanitized.
6. Observe the actual mode's probe evidence on each used API connection and transaction: database, restricted current/session role, cluster, loopback endpoint, backend PID, run identity, effective default/transaction read-only flags, role safety and repeatable-read transaction state. Pair these with independent read-only server session inspection. A probe on some other connection or PGOPTIONS alone is insufficient.
7. Require an actual valid schema-3/ruleset-2 snapshot matching the approved active hash, manual identity/revision and existing equipment projection. No mutation/grant is needed. On every outcome, dispose HTTP resources, stop only the owned child within the deadline and clear temporary secrets/configuration through the approved mechanism.

`ReadOnlyAcceptance.VerifyAsync` queries the **actual supplied connection and current transaction** before application data reads. It checks server-reported database, current/session user, address/port, PostgreSQL major version, `pg_control_system()` cluster identity, application name, both read-only settings and unsafe role flags/memberships. Transaction hooks also require repeatable read. It has five-second probe bounds and closes the connection on any mismatch/error, throwing only a fixed sanitized error. Safe logs identify process/backend/run and verified settings; they contain no connection string, raw provider error, SQL or headers.

Read-only administrative inspection confirmed the existing app role can execute `pg_control_system()`; no privilege was granted. This is not proof that a future API process used that role or passed its probes. Actual API use remains a live gate. These safeguards govern the reviewed trusted application path; they are not protection against arbitrary hostile code running with the runtime role's credentials.

## 7. Actual database identity and schema

Fresh server-reported identity: PostgreSQL **18.7**, `ashenfall_09b3_test`, administrative inspection user `postgres`, address `::1`, port 5432, cluster **7708337984335018212**. All inspection used read-only transactions and the existing private pgpass mechanism; no raw credential file/configuration was read or displayed. No protected or unauthorized database was accessed.

Independent read-only schema verification passed: two empty physical-content tables, exactly one `09D.3C.2.physical.v1` administrative marker, expected columns/PKs/restrictive FKs/checks, fourteen enabled historical/physical guard identities, published index and effective app/publisher/PUBLIC restrictions. EF history still contains its two existing entries. Exactly one V2 release is active; no V3 manifest or draft exists.

Executed migration source bytes were preserved unchanged:

- Forward `1193dc1b331d29a444d38c4e548c753de58e4b459a6d4b2ead114dd72cd33676`.
- Rollback `c4d2870a9fa5007453956a2366892428f9d2bff253cb11c1b4b5667e10314bbe`.

Neither migration nor rollback was executed in this phase. Reused only the separately saved **read-only verification SQL**, not the migration scripts.

## 8. Fresh private backup and evidence

New directory:

`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3C-preparation-20261129-122711-dd5e5c76`

Inheritance was disabled and current-user/SYSTEM child ACLs applied. Earlier directories/files were retained. New custom `before.dump`: **82,630 bytes**, SHA256 **27a50f6e790c879f6efece4a7fa0e24a01e8673b4811eecbd0418629d3349b68**. Dump, nonempty check, archive listing and complete local decoding passed. No database restore occurred; decoding is not a restore rehearsal. Schema/decoded contents/evidence/specification/TRX files remain private outside the repository.

This preparation backup is not a substitute for fresh pre-publication backup/preflight.

## 9. Actual source catalog

Read-only CLI `status`, `history`, `parameters`, `prepare-requirements` and manual `inspect` passed. Actual source release **a5897962-2202-4fe1-b7bb-99a12597ab5d**, version **critical-validation-restored-20261125**, integrity V2, canonical hash **af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e** matches acceptance. Historical canonical hash verification passed.

The active catalog contains one class, one Guardian and four item definitions: sword, two-handed axe, shield and stackable test item. Existing sword +3 fixed damage/+5 flat HP/+10% HP were freshly exposed by parameter inspection and verified by the strict preparation/materialization path. No additional weapons require timing. The proposed version is available; no conflict was silently renamed.

## 10. Structural specification

Private `preparation.json` binds the exact source ID/hash, K 100, sword timing 1400/774, axe timing 2000/1106, the exact three obsolete sword removals, sword endpoint additions 8/13, axe endpoint additions 23/43 and shield armor 20. It uses verified immutable definition IDs. No equipment/item/class creation, arbitrary SQL, upsert or published-content edit is part of it.

## 11. Proposed authored changes

See the complete [owner-readable review](MILESTONE_09D_3C_3C_PUBLICATION_PLAN_REVIEW.md). Only those eight modifier operations, two timing rows, release rules and integrity/ruleset transition are requested. Routine numeric edits are empty. Fifteen numeric difference rows include derived timing/recovery fields; structural differences separately identify new physical rows and format transition.

Class base/progression, thresholds, crit inputs, item categories/stack/hand rules, enemy authored values and Guardian scene behavior remain unchanged. Fresh successor IDs and new hashes are expected catalog metadata changes. No character migration or inventory mutation is required.

## 12. Current V2 versus proposed V3

Current and proposed hypothetical sets use the actual owned items and existing shared calculations, not grants or equipment writes:

| Set | V2 HP/damage | V2 cycle/impact ms | V3 HP/damage | V3 cycle/impact/recovery ms | V3 armor |
| --- | --- | --- | --- | --- | ---: |
| Unarmed | 105 / 27–27 | 1700/940 | 105 / 27–27 | 1700/940/760 | 0 |
| Sword | 121 / 30–30 | 1700/940 | 105 / 35–40 | 1400/774/626 | 0 |
| Sword + shield | 121 / 30–30 | 1700/940 | 105 / 35–40 | 1400/774/626 | 20 |
| Axe | 105 / 27–27 | 1700/940 | 105 / 50–70 | 2000/1106/894 | 0 |

New `validate` output includes exact detached candidate mappings/definitions/modifiers and source-equipment comparison, retaining the existing Valid/Plan fields. It creates no draft. Persisted-release `diff` cannot address an unpersisted candidate; the review uses validated plan/candidate differences instead, without claiming that unsupported comparison command ran.

## 13. Manual-character projection

Manual character **d9a62a3c-4996-4276-8ab8-2c4d6f2ec988** remains level 2, XP 100, revision **54**, historical class **90000000-0000-0000-0000-000000000002**, four owned entries and its existing axe equipped. Current V2 snapshot is HP 105, damage 27–27, crit 5%/+100%.

For that unchanged equipment, the candidate snapshot projects HP **105**, offensive damage **50–70**, cycle/impact/recovery **2000/1106/894**, armor 0, K 100 and the same crit inputs. `fixedDamage=27` remains the compatibility statistic; V3 offensive hit endpoints are 50/70. This is a detached authoritative projection, not an HTTP response or live Godot encounter. No equipment or revision was changed.

## 14. Reference projections

All four approved profiles matched exactly in an independent assertion over the generated plan. Average normal/crit-inclusive damage, attacks/s and theoretical DPS are in the owner review. DPS: unarmed **16.676471**, sword **28.125**, sword/shield **28.125**, axe **31.5**. Axe is 12% above sword. Armor 20/K 100 yields 16.666667% theoretical physical reduction before final rounding. These are not measured gameplay results.

## 15. Actual plan validation

Executed existing CLI `prepare-v3`, offline `show-plan` and read-only `validate` against current PostgreSQL. `validate` regenerated the candidate and checked signature/hash, complete mappings, inventory/equipment compatibility and all profiles. Existing stale/tamper/unsupported-plan/domain regression tests passed; no persistent apply or candidate staging occurred.

Executable plan was created exclusively outside the repository and never overwritten. Repeated validation after code corrections retained identical plan-file bytes and target hash. Additional private review output does not modify the approved artifact.

## 16. Exact plan identifiers

Plan path: `C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3C-preparation-20261129-122711-dd5e5c76\publication-plan.json`.

| Identifier | Value |
| --- | --- |
| Schema / file size | 2 / 10,267 bytes |
| Operation / candidate release ID | `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c` |
| Version | `reviewed-initial-physical-v3` |
| Plan-file SHA256 | `df17ba6fa7edc2e134ec95d896160060734f4c82a86b864942f7c4a49dab7b26` |
| Predicted catalog V3 hash | `48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a` |
| Configuration signature | `9B02646691BA16CB4CF72D7DD3691BF4284003C497815122188C2EA123D6CD4D` |
| New core V1 hash | `372eec26f3fcc8507a7c95162946129a6920a3eca0d789133e14f439782cc14a` |

These are distinct digests, not interchangeable. Target integrity is `ASHENFALL-CATALOG-CONTENT-V3`, combat ruleset 2; expected snapshot schema 3/session contract 2. Source configuration ID/hash equals the accepted active V2 release/hash.

## 17. Historical identity preservation

Four historical class mappings and sixteen item mappings resolve all existing release-specific references. The original manual class maps to candidate class `b8b548f4-5e4e-0353-6f17-c9afd3e153ca` without changing its stored class ID. Complete exact source/target UUIDs and candidate definitions are privately exported in `candidate-review-with-source.json`. Existing owned-item IDs, historical definition IDs, XP, revisions and receipt request hashes/outcomes are untouched. Candidate V3 integrity covers the existing V2 payload/mappings plus physical rules/timing. V1/V2 hash algorithms were not changed.

## 18. Forward restoration

Schema rollback, binary rollback and forward catalog restoration are distinct. Once any V3 content exists the reviewed SQL rollback refuses; do not delete content to circumvent it. A later V3-to-V3 restore clones selected historical configuration into a fresh release and preserves mappings. A historical V2-to-V3 restore without explicit complete K/timing/structural input is rejected.

To recover selected V2 numeric profiles, a future reviewed transformation could retain the historical sword +3/+5/+10 modifiers, provide class-derived 1700/940 weapon timings and explicitly choose K while omitting the new weapon/shield bonuses. This is a **proposal requiring separate validation/approval**, not a generated or executed restoration plan. It does not promise old mechanics or binary compatibility. Retired releases are never reactivated. New commands need compatible refreshed sessions; old receipts retain original request hashes/outcomes and replay semantics. No plan was generated against an active V3 release that does not yet exist.

## 19. Committed-transition readiness

Reviewed `PhysicalCommittedReceiptLiveTests`, but did not execute or enable it. It separately gates exact plan-file SHA256, fresh evidence/identity, the V2 baseline, unique synthetic account/character/item/operation IDs, pre-write private ledger, one intentional publication, fresh-context original receipt replay and exact fixture cleanup. It preserves original-player fingerprints after cleanup. Normal CLI publication and this optional path are **mutually exclusive** for this plan; never publish twice by running both.

Hardened source cleanup to require the exact receipt operation/hash, local-development ownership, expected main-hand equipment and **one affected row for each scoped DELETE** before commit. Added explicit protection against choosing the manual character. Any count mismatch aborts/disposes the cleanup transaction. These changes compiled but remain **live-unexecuted** because this test is prohibited here. An uncertain fixture commit outcome preserves its exact private ledger for investigation; do not rerun, broaden cleanup or restore automatically. Readiness: prepared for separate source/owner review, not authorized or certified by a committed execution.

## 20. Independent final preservation

Fresh independent connections verified active/history/manual inspection equality, schema/privileges/guards, empty physical tables and one unchanged marker. A fresh data-only export matched **all eighteen COPY sections** from the new decoded backup, including exact column lists and sorted rows. Complete schema exports matched after removing only randomized PostgreSQL dump restriction tokens. No meaningful SQL/ACL differences were ignored.

| Before = after fingerprint | SHA256 |
| --- | --- |
| Complete installed state | `c741ff170096d912418f46e4301669861fa6008ab5ae3254d00b5a2d0b687981` |
| Preserved original data | `92b0fe05c098cdf5d0b8722fa514e2957573700dc27855d952538f79e2d67c6e` |
| Accounts/characters/items/equipment/receipts | `39ccdcd72ae6d192ff62a4cbf67bda9729113f2018cc2df8af21472aea25e5be` |

One original character, four owned entries, one equipment row, 23 receipts, four historical/current releases and two EF-history rows remain. No persistent draft/V3 manifest or synthetic fixture exists. Private `table-preservation.json` records per-table counts/SHA256; no raw private account/receipt rows were printed.

## 21. Automated validation and builds

Final safe backend suite: **355 passed, 0 failed, 24 skipped**, 379 total, all database opt-ins cleared. The five C.3B mutation tests and committed-transition test were not rerun. New coverage includes 21 read-only configuration/observation/lifecycle cases, 21 V3 TCP transport cases and one V2 reference-comparison case. Existing catalog integrity/receipt/security/plan/combat regressions passed.

One intermediate new comparison test failed: the reporting helper passed a V3 hash argument for a V2 source, correctly rejected by existing integrity validation. Corrected only that argument to null for ruleset 1, preserving V3 behavior and all integrity assertions; the focused rerun passed **22/22**. This was not a database/test opt-in failure and no data changed. No failing final test is hidden by a skip.

Backend/tests, Balance CLI and Godot C# builds with existing dependencies and `--no-restore`: **0 warnings/errors**. Physical Godot harness at 60 physics ticks/s passed **35 checks**, four synthetic HTTP requests, exit 0, including standalone 100 HP/25 fixed damage. Existing inventory harness passed modal/world/movement, 45/85-item interactions/scroll, local equipment/offline/no-healing checks, exit 0. No live-manual-character scene or C.4 acceptance was launched. No new graphical/performance certification is claimed.

## 22. Created/modified files

Created `backend/Ashenfall.Api/Safety/ReadOnlyAcceptance.cs`, `AcceptanceLifetime.cs`; `backend/Ashenfall.Tests/ReadOnlyAcceptanceTests.cs`, `PersistedCharacterClientPhysicalSafetyTests.cs`; this report and the publication-plan review.

Modified `backend/Ashenfall.Api/Program.cs` (opt-in mode/both context hooks/GET-only acceptance), `backend/Ashenfall.BalanceCli/Program.cs` (additive candidate review), `backend/Ashenfall.CatalogPublisher/Balance/BalancePhysicalPreparation.cs` (read-only V2 comparisons/correct optional hash), `backend/Ashenfall.Tests/BalancePhysicalTests.cs`, `PersistedCharacterClientTests.cs` (partial test fixture reuse), `PhysicalCommittedReceiptLiveTests.cs` (source-only cleanup hardening), `scripts/characters/PersistedCharacterClient.cs` (proxy-disabled loopback transport) and `MILESTONE_STATUS.md`.

Accepted migration bytes, quarantined instructions and historical reports remain unchanged. All new source/documentation corrections remain unstaged. Private plans/backups/evidence are outside the repository.

## 23. Limitations and rollback of preparation

No native-process adapter, private-token lifetime or actual API connection/transaction/Kestrel observation has been live-verified. The prior policy restriction is not declared resolved. A future candidate must be revalidated against fresh data; legitimate character/catalog changes may invalidate this plan rather than authorize resetting data. Optional committed-test cleanup changes need their separately authorized runtime acceptance. Existing trusted-local/single-writer, pending-journal, finite retry/bounded shutdown, receipt-retention and human combat-feel/performance limitations remain.

No database rollback is needed: no database write occurred. Disabling the explicit acceptance key preserves normal API behavior; selective source rollback must preserve all pre-existing milestone work. Private review artifacts may be retained for audit; any new plan bytes require new review. Do not execute migration rollback, reactivate history, delete data or restore backups as a way to undo preparation.

## 24. Decisions and stop point

1. **HTTP safety preparation: PARTIAL.** Review/complete a permitted OS-backed launcher/listener and private-secret lifecycle; retain quarantine. Actual authenticated API-to-PostgreSQL verification requires separate authorization. No real token should be supplied in chat or repository files.
2. **V3 publication plan preparation: PASS.** Owner may review the exact ID, version, file digest, target hash, complete changes/projections/mappings and future restoration/receipt options in the owner review.
3. **Persistent V3 publication: NOT AUTHORIZED.** Exact plan approval, HTTP safety resolution, fresh pre-publication evidence and explicit choice/authorization of one publication path are still required. Stop after preparation; do not start C.4 or 09D.3D.

Compliance: no protected/unauthorized database access; no database write or schema modification; no persistent draft/V3 release, retirement/restoration, original catalog/character/inventory/equipment/receipt mutation, real-token access, real authenticated API launch, committed-transition execution, dependency installation, global-role/authentication change, automatic restore or Git mutation.
