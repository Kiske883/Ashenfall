# 09D.3B.1 — game session architecture and shared domain rules

Date: 2026-11-28. **Static architecture audit; implementation is not authorized
by this report.** The only repository change made for this task is this file.
No builds, tests, backend processes, SQL, database connections, dependency
installation or Git operations were performed. Neither database nor the manual
character/inventory was accessed. Branch identity was supplied by the owner and
was not independently checked through Git.

## 1. Executive summary and decision

The concern is partly correct: inventory presentation and equipment acceptance
depend on backend round trips. **Combat already executes locally in memory,
without HTTP or PostgreSQL per attack or received hit.** Async persistence is
not a fix for an observed blocking database call inside the attack loop. The
actual changes required are local inventory reads, a coherent session model,
live profile changes and a clearly defined synchronization/authority contract.

Recommend a small local session authority for the current single-player
prototype, using shared pure rules and immutable catalog inputs. Equipment
commands update that session atomically at a simulation boundary. A separate,
ordered persistence adapter confirms durable equipment state asynchronously.
Preserve existing backend validation and transactions; do not send client-
calculated effective statistics as authoritative database values. Do not build
an actor cluster, event-sourced platform, message broker or dedicated server now.

This is **Option C with a local, explicitly untrusted development authority,
Option B relative to the database, and explicit checkpoint reconciliation**.
Calling it C does not eliminate optimistic divergence: a local process cannot
make its state authoritative to a future trusted multiplayer service by naming
it an authority. Its immediate offline changes may subsequently be rejected.

**GO for the proposed direction; NO-GO for implementing 09D.3B.2/3 until the
owner approves the numbered decisions in section 19.** The blockers are policy
and contract gaps, not a demonstrated inability to implement the design.
In particular, zero database waiting, immediate offline changes, immediate
durability, unconstrained concurrent writers and secure authoritative outcomes
cannot all be guaranteed together. This recommendation sacrifices immediate
durability of unacknowledged single-player changes, not database consistency.

Reported prior regression: 171 passed, 0 failed, 17 database-dependent tests
skipped in the 09D.3/09D.3A reports. The owner now reports successful manual
movement, combat and persistent equipment acceptance. Those are historical and
owner-provided evidence, **not tests repeated by this audit**.

## 2. Confirmed current architecture and component inventory

References below are source paths/starting line numbers at audit time. A method
can span multiple lines. Paths are relative to the repository root.

| Component and source | Current responsibility and dependencies | Reuse and limitation |
| --- | --- | --- |
| `scripts/characters/CharacterPersistencePreview.cs:27`, `_Ready`, `LoadAsync` (:61), `OnInventoryModal` (:54) | Owns HTTP client, cancellation, inventory session and world creation. Auto-loads a snapshot into a playable preparation world; creates a new encounter after another snapshot. Depends on Godot, transport, inventory and combat nodes. | Keep the working composition/scene boundary. It currently combines orchestration, UI, networking and actor configuration; it is not a reusable game authority. |
| `scenes/world/CharacterPersistencePreview.tscn:1`, `AdventureScene` | Wrapper references `AshenfallDwarfPlayableDemo.tscn`; no alternate map. | Preserve it and the corrected visible preparation world. |
| `scripts/inventory/InventorySession.cs:11`, `RefreshAsync` (:26), `ChangeAsync` (:44) | Owns last confirmed HTTP view, Busy/Stale flags and one-operation gate. No Godot/DB dependency. | Useful persistence adapter behavior. Despite its name, not active gameplay state, a queue, journal or session authority. |
| `scripts/ui/InventoryWindow.cs:35`, `_Ready`, `SetOpen` (:82), `Render` (:106), `SetEncounterStarted` (:79) | Builds the grid/equipment/statistics modal, starts refresh on open and calls session commands. Godot controls/theme and session. | Keep presentation and gestures; replace where it obtains state. Current encounter policy explicitly denies mutations and pauses the world. |
| `scripts/ui/InventoryItemSlot.cs:16`, `SetItem`, `_GuiInput` (:23), drag/drop overrides | Cached tooltip, vector marks, rarity, owned-ID commands and drop hints. | Reuse UI; hints are not the trusted validation boundary. No HTTP is required merely to inspect a loaded item. |
| `scripts/inventory/InventoryView.cs:11`, DTOs, `Decode` (:24), `Validate` (:51), `InventoryPresentation` (:84) | Typed aggregate decoding, coherence/bounds checks, tooltips. System.Text.Json only. | Preserve protocol protection. Presentation and rule hints are mixed with DTOs; not sufficient calculation inputs. |
| `scripts/characters/PersistedCharacterClient.cs:25`, `CreateHttpClient`, `LoadSnapshotAsync` (:33), `LoadAsync` (:93) | Explicit loopback HTTP, private dev header, five-second cancellation, bounded body and schema/identity validation. | Reuse transport. Client owns no DB. V2 hash is checked for format here, not recomputed over a complete V2 catalog. |
| `scripts/characters/PersistedCharacterClient.Inventory.cs:26`, `LoadInventoryAsync`, `EquipAsync` (:32), `UnequipAsync` (:39), `InventoryRequest` (:45) | GET aggregate; PUT equip; DELETE unequip; redirect/status/size/timeout protection. | Preserve security. Expected character ID is checked locally; equipment wire requests select the server's active account character, not an explicit session/character envelope. |
| `backend/Ashenfall.Api/Characters/CharacterEndpoints.cs:18`, route registration and handlers | Development/enablement/subject/loopback/token gate; resolves identity server-side. Maps snapshot (:39), inventory-view, equipment and save routes. | Preserve ownership boundary. No production auth, session ownership lease or idempotent equipment operation protocol exists. |
| `backend/Ashenfall.Api/Characters/CharacterService.cs:14`, constructor and services | Account/character creation, save/allocation (:64), read stats (:100), aggregate (:113), trusted grant/quantity/delete (:134–175), equip (:201), unequip (:225). EF/Npgsql and catalog view. | Keep transaction/ownership/revision orchestration. Do not move this DB service into Godot. It takes a legacy catalog context argument but operation queries now use its character context. |
| `backend/Ashenfall.Api/Characters/CharacterCatalogCommands.cs:8`, `Revision`, `Quantity`, `Equip` | Pure proposed-state validation using catalog, owned rows and equipment. | Strong reuse candidate; `Revision` throws an EF concurrency exception, and its inputs use persistence row types. Those dependencies need adapters for a pure library. |
| `backend/Ashenfall.Api/Characters/CharacterRules.cs:11`, combat calculation; progression (:39–81), equipment (:92), stats (:105) | Decimal arithmetic, allocation, level selection, slot/hands/stack constraints and modifier aggregation. Inputs include row types. | Reuse algorithms and tests, not a rewritten Godot formula. File itself has no DB calls, but referenced row classes reside in the EF context source. |
| `backend/Ashenfall.Api/Characters/ActiveCatalogReader.cs:12`, `LoadAsync` | Requires caller transaction; loads active/historical catalog, rules/modifiers/mappings and verifies V1/V2 hashes. EF/raw async SQL. | Reuse backend loading/integrity. It is active-release-only, not a retained session resolver; loads all historical classes/items/releases per operation. |
| `backend/Ashenfall.Api/Characters/EffectiveCharacterCatalog.cs:15`, `Validate`, `ResolveClass` (:21), `ResolveItem` (:27), `Calculate` (:49), `Snapshot` (:80) | Detached resolution, effective calculations and snapshot creation. Catalog value/entity objects and CharacterRules. | Useful domain boundary, but API/persistence types and mutable nested models prevent simply sharing the existing assembly. Rehashing/full-view work is not desirable per equipment tick. |
| `backend/Ashenfall.Api/Characters/GameplaySnapshotV2Reader.cs:10`, `ReadAsync` | Active view + identity/character/equipment in read-only REPEATABLE READ, then effective V2 response. | Preserve coherent read. Its lifetime is one transaction, not a game session. |
| `backend/Ashenfall.Api/Characters/GameplaySnapshotV2Factory.cs:6`, V2 records/`Create` | Delegates to EffectiveCharacterCatalog, retains historical class ID and release provenance. | Retain Gameplay Snapshot V2 compatibility. It returns results, not base inputs for arbitrary local reevaluation. |
| `backend/Ashenfall.Api/Characters/CharacterGameplaySnapshot.cs`, legacy reader/factory | Explicit V1 endpoint fallback. | Keep compatibility separate; do not silently synthesize V2/session capabilities from V1. |
| `backend/Ashenfall.Api/Characters/CharacterInventoryView.cs:17`, `Create` | Coherent owned/effective item DTOs, applied modifiers, stats and nested V2 snapshot; ownership and compatibility checks. | Reuse DTO concepts and backend calculation. Filters modifier codes and omits class base inputs, XP/allocations and progression rules. |
| `backend/Ashenfall.Api/Characters/CatalogInventoryCompatibility.cs:8`, `Validate`; `CatalogClassTransition.cs:8`, `Resolve` | Explicit historical mappings, compatible category/slot/hands/stack and all owned quantities/equipment. | Retain; do not replace with name matching. Current equality of historical/active max_stack and handedness is intentionally stricter than quantity-only acceptance. |
| `backend/Ashenfall.Api/Catalog/Services/CatalogPublicationSynchronization.cs:11`, `BeginCommandAsync` | Async transaction, shared publication advisory lock, eight-second lock timeout before character row lock. | Reuse persistence-side synchronization; never hold this lock for an entire game session. |
| `backend/Ashenfall.CatalogPublisher/V2CatalogPublication.cs:14,33`, publication entry points | Exclusive advisory/table locks, candidate/hash/reference validation, atomic retirement/activation, rollback. | Preserve unchanged. This implementation is explicitly restricted to the verified test database/admin identity; it is not a general production session service. |
| `backend/Ashenfall.Api/Catalog/Services/CombatCatalogHashV2.cs:20`, `Compute` | Canonical V1 content + combat/progression/modifiers/class and item links. | Preserve format and semantics. SHA-256 is integrity metadata, not client authentication or a proof for an arbitrary filtered payload. |
| `scripts/combat/PlayerMeleeController.cs:129`, `BeginAttack`, `_PhysicsProcess` (:145), `InterruptAttack` (:234) | Target/approach, per-attack duration/impact clock, movement cancellation, one impact sequence. Godot physics/input. | Keep scheduler and targeting. It captures timing/target, not the offensive profile. |
| `scripts/combat/MeleeDamageController.cs:17`, `ConfigureAuthoritativeDamage`, `TryApplyImpact` (:51) | Sets encounter profile before tree entry; validates sequence/range/target, rolls damage and applies health once. | Preserve hit validation. Configuration after tree entry throws; live equipment cannot use this setter unchanged. Current profile is read at impact, not captured by attack ID. |
| `scripts/combat/CombatDamageCalculator.cs:8`, RNG seam/`Calculate` | Pure inclusive range roll, strict chance boundary, critical multiplier and rounding. | Already engine-independent and compiled into backend tests. Share once; it is hit resolution, distinct from effective-stat calculation. Armor/cycle values are carried but not applied as gameplay rules. |
| `scripts/combat/HealthComponent.cs:16`, max setter, `_Ready` (:33), `ApplyDamage` (:41) | Current HP/max HP and signals; Godot node. | Max setter already avoids healing and clamps downward; `_Ready` fills health. Do not recreate it on equipment changes. Current HP is not persisted. |
| `scripts/combat/EnemyMeleeDamageController.cs`, `OnAttackExecuted`/`_PhysicsProcess`; `scripts/enemies/EnemyController.cs` | Delayed local Guardian hit and AI windup/recovery. | Keep local simulation; no HTTP/DB. New inventory policy must not pause these. |
| `scripts/characters/PlayerDefeatController.cs:37`, `OnDied`; `scripts/ui/PlayerHealthHud.cs:15`, `_Ready`; `scripts/world/AdventureCombatFeedback.cs:47`, subscriptions | Defeat latching/input shutdown, health observer, numbers/critical color. | Preserve signals and applied-damage events; never infer a critical from its amount or revive through recalculation. |
| `scripts/catalog/CatalogRuntime.cs:30`, `_Ready`; `CatalogService.cs:25`, `ReloadAsync`; `CatalogAdventureBootstrap.cs`, `StartAdventure`/`Apply` | Separate optional V1 catalog client/cache and catalog-driven adventure. Explicit endpoint only, validated atomic replacement, encounter pinning. | Preserve standalone isolation. This cache is not the persisted V2 session catalog or an interchangeable rules provider. |

## 3. Current execution paths and sequence diagrams

### Current UI and equipment path

```mermaid
sequenceDiagram
    participant U as Player
    participant W as InventoryWindow
    participant S as InventorySession
    participant H as HTTP client
    participant A as CharacterService
    participant D as PostgreSQL
    U->>W: I
    W->>W: Show cached cells; pause adventure
    W->>S: RefreshAsync
    S->>H: GET inventory-view
    H->>A: Authenticated local request
    A->>D: Read-only REPEATABLE READ; catalog and aggregate
    D-->>A: Coherent state
    A-->>S: Validated aggregate
    S-->>W: Confirmed view; render
    U->>W: Right-click or drop (preparation only)
    W->>S: ChangeAsync
    S->>H: PUT equipment / DELETE equipment/slot
    H->>A: expectedRevision
    A->>D: Shared publication lock; character FOR UPDATE
    A->>A: Resolve active catalog; validate proposed equipment/stats
    A->>D: Save equipment and character revision; commit
    A-->>S: 204
    S->>H: GET inventory-view
    H->>A: Read committed result in a new read transaction
    A-->>S: New coherent aggregate
    S-->>W: Publish confirmed UI state
```

| Action | Actual waits, authority and behavior |
| --- | --- |
| Open inventory | `SetOpen(true)` renders cached state immediately and starts GET if not Busy. Refresh marks Busy, disabling commands until completion. Opening also deliberately disables the adventure process mode. It is not a synchronous HTTP freeze. |
| Inspect/hover item | Tooltip comes from the loaded item; no extra HTTP, DB lookup or calculation request. |
| Equip 1H weapon | Client hints, PUT with owned ID/slot/revision, server ownership + mapped rules, row update/insert, character revision +1, 204, GET confirmation. No optimistic gameplay update. |
| Equip 2H weapon | Same path, but occupied off hand rejects locally/server-side. Currently the player must unequip shield first. There is no atomic two-slot switch command. |
| Equip shield | Same path to off_hand; rejected while a two-handed main hand is equipped. |
| Unequip | DELETE slot + expectedRevision, validates remaining effective state, removes equipment row, increments character revision, then GET. Owned item remains. |
| Refresh stats | Inventory refresh includes effective stats and nested V2 snapshot in one response. `/stats` and `/gameplay-snapshot` also exist, but are not extra requests inside `ChangeAsync`. No active encounter reconfiguration follows UI refresh. |
| Enter encounter | Fresh GET snapshot; instantiate/configure before AddChild; replace preparation world only on success. Inventory becomes read-only; snapshot remains pinned. |

A normal successful single-slot mutation therefore adds **one write request and
one read request**, beyond the GET used to open/refresh. A shield-to-2H change
currently requires two separately confirmed mutations, each with its own GET.
Conflict handling issues a GET without replaying the mutation. Failed refresh
after a successful write can leave the UI stale while the database has changed.

### Current combat path

```mermaid
sequenceDiagram
    participant U as Player/input
    participant M as PlayerMeleeController
    participant V as Animation presentation
    participant C as MeleeDamageController
    participant T as Target health
    U->>M: Attack command / target approach
    M->>M: BeginAttack; capture target, duration, impact time, sequence
    M->>V: AttackStarted(sequence)
    loop Physics ticks
        M->>M: Movement interrupt or advance attack clock
    end
    M->>C: AttackImpact(target, sequence)
    C->>C: Validate current sequence, range, line of sight and alive target
    C->>C: Read encounter profile; RNG normal/critical roll
    C->>T: ApplyDamage
    T-->>C: Health changed / possible death
    C->>V: Applied damage + critical flag (yellow number if critical)
    Note over M,T: No HTTP or database operation on this path
```

Normal and critical attacks use the same path; only the controlled random result
and critical multiplier change. Guardian damage originates from AI execution,
waits `ImpactDelay` in physics ticks, validates the committed target/sequence,
then calls player `ApplyDamage`. HP signals update the HUD/defeat controller.
No save of current HP is made.

Source defaults in the current demo: player 1.70 s cycle, 0.94 s impact, remaining
0.76 s recovery; Guardian scene windup 1.20 s, hit 0.10 s after execution,
1.00 s recovery. These are inspected configuration values, not measured latency.

## 4. Latency, coupling and limitations actually identified

1. **Confirmed input/authority delay, not measured network performance:** commands
   wait for two asynchronous HTTP operations before displaying accepted changes.
   Busy rejects further commands instead of queuing them. Inventory opening
   unnecessarily refreshes on every open, including mid-encounter inspection.
2. **Confirmed policy mismatch:** `SetEncounterStarted` denies changes;
   `OnInventoryModal` disables the entire adventure. These were accepted previous
   milestone policies and are now superseded requirements, not evidence of a
   database deadlock. Merely removing both gates would leave stats unchanged.
3. **Missing calculation inputs:** final HP/damage plus item deltas cannot
   reliably reconstruct class base stats, level bonuses, allocations and percent
   stacking. Subtracting currently equipped bonuses is not a valid inverse of
   rounding/clamping. The current DTO cannot support the proposed local rules.
4. **No command durability protocol:** equipment requests have no operation ID,
   receipt, catalog expectation, command sequence or session identity. Same-item
   equip is not a guaranteed no-op; the service still updates revision/timestamp.
   Balance CLI duplicate protection is not equipment endpoint idempotency.
5. **Timeout ambiguity:** client requests have a five-second deadline; supported
   DB commands can wait up to eight seconds for publication locks before other
   work. Cancellation is propagated, but a lost response/cancellation race does
   not prove a committed transaction was rolled back. Existing stale/refresh
   handling is prudent; it is not a durable command receipt.
6. **Catalog mismatch across lifetimes:** per-request active resolution is coherent,
   but it does not preserve the encounter's release across later requests.
   Character revision alone does not detect catalog publication.
7. **Mutable profile constraint:** live configuration currently throws; replacing
   that guard without capturing per-attack offense would create weapon-swap
   exploits between windup and impact. Timing is already captured per attack;
   offense is not.
8. **Domain packaging:** calculation code is mostly pure, but lives in a web/EF
   project and uses persistence types. Referencing that assembly from Godot
   would import inappropriate infrastructure. `CharacterCatalogCommands` also
   exposes an EF-specific exception as a rule result.
9. **Potential costs, not benchmark findings:** every catalog operation reloads
   historical rows and revalidates hashes; UI render recreates all item controls;
   world construction includes synchronous navigation/art initialization. These
   merit measurement, not an assumption that HTTP causes frame-time stalls.

No `.Result`, `.Wait()` or synchronous `GetAwaiter().GetResult()` was found in
the inspected character/inventory/UI/combat C# paths. Transport awaits use
`ConfigureAwait(false)`; Godot orchestration awaits then changes nodes on its
captured engine context. JSON validation, rendering, rule computation and
AddChild/_Ready are synchronous CPU work; an await does not automatically move
all such work off the main thread. No timing, allocation or thread-affinity
benchmark was executed here. No current production failure is inferred merely
from possible future thread races.

## 5. Shared .NET rules: feasibility and boundary

Godot's project targets net8.0 (net9.0 conditionally for Android). API, publisher,
CLI and tests target net8.0. A pure **net8.0 class library** is therefore a
reasonable shared boundary for current desktop development, without targeting
.NET Standard or introducing packages merely for compatibility. Other export
platforms require later build/export validation, not an assumption of support.

Actual project graph:

```text
Godot project -> Godot SDK; currently excludes backend/**/*.cs
API -> ASP.NET Core + EF Core/Npgsql; rules and persistence rows live here
CatalogPublisher -> API
BalanceCli -> CatalogPublisher
Tests -> API + CatalogPublisher + linked Godot pure .cs files
```

No existing compiled assembly provides a clean shared domain dependency.
`CombatDamageCalculator.cs` is already shared with tests by linked source;
`CharacterRules` is not usable that way without its row models. Linked files
are adequate for a tiny transitional pure function, but not a growing session
contract replicated through several compile lists. A library is justified by
two runtime consumers, not by diagram aesthetics.

Proposed dependency direction, names provisional:

```text
Ashenfall.Domain (pure value types/rules; no Godot, EF, Npgsql or HTTP)
    <- Godot session/controller adapters
    <- API entity/catalog adapters and command handlers
    <- Tests; publisher through API or direct pure dependency as needed
```

Extract/adapt **the existing algorithms once**: stat and combat aggregation,
progression/allocation checks, equipment/stack invariants and pure damage
resolution. Move rule inputs to small immutable domain records; map tracked
entities at the backend edge. Domain errors must not be HTTP statuses or EF
exceptions; adapters translate them. Keep EF mappings, SQL locks, publisher
transactions, JSON wire decoding and Godot signals outside the library.
Keep existing public backend method/DTO adapters during migration so V1/V2 and
CLI callers remain compatible. Do not relocate a complete world simulation or
all catalog authoring entities just to extract a few rules.

Backend decimal aggregation and hit-time double RNG/scaling have different
purposes. Preserve their current order/rounding with parity vectors; do not
replace decimal arithmetic with floats for convenience. Share a ruleset version
alongside contract/catalog versions. Hand-authored values stay in the catalog,
not constants in the library. Armor mitigation and attack-speed effects remain
unimplemented pending 09D.3C formulas. SQL guards should remain as defensive
invariants even when a shared C# rule validates the same constraint.

## 6. In-memory session state and ownership

Do not create a second inventory database in Godot. Maintain one session
aggregate with atomic immutable state replacement and a separate synchronization
adapter. A record containing mutable Lists is not deeply immutable; copy/freeze
catalog and definition collections at initialization.

| Data | Available now? | Proposed owner and mutability |
| --- | --- | --- |
| Character ID, historical class ID, revision | In both read DTOs | Domain identity immutable; last acknowledged DB revision belongs to synchronization, not the local action counter. |
| Name, XP, allocated attributes | Character GET includes them; not aggregate/snapshot | Coherent bootstrap required. XP/allocations domain values; no new client XP write authority. |
| Base HP/damage/attributes/armor and V2 base combat | Backend catalog only | Immutable selected class input; do not infer from final stats. |
| Level rules and bonuses | Backend only | Immutable selected class progression slice; derived level mutable only on future authorized progression. |
| Owned IDs, historical/effective definition IDs, quantities, item revisions | Inventory-view | Domain owned instances; historical IDs immutable, quantities mutable only through approved commands. Initial milestone does not add local grant/drop/use/quantity actions. |
| Equipped assignments | Inventory-view | Domain mutable complete assignment, updated atomically. |
| Effective definitions/modifiers | Inventory-view includes selected fields/modifiers | Immutable per pinned release; raw supported calculation inputs must be complete. UI's `GameplaySupported` is descriptive, not a substitute for rule definitions. |
| Compatibility rules | Partly duplicated in UI/backend | Shared code, not mutable per-item UI data; future authored requirements need explicit schema. |
| Effective stats/current offensive profile | Final values in responses/encounter | Derived domain state replaced atomically after valid command; not persisted as trusted client totals. |
| Committed attack profile, attack sequence and clocks | Engine controller only | Encounter runtime, immutable for each committed attack; separate from newly equipped profile. |
| Current/max HP, death latch | HealthComponent only; current HP not saved | One runtime owner. Initially keep HealthComponent as owner/adapter rather than duplicate HP in two mutable stores; extraction into pure simulation can happen later. |
| Position, velocity, camera, nodes, animations, drag focus/tooltips | Godot only | Engine/presentation ownership; never serialize Nodes/RIDs into persistence. |
| Release/version/hash/format, effective mapping subset, ruleset version | Some metadata already present | Session inputs immutable until explicit safe transition. Do not update catalog merely because an inventory refresh returns a different release. |
| Local session ID and monotonic command sequence | Missing | Domain/orchestration identity; not authentication. |
| Pending operations, acknowledged revision, receipts, retry status | Missing | Persistence adapter; network tokens remain private transport configuration, outside domain snapshots. |

Avoid mirroring full inventory in the window, another session model and the HTTP
session as independently editable truth. The UI observes the local session;
confirmed persistence is a separate baseline plus synchronization status. An
offline banner must not relabel speculative state as confirmed server state.

## 7. Minimum bootstrap/command contract changes

Keep Gameplay Snapshot V2 for existing clients. Add a separately versioned,
development-gated **session bootstrap** aggregate (endpoint name to approve),
produced within one read-only REPEATABLE READ transaction:

- Exact character/historical class identity, name, XP, allocations, DB revision.
- Pinned release ID/version, V2 hash **and hash-format**, ruleset/contract version.
- Effective class base stats and V2 combat inputs, per-class progression rules
  needed for calculation, owned instances/quantities/revisions, complete equipment.
- Only the effective item definitions/modifiers for owned items and necessary
  explicit historical mapping pairs. No provider subject, account identifiers,
  unrelated inventories or global catalog dump.
- Calculated effective stats as a parity assertion on bootstrap. Client runs the
  shared rules once and rejects disagreement; it does not treat those outputs
  alone as enough data for later recalculation.

Prefer all rules for the selected class within existing validated bounds, since
`CharacterRules` validates contiguous progression. A smaller current-level slice
would require an explicit different input/validation contract; do not disguise
it as a complete progression. Include future equipment additions only through
a separately validated delta/checkpoint. V1-only data should fail this new
capability cleanly while legacy/demo paths remain available.

A filtered bootstrap **cannot recompute the complete global V2 hash**. Backend
must validate the full immutable catalog before projecting the subset. The client
validates identity, coherence, supported semantics and shape against that trusted
response. A subset digest detects subset corruption but is not proof of inclusion
in the existing global hash; signed payloads/Merkle proofs are not needed for
this local development step. Do not claim client verification of content it
never received. Preserve the existing V2 canonical format unchanged.

For asynchronous persistence, propose an additive equipment-set command and
receipt rather than overloading the existing single-slot routes:

```text
Request: contractVersion, characterId, operationId, localSequence,
         expectedCharacterRevision, expectedCatalogReleaseId/hash,
         complete desired equipment assignment (owned IDs and slots)
Receipt: operationId, committedCharacterRevision, catalogReleaseId/hash,
         canonical assignment, outcome (committed / unchanged)
```

This is a proposed shape, not an implemented API. Session identity/authority
epoch becomes an enforced server concept only if a lease is approved later.
The server derives account ownership from authentication, checks explicit
character identity, looks up owned definitions itself, validates the complete
set and calculates final stats independently. Never accept client quantities,
effective damage, HP or a self-selected historical catalog as trusted facts.
Return machine-readable distinctions for revision conflict, catalog mismatch,
invalid assignment and operation-ID reuse; the existing generic conflict text
is insufficient for an automatic synchronization state machine. Keep diagnostics
free of tokens/connection strings.

## 8. Persistence alternatives and decision matrix

| Criterion | A: confirmed async commands | B: optimistic local + sync | C: trusted in-memory authority + async persistence | D: checkpoints |
| --- | --- | --- | --- | --- |
| Local equipment latency | Waits for network/DB confirmation; rendering can continue | Independent of backend after bootstrap | Independent of DB; remote clients still wait for authority tick/network | Immediate within local session |
| Complexity | Lowest; existing foundation | Moderate: queue, reconciliation, rejected consequences | Highest if remote/secure; moderate as a local abstraction | Low only if explicitly best-effort; validation grows with checkpoint scope |
| DB consistency | Current locks/revisions directly enforce it | Preserved only by server validation/CAS; memory can diverge | Needs ownership/fencing plus validated durable flush | Needs CAS/atomic set, never blind snapshot overwrite |
| Crash recovery | Committed DB survives; timed-out result ambiguous | Unacknowledged memory can be lost | Authority restart loses unflushed memory unless journaled | Since-last-checkpoint loss |
| Lost updates/conflicts | Reject stale revision, refresh | Stop/reconcile speculative branch | Single writer/epoch ideally; DB still checks revision | Coarse conflicts affect more actions |
| Duplicates/ordering | Current endpoints lack receipts; UI one-at-a-time | Stable operation IDs + one in-flight write + bounded queue | Per-session ordered commands plus durable deduplication | Deduplicated checkpoint ID/revision |
| Security | Backend validates; current gate is dev-only | Local state is not secure for trusted rewards | Secure only if authority is trusted and validates simulation | Untrusted client snapshots cannot establish earned outcomes |
| DB writes | Usually each action | Each acknowledged action or approved coalesced set | Batched/ordered flush; persistence still required | Fewest, larger loss window |
| Single-player fit | Good if confirmation delay acceptable; fails strict immediate-offline requirement | Good for current trusted development | Local form gives clean evolution without process/server overhead | Useful complementary checkpoint policy |
| Cooperative fit | Good for meta-game, poor as per-hit protocol | Prediction only; server must reconcile | Correct eventual host/dedicated direction | Save strategy, not combat authority |
| Migration cost | Lowest, but does not satisfy all new principles | Moderate; retain service/guards | Low-to-moderate local interface now, high remote authority later | Moderate aggregate API; unsafe to add all persistent systems at once |

A remains a viable simpler alternative if the owner accepts delayed *application*
while combat continues; it does not meet immediate local equipment changes under
artificial backend delay. D alone does not solve authority or conflicts. A local
C is still B from the persistence server's perspective. A trusted backend session
could remove this ambiguity, but implementing remote simulation/session routing
solely for one-player equipment would be premature.

## 9. Recommended execution model and sequence

Use a local `GameSession` (provisional name) for the current prototype. Bootstrap
once; local UI opens without HTTP and reads cached state. Serialize all local
commands and damage/attack events on the simulation owner thread. Validate a
proposed complete assignment using shared rules, derive new stats, publish one
session state version, then enqueue persistence. The worker sends no Godot
objects and posts immutable outcomes back to that thread. It cannot change
scene-tree nodes directly.

```mermaid
sequenceDiagram
    participant U as Inventory UI
    participant G as Local session authority
    participant R as Shared pure rules
    participant C as Combat / health adapter
    participant Q as Ordered persistence adapter
    participant A as Backend
    participant D as PostgreSQL
    U->>G: Open inventory / inspect cached state
    G-->>U: Current local state + durability status (no HTTP)
    U->>G: Desired equipment command
    G->>R: Validate full assignment; derive stats
    R-->>G: Valid candidate / rejection
    G->>G: Atomic state version at simulation boundary
    G->>C: New next-attack profile; update max HP without healing
    G-->>U: Applied locally; pending persistence
    G->>Q: operationId + desired set + local sequence
    Note over G,C: Movement and combat continue; no database await
    Q->>A: Async equipment-set with acknowledged revision/catalog
    A->>D: Publication gate; character lock; validate; save + receipt
    D-->>A: Commit
    A-->>Q: Durable receipt (or conflict/catalog rejection)
    Q-->>G: Mark acknowledged / synchronization conflict
```

Start with one in-flight persistence write and bounded pending desired states.
Do not spawn a task per drag or parallel requests for adjacent local revisions.
Coalesce only equipment intents not yet sent, after approval that intermediate
sets need not become database history. Never coalesce an ambiguous in-flight
request. Idle/pending state is not a reason to block simulation, but unrestricted
offline backlog is not a reasonable guarantee either (section 12).

## 10. Equipment changes during combat — proposed policies

The owner requires combat equipment changes; detailed semantics below remain
**proposals requiring approval**, not changes performed by this audit.

| Case | Recommended rule and edge cases |
| --- | --- |
| 1H to another 1H | Validate proposed main hand and retain compatible off hand. Atomically update set/derived stats. No attack/cooldown reset. |
| 1H + shield to 2H | One command removes incompatible off hand and assigns the 2H weapon. Shield remains owned in pack. UI should preview/confirm displacement according to owner policy; never discard it. |
| 2H to 1H + shield | Single combined equipment-set intent where desired, or two independent valid commands. Do not invent automatic previous-shield restoration without approval; a drag has no implicit loadout history. |
| Unequip weapon | Valid empty weapon slot uses the existing class/level base damage rules. It does not automatically mean zero damage; an unarmed damage policy requires balance approval. |
| Rapid commands | Validate each against latest local state, assign monotonic sequence, apply at ordered simulation boundaries. Invalid intent has no partial effects. Persistence may lag; UI shows actual local versus confirmed state. |
| During windup / immediately before impact | Attack retains immutable offensive profile selected at `BeginAttack`, including applicable range/timing/crit semantics. Same-tick ordering must be deterministic: accept queued equipment before creating new attacks; existing attack keeps its captured profile. Do not combine old damage with new chance/multiplier. |
| After impact / during recovery | Hit already resolved once. Swap changes subsequent attacks only; remaining recovery is unchanged. Do not restart animation, issue another hit or carry an old sequence into a new attack. |
| Equipment and incoming damage same tick | One simulation-thread order; recommend accepted equipment commands first, then hit resolution. Define explicitly before future defense effects; render-thread arrival order is not authority. Current armor/shields do not mitigate damage. |
| Maximum HP increases | Keep current absolute HP; no automatic heal, revive or percentage refill. Repeated swaps cannot create healing. |
| Maximum HP decreases | Clamp current to new positive max. No artificial damage number; use HealthChanged, not a fake attack. Reject effective max below 1 before state publication. Death latch/current zero stays zero. |
| Inventory open | Pause only player gameplay input/pointer orders, **not simulation or enemies**. Allow UI interaction while damage/death continues. Recommended first policy: no manual movement/attacks while modal is open; approve if keyboard-through-inventory is desired instead. Closing must not resume a queued click/held attack. |

Existing timing capture/sequence guards support this model, but integration is
required. Add immutable per-attack offensive data at `BeginAttack`; consume it
for that attack's impact and discard on interruption/completion/death. Current
`ConfigureAuthoritativeDamage` is initialization-only and cannot be reused for
mid-tree equipment. Do not remove its protection without a new session/attack
boundary. RNG can still be rolled at impact from the captured profile; drawing
new RNG per swap or retroactively rerolling a hit would be incorrect.

`HealthComponent.MaximumHealth` already implements the recommended non-heal/clamp
behavior. Update it through the same ordered session transition and publish HUD
notifications only after the whole set/stat transition is valid. Do not split
equipment, derived stats and HP updates across unrelated continuations. Keep a
single health owner and preserve terminal defeat; recreating the adventure to
apply equipment would reset health, attacks and enemy state and is unsuitable.
For a non-pausing pack, gate input commands and cancel pointer intent instead
of disabling the adventure/player process subtree: physics, collision, attack
clocks already committed and incoming damage must continue. Decide explicitly
whether opening the pack cancels an existing movement destination; recommended
initial behavior is to stop that order without cancelling a committed attack
merely because the UI opened. Do not automatically re-enable a defeated player
when the pack closes.

Future range, timing, shield mitigation and weapon animation changes need their
own approved semantics. Current dwarf presentation uses its authored axe attack;
inventory ownership does not by itself implement a sword/shield world model.
Do not claim weapon visual substitution or new balance from this session work.

## 11. Persistence guarantees and endpoint changes

Current routes are safe confirmed **individual** commands under revision/row
locks, not a robust offline synchronization protocol. Preserve them for legacy
callers. The proposed equipment-set handler should:

1. Authenticate and resolve server account; verify explicit character ID and
   ownership rather than merely whichever account character is active now.
2. Acquire publication shared lock before character row lock; inspect operation
   receipt under that serialization boundary. No lifetime/session DB lock.
3. For a known operation ID, verify request digest/character and return its stored
   outcome. Same ID with a different payload rejects. Do not reject a legitimate
   duplicate solely because its original expected revision is now old.
4. For a new ID, require expected character revision and exact active release/hash
   (recommended policy in section 13). Recheck all owned IDs, quantities, slot and
   hand rules; compute effective stats with the server's shared rules.
5. Apply the whole valid assignment and increment revision once, or return a
   clearly defined unchanged outcome. For shield-to-2H, delete the off-hand row
   before setting main hand inside the same transaction, satisfying immediate
   triggers. No observer sees an invalid committed intermediate state.
6. Store receipt and equipment/revision in **the same database transaction**.
   Commit before reporting durable success. Keep ownership, FKs, row locks,
   immutable historical IDs and optimistic revision checks.

A small persistent operation-receipt table is justified **if durable duplicate
resolution after timeout/restart is required**. It is a future schema change
requiring approval; none exists/was created by this audit. Define retention so
an expired receipt cannot cause a delayed duplicate to execute as new; operation
identity/expiry rules must be explicit. Full event sourcing/outbox is unnecessary
without external side effects. Existing endpoint responses are 204 and cannot
acknowledge a durable resulting revision without another GET.

Do not implement whole-character client snapshot saves: a client must not mint
items, change XP, revive itself or overwrite another writer's state. Equipment
synchronization covers only assignments of known owned items. Future loot and
reward persistence requires trusted, idempotent server commands separately.

## 12. Concurrency, recovery and rejected consequences

Track at least four states separately: **applied in memory**, **pending**,
**confirmed durable**, and **rejected/conflicted**. An operation applied locally
is not made durable by enqueueing it, saving a JSON file, receiving headers or
closing Godot. Last acknowledged DB revision is never incremented speculatively;
local state sequence is a different counter.

| Event | Required behavior under the recommendation |
| --- | --- |
| Fast successive swaps | Single local command order; one outbound request; next expected DB revision comes from the receipt, not local sequence arithmetic. |
| Success while newer local changes exist | Advance confirmed baseline/receipt; never replace newer local equipment with the older response. |
| HTTP timeout/lost response | Outcome unknown. Retry same operation ID after bounded backoff or query receipt; never mint a fresh ID for the same ambiguous operation. Current routes require refresh/manual reconciliation instead. |
| Transient service/network outage | Continue initialized single-player simulation with visible unsynchronized status; bounded queue/coalesced desired set. No mutation retry for auth, validation, catalog or revision conflicts. |
| Queue limit | Example proposed bound: one in-flight + 32 unsent equipment intents, coalesced where allowed. At limit, reject new equipment changes with feedback while movement/combat continues. If the owner requires unlimited offline swaps, retain a bounded final desired assignment instead of claiming every action will be replayed. |
| Backoff | Proposed 0.5, 1, 2, 4 seconds then cap at 10 with jitter; reset on success, suspend on permanent errors. These are tunable sync settings, not measured balance values. |
| Stale character revision | Stop automatic sending; fetch coherent current state; preserve local branch for explicit reconciliation. Never silently rebase over external quantity/deletion/equipment changes. |
| Another session uses same character | DB CAS prevents overwrite, but not two divergent combats. Initially support one intended local writer and fail safely on conflict; this is not an enforced exclusive session guarantee. Approve a server lease/epoch before cooperative ownership or guaranteed single-writer claims. |
| Backend restart | Durable receipt + database commit survives; in-memory backend queues alone do not. Reconnect fetches baseline/receipt before resuming writes. |
| Godot crash | Only acknowledged DB state is guaranteed. Unflushed local equipment/HP/combat progress can be lost. Existing current HP has no durable representation. |
| Graceful shutdown | Stop accepting commands, attempt bounded drain (proposed 3 seconds), display pending status on interactive exit. Forced OS termination cannot be guaranteed to flush. |
| Duplicate/out-of-order acknowledgement | Match operation ID/sequence and advance monotonically; never regress baseline or apply a response twice. |
| New catalog | Stop stale synchronization; retain pinned combat until safe transition; section 13. |
| Invalid owned item / rejection after local use | Mark conflict, stop dependent persistence and reward banking. Do not rewrite inventory or undo combat by blindly applying an old DTO. |
| Death while pack open / network callback arrives | Simulation remains live; latch death once. Pending confirmation cannot heal, revive, reset the encounter or resume attack input. |
| Reconnection | Verify character, release/hash, rule version, durable revision and pending receipts; reconcile before labelling data synchronized. |

A durable local journal is **not required for the first equipment-only prototype
if the owner accepts loss of unacknowledged changes**. A private durable journal
could later improve recovery of intents (not trusted outcomes), with atomic file
writes, ACLs, size limits, no tokens and versioning. It still cannot prove
server acceptance or recover exact combat/RNG/HP without a much larger simulation
checkpoint. Persisting intents after applying them also leaves a crash gap.
Do not claim zero-loss recovery from an asynchronous best-effort journal.

Combat consequences cannot be generally rolled back by unequipping a rejected
weapon: an enemy may already be dead and a player may have survived only because
of speculative max HP. For the current prototype, recommend retaining that
local encounter as **unsynchronized/non-bankable**, blocking any later durable
rewards/progression, then restarting or explicitly reconciling at a safe point.
This is acceptable only with owner approval and honest status presentation.
If all combat consequences must be trusted/durable immediately, use a trusted
session authority or Option A for accepted changes; local optimism cannot meet
that security requirement. No loot/reward banking system is asserted to exist
yet, and this policy must precede its implementation.

## 13. Catalog consistency policy

Existing guarantees are valuable: explicit historical class/item mappings,
immutable definitions/extensions/manifests, compatibility validation for every
owned item, canonical V2 hashing and publication/command advisory locks. Preserve
all of them. Do not pin an EF transaction or hold advisory locks throughout play.

**Current behavior during publication:** a running encounter retains old
offense/HP; a new inventory GET resolves the new active release and may show new
values; a subsequent equipment request resolves the new active release even if
the user made the gesture against old data. Publication need not increment the
character revision, so `expectedRevision` alone does not distinguish these
catalogs. Existing locks prevent a mixed catalog *inside one command*, not
between a session and that command.

| Policy | Benefit | Cost / conclusion |
| --- | --- | --- |
| Pin until logout and allow historical writes | Stable very long sessions | Needs authorized pinned-release resolver, active-session ownership and publication/old-rule compatibility policy. Existing reader rejects non-published active views; a release ID supplied by client is insufficient authorization. Postpone. |
| Pin until safe checkpoint | Stable combat, bounded staleness | Recommended; must explicitly reconcile pending intents when active release changes. |
| Refresh at map/encounter transition | Natural safe boundary already present | Use the existing explicit new-encounter transition now; no new map framework. |
| Reject stale-release synchronization | Preserves server active-catalog semantics | Necessary companion to pinning in this minimal design; continue local encounter flagged unsynchronized, not silent success. |
| Explicit live migration | Can keep long sessions current | Complex attacks/HP/pending operations; not justified now. Never migrate mid-impact. |

Recommended combination: pin inputs until an explicit safe new-encounter
checkpoint; require exact active release/hash on new persistence commands. On a
catalog mismatch, pause synchronization, retain the old encounter, show conflict
and reconcile/rebootstrap at that checkpoint. Do not continually fetch catalog
data to open the inventory. Detecting a publication only on the next sync/check-
point is acceptable; push notifications are not necessary now.

A durable duplicate receipt from before publication can still be returned after
publication; it describes that completed operation, not permission for a new
old-catalog command. For unsent changes, fetch current durable inventory and
the new coherent bootstrap, validate the desired assignment under the new
release, and require explicit acceptance of changed balance before a new command.
Do not silently drop owned IDs or alter historical definition IDs. Rejected
revalidation leaves prior database state intact. Pending old state must not be
marked durable merely because it matches an old local hash.

This recommendation does **not** promise saving equipment against a retired
release while a new release is active. If uninterrupted old-catalog persistence
is mandatory, reject this simpler option and approve the additional pinned
session/lease/read-service policy first. No V2 hash-format change is necessary;
new bootstrap and command contract versions/capabilities are necessary. Gameplay
Snapshot V2 can remain compatible alongside them.

## 14. Future two-player cooperative evolution

| Authority placement | Evaluation |
| --- | --- |
| Local in-process single-player | Recommended now. Direct command calls, no DB wait, shared rules. Trusted only as a development/single-player assumption. |
| LAN listen host | Next plausible step. Host owns both players' commands, combat clocks, RNG, enemy state, HP, equipment, loot and rewards. Clients send intents; no direct peer database credentials. Host operator can cheat, so no secure public progression promise. |
| Dedicated authoritative game process | Appropriate later for Internet/trusted persistence. Server-owned identities, leases/fencing, replication, tick scheduling, reconnect and reward validation required. Do not implement now. |
| ASP.NET process as session host | Can own logical in-memory state/command queue without per-tick HTTP/DB, but current service has no world physics/navigation authority. Reusing the API process alone does not reproduce Godot hit/LOS/AI simulation. Measure and decide deployment later. |
| Separate simulation process, potentially headless Godot | Could reuse current engine simulation more directly. Requires lifecycle/transport/authority design; shared pure stats are only one part, not proof of network determinism. |

Establish now: intent/result boundary, immutable catalog inputs, single simulation
owner, separate durability adapter, pure stat/equipment rules, attack IDs and
profile capture, private transport credentials outside domain state. Postpone:
replication, prediction/reconciliation networking, transport choice, dedicated
hosting, session discovery, public authentication and rewards authority.

For future multiplayer, a client may predict equipment UI, but authority-accepted
ticks determine actual combat. “No database waiting” is compatible with that;
“no network confirmation ever” is not a secure remote-authority guarantee. Shared
C# rules prevent accidental formula drift, not cheating, cross-platform physics
determinism or malicious clients.

## 15. Performance validation strategy — proposed, not measured

Instrument local timestamps and frame/simulation ticks without secrets. Separate
input-to-UI, input-to-domain acceptance, input-to-new-profile, request duration
and commit/receipt duration. Collect p50/p95/p99, frame-time percentiles, GC
allocations and counts at 30/60/120 render FPS with physics tick rate stated.
Do not equate fixed-FPS headless success with interactive responsiveness.

Proposed acceptance thresholds to approve on an agreed reference machine:

| Probe | Proposed acceptance |
| --- | --- |
| Open/close initialized inventory | Zero HTTP and PostgreSQL operations attributable to opening/closing/hover; cached pack visible by next rendered frame. |
| Local equipment command | Accepted/rejected within one simulation tick; new equipment shown by next render. p95 pure validation/recalculation below 2 ms for the agreed inventory sizes. |
| Frame-time effect | At 60 FPS reference target, no new main-thread stall over 16.7 ms attributable to HTTP waiting; p95 incremental open/swap CPU cost below 2 ms. Benchmark existing UI rebuild separately and optimize only on evidence. |
| Artificial backend delay | Inject 0, 250, 2000, 5000 ms and prolonged failure in synthetic HTTP. Local application latency must remain within the same tick/frame criteria; durability latency may grow. |
| Rapid switching | Script 10 intents/s for 30 s plus burst of 100, using valid/invalid complete sets; no duplicate impacts, healing, attack reset or unbounded task/queue growth. These are stress probes, not a new gameplay switching rate. |
| Persistence | At most one outbound mutation in flight; ordered receipts, queue at configured bound; requests/writes/round trips reported, no assumed one-SQL-statement count. |
| Inventory scale | Empty, real four-item fixture, 45 and 85 entries; preserve every owned ID, tooltips and scroll. Larger counts only if justified by a capacity requirement. |
| HTTP/DB counts | Count transport calls, EF commands, commits/locks through test instrumentation. Confirm UI-open count zero after bootstrap; actual DB tests require separate authorization. |
| Failure/recovery | Disconnect/reconnect, response lost after commit, backend restart, Godot kill, conflicting writer, catalog publication and expired receipt. Assert supported durability limits, not zero-loss claims. |

Retain deterministic parity tests, controlled RNG boundaries, swap-before/after-
impact cases, lethal clamping, duplicate-hit prevention and UI pointer isolation.
Test non-pausing inventory with an actual attacking Guardian and owner-operated
rendered captures. PostgreSQL acceptance must prove CAS, receipt atomicity,
trigger-compatible batch order and publication races with exact fixture cleanup.
No benchmark or new passing result is supplied by this audit.

## 16. Proposed roadmap and acceptance gates

The owner's sequence is broadly sensible; split contract/policy approval from
implementation and complete authority/durability decisions before adding rewards.
Do not bundle movement/network simulation into shared stat extraction.

### 09D.3B.2 — shared rules and coherent session bootstrap

- **Scope:** extract/adapt pure rule inputs/algorithms; additive coherent bootstrap;
  introduce single local session/read model behind existing UI. Preserve current
  confirmed equipment and camp behavior until the next milestone.
- **Dependencies/components:** approved authority/data contract; CharacterRules,
  domain row adapters, EffectiveCharacterCatalog, inventory DTO/client/session,
  preview composition and tests. Pure shared library justified in section 5.
- **Contracts/DB:** bootstrap schema/ruleset version; retain old endpoints. No DB
  schema change is intrinsically required for this read model.
- **Risk:** formula drift, float/decimal rounding, filtered-hash overclaim and
  duplicate state ownership.
- **Automated acceptance:** existing parity vectors + coherent bootstrap under
  concurrent writes; exact identities/provenance; no Godot/EF/HTTP dependency in
  pure rules; initialized inventory opens with zero network calls; failure/demo
  isolation unchanged. Current combat/redirect regressions retained.
- **Manual acceptance:** same playable world/HUD/gestures and persisted stats;
  initialized pack opens instantly with API disconnected. No new combat swapping
  claim yet.
- **Rollback:** select existing confirmed session adapter/composition, leaving
  old endpoints functional; no data rollback.
- **Owner decisions:** shared library boundary, bootstrap contents, trust and
  offline-loss policy. Do not start before explicit approval.

### 09D.3B.3 — real-time equipment, ordered persistence and recovery

- **Scope:** atomic local equipment-set commands, non-pausing inventory with input
  isolation, committed attack profiles, max HP transitions, bounded synchronization
  and explicit durability/conflict UI. No loot or new combat formulas.
- **Dependencies/components:** B.2; InventoryWindow/Session, preview lifecycle,
  melee/damage/health adapters, additive API handler and persistence worker.
- **Contracts/DB:** versioned equipment-set/receipt and catalog expectation. A
  minimal operation-receipt table if durable idempotency is approved; no changes
  to historical catalog data. Lease/fencing is an optional separately approved
  extension, not a hidden dependency of the local prototype.
- **Risk:** rejected speculative combat, multiwriter divergence, trigger order,
  lost responses and unacknowledged crash loss.
- **Automated acceptance:** complete swap matrix and attack tick ordering;
  artificial latency does not delay local commands; no heal/reset/extra hit;
  receipt atomicity/idempotency/CAS and rejected publication races in authorized
  fixtures; queue limits and restart/reconnect tests.
- **Manual acceptance:** switch 1H/2H/shield under live attacks with visible pending
  versus durable state; death while pack open; restart shows acknowledged set.
- **Rollback:** disable local-authority equipment mode before new sessions and
  use confirmed adapter; drain/reconcile first. Never discard a pending queue or
  delete receipts blindly. Keep additive endpoint/table compatible during rollback.
- **Owner decisions:** section 19 combat, health, hand transition, offline/rejection,
  catalog and persistence semantics; any schema work requires explicit approval.

### 09D.3C — combat equipment balance

- **Scope/dependencies:** only after B.3 is stable: approved armor/shield mitigation,
  weapon timing/speed and coherent 1H/2H balance. Shared rules + per-attack capture
  are prerequisites, not permission to invent formulas now.
- **Components/contracts/DB:** rules/calculators, authoritative stats/profile,
  animation/timing adapters, publisher/CLI validation. New computed fields require
  capability/contract version decisions; schema/hash evolution only if existing
  authored fields cannot represent approved values.
- **Risks:** speed/damage swap exploits, defense timing, animation desync.
- **Automated/manual acceptance:** formula/rounding bounds, no cooldown reset,
  old profile semantics, no damage-floor exploit; owner combat acceptance across
  weapons and incoming hits at target FPS.
- **Rollback/approval:** select prior formulas/contracts and publish an approved
  forward restoration if balance was published; never mutate retired definitions.
  Owner approves formulas and acceptance targets first.

### 09D.3D — initial item catalog

- **Scope/dependencies:** author agreed weapons/shields/armor/consumables after
  equipment and balance semantics; data work, not an implicit consumable-use UI.
- **Components/contracts/DB:** existing authoring/validator/hash/publisher/CLI;
  explicit historical mappings and compatibility. No schema assumed; new item
  mechanics may need separate design. Publication is a DB write requiring approval.
- **Risks:** compatibility prevents arbitrary slot/hands/max_stack changes;
  insufficient art/visual profiles; excessive items masking integration defects.
- **Acceptance:** canonical hashes, complete mappings, owned quantity/equipment
  checks; owner sees intended icons/rarities/actual approved effects.
- **Rollback/approval:** forward catalog restoration with mappings; owner approves
  item definitions, effects and target database. No blanket rewrite of owned IDs.

### 09D.4 — reward catalog

- **Scope/dependencies:** define authored reward/drop tables and trusted grant
  semantics only after catalog/session consistency decisions.
- **Components/contracts/DB:** catalog authoring, validation/hash and grant input
  models; new tables/provenance format likely need separate review, not assumed.
- **Risks/acceptance:** no client-minted rewards; deterministic table/bounds tests,
  hash coverage and owner review of rewards. No live loot loop in this step.
- **Rollback/approval:** retain old release/read support and forward restore;
  approve tables, provenance, rates and schema before implementation.

### 09D.5 — persistent loot and rewards

- **Scope/dependencies:** trusted, idempotent grant/progression commands derived
  from accepted encounter outcomes; durable operation boundary beyond equipment.
- **Components/contracts/DB:** trusted authority adapter, CharacterService/grants,
  reward receipts/XP validation and ownership; likely additive durable schema.
- **Risks/acceptance:** crash duplication, lost rewards, speculative local victories;
  test duplicate/out-of-order/restart and exactly-once *effect* under supported
  retry protocol, not universal exactly-once transport. Manual persistence check.
- **Rollback/approval:** disable new reward issuance, retain receipt replay/read;
  never subtract accepted rewards casually. Approve trust model and durability.

### 09D.6 — gameplay reward integration

- **Scope/dependencies:** connect accepted victory/loot presentation to D.5 while
  preserving current movement/AI/combat; no multiplayer expansion by implication.
- **Components/contracts/DB:** session reward intents/results, UI and existing
  authority/persistence services; reuse contracts, no new schema unless proven.
- **Risks/acceptance:** double victory/reward and reset abuse; integrated failure,
  restart and owner playthrough with real authorized fixtures.
- **Rollback/approval:** disable reward integration, retain existing game and
  durable records; owner authorizes acceptance environment and visual behavior.

## 17. Source evidence and existing tests to preserve

In addition to the source inventory in section 2, the audit inspected:

- `Ashenfall.csproj`, `backend/Ashenfall.Api/Ashenfall.Api.csproj`, publisher,
  Balance CLI and tests project files for actual assembly/framework dependencies.
- `backend/Ashenfall.Api/Characters/CharacterDbContext.cs:16` and `:34` for
  character/owned revisions and historical IDs; `CharacterEndpoints.cs` for
  server-derived account and actual response codes.
- `backend/MigrationReview/CharacterPersistence09B.sql:119` onward for persistent
  identity/revision constraints, equipment FKs/uniqueness and immediate hand
  checks; test schema adapter and catalog transition scripts as source only.
- `backend/Ashenfall.Api/Catalog/Domain/CatalogEntities.cs` for mutable catalog
  definitions; `CombatCatalogHashV2.cs` for actual coverage and canonical ordering.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj` for linked pure Godot files.
  `InventoryClientTests.cs:38,56,68,94,120` covers confirmed refresh ordering,
  conflict/no retry, Busy/encounter gates, stale confirmation and real redirect
  transport. Preserve security cases while intentionally revising old UI policy
  expectations in a future authorized implementation.
- `ActiveCatalogConsistencyTests.cs:28,48,57,66,81,108,136` covers mapped modifiers,
  allocation, missing/ambiguous mappings, hash, ownership/revisions/hand rules,
  transaction requirement and unequipped-reference handling.
- `CharacterAndCombatTests.cs` covers controlled chance/bonus/rounding/range,
  progression, equipment rules and modifier order; `PersistedCharacterClientTests.cs`
  covers V2 decoding and actual redirect protection.
- `CharacterAcceptance09D2BLiveTests.cs:285,336` covers HTTP aggregate commands
  and publication coordination; `V2CatalogPublicationLiveTests.cs` covers atomic
  rollback/concurrent publication. These were read, not enabled or executed.
- `tests/godot/InventoryUiValidation.cs`, `docs/validate_standalone_isolation.gd`,
  `validate_player_melee.gd`, `validate_counterattack.gd`,
  `validate_combat_feel.gd`, `validate_bidirectional_combat.gd` and
  `validate_health_damage_death.gd` for existing integration expectations.
- Reports `MILESTONE_09D_2_IMPLEMENTATION_REPORT.md`,
  `MILESTONE_09D_2A_ACCEPTANCE_REPORT.md`, `MILESTONE_09D_2B_FINAL_ACCEPTANCE_REPORT.md`,
  `MILESTONE_09D_3_VISUAL_INVENTORY_IMPLEMENTATION_REPORT.md`,
  `MILESTONE_09D_3_MANUAL_ACCEPTANCE_SETUP.md`,
  `MILESTONE_09D_3A_GAMEPLAY_INTEGRATION_REPORT.md` and prior 09C snapshot/security
  reports. Earlier reports describe their own historical stages, not a fresh DB
  baseline. No separately named 09D.1 report was found in the inspected architecture
  document listing; its completion is owner-provided context.

**No new passing test, performance result, current character revision, active
release or database fingerprint is claimed by this static audit.**

## 18. Risks, alternatives and unresolved dependencies

- A local in-memory authority is a useful software boundary, not a production
  security boundary. Current loopback development authentication must not ship
  as Internet/cooperative identity. Preserve disabled redirects, private header
  handling, limits, cancellation and explicit endpoints through any extraction.
- Removing requests from inventory opening is straightforward after bootstrap;
  removing confirmation before local application changes consistency semantics.
  These should be separate acceptance criteria, not one presumed optimization.
- Existing HTTP endpoints cannot atomically remove a shield and equip a 2H
  weapon in one request; a local-only atomic UI transition followed by separate
  old endpoint calls is not durable atomicity.
- A session's retained catalog and server active-catalog validation must be
  reconciled explicitly. Cached hashes/character revision alone do not solve it.
- A pure library prevents formula duplication but does not replace SQL guards,
  ownership checks, transaction ordering or immutable publication policies.
- Whole historical catalog loading/hash verification can become expensive; use
  measured, immutable release-keyed backend caching later with bounded lifetime,
  not speculative cross-request mutable caches or per-frame global rehashing.
- Manual inventory data may now have revisions/equipment beyond the grant-time
  state. Future tests must inspect before mutation and never reset the manual
  character to satisfy an old baseline.
- Do not reuse synthetic GUI fixtures as authoritative session input evidence.
  Coherent bootstrap, DB race handling and real rendered combat need distinct
  authorized validation. Legacy tests intentionally requiring paused/read-only
  encounters will need explicit policy updates, not deletion of their safety intent.

## 19. Explicit owner decisions required

1. **Trust/durability:** accept local single-player authority with unacknowledged
   equipment loss and unsynchronized/non-bankable combat after rejection, or
   require confirmed application/trusted server authority instead?
2. **Shared rules/bootstrap:** approve a minimal pure library and additive coherent
   bootstrap with selected class progression/owned definitions, separate from
   Gameplay Snapshot V2; approve ruleset versioning and subset integrity semantics.
3. **Combat policies:** approve attack-start offensive capture, unchanged cooldown/
   recovery, deterministic same-tick order, non-healing max HP increase/downward
   clamp and no revival; no armor/speed/unarmed rebalance in B.2/3.
4. **Hands/UI:** approve atomic incompatible off-hand displacement for 2H and no
   implicit shield restoration; choose whether the live inventory blocks all
   player gameplay input (recommended) or allows keyboard movement beneath it.
5. **Synchronization:** approve additive complete-equipment-set command/receipt,
   bounded ordered queue, coalescing and durable operation-receipt schema; choose
   acceptable crash/shutdown loss versus a separately designed local journal.
6. **Concurrent ownership:** accept one intended writer with CAS conflict-stop
   semantics initially, or require enforced lease/fencing now? Neither choice
   should be misrepresented as the other.
7. **Catalog policy:** approve pinning until a safe new-encounter checkpoint with
   stale-release sync rejection/reconciliation, or fund authorized historical
   session writes and their additional lifecycle/ownership requirements.
8. **Scope/validation:** approve revised B.2/B.3 boundaries and proposed performance
   targets/reference machine. Authorize future code/schema/live test work
   separately; this report executes none of it.

## 20. Final GO / NO-GO

**GO for architectural review of the local session/shared-rule direction.** It
addresses the demonstrated UI/confirmation coupling while reusing current
combat, validated catalogs, backend services and persistence protections.

**NO-GO for implementation until the owner resolves section 19**, particularly
speculative-combat rejection and publication-during-session policy. It would be
unsafe to label an unsynchronized local inventory “authoritative and durable,”
or simply enable combat swapping against the existing profile/HTTP contracts.
This audit is complete; wait for explicit owner approval before 09D.3B.2.
