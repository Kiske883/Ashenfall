# 09D.3C.1 — Combat balance architecture audit

Audit date: 2026-11-29. Scope: static repository inspection and design only.

## 1. Executive summary

**Conditional GO for the proposed 09D.3C.2 scope, subject to owner authorization of the implementation decisions in section 20. No implementation is authorized by this report.** The approved mechanics fit the existing local shared-domain/session architecture. They cannot be delivered solely by adjusting existing balance numbers.

**VERIFIED:** variable damage, criticals, historical definition resolution, local equipment recalculation, asynchronous persistence, and attack-start damage capture already exist. Armor is calculated but not applied to either physical damage path. Weapon timing is not part of session inputs. Existing generic modifiers can express additive weapon damage and shield armor; explicit weapon timing and a release-scoped mitigation constant need additional storage and integrity coverage. The current hit calculator rounds critical damage before any prospective mitigation; the approved one-final-round rule requires a versioned mechanics change.

**PROPOSED:** reuse endpoint damage modifiers and armor modifiers; add explicit per-weapon timing and release combat rules; introduce integrity V3, session contract 2/ruleset 2 and a new snapshot contract. Keep V1/V2 canonical bytes unchanged. Route both player and enemy physical impacts through one pure domain resolver. Capture offense/timing once; read defense at impact. Keep the standalone scene on its explicit legacy ruleset and 100 HP/25 fixed damage.

**UNVERIFIED:** current PostgreSQL contents, actual equipment/modifiers, active release/hashes, live HTTP responses, rendered timing and performance. No database, build, test runner or gameplay process was used. Historical acceptance is evidence about the previous milestone, not a new test result.

## 2. Verified repository baseline and method

**VERIFIED:** repository `C:\Propio\Proyectos\Ashenfall`; branch `feature/milestone-09d3c-combat-balance`; HEAD `f71ed52`. Read-only `git status --short` was empty before the report was created. Existing work was clean at that checkpoint. Only this report is added.

Read `agents/PROJECT_RULES.md`, the initial environment description, `MILESTONE_STATUS.md`, B.1 architecture audit, B.2 shared-domain report, B.3 dynamic-equipment report and B.3 final closure, then traced the actual source, SQL definitions and validation tooling. Important references below are repository-relative `path:line` locations at this baseline. SQL inspection means reading files, never executing them. No private environment contents or credentials were needed.

Classification used throughout:

| Label | Meaning |
| --- | --- |
| VERIFIED | Established by current source/definitions or explicitly identified repository evidence |
| INFERRED | Consequence of inspected code, not independently observed at runtime |
| PROPOSED | Future design or validation recommendation requiring implementation authorization |
| UNVERIFIED | Cannot establish the current runtime/data fact through static inspection |
| BLOCKED | Evidence acquisition prohibited in this audit; not an encountered application failure |

**VERIFIED, historical:** B.3 is CLOSED — GO WITH DOCUMENTED LIMITATIONS. Its final report records 244 passed/0 failed/18 skipped and owner manual acceptance. These counts were not rerun here (`MILESTONE_09D_3B_3_FINAL_CLOSURE_REPORT.md:92,110,118`).

## 3. Current architecture and data flow

**VERIFIED:** the persistence preview requests a bounded, authenticated, redirect-disabled bootstrap over explicitly configured loopback HTTP. The backend resolves the account, character and active catalog within one read-only REPEATABLE READ transaction. Active release data, V2 manifest, progression, modifiers and explicit historical mappings produce effective stats. The bootstrap is validated/frozen into `GameSession`; inventory uses a projection of that same local state.

Local equip intent → `GameSession.ApplyLocal` → shared stat calculation → immutable local publication → preview updates runtime maximum HP and damage → asynchronous equipment-set persistence. Persistence confirms a baseline/revision; it does not supply each attack's damage. A committed player attack captures its damage profile. Impact validation and random damage happen locally, then health and feedback update.

Key evidence:

- `backend/Ashenfall.Api/Characters/ActiveCatalogReader.cs:12`: loads through the caller's transaction, verifies core and extension hashes and resolves active definitions.
- `backend/Ashenfall.Api/Characters/CharacterSessionBootstrap.cs:47`: REPEATABLE READ plus `SET TRANSACTION READ ONLY` before reads.
- `shared/Ashenfall.Domain/GameSession.cs:17,30,49,111,148`: contracts, version gates, immutable copies, calculation and local publication.
- `scripts/inventory/InventorySession.cs:79,93,111`: local equipment permission/application and separate synchronization.
- `scripts/characters/CharacterPersistencePreview.cs:76,115`: applies local profile updates; configures fresh health before adding the world.
- `shared/Ashenfall.Domain/EquipmentSynchronization.cs:40`: one asynchronous worker, coalesced desired state, immutable in-flight operation and bounded retries.

The separate catalog adventure configures class movement/range/cycle/impact and enemy values before world initialization (`scripts/catalog/CatalogAdventureBootstrap.cs:107`). It is not the persistence session's equipment timing path. A field supported there does not establish support in the persistence preview.

## 4. Evidence-based findings

| ID | Classification | Finding and consequence |
| --- | --- | --- |
| F1 | VERIFIED | `EffectiveCharacterStats.Armor` exists, and both backend/session calculate it. Neither gameplay damage controller supplies defender armor to a mitigation calculation. UI visibility is not gameplay protection. |
| F2 | VERIFIED | `CombatDamageProfile.EffectiveArmor` and `AttackCycleMultiplier` are validated/returned, but not used in damage/timing math (`shared/Ashenfall.Domain/CombatDamageCalculator.cs:19,46,55`). Their names are not implementation evidence. |
| F3 | VERIFIED | `attack_speed` is allowed in SQL and publisher modifier validation, but absent from `GameSession.SupportedStats` and current calculations. It has no established functional timing/unit convention. |
| F4 | VERIFIED | The session class omits catalog class cycle/impact. Session item definitions contain no combat timing. The preview updates HP and damage only (`GameSession.cs:7,12`; `CharacterPersistencePreview.cs:83`). |
| F5 | VERIFIED | Logical duration/impact are captured on attack start, but presentation calculates playback from the live `AttackDuration` setting (`PlayerMeleeController.cs:132`; `DwarfPlayerPresentation.cs:101`). Future dynamic timing must give both the same committed input. |
| F6 | VERIFIED / INFERRED | `InterruptAttack` clears recovery/returns to Idle immediately; another order can start when otherwise valid. Therefore full-cycle theoretical DPS does not prove actual cadence under movement cancellation (`PlayerMeleeController.cs:71,234`). This is existing behavior, not proof that equipment currently restarts attacks. |
| F7 | VERIFIED | Current critical multiplication rounds immediately. Adding mitigation after that integer result would violate the approved order for fractional critical results (`CombatDamageCalculator.cs:55`). |
| F8 | VERIFIED | Core V1 covers class/enemy armor and class timing; V2 includes V1 digest, combat/progression/modifiers and historical mappings. Neither can attest nonexistent weapon timing/K tables. |
| F9 | VERIFIED | Equipment request validation/fingerprinting currently precedes receipt lookup and requires the current ruleset constant. Simply incrementing that constant would break old receipt retries (`EquipmentSetProtocol.cs:15,24`; `EquipmentSetService.cs:24,31`). |
| F10 | UNVERIFIED | Whether the active restored catalog still has the provisional sword modifiers, zero axe contribution or zero shield armor. Seed provenance explains the recorded issues but cannot establish present database state. |

## 5. BAL-001 through BAL-005 root causes

| Issue | Established root and category | Required correction |
| --- | --- | --- |
| BAL-001: axe lacks meaningful extra damage | VERIFIED source fixture gives `training_battle_axe` two-hand identity but no damage modifier. Hand count only constrains equipment; it does not multiply damage. INFERRED source configuration explains equal base damage; current live values UNVERIFIED. | Configure explicit `min_damage`/`max_damage` flat contributions in a new release; preserve existing composition. Two-hand status alone must not invent a damage bonus. |
| BAL-002: sword has provisional HP | VERIFIED `SnapshotFixtureManifest.cs:34` authors sword `max_health` flat +5, percent +10 and fixed damage +3; V2 activation copies modifiers (`V2TestCatalogActivation.cs:64`). This is fixture configuration, not a health formula defect. | New release removes the basic sword HP contribution and replaces its damage setup unambiguously. Do not edit historical rows or heal the character. |
| BAL-003: shield provides no protection | VERIFIED fixture `test_shield` has category armor/off-hand but no modifier (`SnapshotFixtureManifest.cs:27,34`); category does not confer armor. Missing gameplay consumption compounds missing configuration. | Author shield armor flat +20 and consume current effective armor at incoming impact. |
| BAL-004: armor does not mitigate | VERIFIED missing shared physical mitigation and missing runtime defense consumption in both controllers. Existing calculated armor and unused profile field are insufficient. | Introduce one final-round physical resolver with versioned K and current defender profile; integrate both directions exactly once. |
| BAL-005: weapon does not determine speed | VERIFIED missing per-item timing storage, missing bootstrap/effective timing and missing preview/controller update. Generic `attack_speed` is not consumed. Class timing exists in a separate catalog path. | Add explicit weapon cycle/impact inputs and immutable committed timing shared with animation; retain class timing as unarmed fallback. |

Seed evidence: `backend/Ashenfall.Tests/SnapshotFixtureManifest.cs:11–40`, `backend/Ashenfall.Api/Catalog/Services/InitialCatalogSeed.cs:24,35`, `backend/Ashenfall.TestCatalogSeeder/V2TestCatalogActivation.cs:64`. These files were read, not run. No assertion is made about live equipment or active release content.

## 6. Current catalog capability matrix

**VERIFIED** storage and consumers unless explicitly marked proposed. Core entities are in `backend/Ashenfall.Api/Catalog/Domain/CatalogEntities.cs`. Modifier constraints are in `CharacterPersistence09B.sql:71–76`, expanded by `CombatStats09C3.Test.sql`; published extension guards are at `CharacterPersistence09B.sql:80–108`.

| Property | Existing storage/type/unit and validation | Current consumers / integrity | Schema need |
| --- | --- | --- | --- |
| Class min/max | `character_classes.min_damage/max_damage`, integer damage; all V2 fields complete or all-null legacy; min>=0, max>=min, max<int.MaxValue | Effective catalog, snapshot and session; V2 | None for existing damage composition |
| Weapon min/max addition | `item_stat_modifiers` codes `min_damage`, `max_damage`, flat/percent; numeric(12,4), amount -100000..100000; unique item/stat/kind | Both shared/backend effective calculations; V2 covers all modifiers | None if represented as generic flat endpoint additions |
| Level damage/crit | `class_level_rules`: XP bigint; integer health/fixed/endpoint bonuses; numeric critical bonuses; validated contiguous levels 1..1000 and increasing XP | Shared rules/backend/session; V2 | None for approved initial targets |
| Class cycle/impact | `character_classes.attack_cycle_ms/impact_ms`, integer ms; validator cycle>=100, impact 0..cycle | Catalog adventure only; V1 and transitively V2 | None in storage; missing session projection |
| Weapon cycle/impact | No explicit item fields; `attack_speed` modifier is generic numeric without implemented speed semantics | Not calculated/consumed. Modifier bytes covered by V2, but this does not define mechanics | Yes: explicit immutable weapon timing extension |
| Shield/armor-piece armor | `armor` flat/percent modifier, same numeric bounds | `CalculateStats` -> effective armor/UI/session; no mitigation; V2 | No new armor modifier column/table |
| Class armor | Nullable integer `base_armor`, validated nonnegative, null uses existing zero convention | Effective stats; V1 and transitively V2 | None |
| Enemy armor | Nullable integer `enemy_definitions.base_armor`, validated nonnegative | Core catalog/hash; absent from gameplay resolver/session defense | None for armor storage; projection/integration needed |
| Global physical K | No authored storage or current consumer | No hash coverage | Yes: release-scoped combat-rules extension |
| Crit chance/bonus | Class/level V2 fields plus flat `critical_chance`/`critical_multiplier` modifiers; percentage points, bonus not final multiplier | Existing damage rolls; V2 | None; retain conventions |
| Weapon families | Code, category, hand count and visual key only; no semantic family model | Equipment compatibility/presentation, not a speed family system | Not required for current scope. Per-definition timing can later support explicit family references without code/name heuristics |

`CatalogValidator.cs:14,25–54` requires original core schema major 1, valid visuals/categories, legal handedness/slots and nonnegative attributes. A schema-major bump would affect that validator and the Godot core catalog loader; it is not a free version switch.

### Generic modifiers versus explicit weapon properties

**PROPOSED recommendation: hybrid, one source for each meaning.** Keep weapon damage additions in existing generic endpoint flat modifiers and armor in existing armor modifiers. Add `item_combat_timing` keyed by item-definition ID, containing integer `attack_cycle_ms` and `impact_ms`, and one release combat-rules row containing physical K and mechanics version. Require complete valid timing for supported main-hand weapons in new-format releases. Class cycle/impact supply unarmed timing. All new rows remain immutable after publication and participate in successor remapping/hash generation.

An explicit weapon min/max table would give strong weapon-specific typing but duplicate existing functional damage modifiers unless a migration/precedence rule were added. It is unnecessary for these targets. Conversely, reinterpreting `attack_speed.amount` as milliseconds, hiding K in an item, or inferring speed/damage from names/visuals would be ambiguous shortcuts. Keep unused attack-speed rows unsupported, visibly reported, until separately specified; do not make them silently compete with absolute timing.

Future weapon families should reference validated catalog data, not hardcoded sword/axe branches. Do not add dual-wield damage/alternating attacks: the schema permits one-hand off-hand weapons, but that does not establish such mechanics. Main-hand chooses attack timing; existing supported off-hand modifier aggregation remains explicit. New content must not imply extra attacks merely from an off-hand weapon.

## 7. Current calculations and physical damage paths

### Effective character calculation

**VERIFIED:** `shared/Ashenfall.Domain/CharacterRules.cs:11–37,114–143` and `GameSession.cs:111`:

1. Derive level from saved total XP and contiguous effective progression. Validate allocated attributes against earned points.
2. For HP/fixed damage/attributes/armor: `(authored + sum(flat)) * (1 + sum(percent)/100) + temporary`, round away from zero, then existing range policy. HP authored base includes current-level health bonus; fixed damage includes current-level damage bonus. Armor has no level bonus field. Attributes include allocations but do not implicitly add HP/damage.
3. V2 endpoint damage uses class endpoint + corresponding level endpoint bonus + common level damage bonus, then common `fixed_damage.flat` plus endpoint flat; multiply by `1 + (fixed_damage.percent + endpoint.percent)/100`; round away from zero. Both endpoints are validated and ordered.
4. Crit chance = class + level + flat percentage-point modifiers, rejecting negatives and capping at 100. Crit damage bonus = class + level + flat bonus percentage-point modifiers, nonnegative. `critical_multiplier` is the historical code for bonus percent: +100 means multiplier 2, not 100 or 1.
5. Fixed damage remains a compatibility statistic; do not add its already-calculated value again to min/max. Existing temporary stats are not a new combat-effect implementation.

### Outgoing player hit

**VERIFIED:** `PlayerMeleeController.cs:129–165`; `MeleeDamageController.cs:55–87`:

Attack starts -> capture sequence, fixed damage or immutable authoritative profile -> physics timer emits one impact -> validate current sequence, committed target, range/line of sight and live health -> consume even a missed impact -> inclusive integer normal roll -> critical roll -> critical multiplication and immediate rounding -> `target.Health.ApplyDamage` -> emit actual HP removed with the critical flag.

### Incoming enemy hit

**VERIFIED:** `scripts/enemies/EnemyController.cs:91–146`; `EnemyMeleeDamageController.cs:51–107`:

Windup commits target -> transition to recovery before emitting `AttackExecuted` -> store target/sequence and delay -> validate live target, matching cycle, range/line of sight -> fixed `Damage` (or existing development-only variable branch) -> `TargetHealth.ApplyDamage` -> actual HP removed and critical flag. Enemy damage settings are read at impact; there is no corresponding immutable offensive profile captured at windup start.

Repository search of gameplay `scripts` finds exactly two `ApplyDamage` call sites, these controllers, plus the method definition. Tests may call health directly to set scenarios; those are not extra runtime combat paths.

### Health and feedback

**VERIFIED:** `HealthComponent.cs:15–47`: initialization fills to max once; later maximum increases do not heal, decreases clamp, and dead health remains zero. `ApplyDamage` rejects nonpositive/dead hits, clamps lethal damage to zero and emits death once. It has no armor semantics.

`scripts/world/AdventureCombatFeedback.cs:18,122,198` uses the explicit critical flag for yellow; numbers are actual HP loss, including lethal clamping, not inferred from damage magnitude. Preserve colors, animation and this distinction. New mitigation must not run again in health, HUD or feedback.

## 8. Proposed shared domain design and composition

**PROPOSED:** extend the pure BCL-only domain with immutable effective offense, timing, defense and release-rules values. Names below are design names, not implemented APIs:

- `EffectiveOffensiveProfile`: min/max integers, decimal chance/bonus percentages and effective attack timing.
- `AttackTiming`: cycle/impact integer milliseconds, derived recovery `cycle-impact`; authored origin/definition identity for diagnostics.
- `DefensiveProfile`: current effective physical armor, nonnegative integer.
- `PhysicalCombatRules`: positive decimal K, mechanics version and pinned catalog identity.
- `CommittedAttack`: sequence/target plus captured offense/timing/release rules. Do not store mutable session objects as its data source.
- `ResolvePhysicalHit`: validated positive input and controlled RNG -> normal roll -> critical -> current defense -> one final rounding -> result. Return critical identity, rolled normal, final requested damage and useful diagnostic values without adding UI features.

`GameSession.Calculate` remains the shared equipment/progression authority; backend effective calculation must reuse the same composition primitive rather than maintaining a second formula. Godot supplies target/sequence/range validity and health ownership; it does not reinterpret item modifiers. No Godot/EF/ASP.NET/HTTP dependency enters the domain.

**Approved semantics, proposed representation:** weapon additions join flat endpoint terms *before* existing percentage modifiers. For each endpoint:

`roundAway((classEndpoint + levelEndpointBonus + levelDamageBonus + fixedFlat + endpointFlat) * (1 + (fixedPercent + endpointPercent)/100))`.

These are effective integer range construction semantics already in use. The approved single final rounding concerns per-hit critical/mitigation resolution, not removal of existing effective-stat rounding. A different interpretation would change approved modifier semantics and needs a separate decision.

**PROPOSED initial catalog configuration**, conditional on future verified source values class 25/25, level damage +2, no other damage contributions:

| Input | Unarmed | Sword | Axe |
| --- | --- | --- | --- |
| Endpoint flat contributions | 0 / 0 | +8 / +13 | +23 / +43 |
| Effective range | 27 / 27 | 35 / 40 | 50 / 70 |
| Common fixed-damage flat on that weapon | 0 | 0 | 0 |
| Weapon max-health contribution | None | Remove provisional flat +5 and percent +10 | None |

Do not retain sword fixed +3 *and* apply +8/+13, which would yield 38/43. Alternatively +3 and endpoint +5/+10 calculates correctly, but is less clear; select one configuration, not both. Flat removal means removing/zeroing that row only in a new draft. Current active values must first be read under future authorization; do not assume the fixture is the active state. Shield adds armor flat 20; other armor stays authored, with no invented pieces/bonuses. Level-2 HP remains 105 without provisional sword HP modifiers.

## 9. Weapon timing, commitment and animation

**VERIFIED:** defaults are cycle 1700 ms and impact 940 ms (`PlayerMeleeController.cs:17–19`); the approved axe animation is 1.7 s (`resources/animations/DwarfApprovedAxeAttack.tres:5`). Presentation sets clip-length/cycle playback speed, clamped 0.1..10 (`DwarfPlayerPresentation.cs:101,136–141`). Physics timers, not animation hit events, authorize damage.

**PROPOSED:** preserve the authored relative strike position initially, round authored impact to the nearest millisecond once when configuring a draft:

| Profile | Cycle | Impact | Recovery | 1.7-s clip playback rate |
| --- | ---: | ---: | ---: | ---: |
| Unarmed | 1700 ms | 940 ms | 760 ms | 1.0 |
| Sword | 1400 ms | 774 ms | 626 ms | 1.2142857 |
| Axe | 2000 ms | 1106 ms | 894 ms | 0.85 |

Store cycle and impact, derive recovery; do not maintain independently editable contradictory fraction/recovery fields. The impact fraction is initially 940/1700, approximately 0.552941. Rounded sword/axe fractions differ by less than a millisecond from exact scaling; verify actual strike frames visually. These playback rates fit the existing clamp. Catalog validation must reject unsupported timing rather than let the clamp desynchronize logic from visuals. For this clip/rate range, unconstrained existing class cycles of 100 ms or extremely long cycles are not all animation-compatible. New-profile bounds should be derived from clip capabilities and phase constraints; preserve legacy formats unchanged.

At attack start capture complete offense plus cycle/impact/recovery; expose that committed timing to animation and the logical scheduler. Equip modifies only next-attack defaults and current defense, never the active timer, sequence, animation speed or remaining recovery. Committed attacks continue while inventory suppresses player commands. Keep approach, click-to-move, WASD interruption, camera and targeting handlers intact.

**Existing cadence question requiring explicit policy approval:** movement interruption currently releases the remainder of the attack, including recovery; `docs/validate_combat_feel.gd:91–96` explicitly expects retreat to interrupt recovery. The full-cycle DPS targets assume recovery contributes to cadence. Recommend separating movement/animation interruption from attack readiness: allow retreat immediately, but retain a captured next-attack-eligible deadline that equip cannot reset. Recommended ruleset-2 policy consumes the captured cycle even on pre-impact dodge cancellation; no damage occurs after cancellation. This is a proposed intentional cadence change, not an already approved detail. An alternative pre-impact refund must be explicitly specified and tested for exploits. Do not silently remove dodge movement to enforce cooldown.

**VERIFIED Guardian timing distinction:** playable demo overrides windup to 1.2 s, damage delay is 0.1 s, recovery defaults to 1.0 s (`AshenfallDwarfPlayableDemo.tscn:14,44`; `EnemyController.cs:13–14`). Impact is about 1.3 s from windup entry, not a 1.3-s delay. Recovery starts at execution and includes the 0.1-s damage delay; nominal windup+recovery is 2.2 s before state/tick overhead. Core seed windup is instead 600 ms (`InitialCatalogSeed.cs:35`). Preserve the existing encounter override rather than accidentally substituting seed timing. Enemy armor integration must not retime Guardian behavior.

**VERIFIED enemy visual clock:** `scripts/enemies/EnemyAnimationController.cs:86–107` advances the approved attack clip from the actor's normalized phase progress: windup maps to the clip's first 0.6 s, recovery to its following 1.0 s. It starts once per `AttackCycleId`; these clip segments are presentation reference times, not permission to override the logical encounter durations. Preserve this phase-driven animation and delayed validated impact while adding defense; do not introduce animation events as a second damage authority.

## 10. Physical armor integration and numeric policy

**PROPOSED:** call the new domain physical resolver once at each validated player/enemy impact. Read the defender's current immutable local defense at that moment. Player defense updates immediately on local equip publication; NPC defense is initialized from its pinned encounter catalog. Capture NPC offense at windup entry (not only delayed execution), without adding enemy crit systems. Existing NPC fixed damage can be represented as min=max with ordinary no-crit behavior for the new physical path.

Use the same pinned release rules for both sides of an encounter. Do not read global current catalog K after the encounter starts. Changing shield before impact affects armor; changing attacker weapon after commitment does not change the attack. Main-thread ordering defines which side of the impact a same-tick equip falls on; specify and test it, with no retroactive damage repair.

Approved order: validate impact -> inclusive normal roll -> crit roll -> multiply by `1 + bonus/100` -> multiply by `K/(K+armor)` -> nearest integer -> minimum 1 only for a valid **positive** hit -> health -> actual-loss feedback.

Recommended explicit numeric policy for owner approval:

- Preserve midpoint rounding **AwayFromZero**. Compute critical scaling and mitigation in decimal without converting to an intermediate integer or float. Do not pass the existing rounded `FinalDamage` into mitigation.
- Keep current integer effective ranges, strict ordered endpoints and max below `int.MaxValue` for inclusive RNG. Keep current transport/effective bounds and maximum critical result checks until separately reviewed; do not relax overflow checks just because armor might reduce damage.
- Armor is a validated integer 0..int.MaxValue. Reject negative effective armor at profile/session validation; do not treat it as vulnerability or silently clamp malformed network data. Strict stat mode already rejects negative computed values.
- K is release-authored decimal, strictly positive and finite. Proposed supported range 1..1,000,000, at most four decimal places; initial 100. These bounds are implementation proposals, not current schema requirements or a change to the approved formula. Decimal storage/validation must agree end-to-end.
- With bounded pre-mitigation critical damage <=int.MaxValue and K<=1,000,000, the multiplication is within decimal capacity. Checked conversions and explicit division/input checks remain necessary. Decimal does not represent NaN/infinity; reject non-finite floating inputs at boundaries before conversion.
- Zero incoming damage remains zero; do not manufacture a 1-damage hit from a zero roll. Positive fractional mitigated values round once and then clamp to at least 1. A dead/invalid/out-of-range/missed target receives no hit, not minimum damage.
- Reject malformed profiles visibly before persistence encounter startup, with no fallback to demo stats. An impossible runtime profile should fail the hit safely with diagnostic handling, not corrupt HP or crash the scene.

Do not put mitigation inside `HealthComponent.ApplyDamage`: that API is a low-level bounded health mutation, also used by tests. Controller-level resolution keeps target defense explicit, avoids double mitigation and preserves future nonphysical damage extensibility without implementing elemental systems now.

## 11. Catalog integrity, publication and compatibility

**VERIFIED:** `CatalogHash.cs:14–56` covers original class/enemy stats including armor and timing, and item metadata. V1 omits extension rows. `CombatCatalogHashV2.cs:18,54` covers format, release identity, the V1 digest, full class combat data, progression, every modifier and explicit class/item mappings, canonically ordered with invariant serialization. Adding flat damage/armor modifier values needs a new release/hash but not a changed hash algorithm. Adding weapon timing/K tables needs **new integrity coverage**.

**PROPOSED V3:** preserve V1 and V2 byte-for-byte, introduce a distinct `ASHENFALL-CATALOG-CONTENT-V3` manifest. Cover the exact existing V2 content plus complete weapon timing rows, class unarmed timing (already transitively covered), release physical rules including K/mechanics version and all referenced definitions/mappings. Canonicalize units, nullability, ordering, decimals and identifiers explicitly. Golden hash tests must detect any new-field/mapping mutation. Do not relabel extra fields as V2 or trust a V2 digest to attest K.

Original core schema major 1 may remain 1 if its original payload stays unchanged; integrity format, additive schema revision, gameplay response schema and ruleset are separate version axes. Do not bump core `SchemaMajor` without adapting core validators/clients. New extension manifest/schema should carry explicit mechanics/content versions. `CatalogTransition09C3.Test.sql:15` currently CHECKs V2 format only; either add a separate V3 manifest structure or make an explicitly reviewed additive format-aware migration. Prefer a separate V3 manifest/reader branch that cannot cause V2 readers to ignore the new rules and fall back silently. Publication must ensure the required manifest exists, is unique and is verified.

**VERIFIED preservation model:** `V2CatalogPublication.cs:17,44–82` uses READ COMMITTED, the publication advisory lock, then SHARE ROW EXCLUSIVE locks on catalog and character/inventory/equipment tables. Reads occur after locks, so validation and activation use one protected state. It validates hashes, all persisted class/item references, allocation, inventory compatibility and prospective snapshots; retire/activate/count checks happen only afterward (`:91–210`). Savepoint/transaction rollback protects failure; ordinary MVCC readers remain possible. Keep this sequence and lock order, extending locks to new content tables. Do not validate outside the protected state and publish later.

`backend/Ashenfall.Api/Catalog/Services/CatalogPublicationSynchronization.cs:11–18` takes the matching shared advisory lock before command character locks, while publication takes the exclusive lock. Preserve this command/publication order and its bounded lock timeout; do not add a new combat lock that inverts it. Read-only bootstrap/snapshot consistency remains based on one MVCC transaction, not a sequence of independently loaded versions.

New releases use fresh definition IDs and explicit successor mappings for all supported historical references; no name matching, in-place historical changes or character/inventory remapping. Preserve category, hand/slot, stackability/max-stack and quantity compatibility. Armor/timing additions do not justify weakening these checks. Existing guards permit draft edits, then preserve published/retired definitions.

Active sessions retain their pinned format/ruleset/definitions/K. Old sessions must not hot-apply a new release. Persistence may replay an already committed operation; a new write on stale catalog identity must conflict explicitly and require existing reconciliation/checkpoint behavior. Old clients must reject unsupported contracts/rulesets, never silently use legacy math against new content. Restoration creates a **new** validated release, retaining historical hashes; it must not reactivate a retired release. Restoring old numbers into new-format mechanics is distinct from rolling back mechanics binaries.

## 12. Backend/API/session contract impact

| Current contract | VERIFIED availability/gap | PROPOSED extension |
| --- | --- | --- |
| Gameplay Snapshot V2 (`GameplaySnapshotV2Factory.cs:6`) | Level, HP, fixed/min/max damage, crits, identity/revision/release/hash. No armor, timing, K or ruleset | New schema 3 with explicit integrity format/ruleset, effective offense/timing, defense and physical rules; preserve V2 projection for genuinely supported legacy data |
| Inventory-view schema 1 (`CharacterInventoryView.cs:3–17`) | Historical/effective definitions, modifiers, stats incl armor, nested snapshot. Armor is not marked gameplay-supported | Versioned view exposing effective timing/defense and truthful supported flags; retain legacy meaning |
| Session bootstrap contract 1/ruleset 1 (`GameSession.cs:7–33`) | Core class damage/armor, progression, owned definitions/modifiers/mappings. No class timing, weapon timing, enemies or K; strict V2 hash gate | Contract 2/ruleset 2 adds all necessary class/weapon timing and pinned combat rules plus selected encounter enemy defense data |
| Equipment-set request/outcome (`EquipmentSetProtocol.cs:6`) | Contract/ruleset, operation ID, expected revision, release/hash and complete assignments | Version-aware dispatch/fingerprints/outcomes, preserve exact old receipt replay semantics |
| Legacy character/stats/equipment endpoints (`CharacterEndpoints.cs:38–140`) | Persistence rows/compatibility stats; do not carry complete new combat inputs | Keep compatible shapes where meaningful; unsupported gameplay capability explicit, never advertise new mechanics through an incomplete legacy response |

**PROPOSED compatibility approach:** expose explicitly versioned new bootstrap/snapshot capabilities, for example separate new-contract routes under the existing dev group, rather than silently changing a DTO old clients accept. Negotiate exact contract/ruleset/hash-format and fail with a stable unsupported-version response before starting a new encounter. The endpoint naming/status details need owner approval. Strictly validate complete metadata, expected character, revision, definition mapping, all values and complete timing/defense/rules. No mixed catalog requests for enemy armor or K: provide the selected encounter definitions through the same pinned, consistent bootstrap (or one atomically validated matching encounter payload), never combine independently refreshed catalogs.

**Critical receipt compatibility:** route supported old request versions through their old canonical validation/fingerprint. Find and return an exact stored receipt before rejecting a *new* operation for stale active catalog/ruleset; do not alter stored outcomes/hashes. Version-1 pending operations must not be silently recast as version 2. New operations on an unsupported old ruleset should fail explicitly. Existing request hash validates version first, so a global constant change alone is unsafe. Preserve operation identity, ownership and optimistic revisions, and retain unresolved receipts through deployment/rollback.

Maintain current backend Development/enablement/loopback/token gate (`CharacterEndpoints.cs:29–31`), owner-derived identity and `X-Ashenfall-Dev-Token`. Keep `PersistedCharacterClient.CreateHttpClient` with `AllowAutoRedirect=false` (`:25`), explicit endpoint validation, bounded/cancellable requests and safe diagnostics. No secret-bearing config changes are needed for mechanics.

## 13. Balance CLI impact

**VERIFIED:** `BalanceModels.cs:79–135` discovers class base/endpoint/critical values, class cycle/impact, enemy base armor/timing and existing level/modifier rows. Existing modifier amounts have bounds -100000..100000 and four decimals. CLI can change an **existing** endpoint/armor row but does not create missing modifier/timing/rules rows. `parameters` is discovery, not evidence that every advertised modifier has gameplay effect.

`backend/Ashenfall.BalanceCli/Program.cs:10–73` supports status/parameters/inspect/history/diff/plan/restore-plan/validate/apply. Apply requires explicit `--apply` or typed confirmation; no credentials/tokens are accepted as CLI arguments. `BalancePlanner` clones fresh IDs, verifies source/active hashes and stale plans, maps historical components, detects no-ops and validates the candidate. `BalanceManagementService.cs:26,38,59,89` separates read-only inspection from locked transactional application and delegates publication.

**PROPOSED:** register weapon cycle/impact and release K/mechanics parameters with units/bounds; include new fields in clone/materialize/signature/diff/expected-profile calculations, no-op detection, history and restore. Initial fixture/row creation must use reviewed draft preparation, not a numerical `--set` to a nonexistent row. Routine subsequent numerical changes require no source changes. Add format/ruleset to reviewed plans and strict stale-plan checks; do not reuse old V2 plan target hashes for V3 publication. Preserve old plan parsing for supported historical inspection, with explicit rejection of unsupported apply.

Guarded isolated targeting, server/cluster preflight, advisory/table locks, explicit authorization, duplicate-operation detection and atomic rollback remain mandatory. Do not invoke the original production `publish-initial` entry point: it targets the protected development database and is unrelated to this work. No CLI command was executed in this audit.

## 14. Standalone/offline compatibility

**VERIFIED:** `scenes/world/AshenfallDwarfPlayableDemo.tscn:17,37` sets 100 max HP and 25 fixed damage. `MeleeDamageController` uses fixed damage unless configured otherwise or explicitly using the existing development experiment. The persistence preview configures authoritative stats separately. Class timing defaults are 1.70/0.94 s; this must not become dependent on successful HTTP.

**PROPOSED:** explicitly select a local legacy combat ruleset for the standalone scene. Preserve fixed 25, HP 100, current Guardian behavior, navigation/camera/HUD and existing feedback. New persistence-mode defense/K/timing must come from a validated supported session, never a standalone fallback on errors. Keep the existing development-only experiment separate; do not add a new runtime debug override or force-crit mode. Test standalone with persistence configuration absent and API unreachable; no catalog autoload/default endpoint should be needed to play it.

Legacy sessions keep legacy rounding/behavior. New ruleset resolution must not retroactively apply armor or cadence policy to old/demo scenes. This explicit separation avoids calling every old `ApplyDamage` through a new global mitigation hook.

## 15. Independent mathematical acceptance checks

**VERIFIED mathematics only:** the following arithmetic was checked independently using plain numerical evaluation, without executing project code or tests. It does not establish implementation correctness.

| Scenario | Calculation/result |
| --- | --- |
| Incoming 30, armor 0, K100 | 30*100/100 = **30** |
| Incoming 30, armor 20, K100 | 30*100/120 = **25** |
| Incoming 40, armor 100, K100 | 40*100/200 = **20** |
| Incoming 40, armor 300, K100 | 40*100/400 = **10** |
| Normal 40, critical +100%, armor100 | 40*2*100/200 = **40** |
| Incoming 1, armor int.MaxValue, K100 | Positive fraction rounds to 0; positive-hit minimum gives **1** |
| Incoming 0, any valid armor/K | **0**, no minimum damage |
| Midpoint: incoming5, armor100, K100 | 2.5 -> **3**, proposed preserved AwayFromZero |
| One-round counterexample: roll1, crit +150%, armor100 | 1*2.5/2 = 1.25 -> **1**. Premature crit round 2.5->3 then 1.5->2 is **wrong** |
| Sword normal range | 25+2+[8,13] = **35–40** |
| Axe normal range | 25+2+[23,43] = **50–70** |

At chance 5% and bonus +100%, expected multiplier is `1 + 0.05*1 = 1.05`. Uniform inclusive ranges give:

| Profile | Average normal hit | Expected damage/cycle | Theoretical DPS, no armor |
| --- | ---: | ---: | ---: |
| Unarmed | 27 | 28.35 | 28.35/1.7 = **16.67647** |
| Sword | 37.5 | 39.375 | 39.375/1.4 = **28.125**, approximately **28.13** |
| Axe | 60 | 63 | 63/2 = **31.50** |

`31.5/28.125 - 1 = 12%`. These are sustained uninterrupted theoretical cycles, not measured encounter DPS. Armor/rounding changes expected DPS; mean damage then round is not equivalent to averaging individually resolved hits. For example the Guardian's 10 against shield armor20 gives 8.333... ->8, so quantization yields 20% reduction for that particular integer hit although the continuous factor is 100/120.

The mitigation fraction is K/(K+A), reduction A/(K+A). For K>0 and A>=0, zero armor preserves incoming, increasing armor reduces continuous damage and cannot make it negative; reduction approaches but never reaches 100% for finite armor. Integer results have plateaus and the minimum-1 floor, so strict decrease for every increment is neither possible nor required. No formula incompatibility with approved decisions was found.

## 16. Required automated/manual validation

**PROPOSED future tests; none executed in this audit.** Extend existing focused tests rather than replacing their safety assertions.

| Area | Required cases and expected evidence |
| --- | --- |
| Shared composition | Reference 27/27,35/40,50/70; health105 after sword modifier removal; shield20; class/level/flat/percent order; no common damage double-count; backend/session parity |
| Crit/random | Controlled inclusive min/max; chance0/5/15/100 at boundaries; bonus100/150/200/300; invalid RNG outputs; zero range; max<int.MaxValue; existing exact RNG conventions |
| Mitigation | Every section-15 example; both actors; midpoint; zero/negative/huge armor; zero/negative/malformed K; checked limits; no double mitigation; decimal precision; lethal actual-loss feedback |
| Attack commitment | Swap sword->axe before/at/after impact; old damage/crit/cycle/impact/recovery retained; next attack uses new; equip cannot reset readiness/sequence or add impact; pre/post-impact movement cancellation policy |
| Defense | Shield equip just before enemy impact protects; removal before impact removes protection; equip after impact has no retroactive effect; death/max-HP changes never revive/heal |
| Animation/scheduling | Sword774/1400 and axe1106/2000; logical/visual strike alignment; invalid/extreme rates rejected; 30/60/120 render and physics schedules tested distinctly, tick quantization tolerance explicit |
| UI/input | Inventory open keeps committed attack and visible world, blocks movement/new attack commands; closing restores controls; drag/drop no accidental attacks; health bars correct; yellow crit numbers unchanged |
| Hash/mapping | V1/V2 golden hashes unchanged; V3 any timing/K/armor/modifier/mapping mutation invalidates hash; deterministic ordering/decimal normalization; incomplete or ambiguous successor mappings reject |
| Protocol/receipts | Old stored receipt replay after new ruleset/release; unknown versions fail closed; old payload same operation rejected if changed; timeout/duplicate retries do not mutate twice; preserve operation fingerprints |
| Publication | All owned items/quantities/slots/handedness validated; publication/read/equip concurrency; new table locks; failure leaves old release active and no partial manifest; exactly one active; restore creates fresh release |
| Standalone |100HP/25fixed, no required API/DB, camera/movement/dodge/Guardian/defeat unchanged |
| Performance/recovery | No attack/impact network or database; local equip no network wait; bounded allocation/lock cost; pending/ack/offline/reconcile behavior unchanged; performance measured without overstating historical certification |

Existing reuse points include `backend/Ashenfall.Tests/GameSessionTests.cs`, combat calculator/snapshot/hash/publisher/balance tests, equipment transport/security tests, and `docs/validate_combat_feel.gd`, `validate_counterattack.gd`, `validate_player_melee.gd`, `validate_bidirectional_combat.gd`, `validate_health_damage_death.gd`, `validate_catalog_gameplay.gd`, `validate_dwarf_playable.gd`. The combat-feel recovery assertion needs an explicitly reviewed new-ruleset expectation rather than casually weakening it. Audit old B.2 read-only/pause assumptions before reusing them against B.3 dynamic equipment.

Manual C.4 acceptance: verify live baseline and backups; start verified isolated API/new Godot editor; load session, inspect derived profiles; perform sword/axe full attacks and dodges, swap at each phase, equip shield before incoming hit, inspect damage/HP/feedback, test inventory input, defeat, restart, API loss and delayed persistence. Record scene, release/hash/ruleset, actual timings, screenshots/video and measured frame/latency results. A headless pass does not prove strike-frame visual alignment.

## 17. Detailed implementation roadmap and dependencies

### 09D.3C.2 — mechanics implementation (PROPOSED)

1. Approve precise contracts, cadence cancellation policy, numeric bounds and V3 design. Specify DTOs/test vectors first; no database needed to implement pure fixtures.
2. Add shared immutable profiles, composition reuse and final-round physical resolver. Preserve explicit legacy rules. Deterministic tests before engine integration.
3. Add version-aware snapshot/bootstrap/command handling and receipt compatibility. Provide consistent full inputs for player and selected enemies; reject unsupported/mixed profiles.
4. Integrate both physical controllers and runtime defense; synchronize logical and presentation committed timing. Keep movement/UI/HP semantics. No per-hit transport.
5. Run safe non-DB regression/build/headless checks and synthetic rendered validation after authorization. Keep persistence startup gated until a valid new-format catalog exists; do not invent defaults to make an incomplete real environment start.

### 09D.3C.3 — catalog schema, tooling and balance (PROPOSED)

1. Review additive weapon-timing/combat-rules/V3-manifest SQL, guards, grants and reader/publisher lock extensions. No automatic startup migration.
2. Extend Balance CLI/plan formats, cloning/remapping/hash verification/diff/no-op/restore and candidate compatibility checks. Prepare initial endpoint modifiers and remove provisional sword health only in new drafts.
3. With explicit DB authorization, verify isolated cluster/database/current release/character/inventory/receipts; create a private verified backup. Stop on unexpected state. Run transactional rollback publication tests before persistent activation.
4. Prepare/validate the new release; verify target damage/timing/armor/K with the shared formulas, canonical V3 hash and all historical links. Publish only under a separately approved execution scope; verify independent fresh-connection state and no unintended character changes.

### 09D.3C.4 — live acceptance (PROPOSED)

Real PostgreSQL -> authenticated real TCP API -> real Godot player/enemy/defense/timing -> dynamic equipment phases -> asynchronous save/retry/restart -> rollback/forward restoration rehearsals -> regression/performance evidence. Keep manual and automated evidence distinct. Acceptance includes unchanged standalone100/25 and all current security gates.

**Sequencing adjustment for approval:** schema/format/contract *design and code preparation* from C.3 must precede C.2 backend integration; pure C.2 mechanics can run against in-memory new-format fixtures before any schema application. Actual C.3 migration/catalog publication follows reviewed code/tests and explicit database approval. This avoids either implementing against undefined units or activating new content before its consumer exists. No phase is started by this audit.

## 18. Migration, publication, rollback and preservation strategy

**PROPOSED only; no executable migration or publication command is supplied/authorized here.**

1. Inventory existing schema/guards and fingerprints under future permission. Pin exact local host/port/system identifier and database name, not only an environment variable; never connect to the protected database. Verify no unexpected clients and review every write scope.
2. Add new tables/constraints/guards and least-privilege grants transactionally where supported; maintain original object protections. Existing immutable releases have no fabricated retroactive values. Only new-format releases require complete new extensions.
3. Ensure reader/publisher/CLI understand both historical formats and new format before activation. Preserve all original class/item/owned/equipment IDs, XP, revision and receipt fingerprints. Equipment commands alone may legitimately change revision; publication must not.
4. Prepare one new draft cloned through explicit successor mappings. Validate all data, rule bounds, profile calculations, visual timing support, mappings and inventory constraints; recompute full hash from persisted draft inside protected publication transaction.
5. Publish via the extended existing lock/savepoint workflow, then independently verify active release/hash, historical hashes, character/inventory/equipment/receipt fingerprints and real endpoints.
6. Rollback before commit is transactional. After publication, restore approved numeric configuration through a **new** validated release, preserving history. Do not DELETE published rows, disable triggers, reactivate retired content, drop the DB or reset the manual character. Keep a tested compatibility binary/config rollback path; a V3 active catalog is unsafe for a V2-only binary without explicit refusal/compatible restoration.
7. Do not remove additive schema while any new release/session/receipt depends on it. Preserve unresolved operation history; shutdown bounds are not proof that every local change saved. On interruption, inspect actual committed state before retrying. No blind rerun or automatic cleanup of owner data.

## 19. Risks, limits and unresolved technical questions

- **INFERRED:** an incomplete deployment could let a legacy reader ignore a new manifest and serve old rules. Require explicit format detection and refusal, not missing-row fallback.
- **INFERRED:** changing the global ruleset constant breaks pending old requests at fingerprint validation before receipt lookup. Version dispatch/replay tests are a release gate.
- **VERIFIED:** post-impact retreat clears recovery today. Decide cadence policy explicitly while retaining dodge movement. Equipment must not introduce a second cancellation mechanism.
- **INFERRED:** generic modifier rows can hit targets but existing fixed/percent contributions can double-count. Validate full persisted candidate instead of applying isolated example deltas.
- **VERIFIED:** current session lacks enemy data and timing/K. Fetching these via an independent catalog autoload would risk mixed versions and unsafe default endpoints. Use a single pinned acceptance boundary.
- **UNVERIFIED:** current inventory and active catalog values, actual armor or visual timings. No baseline restoration is authorized simply because source fixtures differ from historical acceptance.
- **VERIFIED:** local simulation remains a trusted prototype, not multiplayer authority. Do not claim anti-cheat or concurrent-client leases.
- **VERIFIED, historical limits:** B.3 closure records no durable local pending journal, bounded shutdown rather than guaranteed save, finite retries/explicit recovery, speculative conflict outcomes, outstanding receipt retention and no live committed-activation receipt replay test (`FINAL_CLOSURE_REPORT.md:225–242`). Preserve these limitations.
- **VERIFIED, historical performance:** 85-item local intent p95 under contention was **2.6580 ms**, above the proposed 2-ms target; isolated repeat p95 **0.8829 ms**. Graphical automated performance measurements were incomplete due to the documented execution restriction (`FINAL_CLOSURE_REPORT.md:194–221`). No new certification is claimed.

**PROPOSED performance boundary:** compute/freeze aggregate profiles on local state changes, not each frame/impact. Attack start copies a small immutable profile; impact reads one current defense reference and performs bounded numeric work. Do not enumerate all inventory or acquire a network/persistence lock in the damage callback. Existing local mutation locking is short but session validation/copying scales with inventory; measure added work, avoid repeated LINQ allocations in hit loops and preserve off-main-thread HTTP/hash work. Main-thread application of acknowledged/local publications must remain bounded; no `.Wait()`/`.Result` or synchronous network fallback.

## 20. Decisions requiring explicit owner approval

The approved damage targets, additive composition, diminishing-return formula, initial K100, crit conventions, shield armor20 and higher axe DPS are **requirements**, not reopened questions.

Approve implementation details before C.2:

1. Hybrid representation: existing endpoint/armor modifiers plus explicit weapon timing and release rules; no reinterpretation of unused `attack_speed`, no new family/dual-wield mechanics.
2. Integrity V3, session contract2/ruleset2 and new snapshot schema/capability strategy, with original formats and receipt fingerprints preserved. Exact route/version dispatch and unsupported-version responses need specification.
3. Decimal final-hit resolution with AwayFromZero midpoint; proposed K bounds/precision, armor validation and existing damage overflow limits; one mitigation site per direction.
4. Attack readiness independent of movement cancellation, including whether pre-impact dodge consumes the full committed cycle. Preserve immediate retreat while preventing equip/recovery speed exploits.
5. Pinned enemy-defense/encounter inputs in the consistent bootstrap and strict failure for missing inputs; preserve current Guardian timing overrides.
6. Split schema/contract preparation ahead of engine integration, followed by separately scoped database migration/publication and live acceptance authorization. The current task grants none of that execution.

## 21. Final recommendation and audit closure

**GO for the architecture and a bounded 09D.3C.2 implementation proposal; NO-GO for starting implementation/publication until the owner approves section 20 and explicitly authorizes the next phase.** No technical incompatibility requires reopening the approved balance direction. Schema additions, a new integrity format and explicit API/session/ruleset evolution are required for a coherent, catalog-driven implementation. Damage/armor numbers alone are configurable with existing modifiers, but cannot implement mitigation or weapon timing.

Audit evidence: static code/schema/test/document review; independent arithmetic; baseline checks. No builds/tests were run, and no pass counts are newly claimed. Runtime, PostgreSQL and graphical checks are **UNVERIFIED/BLOCKED by this audit's execution restrictions**, not attempted failures.

Closure safeguards: no application code, test, scene, asset or configuration modified; no database accessed; no SQL/migration executed; no catalog or persisted records modified; no backend/proxy/Godot process started; no dependencies installed; no Git mutation performed. **Only this requested audit report was created.** Await owner authorization before 09D.3C.2.
