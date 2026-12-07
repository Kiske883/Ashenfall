# 09D.3C.2 — Combat mechanics implementation

Date: 2026-11-29. **IMPLEMENTED; VERIFIED with synthetic inputs. Live migration, publication and PostgreSQL acceptance are DEFERRED.**

## 1. Executive summary

Implemented catalog-driven physical combat on the existing GameSession architecture: additive weapon ranges, immutable offensive timing, current defensive armor, one-final-round mitigation, independent attack cadence, versioned bootstrap/snapshot contracts and V3 catalog infrastructure. Standalone and existing V2 persistence sessions retain their legacy behavior. No live balance values were changed.

The actual persisted-character preview was exercised against a synthetic authenticated loopback TCP server, with real world/player/navigation/Guardian controllers. Headless checks cover 30/60/120 physics rates; a Vulkan Forward+ rendered run completed and its screenshots were inspected. These are synthetic gameplay results, not PostgreSQL/API database acceptance or human combat-feel acceptance.

**GO for owner review and authorization of 09D.3C.3 implementation/preparation. NO-GO for immediate migration/publication:** reviewable SQL exists, but live execution, V3 publisher transaction checks and the remaining Balance CLI work require the next phase and explicit authorization.

## 2. Verified repository baseline

Branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`. Initial read-only Git inspection showed only the untracked C.1 audit. That audit was preserved. Read project rules and relevant milestone documentation; no owner work was reset or overwritten. All changes remain unstaged.

No PostgreSQL database was accessed, including the protected development database. No migration, publication, restoration, persisted-character modification, dependency installation or Git mutation occurred. Tests used synthetic credentials only; private configuration was not read.

## 3. Implemented architecture

One coherent backend catalog/character transaction produces the versioned bootstrap. GameSession validates and freezes the complete inputs, calculates effective stats through existing CharacterRules, and atomically publishes a `SessionCombatView` containing state, offense and defense. Equipment remains local; asynchronous persistence separately confirms revision/assignments.

At attack start the melee controller captures the offensive profile and commits a monotonic simulation deadline. A movement command cancels animation/pending impact and immediately releases movement, while the deadline survives. At impact the controller validates target/sequence/range, then the shared domain rolls damage/critical, reads current target defense, mitigates once, rounds once and returns damage. Health clamps lethal loss; feedback displays actual HP removed.

No attack, impact or equipment gesture waits for HTTP or PostgreSQL. New physical profiles activate only for a validated contract-2/ruleset-2 V3 session; there is no persistence-error fallback to standalone values.

## 4. Created and modified files

Paths below are relative to the repository; grouped rows name every affected implementation file.

| Area | Files |
| --- | --- |
| New shared domain | `shared/Ashenfall.Domain/PhysicalCombat.cs`, `PhysicalGameplaySnapshot.cs` |
| Existing shared integration | `shared/Ashenfall.Domain/GameSession.cs`, `EquipmentSetProtocol.cs`, `EquipmentSynchronization.cs` |
| New catalog source | `backend/Ashenfall.Api/Catalog/Services/CombatCatalogHashV3.cs`; `Catalog/Persistence/PhysicalCatalogMappings.cs` |
| Catalog context/publisher | `backend/Ashenfall.Api/Catalog/Persistence/CatalogDbContext.cs`; `backend/Ashenfall.CatalogPublisher/V2CatalogPublication.cs` |
| Backend character path | `backend/Ashenfall.Api/Characters/ActiveCatalogReader.cs`, `EffectiveCharacterCatalog.cs`, `CharacterSessionBootstrap.cs`, `GameplaySnapshotV2Reader.cs`, `CharacterInventoryView.cs`, `CharacterEndpoints.cs`, `EquipmentSetService.cs` |
| Godot character/transport | `scripts/characters/CharacterPersistencePreview.cs`, `PersistedCharacterClient.Session.cs`, `PlayerController.cs`, `DwarfPlayerPresentation.cs` |
| Godot combat/enemy | `scripts/combat/PlayerMeleeController.cs`, `MeleeDamageController.cs`, `EnemyMeleeDamageController.cs`, `HealthComponent.cs`; `scripts/enemies/EnemyController.cs` |
| Inventory | `scripts/inventory/SessionInventoryProjection.cs`; `scripts/ui/InventoryWindow.cs` (truthful physical-armor note only) |
| New tests/fixtures | `backend/Ashenfall.Tests/PhysicalCombatTests.cs`, `PhysicalCatalogTests.cs`; `tests/fixtures/PhysicalSessionFixture.cs`; `tests/godot/PhysicalCombatValidation.cs`, `PhysicalCombatValidation.tscn` |
| Existing tests | `backend/Ashenfall.Tests/Ashenfall.Tests.csproj`, `CatalogTests.cs`, `CharacterEndpointSecurityTests.cs` |
| Review-only migration | `backend/MigrationReview/PhysicalCombat09D3C2.Test.sql`, `PhysicalCombat09D3C2.Test.Rollback.sql` |
| Documentation/evidence | This report; `MILESTONE_STATUS.md`; `images/09D3C2_world.png`, `09D3C2_inventory.png`, `09D3C2_after.png` |

The EF-model regression now explicitly expects the original four core entities plus two additive physical entities, retaining the original migration/guard assertions. No old migration or V1/V2 canonical implementation was edited.

## 5. Shared domain changes

**IMPLEMENTED / VERIFIED:** immutable `AttackTiming`, `PhysicalRules`, `OffensiveProfile`, `DefensiveProfile`, weapon timing and enemy definition inputs. A `SessionPhysicalConfiguration` is optional only for the supported legacy contract; it is mandatory for contract 2. All lists are defensively copied. The atomic publication constructs profiles when local state changes, not on every hit.

Class timing supplies unarmed attacks; the effective main-hand weapon selects its explicit timing. Existing modifiers remain the only source of additive weapon damage and armor. Two-hand transitions still displace off-hand atomically, never implicitly restore it, and reject a shield alongside a two-hand weapon.

Domain code remains independent of Godot, EF Core, HTTP, ASP.NET and PostgreSQL. Existing legacy constants remain contract1/ruleset1 rather than being globally replaced.

## 6. Damage calculation and mitigation

**IMPLEMENTED / VERIFIED:** existing class/level/common-fixed/endpoint-flat/endpoint-percent composition is unchanged. Fixed compatibility damage is not added a second time to effective endpoints. Synthetic sword uses +8/+13 endpoint flats; axe +23/+43; no sword fixed +3 or HP modifiers are included in the new synthetic fixture.

Per-hit calculation uses decimal intermediate damage: inclusive integer normal roll -> configured critical outcome -> multiply by `1 + bonus/100` -> `incoming*K/(K+armor)` -> `MidpointRounding.AwayFromZero` once -> minimum 1 only for a positive hit. RNG threshold comparison preserves the existing double random-source convention, including the immediately preceding representable value below a critical threshold. Zero damage remains zero.

| Tested input | Final damage |
| --- | ---: |
| 30, armor0, K100 | 30 |
| 30, armor20, K100 | 25 |
| 40, armor100, K100 | 20 |
| 40, armor300, K100 | 10 |
| 40, critical bonus100%, armor100 | 40 |
| 1, critical bonus150%, armor100 | 1 |
| Positive sub-unit mitigated result | 1 |
| Zero incoming | 0 |
| 5, armor100, K100 | 3 (midpoint away from zero) |

Bounds: K 1..1,000,000, value precision at most four decimal places; armor 0..int.MaxValue; ordered nonnegative damage range with maximum below int.MaxValue for inclusive RNG; critical chance 0..100 and nonnegative bonus; maximum pre-mitigation critical damage <=int.MaxValue. Invalid inputs reject explicitly; no silent catalog clamp. Decimal overflow is not hidden. Critical tests cover 0/5/15/100% and +100/+150/+200/+300% bonuses, range endpoints, invalid RNG, monotonicity and maximum supported values.

Mitigation is not in `HealthComponent.ApplyDamage`. Both physical controllers call the same resolver exactly once. The actual outgoing harness hit is checked against enemy armor100; the actual incoming Guardian10 hit becomes 8 at shield armor20. Lethal requested damage is clamped by health and feedback correctly reports only the final 3 HP removed.

## 7. Weapon timing and animation integration

**IMPLEMENTED / VERIFIED synthetically:** offense captures cycle/impact/recovery; scheduler and presentation read the committed values. Recovery is derived, not a separately editable contradictory number.

| Profile | Damage | Cycle | Impact | Recovery |
| --- | --- | ---: | ---: | ---: |
| Unarmed | 27–27 | 1700 ms | 940 ms | 760 ms |
| Sword | 35–40 | 1400 ms | 774 ms | 626 ms |
| Axe | 50–70 | 2000 ms | 1106 ms | 894 ms |

The existing manual animation clock now maps captured preparation to the authored 0.94/1.70 strike anchor and captured recovery to the remaining clip. It does not introduce animation-driven damage. This supports independently authored impact timing rather than assuming a fixed fraction for every weapon. Supported cycle bounds are 170..17000 ms; preparation 94..9400 ms and recovery 76..7600 ms, matching the approved clip's phase rates 0.1..10. No new animation asset is required.

The harness checks axe impact within one physics tick of 1106 ms and the sampled visual clock near the authored strike anchor. **PARTIALLY VERIFIED:** rendered frames were inspected, but frame-by-frame artistic strike/contact alignment and human feel still require owner acceptance. The dwarf retains its existing axe presentation even when the synthetic sword is equipped; model replacement is outside scope.

## 8. Movement and dodge preservation

**VERIFIED in the actual preview scene:** native WASD action input and camera-picked mouse input produce displacement, cancel pending player damage and avoid a committed Guardian impact. Recovery movement also displaces immediately. Tests do not merely call movement methods and assume success.

Physical-mode attacks do not set `MovementLocked`; legacy scenes keep their existing behavior. A validated navigation command notifies melee cancellation. Physics order for new rules is movement actor -> melee -> presentation. Thus a pending mouse movement is acquired before that tick's impact; WASD is checked before damage emission as well. Inventory still sets `InputEnabled=false`, discards pointer orders and prevents movement/new commands without pausing the committed attack or the world.

Same-tick policy: a movement command accepted in the tick crossing the impact threshold wins and cancels that pending impact. Movement after an already completed impact cannot undo damage. This ordering was exercised at all three physics rates.

## 9. Attack cadence and cancellation policy

**IMPLEMENTED / VERIFIED:** `AttackCadence` uses monotonic accumulated simulation time, independent of animation/approach/movement state. Deadline is committed once from captured cycle. Pre-impact cancellation still consumes that cycle. Equip, recovery cancellation and repeated attack commands cannot reset it. Large frame steps cannot create extra catch-up impacts.

A 60/120-Hz synthetic test exposed float animation-state residue at an expired double cadence deadline. Corrected physical attack completion to honor that same cadence deadline, removing the extra one-tick rejection. Tests were rerun successfully. Cancellation releases animation and movement while preserving readiness; no invulnerability, speed penalty or new dodge skill was introduced.

## 10. Dynamic equipment behavior

**IMPLEMENTED / VERIFIED:** sword+shield -> axe atomically removes shield; axe -> sword leaves off-hand empty; explicit shield re-equip restores armor immediately. Current offense/defense/timing publish together. In-flight sword damage/timing survive a switch to axe; the next attack uses axe. Switching back during axe recovery does not shorten it. Current shield defense is read at enemy impact, not windup.

Maximum increases do not heal, decreases clamp current HP, and changes after death cannot revive. The harness tests these against real health/defeat components. Local desired versus confirmed state, coalescing, save-on-close, autosave, finite retry and bounded shutdown architecture remain intact.

## 11. Catalog V3 implementation

**IMPLEMENTED; DB execution UNVERIFIED:** `catalog_combat_rules` stores release-scoped ruleset/K; `item_combat_timing` stores per-definition cycle/impact. EF mappings use restrictive foreign keys. Generic modifiers continue to store endpoint damage/armor; enemy armor reuses the original field.

`CombatCatalogHashV3` canonically covers the unchanged V2 digest plus physical rules and all weapon timing rows. The nested V2 digest covers core stats (including enemy armor/unarmed timing), progression, modifiers and successor mappings. Ordering is ordinal and decimals normalize invariantly. Tests prove K/timing mutations change V3, ordering does not, and V1/V2 outputs remain unchanged. V3 rejects unsupported `attack_speed` rows rather than silently interpreting them as a competing timing rule.

The existing manifest table gains an explicit V3 discriminator in the proposed migration. This is deliberate: the baseline V2 reader's `hash_format != V2` gate rejects a V3 row rather than overlooking a separate new manifest and accepting incomplete V2 data. Current capability guards also explicitly reject V3 on the legacy snapshot path. Unknown formats fail closed. No historical manifest is backfilled or relabeled.

## 12. Historical integrity and publication

**IMPLEMENTED / PARTIALLY VERIFIED:** the existing `V2CatalogPublication.PublishAsync` remains the single publication mechanism and supports V3 candidates. Its existing identity checks, advisory/table locks, protected reads, inventory/mapping validation, savepoint/transaction rollback, retire/activate and exactly-one-active checks remain. New physical tables are also locked; V3 requires enabled physical immutability guards and recomputes the complete hash. Prospective character bootstraps are validated before activation.

Class/item historical identifiers, ownership, quantities, XP, revisions and receipts are not rewritten. Mapping compatibility rules remain intact. Synthetic backend projection tests compare character/inventory/equipment serialization before/after and find no mutation.

**DEFERRED:** real V3 publication concurrency, SQL trigger behavior and rollback transaction tests. No PostgreSQL connection was opened to exercise this new branch. It must pass rolled-back integration tests before any persistent publication in C.3.

## 13. API and session compatibility

**IMPLEMENTED / VERIFIED with synthetic factory/transport/security tests:**

- Catalog integrity V3; Session Contract2; Combat Ruleset2; Gameplay Snapshot3.
- `GET /api/v1/dev/character/session-bootstrap?contractVersion=2` advertises support for the new contract while still accepting supported legacy responses. A V3 session without that capability request returns409.
- `GET /api/v1/dev/character/gameplay-snapshot-v3` returns complete schema3 identity/revision/catalog/hash-format, effective stats, offense/timing and defense/K. It requires a V3 session; older catalogs return409.
- Legacy gameplay-snapshot refuses V3 rather than returning a misleading V2 combat contract. Legacy V1/V2 behavior is retained for supported catalogs.
- Inventory views/projected UI carry schema2 for new physical sessions. Backend legacy nested V2 snapshot is absent for V3; complete physical gameplay data is delivered through the versioned bootstrap/snapshot. Old inventory decoders reject unsupported schema rather than misapply it.
- Strict bootstrap decoding requires complete new physical inputs, rejects duplicate/missing fields and inconsistent recovery, checks versions/identity and recalculates parity. Missing physical configuration is permitted only for contract1/ruleset1.

The same read-only REPEATABLE READ context loads character, active release, mappings, owned/equipped definitions, rules and enemies. There are no independent combat-time enemy requests. Development-only identity/loopback/token gating and `X-Ashenfall-Dev-Token` are unchanged. Authenticated transport still disables automatic redirects; new methods reuse bounded, cancellable transport and redirect rejection.

## 14. Equipment receipt compatibility

**IMPLEMENTED / VERIFIED synthetically; live replay DEFERRED:** accept only supported request pairs (1,1) and (2,2). Version1 canonical request grammar/hashes are unchanged; version2 has a distinct prefix. Outcomes match request version. Synchronization creates requests from the confirmed session's actual version, not a replaced global constant.

The authenticated service looks up a stored receipt before applying current catalog/revision/ruleset checks for a new mutation. `ReplayReceipt` verifies ownership, operation ID, original request hash and original outcome without recasting it. Changing payload under the same operation rejects. New operations must match current bootstrap contract/ruleset and catalog.

Tests exercise the actual receipt replay helper for both versions, original hash preservation, conflicting payload/revision, supported transitions and a contract2 in-flight/coalesced save: a sword acknowledgement does not overwrite newer local axe stats, and the following save confirms the axe. Existing regression covers unknown-outcome retry/offline/reconciliation behavior. Real committed catalog-transition replay remains an explicitly unexecuted PostgreSQL acceptance case.

## 15. Enemy combat integration

**IMPLEMENTED / VERIFIED synthetically:** the bootstrap supplies enemy damage/armor from the same pinned catalog as player rules. The preview initializes its existing Fallen Guardian from those combat inputs. Offense is captured at windup entry and both sides use the shared resolver/current defense. Enemy random source is retained rather than allocated each impact.

Guardian scene behavior remains windup1.2s, recovery1.0s, damage delay0.1s (impact about1.3s), preserving the approved scene override rather than substituting the seed's600ms windup. Its existing animation phase controller, range, targeting, navigation and impact validation remain. Moving the override into authored encounter timing is future balancing work, not silently performed here.

## 16. Standalone compatibility

**VERIFIED:** standalone instantiation still initializes100/100 HP, fixed25 damage and no physical session requirement. Its legacy controller/animation behavior is preserved. Four-hit zero-damage counterplay, combat feel, movement/navigation, camera, targeting, health/HUD/death and Guardian checks passed in the existing regression tools. No backend is required to start standalone.

## 17. Migration and rollback preparation

**IMPLEMENTED SOURCE; NOT EXECUTED:** the forward/rollback files are reviewed-operation SQL source, not startup EF migrations. They pin the isolated test database, loopback port5432, admin identity and expected cluster system identifier; use bounded waits and the existing publication lock; preserve all historical rows/hashes/references/receipts. Future execution must freshly verify those identities and prerequisites, not assume this audit's cluster information is current.

The forward file extends the manifest format CHECK and creates two guarded additive tables. K uses unconstrained PostgreSQL numeric plus an explicit four-place CHECK, avoiding numeric(p,s) silently rounding excess input precision. App gets SELECT only; draft publisher gets narrowly scoped DML protected by immutability guards. No global role/cluster changes or schema CREATE privileges are granted.

Rollback requires quiescent clients and refuses if any V3 manifest or new content row exists. It never deletes content to make rollback pass. If active/historical V3 content exists, retain additive schema and restore through a new compatible release; do not reactivate retired content or run a V2-only binary that might ignore new rules. Preserve unresolved receipts. Backup, migration execution, SQL rollback and publication require separate owner authorization.

## 18. Automated validation results

| Validation | Actual result |
| --- | --- |
| Backend/test project build | Success, 0 warnings/errors |
| Godot C# project build | Success, 0 warnings/errors |
| Balance CLI build (no invocation against DB) | Success, 0 warnings/errors |
| Full safe backend suite | **286 passed, 0 failed, 18 skipped**, 304 total |
| New focused domain/catalog coverage | 40 cases in the full suite; calculations, timing, profile publication, contracts, mapping/hash/projection and receipt compatibility |
| Additional new endpoint security cases | Included in full-suite count |
| PostgreSQL/live opt-ins | Disabled in child processes; all 18 DB-dependent cases skipped |

Skipped groups: four original publisher tests, five concurrency/snapshot tests, four V2 publication tests, two D.2B acceptance tests, two balance-management tests and one dynamic-equipment live test. No skip was converted into a claimed pass.

An initial run correctly failed the old four-entity EF assertion after adding two mappings; the test now explicitly asserts six mapped entities plus both new table names while preserving original migration checks. Concurrent builds once contended for the shared domain DLL; sequential builds succeeded. Neither transient failure is a current build failure.

## 19. Synthetic gameplay and regression evidence

| Executed tool | Result |
| --- | --- |
| `PhysicalCombatValidation.tscn`, headless, physics30 | 35 checks passed, exit0 |
| Same, physics60 | 35 checks passed, exit0 |
| Same, physics120 | 35 checks passed, exit0 |
| Same, rendered Vulkan Forward+, physics60 | 38 checks including3 captures, exit0 |
| Existing `InventoryUiValidation.tscn`, headless | Passed: visible world, modal controls,45/85 items, native interactions, local changes, offline/retry and no-free-healing |
| `validate_counterattack.gd` | 6 PASS lines; final0 failures, exit0 |
| `validate_combat_feel.gd` | 17 PASS lines; final0 failures, exit0 |
| `validate_player_melee.gd` | 25 PASS lines; final0 failures, exit0 |
| `validate_bidirectional_combat.gd` | 30 PASS lines; final0 failures, exit0 |
| `validate_health_damage_death.gd` | 50 PASS lines; final0 failures, exit0 |
| `validate_dwarf_playable.gd` | 61 PASS lines; final0 failures, exit0 |
| `validate_catalog_gameplay.gd`, explicit API-unavailable expectation | 3 PASS checks,0 failures, exit0 |

The catalog script was first run with no API while still expecting its historical `prototype-1` success fixture; it failed startup as expected for that mismatch. It was rerun in its supported API-unavailable mode and passed. Positive historical-catalog gameplay was not live-tested, and no unverified API was contacted to manufacture a pass.

The new harness serves synthetic contract2 JSON from its own random loopback port, authenticates an in-memory token, performs real preview startup/restart/local equip/save and then stops that server to test offline continuation. It makes no PostgreSQL calls. Four synthetic HTTP requests were observed per run; attacks/impacts/gestures do not produce requests. Cadence boundary failures at60/120Hz were fixed and rerun; an early exit-time Jolt allocation warning was eliminated by freeing test scenes and allowing cleanup frames.

Rendered evidence (synthetic data only):

- [Playable world and105/105 HUD](images/09D3C2_world.png).
- [Inventory overlay, axe50–70 and current armor0](images/09D3C2_inventory.png).
- [Post-combat world,97/105 HP and lethal-loss feedback](images/09D3C2_after.png).

These images were actually rendered and inspected. They do not certify every animation contact frame or a sustained graphical FPS target. Physics rates above are simulation configurations, not claims of30/60/120 rendered FPS.

## 20. Performance measurements

An isolated focused unit run, Debug/net8, warmed1000 calls then resolved100,000 synthetic impacts in **49.583ms**, approximately0.496 microseconds/call. Allocation delta was608 bytes including stopwatch/harness overhead. This is a small synthetic measurement, not a production benchmark, zero-allocation certification or graphical frame budget guarantee. The final critical threshold comparison avoids an unnecessary decimal conversion of the RNG unit; damage intermediates remain decimal.

The existing inventory harness reported local update0.690ms and next process frame9.722ms in its particular run; these are individual observations, not percentile acceptance. Preserve B.3's85-item contention p95 limitation (historically2.6580ms versus proposed2ms; isolated repeat0.8829ms). No full graphical performance certification is claimed.

## 21. BAL-001 through BAL-005 status

| Issue | C.2 status |
| --- | --- |
| BAL-001 axe damage | IMPLEMENTED / VERIFIED in synthetic additive50–70 fixture; live configuration DEFERRED |
| BAL-002 sword HP modifiers | Synthetic balanced sword excludes provisional HP/fixed+3; actual catalog unchanged, removal DEFERRED to new release |
| BAL-003 shield armor | IMPLEMENTED / VERIFIED local armor20 and actual incoming mitigation; live modifier publication DEFERRED |
| BAL-004 physical armor | IMPLEMENTED / VERIFIED both directions, current defense and one-final-round calculation |
| BAL-005 weapon speed | IMPLEMENTED / VERIFIED captured1400/2000 cycles, impact scheduling, readiness and animation clock; live timing rows DEFERRED |

Theoretical unmitigated DPS is verified as16.67647/28.125/31.50 with5% chance/+100% critical bonus. Axe advantage is12%. These are full uninterrupted cycles, not empirical encounter DPS.

## 22. Remaining Balance CLI/publication work

**DEFERRED to C.3:** extend BalanceCatalog loading, cloning/remapping, canonical format dispatch, plan schema, parameter discovery/edit bounds, diff/configuration signatures, no-op detection, expected profiles, history and forward restoration for timing/K/V3. Current CLI remains compatible with V2 and fails closed on unsupported V3; do not use it to operate a V3 release until extended.

Register explicit timing milliseconds and K units/bounds; preserve generic endpoint/armor modifier amounts. Initial absent modifier/rules/timing rows need reviewed draft preparation, not numerical edits to nonexistent parameters. Keep one publication mechanism and the same locks/guards. V3 migration/publication/rollback and real receipt concurrency tests must execute only under separately approved isolated database scope before persistent activation.

## 23. Limitations and unresolved risks

- No PostgreSQL migration/publication/trigger/privilege/transaction test was executed. SQL is review source, not live-proven schema.
- Actual restored catalog and manual character were neither accessed nor changed. No claim that live values now match the synthetic balance targets.
- New contracts were tested through synthetic projection, transport and real Godot/TCP fixture; a real ASP.NET+PostgreSQL V3 response remains deferred.
- Human dodge/cadence feel, same-tick input ordering feel, shield-switch tactics and precise frame-level visual contact require owner evaluation. No invulnerability was added.
- Existing two-hand axe art is reused for every weapon profile; art replacement is not included.
- Existing single-writer/trusted-prototype limitations, no durable local pending journal, finite recovery retries, bounded-not-guaranteed shutdown save and receipt-retention debt remain. This is not multiplayer-authoritative combat.
- Catalog publication during an active old session still requires explicit reconciliation for new mutations. Historical receipt replay is supported in code but must receive real committed-transition acceptance later.

## 24. Manual validation and owner decisions

For database-free reproduction, build `Ashenfall.csproj`, clear inherited `ASHENFALL_*` variables **in a new test process/session only**, then run:

```powershell
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe' --path 'C:\Propio\Proyectos\Ashenfall' --rendering-driver vulkan res://tests/godot/PhysicalCombatValidation.tscn -- --physics=60
```

This scene owns a synthetic server and exits automatically; it is not a manual-character grant or a live API startup procedure. It saves captures under Godot `user://`. For headless checks add `--headless` and select physics30/60/120. The actual normal preview scene remains `res://scenes/world/CharacterPersistencePreview.tscn`; do not expect new mechanics from its existing V2 database until C.3 prepares/publishes valid V3 content.

After C.3 is separately authorized and accepted: launch a newly configured preview editor; verify105 HP/unarmed27; equip sword35–40/cycle1400 and shield armor20; attack and dodge before/after impact; swap to axe during both phases; confirm old attack commitment and next-attack50–70/cycle2000; equip/remove shield just before an incoming impact; check no heal on stat changes, death cannot revive, inventory input isolation, API loss and restart/recovery. Compare release/hash/ruleset through authenticated endpoints. Do not mutate the owner's manual fixture without the appropriate later authorization.

No previously approved formula/design decision needs reopening. Owner review is still needed for cadence feel and approval to begin C.3; no further live work is implicitly authorized.

## 25. Recommendation and stop point

**09D.3C.2: GO for review, mechanics implemented and synthetically verified.** **09D.3C.3: GO for explicitly authorized tooling/schema review and controlled integration work; NO-GO for unreviewed immediate publication.** The overall combat-balance milestone is not closed and live acceptance remains outstanding.

No database access, migration execution, catalog mutation, persisted-character change, dependency installation or Git mutation occurred. Only authorized source/tests/review SQL/documentation/evidence were changed. Stop here and await owner authorization before C.3/C.4.
