# Milestone 09D.4 - final closure assessment and consolidation

Formal closure date: **2026-12-07**. Status: **CLOSED - OWNER AUTHORIZED**.

## Executive summary and decision

**CLOSED - GO, explicitly authorized by the owner on 2026-12-07.** Persistent rewards/loot, advanced
equipment and their integration are implemented and technically validated. The
owner explicitly confirms **09D.4.13 final combat visual acceptance: 8/8 PASS**.
The accepted joint-driven sword animation is now shared by the offline tool and
runtime. No unresolved technical blocker was identified in the reviewed evidence.

The owner explicitly confirms:

- Final combat gameplay acceptance: **8/8 PASS**.
- Manual character level-up and HUD progression: **PASS**.
- Manual restart persistence of experience, inventory and equipment: **PASS**.
- Formal milestone closure: **AUTHORIZED**.

The earlier acceptance-record gaps are resolved by this explicit confirmation.
Git consolidation remains exclusively with the owner. This closure update is
documentation-only: no tests rerun, gameplay changes or database operations.

## Complete delivered functionality

| System | Implemented delivery and source | Validation / owner acceptance boundary |
| --- | --- | --- |
| Persistent encounters, rewards and loot | Durable current/archive encounters; once-only character XP, eligible equipped-item XP and recorded drop/no-drop outcomes; generated properties frozen before pickup. Explicit advancement requires completed enemies and collected drops. [AdvancedGameplay](../../shared/Ashenfall.Domain/AdvancedGameplay.cs), [persistence service](../../backend/Ashenfall.Api/Advanced/AdvancedPersistence.cs) | Actual PostgreSQL transactions, concurrency, receipt replay and API restarts recorded in the [live report](MILESTONE_09D_4_LIVE_ACCEPTANCE_REPORT.md). Owner later confirms ground generation and pickup in 09D.4.4 feedback |
| Advanced equipment and rarity | Policy-driven randomized original bases, requirements, initial/max level, sockets and numerical enchantments; normal, magic, extraordinary and legendary. Generated provenance is immutable; legacy items are preserved. [AdvancedEquipment](../../shared/Ashenfall.Domain/AdvancedEquipment.cs) | Domain/live tests and seeded quality boundaries; owner confirms meaningful rarity statistics and inspection/comparison. Balance remains provisional |
| Equipment progression | Independent XP for eligible equipped generated items, capped progression and derived stat improvements; no XP granted to ordinary inventory items. Original generation remains intact | Live award/persistence tests and owner-confirmed equipment leveling/stat gains; legacy equipment does not automatically acquire generated progression |
| Character progression | Configurable levels 1-20, preserved levels 1/2 and accumulated XP; authoritative thresholds drive level, total XP, progress, remaining XP and max-level HUD state, with level-up feedback. [CharacterExperienceProgress](../../shared/Ashenfall.Domain/CharacterExperienceProgress.cs) | [09D.4.4](MILESTONE_09D_4_4_VISUAL_READABILITY_AND_PROGRESSION_REPORT.md): real rolled-back 275-to-300 XP reward/level-up, rendered HUD and persistence checks. Owner explicitly confirms manual character level-up/HUD progression and restart persistence PASS on 2026-12-07 |
| Modifiers, enchantments and names | Original/generated bases, item-level growth, numerical enchantments and gems feed shared effective statistics. Rename/reset preserves item identity and never selects stats/visuals | Actual authenticated rename/restart tests, modifier/domain tests and inspection evidence. No spell/passive/status-effect engine is implied |
| Gems and sockets | Supported strength, vitality and critical-chance families; compatible insertion, same-original-gem extraction/reuse, ownership and occupancy protection. Compact occupied-socket X plus native drag extraction | Actual PostgreSQL/API identity preservation and restart; owner explicitly accepts insertion, extraction, X and drag-and-drop in 09D.4.5-7 feedback |
| Inventory UX | Readable panels, grid/equipment slots, comparison, tooltips, scroll, right-click, native dragging, modal input isolation and pending-operation feedback. Shared rarity palette and attribute-based gem glyphs | Owner provisionally accepts the layout/workflow, then explicitly freezes inventory presentation/icons and gem gestures in later feedback. Future gem-management UX/art is deferred |
| Ground pickup | Visible rarity/gem identity and pickup feedback; world click approaches the persisted drop and claims its exact generated item once; unclaimed drops do not expire | Real pickup/replay and rendered/synthetic interaction tests; owner confirms generation and pickup |
| Dynamic equipment presentation | Visible sword, two-handed axe and shield synchronized with accepted equipment; captured offense/visuals remain coherent through active-attack equipment changes | Existing equipment/intent tests plus final owner sword/shield and axe acceptance. Complete modular armor visuals are not claimed |
| Approved weapon animation | Accepted guard/locomotion and shield side carry; definitive raised-wind-up candidate-3 sword FK curve, steady local wrist and constant grip attachment; axe retained | [09D.4.13](MILESTONE_09D_4_13_APPROVED_SWORD_INTEGRATION_REPORT.md): runtime equivalence and **8/8 owner gameplay PASS** |
| Offline animation tools | Three static sets, pose/camera/close-up selection, shield, play/pause, single/loop, slow motion and timeline scrubbing; no API/DB requirement | [Shared authoring architecture](CHARACTER_ANIMATION_AUTHORING.md), accepted static/animated previews and retained lightweight checks |
| Integrity and recovery | Authenticated bounded commands, character/item revisions, atomic receipts, durable endpoint/character-bound journals, retry and definitive-rejection reconciliation; unknown outcomes retained | Real response-loss/replay, restart, duplicate-command, rollback and concurrency evidence. Recovery boundaries are detailed below |

The provisional level-20 catalog uses authored total XP thresholds
`50 * level * (level - 1)` for levels 3-20, HP bonus `5 + 3 * (level - 2)` and
damage bonus `2 + floor((level - 2) / 2)`. The UI reads catalog rows rather than
inventing a progression formula. No new allocation-point economy was added.

## Implementation and refinement history

- **09D.4 / 09D.4.1:** shared domain, persistence/API/UI integration followed by
  integrity hardening: quantity/provenance checks, published policy validation,
  socket ownership, migration/rollback synchronization and controlled provisioning.
  The original fixed-loot/capacity proposal was superseded by the approved
  [advanced equipment design](MILESTONE_09D_4_ADVANCED_EQUIPMENT_AND_PERSISTENT_LOOT_DESIGN.md).
- **09D.4.2A and consolidated live phase:** verified private backup and baseline;
  resolved existing Npgsql localhost authentication without weakening it;
  forward/failure/reverse validation, schema installation, catalog/policies,
  isolated fixtures, real PostgreSQL and owned-process HTTP/restart acceptance.
  Earlier preparation-only gates were superseded by explicit owner authorization
  and executed evidence, not by assuming an unattempted operation succeeded.
- **09D.4.3-5:** corrected rejected/unknown pending-operation handling, redesigned
  inventory within scope, strengthened configurable rarity quality, added level-20
  catalog/HUD, shared rarity/gem presentation, recognizable icons, native gem
  gestures and visible weapons/shield. Owner feedback accepts these increments
  at the granularity recorded above.
- **09D.4.6-9:** compact X extraction and accepted shield/locomotion refinements.
  Several sword trajectories passed geometry tests but failed owner visual
  acceptance. Their historical results are not approval of those rejected attacks.
- **09D.4.10-12:** changed methodology to accepted joint-authored static keys,
  then offline transitions and raised wind-up. Candidate 3 became the fully
  accepted provisional animation.
- **09D.4.13:** moved the exact approved keys/curve into a shared runtime source
  and rig binding. Focused integration/regression passed; the owner now accepts
  all eight final gameplay visual criteria.

## Architecture, persistence and preservation assessment

Domain generation/progression/commands are shared independently of Godot meshes.
Backend commands acquire the shared catalog-publication lock and character lock,
validate ownership/revisions/catalog references, persist dependent rows and the
receipt in one transaction. Duplicate receipt replay precedes current policy
reads and rejects a conflicting payload. Read models use read-only REPEATABLE
READ. Publication uses the existing exclusive synchronization and explicit
historical class/item mappings; historical definitions are not rewritten.

Six additive advanced tables hold policies, item instances, socket occupancy,
encounter runs, ground drops and receipts. Published policies and generated
properties remain immutable. Frozen historical policies are rehashed and
validated against their historical manifest, with explicit compatible active
definition resolution. This preserves existing drops, items and encounters
across the level-20 successor publication.

Last documented live catalog (09D.4.4/5, **not freshly queried here**):

| Field | Historical verified value |
| --- | --- |
| Isolated database | `ashenfall_09b3_test` |
| Release | `a4d44000-0000-0000-0000-000000000001` |
| Version | `character-progression-20-09d4-v3-20261207` |
| Integrity format | `ASHENFALL-CATALOG-CONTENT-V3` |
| Canonical hash | `972a7f780ce07d1518ada5e335588f4c877da693018c013943cb59a68f027c36` |

The last live compatibility audit verified 33 policies, 61 instance records and
26 enabled database guards. The original owner character
`d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` retained its historical class, 100 XP,
revision 65 and scoped inventory/equipment/receipt fingerprints. These are
historical preservation observations, not promises about state after owner play.
The original private pre-migration backup was verified and never overwritten or
restored in the recorded execution. No protected database was accessed.

Normal startup does not migrate, publish policies/catalogs or grant items.
Authenticated transports retain redirect/proxy protections and the local
development header; production authentication/multiplayer is not implied.

Recovery must preserve exact pending operation IDs and payloads, journals,
immutable policies and receipts. Stable endpoint/character configuration is
required for journal reconciliation. Corrupt/mismatched journals are retained
for review. Definitive rejection is reconciled against fresh authoritative state;
an uncertain committed outcome is replayed rather than silently discarded.
Populated advanced tables deliberately prevent empty-only schema rollback.
Never subtract awarded XP, delete history or restore the pre-migration backup
over later owner progress as an automatic rollback.

## Validation and owner acceptance evidence

These are **reviewed historical execution results**, not suites rerun for closure.
Counts from different runs overlap and must not be added into one grand total.

| Evidence | Actual recorded result |
| --- | --- |
| Latest broad backend run in 09D.4.4/5 | 469 passed, 0 failed, 36 database-dependent skips |
| Final installed PostgreSQL matrix in 09D.4.4 | 38 passed, 0 failed, 2 phase-inapplicable skips; earlier fixture pin corrected and rerun |
| Migration and integrity | Actual forward/failure/reverse/reapply validation and committed installation; independent baseline/guard/ACL/owner-data checks |
| Real HTTP and restart | Authenticated defeat/pickup/rename/socket/equipment operations, lost-response receipt replay, concurrent duplicate commands, API restarts and independent persistence checks; missing token 401 |
| Progression/catalog compatibility | Rolled-back publication rehearsal; committed valid successor; four pending historical defeats and 275-to-300 XP level-up tested with rollback/preservation checks |
| Latest 09D.4.13 focused .NET regressions | 49 passed, 0 failed, 0 skipped |
| Latest offline / rendered runtime sword checks | 261 / 28 checks passed; 310 runtime equivalence samples, maximum basis error 0.000009794 |
| Existing equipment / physical / intent checks in 09D.4.13 | 65 / 36 / 26 passed; standalone 100 HP / 25 damage preserved |
| Builds/import | Reported affected .NET/Godot builds with 0 warnings/errors; final full isolated headless editor import passed |

Some PostgreSQL concurrency checks demonstrate actual blocking with both test
transactions rolled back, not a committed cross-connection reward race. The
HTTP duplicate/restart checks supply separate committed fixture-only evidence.
Synthetic rendered fixtures prove presentation, not a live PostgreSQL connection.
No skipped test or screenshot is represented as proof of a different scenario.

Owner acceptance recorded in the current request:

| Final 09D.4.13 gameplay criterion | Result |
| --- | --- |
| Runtime matches approved offline preview | PASS |
| Attack strength and natural movement | PASS |
| Cutting-edge alignment | PASS |
| Locomotion-to-attack transitions | PASS |
| Recovery and repeated attacks | PASS |
| Visual damage synchronization | PASS |
| Sword-and-shield combat | PASS |
| Two-handed axe regression | PASS |

Earlier explicit feedback also supports readable inventory/inspection, meaningful
rarity statistics, equipment level/stat gains, ground loot, gem identity/gestures,
compact X, visible equipment and accepted shield/locomotion behavior.
**Owner confirmation on 2026-12-07 resolves the prior acceptance-record gap:**
manual character level-up/HUD progression and restart persistence of experience,
inventory and equipment all PASS. No remaining milestone acceptance gate is
recorded. Existing technical evidence is retained; no tests were rerun for closure.

## Known limitations, artistic debt and deferred functionality

**No current technical blocking defect is established by this review.** The owner
has resolved the acceptance-record boundary and explicitly authorized closure.

Acceptable prototype/artistic debt: procedural models/materials/environment,
provisional balance/pacing, more polished inventory/gem UX and future imported
assets. No further visual refinement is required for the now-accepted sword.

Documented technical debt and limits:

- Model-specific joint/attachment/node paths and the single Guardian/map binding
  remain presentation-adapter coupling. The domain/persistence must not acquire
  those dependencies. Archived rejected-animation diagnostics remain separate
  from the active shared runtime curve. Development tooling/export separation
  merits later review; no unrelated refactoring is authorized here.
- Combat observation and reported positions retain the local single-player trust
  boundary. This is not server-authoritative anti-cheat or multiplayer.
- No inventory capacity cap, but payload/depth/record safety bounds still apply;
  large-history/inventory pagination and measured performance remain future work.
- Legacy items remain non-progressing unless explicitly adopted through a future
  approved migration/policy. Enchantments are numerical; only the supported three
  gem families are implemented. Reserved colors do not implement new attributes.
- The authored level cap is 20, not a paced twenty-level adventure. Full modular
  armor presentation and a complete allocation UX are not claimed delivered.
- Persistent rewards, items, names, gems, XP and encounter outcomes are not full
  adventure save/resume. Partial HP, player location, exploration, NPCs, quests,
  campaign completion, spells and new maps remain outside this milestone.
- A crash before any durable encounter/death association can lose an unconfirmed
  observation; committed outcomes do not reroll. Recovery and populated-schema
  rollback restrictions must remain documented.

These limitations do not reopen accepted functionality for optional improvements.

## Focused closure checks and Git review

This task changed documentation/rules only. Fresh checks covered report/source
cross-references, local evidence targets, status/roadmap consistency, whitespace
and conflict markers, unchanged non-document working files and unchanged Git
index bytes. All four edited/new documents passed UTF-8/newline/whitespace checks;
43 local links resolved, 183 non-document file digests and the index SHA-256
remained unchanged. `git diff --check` and `git diff --cached --check` passed. Git emitted
42 CRLF-to-LF normalization notices in the accumulated tree, not whitespace
errors; no line-ending conversion was applied. No code change justified another
build, runtime, live database or expensive full-suite campaign.

Read-only Git observation before this review's edits:

- Branch: `feature/milestone-09d3c-combat-balance`.
- 478 file paths: **47 tracked modified, 431 untracked, 0 staged** using full
  untracked-file enumeration. This includes earlier milestones, not just 09D.4.
- Groups: agents 1, backend 69, docs 294, scripts 41, shared 13, tests 38,
  assets 18, resources 2, scenes 2.
- Changed/untracked evidence media: 259 PNG/MP4 files, 49,496,319 bytes. Historical
  evidence is retained; no cleanup or staging was performed.
- This review adds one closure report: expected final **479 paths, 47 tracked
  modified and 432 untracked**, still **0 staged**. The final focused check verifies
  those counts and index/non-document preservation.

Closure-task deliverables: this report, `MILESTONE_STATUS.md`, the owner-acceptance
addendum in the 09D.4.13 report, and `agents/PROJECT_RULES.md`. Existing rules retain
single-player/visual-replaceability and shared-animation methodology. The scoped
autonomy rules now explicitly prevent repeated approval requests for already
authorized isolated test operations while preserving target/data/credential and
execution-policy safeguards. All Git mutations remain exclusively owner-controlled.
This milestone assessment is not attribution or security approval of every file
in the larger working tree; the owner reviews and consolidates that tree personally.

## Proposed next milestone

**Milestone 10 - Exploration and Persistent Fog of War** is recorded in the
[roadmap](MILESTONE_STATUS.md) as the next proposed milestone, **pending owner
design approval**, without design or implementation:

- Hide unexplored territory.
- Retain previously explored territory visibly darkened.
- Reveal the surrounding environment from current character visibility.
- Hide enemies outside current visibility.
- Persist exploration independently per character.
- Keep gameplay fog of war distinct from atmospheric fog.
- Preserve single-player priority and visual replaceability.

No visibility algorithm, persistence schema, migration or rendering design has
been selected. Do not start Milestone 10 under this closure task.

**Final decision: CLOSED - GO, owner authorized on 2026-12-07.** Combat acceptance
is complete at 8/8; manual character progression/HUD and restart persistence are
explicitly accepted. Documented deferred debt does not block this closure.
Milestone 10 remains proposed, pending owner design approval. The owner personally
consolidates changes in Git.
