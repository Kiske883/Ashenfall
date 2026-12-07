# 09D.4.1 — integrity hardening and live acceptance preparation

2026-12-06. **CONDITIONAL GO for owner review; 09D.4 remains OPEN.** Architectural direction is accepted. This continuation corrects source-confirmed integrity gaps, prepares executable opt-in PostgreSQL tests and records remaining live/manual gates. No PostgreSQL access, migration, policy/catalog publication, credential retrieval, real API launch or owner-character mutation occurred. Git status was inspected read-only as required by project rules; no Git mutation occurred. All earlier working-tree changes are preserved.

## Investigation and resolution matrix

“Confirmed” below means a source-level gap, not evidence that the actual database was corrupted or that the normal API exposed it. Historical reports are not fresh database observations.

| Concern | Classification and evidence | Resolution / remaining boundary |
| --- | --- | --- |
| Baseline checks before publication lock | **Confirmed TOCTOU gap**: original forward SQL read release/guards before acquiring the advisory lock | Identity-only gate first; exclusive publication advisory lock and deterministic ACCESS EXCLUSIVE existing-table locks before mutable schema/catalog/marker/role/quiescence checks. Lock/statement timeouts retained |
| Trigger names/counts alone | **Defense in depth**; no evidence original guards were wrong | Verify relation/function namespace, function OID binding through catalogs, argument count/trigger return type, event bitmask, row/before behavior, enabled/noninternal/nonconstraint status, no WHEN predicate/arguments/deferral/security-definer substitution. Verify publication-index relation/key/predicate/uniqueness/readiness. Independent body/ACL fingerprints remain a live gate |
| Marker/schema prerequisites | **Defense in depth**; prior physical marker checks existed | Exact original two EF markers and physical marker required; extension marker absent forward, exact three-row marker envelope required reverse. Stop on future/unexpected schema rather than adapting it automatically |
| Missing/null/zero/malformed generation IDs | **Confirmed SQL gap**: text expression unique index allowed missing/null values | Required nonempty UUID CHECK; unique expression casts to UUID, preventing equivalent textual UUIDs bypassing uniqueness. Malformed casts/checks reject before commit |
| Instance/drop hash association | **Confirmed SQL gap**: JSON equality existed without comparing stored generation SHA values | Deferred instance proof checks both exact immutable generated JSON and equal instance/drop generation hashes, owner/identity, compatible owned definition via identity/explicit successor and claimed outcome. C# independently recomputes canonical generation hash |
| Claim without exact owned item | **Confirmed SQL gap**, though normal pickup created both | Deferred false→true claim constraint requires final owned row, quantity 1, same owner/ID, matching instance revision/hash/generated JSON. Drops must start unclaimed. Later authorized owned deletion leaves historical claimed records intact; no permanent restrictive drop→owned FK |
| Owned-only revision update | **Confirmed SQL gap**, not a demonstrated normal equipment-set defect | Deferred check on both owned INSERT/UPDATE and advanced-instance INSERT/UPDATE. Final revisions and quantity must agree; changed instance state requires the next revision. Equipment-set changes character revision/slot assignments, not owned-item revision, and remains compatible |
| Generated metadata downgrade | **Already protected on UPDATE** by immutable generated JSON/hash guard and application validation | Preserve guard; prevent direct metadata DELETE while owned item exists. Legitimate owned deletion can cascade metadata only after ownership row removal, subject to socket/equipment protection |
| Quantity-one semantics | **Already protected for generated nonstackable definitions and normal API** | Add independent owned/instance DB checks so metadata cannot be attached to a stack or bypassed by legacy quantity updates. Do not introduce a second quantity authority |
| Socket uniqueness/ownership/equipability | **Already protected** by unique gem/socket keys, composite owner FKs, domain checks, category/hand rules and existing mutation safeguards | Add character locking on socket INSERT/UPDATE/DELETE; forbid in-place reassignment, guard occupied host/gem deletion through owned rows, and defer final occupancy validation. Insert-then-extract in one transaction is accepted if no occupancy remains |
| Policy draft referenced by run | **Confirmed SQL gap**; application already queried published policies | DB run guard requires published parent and exact stored policy-hash association. Published policy mutation/deletion remains forbidden. Runtime policy grants stay SELECT only |
| Policy canonical validation/publication | **Accepted trust boundary plus operational gap**: C# validated reads; no controlled provisioning entry point existed | Add `AdvancedPolicyProvisioner.Validate/PublishAsync/PublishInTransactionAsync`: exact admin target, exclusive catalog lock, verified active V3, strict typed decode, canonical C# hash, draft insert, persisted readback/revalidation, publication, exact duplicate no-op/conflict rejection. No route/startup hook/CLI auto-publication |
| JSONB text versus canonical hashes | **Not a defect in the domain hash**, explicitly different encodings | PostgreSQL compares hash metadata and JSONB semantic equality; it does not calculate the C# canonical digest. Reordered/whitespace-varied input test proves typed canonical hashing remains stable. Runtime/provisioner recomputation remains mandatory |
| Empty rollback check racing inserts | **Confirmed SQL window for noncooperating table writers**; cooperative service calls already use advisory locking | Reverse acquires deterministic ACCESS EXCLUSIVE locks on all advanced/dependent tables **before** marker/emptiness checks. Hold locks through reverse DDL; refuse populated state; no CASCADE or data compensation |
| Legacy item progression | **Accepted explicit limitation**: existing items keep their accepted stats and are non-progressing | Assess a versioned adoption origin below. No legacy conversion or fake generated drop implemented |
| Writable real-API restart acceptance | **Remaining operational gate**, not an attempted or blocked operation | Existing native acceptance runner deliberately accepts read-only API profiles. Do not weaken it. A fixture-specific writable owned-process driver/manual procedure needs separate review/authorization before committed TCP/restart tests |

Original catalog triggers/functions and combat formulas were not rewritten. New triggers supplement existing owned/equipment lifecycle constraints. PostgreSQL syntax/locking/trigger behavior has **not** been certified by static tests or executed here.

## Locking, deferred checks and lifecycle details

Forward: verify exact isolated DB/role/cluster/loopback/5432/PG18 → exclusive existing publication advisory lock `(1095977030,1128354865)` → fixed ordered ACCESS EXCLUSIVE original-table locks → mutable preflight → additive DDL. Reverse follows the same advisory-first discipline and locks all six new tables plus affected original tables before inspecting emptiness. Both retain 8-second lock and 30-second statement timeouts. Unexpected sessions cause a stop; no process termination, role/configuration change or FORCE operation is introduced.

This protects cooperating publication/application transactions and direct table DML/DDL. Global role changes or function replacement by an uncoordinated DBA cannot be made impossible by these database-local table locks: independently verify body/ACL/role fingerprints, maintain quiescence and stop on differences. SQL trigger identity checks are stronger than name/count matching, but do not claim cryptographic attestation of reviewed function bodies.

Deferred consistency reads final rows, accommodating the existing multi-SaveChanges transaction. A pickup may insert owned/instance rows before marking its drop claimed, but cannot commit without all matching state. A revision update on either side cannot commit an inconsistent pair. A historical claim is checked at its transition, not forever; later legitimate unequipped/unoccupied item removal can retain its drop and receipt. Direct metadata removal while ownership remains is rejected. Socket removal returns the exact existing gem through normal domain operations, without generating a replacement or treating it as a loose consumable.

All ordinary service writers retain publication-lock → character-lock discipline. Trigger locking does not promise deadlock-free arbitrary direct SQL that deliberately takes rows out of order; PostgreSQL abort/timeout must preserve the transaction, not weaken guards. New generic trigger branches separate table-specific NEW fields so a drop trigger does not access a run-only field.

## Policy publication boundary

`AdvancedPolicyProvisioner` is an explicit trusted administration method, not a new HTTP endpoint. `PublishAsync` owns one transaction. `PublishInTransactionAsync` requires caller-owned READ COMMITTED and never commits, supporting rollback-only acceptance. Both execute the same checks. Runtime app cannot write policy rows. Existing `AdvancedGameplayService.ExecuteAsync` remains the runtime wrapper; its new caller-owned `ExecuteInTransactionAsync` mirrors `EquipmentSetService` for testability without nested commits or alternate calculations.

The provisioner reads the actual verified V3 catalog under the exclusive publication lock, validates generation structural identities and supported enemy codes using the existing shared catalog-policy validator, calculates the canonical SHA-256, inserts a draft, reads its PostgreSQL-stored typed snapshot back, checks version/hash again and publishes. Exact existing published ID/version/content is a no-op; conflicting IDs/versions or an existing draft are rejected. Published policy rows and historical FK references remain immutable/retained.

PostgreSQL enforces lifecycle, shape/size constraints, ownership, UUIDs, revision/quantity associations, stored-hash equality and published-run association. C# owns full semantic policy/progression/range/effect validation and canonical hashing. An administrative raw SQL write is not a substitute for the provisioner; a privileged DBA is not a hostile-client security boundary. No PostgreSQL JSONB textual hash equivalence or new extension/dependency is assumed.

## Future legacy-equipment adoption recommendation — NOT implemented

Recommend a separately approved **versioned origin union**, not random generation and not a fake claimed ground drop:

- Keep `owned_items.id`, historical definition, quantity and ownership unchanged. Resolve its accepted active definition explicitly and capture the complete accepted flat/percent numerical modifiers and weapon timing, source release/hash, original rarity and a canonical accepted-profile hash.
- Add immutable origin metadata distinguishing `generated` (existing generation/drop provenance) from `adopted` (adoption operation/policy/source-catalog provenance). An adopted item is not required to invent a ground-drop receipt. The deferred provenance guard must branch on a new, explicit supported schema/origin; do not make current generated-claim requirements optional globally.
- Use an independent adoption progression policy with level-1 increment zero so accepted initial statistics are exactly unchanged. Item XP starts at zero; current level derives from its own curve. Preserve historical `common/uncommon/rare/epic/legendary` rather than silently converting to Normal/Magic/etc. Equip requirement defaults to the existing eligibility (currently no extra level requirement), not character level or generated item level.
- One character/item lock transaction validates the pre-adoption accepted profile, expected revisions and policy, inserts immutable adoption metadata plus receipt, and advances the existing revisions once. Same operation/item replay is idempotent; another adoption cannot recapture or compound already calculated values.
- Continue using shared effective modifiers/rounding and attack capture. Do not add unapproved sockets, enchants, rarity changes or new formulas during adoption. Reconciliation must not heal/revive or alter an already committed swing.
- Prefer schema-2 instance/origin contracts with a dedicated adoption receipt/provenance FK or canonical snapshot, subject to a separate design. This changes current `GeneratedItem`/null-legacy distinction and DB provenance guards, so requires additive migration and client compatibility review. Do not retrofit it as a schema-1 rename.
- After XP/customization/history exists, rollback means retain provenance and disable/restrict the operation, not erase metadata or subtract XP. Any zero-XP reversible adoption would still require an explicit reviewed policy and receipt/state checks.

No adoption endpoint, conversion script, data migration or owner item modification was created.

## Representative policies and deterministic acceptance fixtures

New `tests/fixtures/advanced-equipment-acceptance.synthetic-v1.json` is a separate typed envelope, schema 1, with one ordinary random policy and **19 deterministic fixture policies**. The original `advanced-gameplay-policy.synthetic-v1.json` and `AdvancedFixture` remain unchanged.

| Archetype / purpose | Proposed synthetic values and status |
| --- | --- |
| Guardian sword | Existing synthetic ID `ee...0011`; damage-flat generation 8–10 minimum / 13–16 maximum; timing 1400/774 ms |
| Two-handed axe | Existing synthetic ID `ee...0012`; damage-flat generation 23–28 / 40–43; timing 2000/1106 ms; off-hand exclusion unchanged |
| Shield | Existing synthetic ID `ee...0013`; off-hand armor-flat 15–20; independent armor-per-level +1 |
| Chest armor | Proposed **synthetic** definition `ee...0031`, `acceptance_chest`; chest armor-flat 8–12, +1 per item level. Real availability requires later verification/addition approval |
| Equipment rarity | Four independent policies per archetype: normal/magic/extraordinary/legendary; ordinary weights 60/25/12/3, numerical armor/health enchantments and 0–2 sockets from the reviewed fixture policies |
| Item progression | Initial 1–2; potential 2–5 (legendary 3–5); curve 0/10/30/60/100; requirement 1 independent of item level; equipment XP10 per eligible equipped item |
| Strength gem | Proposed synthetic `ee...0041`, nonstackable consumable gem, flat `strength` 1–3; tag `strength` |
| Critical gem | Proposed synthetic `ee...0042`, flat `critical_chance` 1–2 percentage points; tag `critical` |
| Vitality gem | Proposed synthetic `ee...0043`, flat `vitality` 1–3; tag `vitality` |
| Gem lifecycle | Static level 1, no equipment XP, no sockets; all equipment accepts these three tags; insertion/extraction uses the same owned identity |
| Ordinary loot | Guardian XP25, 30% one-item drop / 70% no-drop, equal weights among the seven equipment/gem generator choices; pickup 2.0 / vertical0.75 |

These are **proposals, not published balance or verified real catalog IDs**. `ee...` IDs and repeated `a` catalog marker belong only to offline fixtures. Full UUIDs/typed values are in the JSON file. Sword/axe existing real successor IDs must be inspected later; do not map by names. Shield/armor/gems require later catalog availability and approved-content decisions. Strength/vitality are existing supported attributes; they do not imply new HP/damage derivation formulas. Critical chance uses the existing combat stat code. No new stat identifiers, gem engine, effect formulas or speed modifiers were introduced.

Deterministic policies each pin one archetype/rarity and a 100% **fixture-policy** drop probability. No forced-critical/rarity runtime override is added. Nineteen ordinary begin/defeat/pickup/advance sequences exercise 16 equipment outcomes and three gems without random farming. Range draws can still use controlled RNG in tests. Approved future fixture provisioning can bank these outcomes on disposable characters, then move them to the intended ordinary policy through explicit completed-encounter advancement. Do not point the preview at an unsupported multi-enemy map or secretly replace its live policy.

## Prepared live coverage and operational limits

See [step-by-step gated runbook](MILESTONE_09D_4_1_LIVE_ACCEPTANCE_RUNBOOK.md). New `AdvancedEquipmentLiveTests` has **11 opt-in test methods**, including theories with multiple cases; default discovery reports each skipped theory as one skipped method. No new live test executed here.

| Requirement | Prepared evidence path |
| --- | --- |
| Forward success/failure rollback and empty reverse/reapply | Actual SQL in an outer transaction, failure injection, quiescence, restricted policy grants, fresh baseline fingerprints |
| Exact original/owner preservation | Private verified backup/evidence; all 24 fixed tables plus trigger/function/ACL/constraint fingerprint before/after each rollback test; fixture subject/owner/IDs verified before mutations |
| UUIDs/hash/claim/revision/metadata/quantity | Raw negative PostgreSQL matrix plus deferred final-state checks; successful real pickup then later removal preserves claim history |
| Published/draft policy/run provenance | Actual canonical draft/publish/readback/no-op under rollback; invalid run/draft/hash and immutable-policy rejection; app DML denied |
| Gem/socket ownership and old mutations | Invalid index/cross-owner/duplicate/equip/occupied-host cases, real insert/extract service commands and composite FK/guard checks |
| Character/item XP and receipts | Actual production service path, receipt replay, item recipients, XP/revision assertions and five SaveChanges failure points |
| Concurrent defeat/pickup/socket operations | Two independent PostgreSQL app connections, observed `pg_blocking_pids`, A rollback then B executes/rolls back; full fresh baseline preserved |
| Pending-drop successor publication | Real cloned canonical catalog candidates, missing mapping rejection and compatible transactional publication, always outer rollback |
| Training | Real service reward refusal and runtime policy-write denial; existing synthetic gameplay tests cover no reward-journal replay and ordinary customization |
| Lost TCP ack / committed duplicate / real API restart / journal recovery | Explicit fixture-only persistent HTTP protocol and owner/process gate in runbook; **not an implemented/executed writable native test runner**. Existing synthetic journal/restart tests are not substituted for this live evidence |
| Populated rollback refusal | Actual reverse artifact under outer rollback; locks/emptiness fail closed |

Tests require a private custom-format backup/hash/evidence file, exact isolated identity and dedicated pre-provisioned disposable characters whose subjects begin `acceptance-09d4-`. They never create persistent fixtures automatically, and never permit the owner's character. Policies/runs/receipts are retained immutable history, so fixture provisioning is a separately approved persistent ledger delta; installed tests themselves roll back every write and compare the entire post-provisioning baseline. Do not promise that later committed HTTP acceptance can have zero persistent changes or solve cleanup by deleting receipts.

An actual writable HTTP process cannot see uncommitted fixture setup. Reusing the read-only acceptance runner for POST would violate its safety contract. No such bypass was added. A newly reviewed fixture-specific writable process driver/manual protocol is required before that gate; this is a remaining next-phase preparation/authorization dependency, not an attempted operation reported as blocked.

## Offline validation results

The final complete backend regression run passed **438 tests, 0 failed, 36 skipped** (474 total). Of the skips, 25 were existing database-dependent tests and 11 are the newly prepared live methods. The final advanced set includes **61 passing focused tests**, including the shutdown regression below. These are source/offline results only, not PostgreSQL syntax or transactional certification.

| Executed check | Actual result |
| --- | --- |
| Complete backend project | 438 passed / 0 failed / 36 skipped; all database opt-ins removed from child environment |
| Focused advanced generation, integrity, transport and artifact coverage | 61 passing tests included in the complete run; policy envelope validates and 19 normal domain reward/pickup sequences cover all proposed equipment/gem fixtures |
| Godot project build | 0 warnings / 0 errors |
| Backend/API/tests and Balance CLI builds | 0 warnings / 0 errors |
| Godot headless editor import | Exit 0, bounded 60 frames |
| Advanced gameplay harness | 30 checks passed, own synthetic TCP service, no PostgreSQL |
| Physical combat harness | 36 checks passed at 60 physics ticks/s; standalone 100/100 HP and 25 fixed damage retained |
| Inventory UI harness | Passed existing world/input/modal/drag/scroll/local equipment/no-healing/failure-retry checks; headless, no rendered acceptance claim |
| Attack intent harness | 26 checks each at 30, 60 and 120 physics rates; all passed, accelerated render step is not human frame-rate acceptance |
| Existing GDScript checks | standalone_isolation, counterattack, health_damage_death, combat_feel and enemy_pursuit: all exit 0 / no failures |
| Launcher regressions | 52 synthetic cases + 2 harmless native process lifecycle checks passed; no real API/editor/database/credential access |
| Source/document checks | 19 task files checked for UTF-8, final newlines, whitespace/conflict markers and JSON/dollar delimiters; 22 local Markdown targets valid; seven PowerShell documentation blocks parsed without executing them. Not a PostgreSQL syntax check |

One initial compile error used a nonexistent enemy collection on the physical catalog container; it was corrected to the existing active catalog enemy definitions before passing builds. An intermediate full-suite run had **436 passed / 1 failed / 36 skipped** because an existing loopback redirect-test listener received `ObjectDisposedException` from `AcceptTcpClientAsync` during its own cancellation/Stop teardown. The test helper now handles that exception **only when its lifetime is cancelled**, matching its existing cancellation/socket catches. A new 64-iteration immediate listener-disposal regression passed, all redirect/security assertions remain intact, and the final full run passed. No production transport, credentials or database guard was relaxed.

No database or real API launcher was used. Current PostgreSQL state, SQL syntax, real trigger behavior and committed HTTP/restart behavior remain unverified. Documentation/source integrity checks are performed without modifying the index.

## Changed-file inventory

New:

- `backend/Ashenfall.Api/Advanced/AdvancedPolicyProvisioner.cs` — controlled canonical policy validation/publication, caller-owned variant; not registered with API routes/startup.
- `backend/Ashenfall.Tests/AdvancedIntegrityHardeningTests.cs` — offline order/identity/deferred-guard/canonical-policy/representative-fixture regression.
- `backend/Ashenfall.Tests/AdvancedEquipmentLiveTests.cs` — explicit private-evidence gates, rollback-only real PostgreSQL matrix, independent connections and preservation fingerprints; unexecuted.
- `tests/fixtures/AdvancedAcceptanceFixture.cs` and `advanced-equipment-acceptance.synthetic-v1.json` — separate representative proposed policies/fixtures; Godot-generated script UID sidecar if imported.
- This report and `MILESTONE_09D_4_1_LIVE_ACCEPTANCE_RUNBOOK.md`.

Modified selectively:

- `backend/MigrationReview/AdvancedEquipment09D4.Test.sql` and `.Test.Rollback.sql` — stronger locked preflight, UUID/claim/hash/revision/socket/policy/lifecycle enforcement and race-free empty-only reverse.
- `backend/Ashenfall.Api/Advanced/AdvancedPersistence.cs` — caller-owned command path reusing existing logic, guards and transaction ownership; normal wrapper still owns one commit.
- `shared/Ashenfall.Domain/AdvancedGameplay.cs` — overload reusing the existing catalog-policy validation for provisioning without inventing a character or second stat engine.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj` — link the independent fixtures/JSON.
- `backend/Ashenfall.Tests/PersistedCharacterClientTests.cs`, `AdvancedRedirectTests.cs` — narrowly fix the observed synthetic listener cancellation race and add bounded shutdown coverage; production transport unchanged.
- Advanced architecture, original implementation report addendum, RPG data-model addendum and milestone status — current hardening/gates, retaining prior historical acceptance evidence.

No Godot gameplay, combat formulas, active catalog, inventory, schema installation, project rules or unrelated source was changed. Do not reset whole shared files: earlier uncommitted milestone work remains in them.

## Owner decisions and recommendation

Approve the hardened source/artifacts and proposed fixture policy values before any execution. Then separately authorize read-only baseline/backup, migration rollback tests, persistent additive installation, any necessary catalog additions/policy provisioning and disposable fixture ledger, rollback-only installed tests, and writable TCP/restart/manual acceptance. Real IDs/content/hashes, fixture process tooling, private evidence/backup, and actual target/guard verification remain unresolved live dependencies.

Feature-disable is fail-closed for characters with advanced metadata, not a silent legacy-stat fallback. Empty-only reverse is available only before any new state exists; after provisioning/history, retain additive schema/provenance and stop writes. No deletion/reset/XP subtraction/restore-over-later-data compensation is approved.

**CONDITIONAL GO for owner review. NO-GO for unattended live execution or milestone closure until the listed gates and remaining writable HTTP process preparation are satisfied.** Stop before any live database access; no operation has been labelled blocked without an actual attempted failure.
