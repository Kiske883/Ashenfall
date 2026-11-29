# 09D.2 — active catalog consistency and inventory contracts

Closure update (2026-11-27): read-only and transactional PostgreSQL acceptance
have now passed. See [09D.2B final acceptance](MILESTONE_09D_2B_FINAL_ACCEPTANCE_REPORT.md)
for executed evidence, preserved state and the owner approval boundary for 09D.3.
The implementation-time limitations below describe the original validation stage.

**Implemented and validated without PostgreSQL access. GO for owner review and
separately authorized isolated PostgreSQL validation; live acceptance remains
pending.** No 09D.3 work, loot, reward, currency, capacity/grid, stack merge/split
or Godot UI was implemented. No database connection, SQL execution, migration,
schema/catalog/player mutation, secret access or Git write operation occurred.

## Original inconsistency and decisions

Gameplay Snapshot V2 resolved historical classes and equipped items through the
active release, but `CharacterService` used historical definitions for `/stats`,
attribute allocation, equipment and quantity validation. A UI could therefore
show historical modifiers while combat used active ones. Catalog reads also
used a second EF context outside a mutation's transaction, allowing publication
to move the active release during validation.

Reused the existing `CharacterService`, `CharacterRules`,
`CatalogClassTransition`, `CatalogInventoryCompatibility`, V2 factory,
canonical hashes and publisher. No new schema or hash/snapshot version was
necessary. Existing constructors, endpoints and legacy response DTOs remain
available. The additional aggregate contract is separate from Gameplay Snapshot
V2; its own `schemaVersion=1` is not a change to the gameplay snapshot protocol.

## Shared resolution and data flow

`ActiveCatalogReader.LoadAsync` loads a detached `EffectiveCharacterCatalog`
on the caller's existing `CharacterDbContext` connection and transaction. It
rejects calls without an operation transaction before issuing a query. It loads
the active release and definitions, historical references, progression,
modifiers, successors and V2 manifest. It verifies the stored V1 content hash
and, for V2, the existing canonical V2 hash. Unsupported manifests or populated
V2 combat definitions without their manifest fail closed.

`EffectiveCharacterCatalog` is the shared pure resolution/calculation layer:

- Class resolution delegates to `CatalogClassTransition`.
- Item resolution requires a unique explicit mapping to an active definition,
  plus unchanged code/category/slot/hands/stack structure, as previously required
  by the V2 factory. There is no name matching or historical fallback.
- Progression and modifier rows come from the resolved active definitions.
- Effective base/attribute/armor values and combat values use the existing
  `CharacterRules` formulas, rounding, percentage-point semantics and bounds.
- Snapshot creation preserves original character/class identity and revision.
  The existing V2 factory delegates to this same implementation and retains its
  public signature for publisher and test callers.

`GameplaySnapshotV2Reader` now loads this view inside its existing read-only
REPEATABLE READ transaction, then resolves the authenticated account, character
and equipped historical item IDs within that same view.

`EffectiveStatsAsync` derives its existing `EffectiveCharacterStats` response
from the coherent aggregate reader. Save/allocation, equip and quantity changes
use the shared view. Equip validates the proposed effective statistics before
saving; unequip validates the remaining equipped set. Trusted internal grants
still require an explicitly active definition for a **new** instance; they do
not rewrite existing historical IDs or become a public grant endpoint. Creation
also validates an active class within its operation transaction.

`CharacterCatalogCommands` holds pure revision, mapped quantity and equip
validation used by the service and synthetic tests. Ownership checks, slot rules,
two-handed restrictions and revision behavior remain enforced. Allocation is
validated against active progression, then proposed statistics are checked before
mutating the tracked character. XP cannot decrease; the existing public PUT still
rejects client-controlled XP changes.

## Transaction and publication protection

### Coherent reads

`InventoryViewAsync` and `/stats` use one REPEATABLE READ transaction with
`SET TRANSACTION READ ONLY`, one context/connection and no independent catalog
context. Character, owned items, equipment, effective statistics and provenance
therefore come from the same MVCC view. Snapshot V2 keeps the same guarantee.
Concurrent publication can leave an already-started read on the previous
complete release; that is valid, rather than a mixed result.

### Commands

Existing item/equipment transactions and character-first row locking are retained.
They now acquire a **shared transaction advisory lock before the character row
lock**, using the existing publisher's exact namespace/resource integers.
`CatalogPublicationSynchronization` owns those constants; the publisher's public
constants alias them without changing their values or publication behavior.

The supported publisher takes the corresponding exclusive advisory lock before
its table locks. Thus it cannot activate another release during a command's
catalog validation/mutation, and a waiting command reloads only after publication
finishes. Shared command locks remain compatible with operations on different
characters; ordinary character row locks still serialize same-character writes.
Lock order is publication gate -> character -> item/equipment. The gate has an
eight-second transaction-local lock timeout and is released on commit/rollback.

`SaveAsync` now uses an explicit transaction and row lock rather than validating
outside its conditional update. It preserves optimistic revision checks and
increments once after validation. Existing atomic soft deletion does not interpret
catalog statistics and remains unchanged. Legacy raw inventory/equipment GETs
still return historical persistence rows; they are not silently repurposed as
active UI DTOs.

These are implemented guarantees for the **supported publication pipeline**,
reviewed in code, not newly proven PostgreSQL lock behavior in this milestone.
Arbitrary administrative SQL that ignores the publisher's synchronization is
outside that contract. No concurrent database operation was executed here.

## Additive API contract

New endpoint: **`GET /api/v1/dev/character/inventory-view`**.

It inherits the existing Development/enablement/loopback/private
`X-Ashenfall-Dev-Token` gate. It takes no account/character selection from the
client. The subject resolves the server-owned account; no active character
returns 404. Invalid authoritative inventory/catalog data produces generic 500;
database/timeout failures produce generic 503 without connection details.
The existing `/stats` route also has controlled read-error responses.

`CharacterInventoryView` fields:

| Field | Meaning |
| --- | --- |
| `schemaVersion` | Inventory-view protocol 1 |
| `characterId`, `characterRevision` | Server-owned active character and its revision |
| `historicalClassId`, `effectiveClassId` | Preserved original identity and resolved active class |
| `catalogReleaseId`, `catalogVersion`, `catalogHash` | Active release provenance; V2 hash for V2 |
| `items` | Owned item DTOs below, ordered by ID for stable presentation |
| `equipment` | Slot, owned-item ID and effective definition ID, ordered by slot |
| `effectiveStats` | Existing calculated level, HP, fixed damage, attributes and armor |
| `gameplaySnapshot` | Existing full Gameplay Snapshot V2 from the same view, or null for legacy V1 |

Each `InventoryItemView` contains `ownedItemId`, `historicalDefinitionId`,
`effectiveDefinitionId`, `code`, `displayName`, `category`, `rarity`, `stackable`,
`quantity`, `maximumStack`, `equipSlot`, `handRequirement`, `isEquipped`,
`equippedSlot`, `modifiers`, `visualKey` and `itemRevision`.

Modifiers contain `statCode`, `modifierKind`, decimal `amount` and
`gameplaySupported`. This flag identifies implemented gameplay fields; actual
contribution also requires `isEquipped`. Strength/dexterity/vitality/armor are
calculated/displayable data, but their modifiers are not flagged as implemented
combat effects. `attack_speed` is not exposed as a supported calculated modifier.
No mitigation, speed mechanic, requirement, icon, random affix or inventory
position is invented. Critical modifiers retain additive percentage-point units.

Illustrative **excerpt** from the synthetic test fixture, not a live HTTP response:

```json
{
  "schemaVersion": 1,
  "characterRevision": 1,
  "items": [{
    "code": "guardian_sword",
    "category": "weapon",
    "rarity": "common",
    "stackable": false,
    "quantity": 1,
    "maximumStack": 1,
    "equipSlot": "main_hand",
    "handRequirement": 1,
    "isEquipped": true,
    "equippedSlot": "main_hand",
    "itemRevision": 1,
    "modifiers": [{
      "statCode": "fixed_damage", "modifierKind": "flat",
      "amount": 8, "gameplaySupported": true
    }]
  }],
  "effectiveStats": { "level": 2, "maxHealth": 121, "damage": 35 },
  "gameplaySnapshot": {
    "schemaVersion": 2,
    "effectiveStats": { "level": 2, "maxHealth": 121, "fixedDamage": 35,
      "minDamage": 35, "maxDamage": 35,
      "criticalChancePercent": 5, "criticalDamageBonusPercent": 100 }
  }
}
```

Full responses include all identity/provenance fields specified above. Consumers
must treat character revision **and** catalog release/hash as the view's identity.
No equipment writes were added to Godot; existing equip/unequip request/204
response contracts remain unchanged. Legacy `/inventory` and `/equipment` shapes
are unchanged and should not be used as the new effective UI presentation.

## Compatibility and security

- No historical class/item IDs, successors, catalog records or hashes are changed.
- No new catalog hash version or gameplay snapshot version is introduced.
- V2 requires its complete progression/manifest and explicit compatible mappings.
- Existing legacy V1 service fallback to level one only applies to genuinely V1
  active content with no authored progression. It does not repair missing V2
  rules or manifests. The prior V1 gameplay snapshot factory's strict behavior
  remains unchanged; V1 extensions still are not attested by the V1 base hash.
- Account identity comes exclusively from the existing boundary. Aggregate
  construction rejects foreign item/equipment rows instead of leaking them.
- No public grant/quantity/reward API was introduced.
- HTTP redirect protection was not modified and its real TCP regressions remain
  in the passing suite. No secrets or private environment files were accessed.
- No Godot code or scene was modified. Encounter statistics and HP remain pinned;
  live refresh/current-HP policy still belongs to a subsequent approved milestone.

## Actual validation

Final non-database backend suite: **144 passed, 0 failed, 15 skipped, 159 total**.
The 15 database-writing opt-in tests remained disabled: four legacy publisher,
five live character/concurrency, four V2 publisher and two balance tests.
No skipped test is claimed as passing. Earlier baseline suite also passed after
the shared extraction; no formula/hash compatibility regression was observed.

Ten new pure tests in `ActiveCatalogConsistencyTests` cover:

- Historical class/item resolution and unchanged persisted IDs/revisions.
- A historical weapon bonus of +3 versus active +8: UI and V2 both use +8,
  giving level-two fixed/range damage 35 rather than historical 30; HP is 121.
- Allocation against the active level-two two-point budget.
- Missing, ambiguous and incompatible item mappings and missing class mappings.
- Invalid canonical hash, quantity constraints, stale revisions, ownership,
  slots and opposing-hand restrictions.
- Aggregate JSON identity/stack fields and ownership rejection.
- Display-only armor versus unsupported speed mechanics.
- Explicit V1 presentation without fabricated V2 combat fields.
- Loader rejection without an operation transaction and unchanged publisher keys.

Two new in-process HTTP security cases cover the aggregate route in Development
and Production: absent/wrong token and nonlocal requests are rejected before
database use. The first focused run (before the last two pure cases) reported
13 passed/0 failed/0 skipped, including three existing security cases.

Backend API/publisher/tests, Balance CLI and Godot C# builds passed with zero
warnings/errors. Headless standalone isolation passed at actual 100/100 HP and
25 damage without a catalog endpoint. Headless persistence-offline validation
passed: no encounter starts without a snapshot. All catalog/persistence endpoint
environment variables were removed from those Godot validation processes.

No PostgreSQL read/write or SQL execution occurred. Pure tests call the same
resolution, calculation and command-validation helpers as the service, but do
not prove the EF command sequence, real SQL permission/isolation behavior or
successful HTTP 200 aggregate against PostgreSQL. Existing controlled connection-
failure security tests exercise unavailable configuration, not a real database.

## Changed files

Created:

- `backend/Ashenfall.Api/Characters/EffectiveCharacterCatalog.cs`
- `backend/Ashenfall.Api/Characters/ActiveCatalogReader.cs`
- `backend/Ashenfall.Api/Characters/CharacterCatalogCommands.cs`
- `backend/Ashenfall.Api/Characters/CharacterInventoryView.cs`
- `backend/Ashenfall.Api/Catalog/Services/CatalogPublicationSynchronization.cs`
- `backend/Ashenfall.Tests/ActiveCatalogConsistencyTests.cs`
- This report.

Modified:

- `backend/Ashenfall.Api/Characters/CharacterService.cs`
- `backend/Ashenfall.Api/Characters/CharacterEndpoints.cs`
- `backend/Ashenfall.Api/Characters/GameplaySnapshotV2Reader.cs`
- `backend/Ashenfall.Api/Characters/GameplaySnapshotV2Factory.cs`
- `backend/Ashenfall.CatalogPublisher/CatalogPublication.cs` (constant aliases only)
- `backend/Ashenfall.Tests/CharacterEndpointSecurityTests.cs`

## Proposed isolated PostgreSQL validation — requires separate approval

Do not run database opt-ins indiscriminately. Existing live fixtures have pinned
release assumptions and must be adapted/reviewed for the selected environment.
No new live fixture or migration was created/executed here.

After approving an isolated environment and exact disposable fixtures:

1. Verify actual database/cluster/host/port, permissions, guards, active hashes,
   historical mappings and player/inventory fingerprints. Never use the protected
   development database or assume loopback proves the target.
2. Prepare authorized historical/active fixtures with different item modifiers
   and progression budgets. Keep the published hashes valid; no in-place edits.
3. Retrieve real authenticated inventory-view, `/stats` and V2 snapshot; assert
   shared effective values, provenance, ownership, revision and DTO metadata.
4. Exercise Save/equip/unequip/quantity using independent contexts: stale
   revisions, wrong owner, two-handed/off-hand, quantities and missing mappings.
   Verify failures leave no row/revision changes and success preserves original
   definition IDs while incrementing intended revisions only.
5. Observe a writer's shared advisory lock and character lock in PostgreSQL;
   prove publication waits, then prove a queued command sees the newly committed
   catalog. Check different-character commands remain concurrent. Verify old
   repeatable-read GETs keep a complete old view, fresh GETs see the new view.
6. Verify rollback for failures after locks/data reads and after mutation attempts,
   bounds on lock waits, and no deadlock with the publisher's lock order.
7. Repeat snapshots/aggregate reads after reconnect. Clean only exact authorized
   fixture rows, or roll back explicitly where independent connections permit it.
   Independently compare final hashes/guards/fingerprints using fresh connections.

No new positive live HTTP, concurrency or PostgreSQL acceptance is claimed until
these steps actually run. The shared-lock permission and supported-publisher
coordination are the most important remaining live checks.

## Limitations, rollback and recommendation

The loader currently reads historical definition collections per operation;
larger catalogs may require measured query optimization, not a cross-request
cache that loses transaction/release consistency. A new canonical hash check
is reused rather than changed. Legacy raw endpoints remain intentionally raw.
There is no UI client for the aggregate yet, no capacity model and no new game
mechanic. The two-context service constructor is retained for compatibility,
but catalog-dependent operation queries use only the character context.

Source rollback must selectively restore these six modified files and remove
only these seven additions, preserving unrelated owner work. No database rollback
is required because no database operation or schema change was performed.

**GO for code review and separately authorized isolated live validation.**
The scoped implementation and non-database regressions are complete. Do not
claim PostgreSQL acceptance, hot equipment refresh or Godot inventory readiness,
and do not begin 09D.3 without owner feedback.
