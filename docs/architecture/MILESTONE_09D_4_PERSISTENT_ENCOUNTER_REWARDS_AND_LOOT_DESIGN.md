# 09D.4 — persistent encounter rewards and loot pickup

> Superseded decision record, 2026-12-06: the owner authorized architecture plus offline implementation of [advanced equipment and probabilistic loot](MILESTONE_09D_4_ADVANCED_EQUIPMENT_AND_PERSISTENT_LOOT_DESIGN.md). Fixed-only loot, spawn-only placement, the 100-item cap and mandatory discard proposal below are not approved implementation defaults. New work has no database execution/publication authority. Historical Phase A text is retained.

**Phase A architecture/design proposal — 2026-12-06.** The owner approved this milestone as the next functional priority and authorized design only. C.4 is accepted and closed. **GO for design review; NO-GO for implementation/migration until the decisions in section 12 are approved.** No database access, source change, migration, publication, credential retrieval or gameplay execution occurred.

Target loop: **defeat → XP → generated ground loot → pickup → persisted inventory → equip → reload**. Start with the existing Guardian encounter, item definitions, accepted V3 physical rules and temporary visuals. No new map, multiplayer, random affixes, full world checkpoint or artistic overhaul.

## 1. Inspected implementation and reusable boundaries

Read [project rules](../../agents/PROJECT_RULES.md), [C.4 closure/functional assessment](MILESTONE_09D_3C_4_FINAL_CLOSURE_AND_RPG_ASSESSMENT.md), [C.4B evidence](MILESTONE_09D_3C_4B_COMBAT_TRAINING_DIAGNOSTICS_REPORT.md), [shared session implementation](MILESTONE_09D_3B_2_SHARED_DOMAIN_SESSION_IMPLEMENTATION_REPORT.md), [dynamic equipment closure](MILESTONE_09D_3B_3_FINAL_CLOSURE_REPORT.md), [data model](RPG_DATA_MODEL.md), and the source/schema/tests below. Repository status contains substantial earlier uncommitted work; it must remain intact.

| Existing component | Reuse / actual gap |
| --- | --- |
| [CharacterRules](../../shared/Ashenfall.Domain/CharacterRules.cs), [GameSession](../../shared/Ashenfall.Domain/GameSession.cs), [PhysicalCombat](../../shared/Ashenfall.Domain/PhysicalCombat.cs) | Shared XP thresholds, allocation budgets, effective stats, stack/equipment rules and combat. Reuse unchanged formulas. There is **no authoritative enemy XP award value or reward policy**. `SaveAsync` accepts a development XP value; it is not defeat validation. |
| [CharacterService](../../backend/Ashenfall.Api/Characters/CharacterService.cs) | XP/allocations, trusted grants, quantities, deletion and equipment already exist. `GrantItemAsync`, `SaveAsync` and `DeleteItemAsync` own/commit separate transactions: calling them sequentially cannot make one atomic reward/pickup/discard. Reuse their validation through narrowly scoped transaction-aware routines, not another inventory implementation. |
| [EquipmentSetService](../../backend/Ashenfall.Api/Characters/EquipmentSetService.cs) | Existing durable request fingerprint/outcome replay, character lock and caller-owned `ApplyInTransactionAsync` are the transaction pattern. Do not change old equipment fingerprints or store reward operations in equipment receipts. |
| [Publication synchronization](../../backend/Ashenfall.Api/Catalog/Services/CatalogPublicationSynchronization.cs), [active reader](../../backend/Ashenfall.Api/Characters/ActiveCatalogReader.cs), [inventory compatibility](../../backend/Ashenfall.Api/Characters/CatalogInventoryCompatibility.cs) | Shared publication lock before character locks; commands resolve one catalog state. Explicit historical class/item successors already exist. Pending ground drops will be an additional publication-compatibility input. |
| [Character schema](../../backend/MigrationReview/CharacterPersistence09C2A1.Test.sql), [equipment receipt migration](../../backend/MigrationReview/EquipmentReceipts09D3B3.Test.sql), [physical migration](../../backend/MigrationReview/PhysicalCombat09D3C2.Test.sql) | Existing rows/FKs/guards/revision rules must remain. Owned-item inserts require a **published** definition; inserting an old retired drop definition directly will fail. No encounter/reward/drop/claim tables exist. These scripts are inspected sources, not commands to rerun. |
| [EnemyDeathController](../../scripts/enemies/EnemyDeathController.cs), [AdventureObjective](../../scripts/world/AdventureObjective.cs) | Death and one-shot objective notifications exist, but no durable defeat identity or award hook. Godot node instance IDs and a health signal are not durable encounter identities. |
| [InventorySession](../../scripts/inventory/InventorySession.cs), [EquipmentSynchronization](../../shared/Ashenfall.Domain/EquipmentSynchronization.cs), [typed client](../../scripts/characters/PersistedCharacterClient.cs) | Local equipment, async retries, bounded shutdown and redirect-disabled authenticated transport. Equipment synchronization is in-memory, not an existing durable reward outbox. Current refresh rejects unresolved gear changes; do not overwrite that safeguard. |
| [InventoryWindow](../../scripts/ui/InventoryWindow.cs), [inventory projection](../../scripts/inventory/SessionInventoryProjection.cs) | Reuse inventory/equipment UI. There is **no total inventory capacity rule**. `MaximumStack` limits an instance, not the number of instances. No ground pickup or player discard UI exists. |
| [Preview](../../scripts/characters/CharacterPersistencePreview.cs), [launcher](../../backend/Start-AshenfallInventoryPreview.ps1) | Existing playable camp/encounter, training/diagnostics and owned API lifetime. Training currently allows ordinary equipment persistence; it must never gain reward permissions. |

Reviewed tests include [rules/combat](../../backend/Ashenfall.Tests/CharacterAndCombatTests.cs), [session](../../backend/Ashenfall.Tests/GameSessionTests.cs), [synchronization](../../backend/Ashenfall.Tests/EquipmentSynchronizationTests.cs), [equipment transport](../../backend/Ashenfall.Tests/EquipmentSetTransportTests.cs), [catalog compatibility](../../backend/Ashenfall.Tests/CatalogInventoryCompatibilityTests.cs), [live character acceptance](../../backend/Ashenfall.Tests/CharacterAcceptance09D2BLiveTests.cs), [physical tests](../../backend/Ashenfall.Tests/PhysicalCombatTests.cs), [synthetic physical gameplay](../../tests/godot/PhysicalCombatValidation.cs) and [inventory GUI](../../tests/godot/InventoryUiValidation.cs). They are reusable regression evidence, **not existing reward/pickup tests**. No tests were run in Phase A.

## 2. Architecture and trust boundary

Keep one pure domain assembly and the current backend as persistence authority. Add bounded reward policy/outcome/admission records to that domain; no Godot or EF types there. A small backend `EncounterRewardService` uses the existing contexts, catalog resolver and transaction pattern. Extend the existing typed client with encounter/reward/pickup methods; do not add another authenticated transport. One Godot encounter coordinator binds durable run/spawn IDs to existing death signals and reconstructs drops from server state. Ground-drop logic owns a replaceable visual child.

The **database is authoritative for registered encounters, issued XP, generated outcomes, unclaimed drops, successful pickup and receipts**. Godot is authoritative only for local combat simulation/presentation in this prototype. The backend validates authenticated ownership, registered spawn identity, eligibility and request consistency; it cannot independently prove that an enemy actually died or where the player stands. Do not call a client death report server-verified combat. No server combat simulator, movement replication or multiplayer authority is proposed.

Commands never accept XP amounts, reward item definitions, quantities, rarity, RNG results or desired reward outcomes from the client. They resolve them from a server-selected, validated policy. Position reporting is explicitly weaker than authoritative movement; see section 7. The local Development/loopback/token gate remains unchanged (`X-Ashenfall-Dev-Token`, not Bearer). Production authentication and a tamper-resistant multiplayer reward authority are outside this milestone.

### Encounter lifecycle and identity

- Backend creates a random `RunId`, bound to the authenticated character, stable adventure key, map revision/manifest, catalog identity and reward-policy version/hash. The manifest registers stable `SpawnKey` values and enemy definition IDs. Scene paths, mesh names, presentation keys and Godot instance IDs are not spawn keys.
- At startup, GET the current run. If absent, explicitly begin one; if present, resume it. A unique current-run index includes both active and completed states. Scene reload, F8, application restart and Retry **do not create a new run**.
- Each spawn has one durable defeat identity `(RunId, SpawnKey)`. Different operation IDs reporting that same defeat cannot grant a second award. A legitimate later run has a different RunId, so a future enemy respawn can award again under the approved repeat policy.
- A run becomes completed when all its registered spawns have confirmed defeats. Completed runs remain current while loot is unclaimed and until explicit advancement; completion alone never starts a successor run.
- Recommended initial repeat rule: explicit **Begin new encounter** is allowed only after all registered enemies are defeated and all generated drops are claimed. Archive the old run and create its successor atomically. No automatic advancement, cooldown or expiry. This repeat/farming policy is a proposal requiring approval.
- On reload, confirmed defeated spawns remain defeated/non-targetable and do not award again; unconfirmed local deaths may respawn. Player position/current HP are not restored by this feature; existing new-encounter initialization remains distinct from refreshing rewards.
- Keep archived run/spawn/outcome identities for idempotency. Never reset a claimed drop or defeat row to enable a replay. New encounters use new identities.

## 3. Proposed reward policy and balance decisions

**Nothing in this table is approved balance or an automatic seed.** The existing active catalog is not queried or modified in this design phase. Historical V3 acceptance identifies `reviewed-initial-physical-v3`; future preparation must verify actual state and stop on differences.

| Proposal for initial normal Guardian encounter | Rationale / approval gate |
| --- | --- |
| **25 XP** per registered defeat | A simple proposed starting reward; there is no existing enemy XP source. Owner must approve or replace it. Existing thresholds/formulas stay unchanged. |
| **One `guardian_sword`, quantity 1, guaranteed** | Reuses an existing nonstackable, one-handed catalog item and equipment path. Resolve its reviewed definition UUID while authoring policy, not from a client name. No new item class, rarity override, affix, weapon stat or combat balance. Owning another sword is valid, not a reason to grant twice or auto-equip. |
| Loot generator `fixed-v1` | Data-driven fixed result is sufficient for the first loop. Store an explicit no-drop result too if an approved policy specifies none. No probabilistic policy is silently enabled. |
| Separate immutable reward-policy manifest | Pins enemy/item definition IDs, source catalog identity/hash, XP and fixed loot specification. Use a new canonical policy hash format/version, not a fabricated V3 hash. |
| Pickup radius **2.0 world units**, vertical tolerance **0.75** | Proposed interaction limits, independent of melee reach and art size. Owner approval required. |
| Capacity **100 owned instances**, including equipped items; one stack is one instance | New proposed inventory rule, not current behavior. See capacity/recovery decision below. Do not truncate existing inventories. |

Current level comes from `DeriveLevel`, not a saved level field. Under the historical two-level fixture, XP 100 plus proposed 25 remains level 2; no level 3 is invented. Test level-up using a disposable synthetic character that crosses an existing threshold. Reuse existing effective-stat calculation; no new attribute formulas. Apply a confirmed new stat baseline without healing current HP, reviving the player or replacing an already captured attack profile. Future attacks may use the accepted new level profile after reconciliation, just as local gear changes already update subsequent attacks.

### Policy provenance and generated outcomes

Keep reward authoring separate from immutable combat catalog content: a policy version references the reviewed catalog release/hash and existing definition UUIDs. Validate all references, stack bounds, XP overflow bounds and supported generator before publishing that policy, then prohibit edits/deletion. The app role reads policies but cannot author/publish them. Select one explicit policy version in trusted encounter configuration; missing/unsupported configuration blocks reward-enabled encounter creation, not a fallback reward.

Policy authoring/publication needs one short transaction locking its draft parent row before reading entries, canonical hashing and draft→published transition. Entry guards take the same parent lock. Hash only the defined schema/generator/catalog identity and ordered gameplay entries, with explicit invariant encoding and test vectors; exclude mutable publication timestamps. Do not equate ordinary JSON serializer output with a canonical hash specification. This is a small new authored-policy boundary, not a second combat catalog or a replacement for the existing publisher.

This avoids a combat-catalog publication or V4 hash just to add rewards. **V3 does not attest the policy.** Outcomes expose both catalog and reward-policy provenance. Normal catalog publication must additionally validate unresolved drop references and supported successor mappings; it must not mutate old policies or outcomes. New runs require an explicitly compatible policy for the selected active catalog. Existing runs retain their frozen policy.

For `fixed-v1`, generated DropId/quantity/source definition and defeat outcome are stored in the same commit as XP; after commit every retry reads them. Do not send provisional outcomes before commit. UUIDs generated in a transaction that rolls back were never delivered as accepted rewards. If random loot is later approved, introduce an explicitly versioned generator and persist its outcomes once; retries must read the stored result before any RNG call. If identical results are required even across uncommitted retries, first persist a server-only run seed and define canonical per-spawn deterministic draws and unbiased sampling. That random extension is **not part of initial fixed-v1 implementation** and cannot be enabled merely by editing a probability value.

### Capacity and recovery

Implement capacity under the same character lock as **all** grant/pickup admission paths, using one required trusted server rule/version. Count existing owned instances, including equipped items. The first pickup creates a separate owned instance; automatic stack merging/splitting is out of scope. Quantity must fit the resolved definition's max_stack. Reject incompatible quantities without splitting, clamping or destroying a drop.

For a finite cap, recommend a minimal explicit **discard unequipped item** action using the existing deletion validations, a confirmation and a durable command receipt. No ground drop is created by discard. Equipped/stale/foreign item deletion is rejected. This is a capacity-recovery dependency requiring owner approval, not a pre-existing UI. A claimed reward remains claimed after its owned item is discarded; it can never be collected again.

If the owner prefers current unbounded inventory, amend that decision and the inventory-full acceptance scope explicitly before implementation. Do not claim an inventory-full test passed against a nonexistent limit. Existing inventories above a subsequently approved cap remain readable/equippable; reject new grants until below capacity, never delete data to fit. Without an approved limit/recovery policy, capacity handling is a Phase B blocker.

## 4. Domain entities, tables and relationships

Prefer six additive tables with existing character/catalog FKs; no separate reward inventory or persistent combat-health model. Names below are proposed, not existing objects or executable DDL.

| Entity/table | Proposed persisted fields and invariants |
| --- | --- |
| `reward_policy_versions` | UUID PK; unique version key; schema/generator version; pinned catalog release/hash/format; policy canonical SHA256; draft/published state and timestamps. Publication validates actual rows. Published policy/content cannot change. Retain referenced policies; no runtime authoring. |
| `reward_policy_entries` | PK `(policy_id, enemy_definition_id)`; XP bigint >= 0; optional fixed item-definition FK and quantity. `fixed-v1` permits either no item/quantity 0 or one existing item/positive quantity; validate quantity <= max_stack and nonstackable quantity 1. Enemy/item must belong to the intended source release. No arbitrary stat/rarity payload. |
| `encounter_runs` | UUID PK; character FK; adventure key, map revision, manifest hash; policy FK/hash; catalog release/hash/format; state active/completed/archived; predecessor run ID; row revision/timestamps. Unique `(id, character_id)` for composite ownership FKs. Partial unique `(character_id, adventure_key)` where state is active or completed. Unique non-null predecessor prevents two successors. Runtime runs are reward-eligible normal mode only; training creates none. |
| `encounter_spawns` | PK `(run_id, spawn_key)`; character ID with composite run FK; explicit unique `(run_id, spawn_key, character_id)` for dependent ownership FKs; immutable enemy-definition FK, logical drop anchor and manifest identity; alive/defeated state; defeat timestamp/identity; XP granted; immutable generated outcome. Single monotonic alive→defeated transition; no respawn/reset within a run. |
| `ground_drops` | UUID PK; explicit unique `(id, character_id)`; composite run/spawn/character FK; unique `(run_id, spawn_key, loot_ordinal)`; immutable source item definition, quantity, position/map revision and policy provenance; unclaimed/claimed state, revision; claim timestamp and granted-item audit identity/outcome. Check all claim fields are absent/present consistently. No public deletion, expiry, transfer or reset. |
| `encounter_operation_receipts` | PK `(character_id, operation_id)`; command kind/schema; canonical request SHA256; bounded immutable outcome JSON; created time. Stores begin/advance/defeat/pickup and approved discard outcomes, including successful natural-key duplicate no-ops. INSERT/SELECT only for runtime; reject same operation ID with different canonical payload or command kind. Separate namespace from unchanged equipment receipts. |

Add nullable `owned_items.source_ground_drop_id`, unique when non-null, with composite FK to `(ground_drop_id, character_id)`. Existing items stay NULL. Make the provenance field immutable with an additive guard, without weakening/replacing the existing owned-item guard. A successful pickup sets it exactly once.

The drop's granted-item UUID is retained **audit identity**, not a restrictive live-item FK: existing legal owned-item deletion must remain possible. The live owned row references the drop. Deferred insert/claim consistency checks verify that a newly claimed drop and its new owned item match at commit; ordinary later deletion does not erase the claim/receipt or permit a second grant. No ON DELETE cascade may erase run/defeat/drop/receipt history. Soft-deleted characters retain inaccessible history; hard-deletion/retention tooling is outside this milestone.

Indexes: current-run lookup; spawns by run/state; drops by character/run/state and definition; receipts by character/operation; policy-entry definition references. Enforce nonempty UUIDs, bounded keys/JSON, finite bounded positions, nonnegative XP, positive quantity/revisions and monotonic lifecycle/immutable fields. Composite FKs must reject cross-character run/spawn/drop/source links even when every individual UUID exists. Aggregate overflow, quantity compatibility and admission remain validated on actual rows inside the command transaction.

## 5. Contracts and complete command sequences

Proposed versioned capability `encounterRewardsVersion=1` is separate from unchanged session contract 2/combat ruleset 2. Add endpoints under the existing development character gate; authenticated subject resolves character, never a request account selector. Example route names are a proposal:

| Endpoint | Request / result |
| --- | --- |
| `GET /encounter/capabilities` | Read-only version-1 capability, rewards enabled/disabled, policy identity and approved interaction/admission limits. Keep these out of the unchanged session contract 2. Training returns disabled; no run creation. |
| `GET /encounter/current?adventureKey=...` | Validated allowlisted adventure key; returns current run/spawns/unclaimed drops and frozen provenance, or 404. Read-only; no automatic creation. |
| `POST /encounter/begin` | OperationId, expected character revision and expected active catalog identity; server chooses manifest/policy. Creates a run or returns a clearly typed existing-current-run no-op. Receipt makes retries stable. |
| `POST /encounter/{runId}/advance` | OperationId, expected revisions and predecessor; explicit new encounter only after completion/no unclaimed loot. Atomically archive predecessor/create successor. |
| `POST /encounter/{runId}/spawns/{spawnKey}/defeat` | OperationId and expected revisions; no XP/item/loot RNG fields. Returns durable defeat result, actual XP delta/total/derived level, resulting character revision and generated drops/provenance. |
| `POST /ground-drops/{dropId}/pickup` | OperationId, expected character/drop revisions, expected active catalog identity and reported player position/map revision. Returns stable claimed outcome, source/granted definition identities and owned item ID. |
| `POST /inventory/{ownedId}/discard` (if finite cap approved) | OperationId and expected character/item revisions. Deletes only an authenticated owner's unequipped item after explicit UI confirmation, through transaction-aware existing validation. |

DTOs must reject unsupported versions, missing/duplicate required fields, unknown extra reward-amount fields and unbounded identifiers/payloads. Preserve existing response contracts/authorization and redirect/proxy protections. Suggested outcomes: 200/201 typed success; 401 authentication; 404 absent/foreign identity; 409 revision/catalog/payload/run-state/capacity conflict; 422 invalid command/range; 503 service unavailable. Return safe stable codes, not provider exceptions or SQL.

Canonical requests include command kind/version, target IDs, expected revisions/catalog and pickup position when applicable, using specified field ordering/numeric encoding. Freeze the exact bytes/operation ID for retry. Replay existing receipts **before** checking today's revision, range or catalog, as current equipment replay does. Return historical command outcomes unchanged; clients must not downgrade newer character state from an old receipt. Fetch a fresh coherent bootstrap for current state.

Authentication, active-character ownership and the server's normal reward capability gate precede receipt access. Replay priority never bypasses training isolation or exposes another character's receipt. New contracts/capabilities belong to the added endpoints; existing gameplay snapshot, inventory and equipment DTO shapes/fingerprints remain compatible.

### Reward sequence

```mermaid
sequenceDiagram
    participant G as Godot encounter coordinator
    participant J as Local pending-command journal
    participant A as Authenticated encounter service
    participant D as PostgreSQL
    G->>J: Atomically store run/spawn/op ID and frozen request (no secrets)
    G->>A: Report registered normal spawn defeat
    A->>D: BEGIN READ COMMITTED; shared catalog lock; character FOR UPDATE
    A->>D: Read receipt, run, spawn, pinned policy and current catalog
    alt Receipt exists
        D-->>A: Original validated outcome
    else Spawn already defeated
        A->>D: Record no-op alias receipt; no XP/drop mutation
    else New eligible defeat
        A->>D: Add checked XP; derive/validate stats; revision +1
        A->>D: Mark defeat; materialize fixed loot; insert receipt
    end
    A->>D: COMMIT
    A-->>G: Confirmed durable outcome
    G->>J: Remove acknowledged entry atomically
    G->>G: Show XP/drop and reconcile baseline without healing
```

### Pickup sequence

```mermaid
sequenceDiagram
    participant G as Godot pickup controller
    participant A as Authenticated encounter service
    participant D as PostgreSQL
    G->>G: Check map and logical range; freeze/journal operation
    G->>A: Pickup drop ID, revisions, catalog and reported position
    A->>D: BEGIN READ COMMITTED; shared catalog lock; character/run/drop locks
    A->>D: Check owned operation receipt before current revisions
    alt Receipt exists
        D-->>A: Original validated outcome
        A->>D: COMMIT
        A-->>G: Replay exact outcome
    else No receipt
        A->>D: Verify ownership, normal capability and drop state
        alt Already claimed by this character
            A->>D: Record no-op alias receipt; retain original item outcome
            A->>D: COMMIT
            A-->>G: Already-claimed outcome; no new item
        else Invalid range, capacity or catalog mapping
            A->>D: ROLLBACK; leave drop unchanged
            A-->>G: Visible definitive rejection; drop remains
        else Admitted pickup
            A->>D: Insert owned item using active compatible definition and source drop
            A->>D: Mark claimed; character revision +1; insert receipt
            A->>D: COMMIT
            A-->>G: Confirmed item/outcome
            G->>G: Remove world marker; refresh inventory; equip only by user action
        end
    end
```

These are proposed sequences, not test results. A failed operation does not leave a success receipt. A successful natural-key duplicate can append a receipt without modifying XP/items/character revision.

## 6. Transaction, consistency and failure design

Use the existing command synchronization: one **READ COMMITTED** transaction/DbContext/connection; shared catalog advisory lock first, then character row, run, spawn/drop rows in stable key order, then owned-item rows. Publication takes its existing exclusive catalog lock. Reuse bounded lock/statement timeouts and existing effective-catalog validation. Do not validate on one connection and commit on another. Published reward policies/manifests are immutable; no mutable in-memory policy may override a pinned version.

Total capacity is an application admission rule evaluated under that character lock on every supported item-grant path, not an invalid cross-row SQL CHECK. Ordinary database quantity/ownership/uniqueness constraints still apply. Direct administrative SQL is not a player inventory API and is not authorized by this design.

Defeat commits XP increment, character revision, defeat identity, loot outcome and receipt together. Validate XP addition with checked bigint arithmetic and the existing rules; allocations/class/equipment remain unchanged. Pickup commits new owned item, provenance, claimed drop, character revision and receipt together; no auto-equip. Discard, if approved, commits deletion/revision/receipt together. No nested independent service commit, broad compensation DELETE or background best-effort grant is acceptable.

Concurrent operations for a character serialize on its row lock, including capacity counts. Concurrent duplicate requests replay the first receipt. Different IDs for the same defeat/drop read its durable natural-key outcome and do not grant again. A foreign character cannot obtain/replay the result through supplied IDs. Constraint failures roll back the entire operation. Unique source-drop provenance plus immutable claim/receipt state prevents a second owned item, including after legitimate item deletion.

| Failure/event | Required behavior |
| --- | --- |
| Duplicate death signals/requests | Same run/spawn returns one award; extra successful operations are receipt-only no-ops. No revision inflation from duplicate awards. |
| Timeout/disconnect after possible commit | Keep the exact pending request; retry it. Existing receipt is decisive. Never generate a new operation or reroll merely because a response was lost. |
| Definitive revision conflict | Nothing for that request committed. Resolve pending gear/current baseline, then issue a new operation with current revisions; natural defeat/drop key still prevents duplication. Do not edit an unresolved request in place. |
| HTTP 404 from an ordinary status read | Not proof that an in-flight write cannot commit. Resolve by replaying the frozen command, not speculative regrant/rebase. |
| Inventory full/stack incompatibility | No owned item, claim or success receipt; no XP reversal. Drop remains visible/unclaimed across reload. Free capacity through approved discard, then use a new pickup operation. |
| Partial DB failure, deadlock or lock timeout | Entire current transaction rolls back; report bounded retryable error. No secondary connection or partial reward survives. After uncertain commit, retry original idempotent command. |
| Crash before local intent is journaled | No durable defeat was accepted; the server's alive spawn can reappear. This is not a full combat-state save. Do not claim exactly-once delivery of an unrecorded local event. |
| Crash after journaling/before acknowledgement | Restart reads bounded journal and server current run; replay exact requests. Never accept journaled XP/item results as authority. |
| Scene reload/logout/restart | Resume current run and reconstruct confirmed dead spawns/unclaimed drops. Do not create a new run or clear pending outcomes. |
| Catalog publication while command waits | Shared publication lock and active hash check prevent mixed reads. For new pickups, require explicit compatible successor resolution; otherwise leave the drop unclaimed. |

Use a small bounded `user://` pending-command journal for reward/pickup delivery hints, not a second world save. Store only character/run/spawn/drop/op IDs, canonical request/version and endpoint identity; no tokens, passwords or accepted outcome authority. Write temporary file then atomic replace, validate bounds/schema on read and quarantine corrupt entries visibly. Partition by explicit configured character/server identity; never replay another character's journal. Existing equipment retries remain in their current coordinator.

Serialize cross-feature persistence at the **session** boundary: bank or resolve equipment's in-flight operation before reward/pickup writes, using a small shared async command gate and existing reconciliation. This must not lock movement/combat or discard pending gear. Local later gear intents can queue during a reward request; adopt the authoritative new baseline then revalidate/reapply them, or show an explicit conflict. Do not call existing whole-session reinitialization while `CanReinitialize` is false. Preserve current HP/death and immutable committed offense on refresh. Return to the ordinary coherent bootstrap rather than adding a second stat calculator.

## 7. Ground-drop lifecycle, range and catalog compatibility

Initial drop position is the registered **logical spawn anchor**, not an unvalidated client corpse coordinate. That anchor lives in the versioned encounter manifest and is checked against map bounds and a reachable placement during authoring. This is an explicit prototype choice for approval; precise moving-corpse placement can be designed later. World markers have stable DropId, map/run identity and quantity; the backend stores the anchor. Presentation may add a visual height offset without changing pickup distance.

Left-click a ground-drop collider to approach using navigation, then request pickup when within the approved logical radius/tolerance. Consume the click before ground/attack picking. WASD/terrain click cancels approach; timeout/unreachable drop cancels safely. Inventory modal suppresses interaction; opening it does not trigger a pickup/attack. No movement lock, special damage immunity or auto-pickup at arbitrary distance. Do not remove the marker until a confirmed claim; pending/rejected/offline state remains visible. Reuse stable collision proxies and existing camera/world-pick ordering.

Godot validates actual local range. The backend validates finite/bounded **reported** player position, map revision and distance to the stored drop anchor. It has no authoritative player-position store, so forged local reports cannot be excluded. Owner must accept this explicit single-player trust boundary before implementation; stronger range proof needs a future authoritative movement/combat host, not a fabricated security claim.

Uncollected loot has **no automatic expiry** in the first version. Scene changes and logout hide its visual only; application restart restores it from the same current run when that map is loaded. It is not teleported into inventory. Explicit run advancement is blocked until all drops are claimed; full inventory therefore needs the approved recovery path. Deleting a visual or resetting a scene never deletes a database drop. Character soft-delete prevents access but retains history. Any later expiry/abandon/cleanup policy needs separate approval and cannot silently destroy loot.

Frozen drop source definitions may become retired. Existing owned-item INSERT guards prohibit granting them directly. At pickup, use existing **explicit** historical item successor resolution into the active published catalog, validate code/category/slot/handedness/stack compatibility and current quantity, and create the new owned instance with that active definition. Retain original source definition/policy/catalog IDs on the drop and both source/granted identities in the receipt. No name matching or arbitrary fallback. Require the client's expected active hash so a changed effective definition is reviewed/refreshed before a new claim, rather than silently substituting modifiers. Missing/ambiguous/incompatible mapping leaves the drop intact.

Extend publication preflight to unresolved drop definition/quantity references. Preserve all old mappings and historical definitions. Existing runs retain enemy/policy identity; published policy content does not change just because the active combat catalog changes. Block new runs on unsupported policy/catalog combinations, and never modify a run to force compatibility.

## 8. Training isolation and replaceable visuals

Freeze preview mode for the encounter. Training must create **no reward run, defeat award, drop, reward receipt or pickup**. The preview does not bind reward death listeners or replay normal pending reward journals while training; it keeps its existing HP100000/diagnostics and ordinary authorized equipment saves.

Defense in depth: proposed normal API startup requires explicit `ASHENFALL_REWARDS_ENABLED=1`; default is disabled. A training launcher always forces it to 0 for its owned API and restores the previous process environment on every outcome. The backend checks this at both endpoint/service boundaries for begin, advance, defeat and pickup, even if a normal RunId is supplied. Capability reporting exposes rewards-disabled state. This prevents accidental persistent rewards through the supported training workflow; a boolean sent by a client is not authority. A user controlling the machine and deliberately using a separate normal API remains inside the documented local trust limitation, not a solved multiplayer anti-cheat problem.

Use a simple replaceable mesh/icon child for the drop marker and an independent collider/logical position. No skeleton/animation/material names enter policy, IDs, pickup rules or receipts. Reuse the inventory window after confirmation. The only necessary new scene contract is a configurable presentation child/anchor; inspect and document any path assumption. Importing a later Blender/glTF/GLB marker must not require domain or migration changes. No graphical overhaul or art-derived collision is included.

## 9. Forward migration and rollback proposal

No SQL file is created/executed in Phase A. Proposed future reviewed test migration: `EncounterRewards09D4.Test.sql` (name not an existing artifact).

1. Before authorized execution, verify PostgreSQL 18, exact `ashenfall_09b3_test`, loopback:5432, independently pinned cluster `7708337984335018212`, admin identity, quiescence, existing schema/migration markers, all expected guard definitions and actual catalog/character fingerprints. Historical expected identities are not fresh evidence. Stop on any difference; never connect to `ashenfall_dev`, rebuild or reset data to force a baseline.
2. Obtain a fresh private verified backup/schema export and preservation evidence. Review DDL lock duration, disk space and active clients. No automatic migration at normal API startup.
3. In a bounded DDL transaction, create policy tables before run/spawn/drop/receipt dependencies; add ownership unique keys/FKs and indexes; add nullable owned-item provenance plus its unique/composite FK/immutability and deferred consistency guards. New tables are initially empty. Use ordinary indexes under approved quiescence for this small isolated database; do not invent concurrent-index syntax inside a transaction.
4. Add a distinct reviewed migration marker consistent with existing history conventions; do not rewrite old EF/physical markers or catalog trigger bodies. Keep all existing constraints enabled. Ensure table creation failure rolls back new DDL/marker together.
5. Revoke PUBLIC access to new objects. App gets policy SELECT only; minimal runtime SELECT/INSERT and lifecycle UPDATE, receipt SELECT/INSERT only; no policy DML, broad runtime DELETE, schema CREATE, superuser or global role changes. Dedicated reviewed authoring path uses existing authorized identities with database-local grants only. Set secure search paths for any new trigger functions; no trigger bypass or broad SECURITY DEFINER mutation API.
6. Separately validate/publish the explicitly approved reward policy using real canonical policy hash and existing catalog definitions. This is new reward-policy data, **not** replacement of the active V3 catalog. No default seed or policy publication on API startup.
7. Verify new object definitions/grants/FKs/guards, existing data/schema fingerprints, unchanged active combat hashes and untouched original character/inventory/receipts. Then enable only approved isolated integration fixtures.

Existing rows need no backfill beyond the nullable provenance column. Existing characters have no run until explicit begin. Old clients/routes/session contracts continue working with rewards disabled. Above-cap existing inventories are preserved. Future schema review must compare expected constraints with actual emitted SQL and test the original character before/after without mutation.

Rollback before feature data: disable reward commands and use separately reviewed reverse DDL in dependency order, only after asserting every new policy/run/drop/receipt table is empty (including no published policy) and every owned provenance value is NULL. Never automatically drop new tables after partial/uncertain execution.

Rollback after rewards/pickups exist: **disable new writes and retain additive schema/data**. Do not delete receipts, subtract XP, delete granted items or reactivate old policies/catalogs as a rollback. A full backup restore would overwrite legitimate equipment changes and is not authorized by this design. Any compensating gameplay correction requires separate reviewed operations and identities. Exact synthetic fixture cleanup is possible only for its recorded IDs and verified dependency counts under future test authorization, not the owner's character. Immutable policy fixtures may need retention; do not weaken guards to remove them.

## 10. Implementation work packages and order

| Order | Work package | Exit evidence |
| --- | --- | --- |
| 1 | Approve decisions, request/outcome versions, map/spawn manifest, fixed policy values, capacity/recovery, training and trust boundaries | Written owner sign-off; no silent defaults |
| 2 | Shared immutable DTOs/validation, canonical request/policy hashing and pure reward/admission rules using current progression/stack code | Deterministic unit tests; no infrastructure dependency |
| 3 | Reviewed additive schema/EF mappings and least-privilege design; no execution until separately authorized | Static SQL/object/rollback tests, original schema compatibility |
| 4 | Transaction-aware encounter/reward/pickup/approved discard service, receipts and pending-drop publication compatibility | Atomicity, replay, ownership and concurrency tests; no duplicate inventory service |
| 5 | Extend existing typed client and InventorySession command reconciliation; bounded local pending journal | Synthetic transport/restart/lost-ack tests; redirect protections unchanged |
| 6 | Existing preview death binding, drop marker/navigation/pickup, XP/status feedback, recovery action and training gates | Complete offline synthetic gameplay loop; no combat/art redesign |
| 7 | Separately approved policy provisioning/migration and isolated PostgreSQL/TCP acceptance | Verified target/backup, actual transaction/cleanup/preservation evidence |
| 8 | Owner normal gameplay/reload/error acceptance, documentation and closure review | Complete loop accepted; no automatic milestone advance |

Overall complexity: **HIGH relative to C.4**, owing to identity/atomicity/retry and cross-feature reconciliation, not the placeholder drop. Build this single-enemy slice before multiple loot tables/maps. No fixed delivery date is defensible before the policy/capacity/authority decisions are approved.

## 11. Automated and manual acceptance

New tests required (none exist yet):

- **Reward/XP:** valid registered normal defeat awards approved XP exactly once; natural-key duplicates and exact request replay; altered payload/operation kind rejected; correct derived level/allocations/overflow handling; XP changes do not replace captured offense, heal current HP or resurrect death.
- **Loot:** exact fixed-v1 definition/quantity/provenance; unsupported generator rejected; first committed DropId/outcome retained across retries/restarts; any later random generator must prove no reroll after commit and deterministic seeded behavior if that stronger contract is adopted.
- **Pickup:** local approach/range/vertical/map checks; foreign/not-found drop; finite position bounds; no claim through UI modal; current successor mapping/slot/max_stack/quantity integrity; concurrent same/different operation IDs yield one owned item; replay after that item is equipped or discarded cannot create another.
- **Capacity:** full inventory with equipped rows counted; below-cap admission; above-cap grandfathering; rejected claim remains uncollected after reload; approved discard rejects equipped/stale/foreign items and frees capacity atomically. No automatic data loss or unwanted stack merge.
- **Transactions:** failures between XP/defeat/drop/receipt writes and between owned insertion/claim/receipt all roll back; lost response after commit replays; publication shared/exclusive lock consistency; revision races with equipment saves; bounded lock failures; no secondary connection commits.
- **Resume:** crash before journal, after journal, before commit and after commit; truncated/corrupt journal; current run identity survives F8, scene reload and restart; old outcome cannot downgrade newer character state; explicit advancement produces a new eligible run while replaying an old defeat never re-awards.
- **Isolation:** unauthorized token/nonlocal/production absence; same operation UUID on another character cannot access outcome; all composite FKs reject foreign links; training disables every reward route/service and journal replay while normal equipment/diagnostics still work; no tokens in journal/logs.
- **Migrations:** empty forward application, failure rollback, backward-compatible old rows/clients, receipt/provenance immutability, policy hash/guards/permissions, actual owned-insert published-definition guard and mapped pickup, unused-only reverse proposal, preservation of original tables/hashes.

Reuse existing rules/session, catalog compatibility, equipment synchronization/transport/security tests. Extend [PhysicalCombatValidation](../../tests/godot/PhysicalCombatValidation.cs), [InventoryUiValidation](../../tests/godot/InventoryUiValidation.cs) and an explicit synthetic reward server fixture rather than starting the real API for offline tests. Run existing approach/movement/physical combat/health/Guardian/standalone harnesses at supported 30/60/120 physics rates. Future live tests need explicit isolated opt-ins, private evidence, scoped fixture IDs and before/after fingerprints; rollback-only tests cannot prove a committed lost-response/restart scenario, so approve and clean a dedicated committed synthetic fixture separately. No such execution is authorized now.

Owner manual acceptance, after implementation and separate environment approval:

1. Normal mode, training off: enter/resume the registered encounter, confirm accepted combat, defeat the Guardian, see one approved XP update and one replaceable ground drop at its documented anchor.
2. Walk/click to the drop; test outside/inside range and modal input suppression. Pick it up, confirm inventory quantity/identity/saved revision, equip explicitly, and verify authoritative stats with current HP preserved.
3. Repeated click/retry and two concurrent pickup attempts create one item. Reload/F8/restart before pickup restores the same drop; after pickup it does not reappear. Repeat old death/operation IDs: no additional XP/loot.
4. Use a disposable full-inventory fixture: pickup fails visibly without removing the marker, reload retains it, approved discard frees space, and one new pickup succeeds. Do not fill or delete the owner's real manual inventory for this test.
5. Disconnect before request, during save and after a committed response is lost; restart and reconcile. Confirm stable outcomes, no duplication/reroll, no lost confirmed item, no healing and no overwritten pending equipment.
6. Complete/collect the run, explicitly begin a legitimate new one, and verify new identities/rewards. A mere scene reload must not behave as new-run creation.
7. Training: diagnostics and HP override still work, but no reward registration, XP, drop, receipt or pickup is persisted even when attempting a normal run/drop ID against that training API. Normal standalone demo stays offline and unchanged.

## 12. Risks, owner decisions and Phase A outcome

Owner decisions required before implementation:

1. Approve/replace proposed **25 XP + one existing guardian_sword** and fixed-v1, with no rarity/stat/affix change.
2. Approve separate immutable reward-policy provenance and initial catalog pin rather than modifying published V3.
3. Approve durable current-run/registered-spawn identities, explicit repeat eligibility, and no new run on reload.
4. Approve no drop expiry, retention across logout/restart, and blocking advancement while drops remain.
5. Approve spawn-anchor placement and **2.0/0.75** pickup limits, accepting reported-position validation as a local prototype limitation.
6. Approve the **100-instance cap plus minimal unequipped discard recovery**, or explicitly revise that requirement; do not silently introduce finite capacity.
7. Approve server-disabled training rewards and explicit normal capability enablement; no claim of hostile-client anti-cheat.
8. Approve current-HP-preserving level/stat reconciliation and ordered interaction with pending gear saves.
9. Approve the six-table/additive-provenance schema direction, new receipt/contract versions and bounded local pending journal; review exact SQL before future execution.
10. Separately authorize the implementation phase and, later, narrowly scoped migration/policy/live-test writes to the isolated database. Existing owner character mutation is not implied.

Principal risks are fake local defeat/position reports, duplicate farming through incorrect run creation, transactional grant reuse, stale drop mappings, pending-gear revision conflicts, capacity dead ends, loss of a pre-journal local death, and destructive receipt cleanup. The design addresses supported workflow integrity; its stated local trust/crash boundaries remain real. Rewards, pickup and capacity are new features with no current acceptance evidence.

**Phase A result: proposal ready for owner review.** Implementation is blocked by unapproved policy/capacity/lifecycle/schema decisions, not by an encountered runtime failure. No database or policy operation was attempted, and none is described as execution-policy blocked. Only this design report is created; all existing rules, reports, source, scenes, tests and working-tree changes are preserved. Appropriate checks are local documentation links/sections/fences, unchanged existing-file hashes and read-only diff integrity. No build or runtime test is warranted for a design-only document.

Actual Phase A checks: **37 local links resolved, 12 numbered sections present, two sequence diagrams structurally checked**, balanced fences, no trailing whitespace/conflict markers, and `git diff --check` passed. SHA256 comparison of **447 existing source/test/scene/resource/document files found zero changes or removals**; the only added checked file is this report. Diagrams were not rendered, and no new runtime, database or automated gameplay pass count is claimed.

Stop here for owner approval. Do not implement 09D.4 Phase B, publish a reward policy, execute migrations or begin another milestone from this proposal.
