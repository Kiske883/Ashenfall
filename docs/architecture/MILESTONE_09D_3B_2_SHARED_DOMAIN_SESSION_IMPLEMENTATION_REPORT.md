# 09D.3B.2 — shared domain rules and in-memory session

Date: 2026-11-28. **Implemented and non-database validated. GO for B.2 owner
review; live PostgreSQL acceptance requires separate authorization.** B.3 was
not started. The owner's approval of all eight 09D.3B.1 decisions supersedes
that audit's historical implementation NO-GO, but does not extend this task's
scope to combat swapping, speculative persistence or database access.

## 1. Executive summary and actual scope

Godot and the backend now reference the same pure net8.0 `Ashenfall.Domain`
assembly. Existing character formulas were extracted with their decimal
arithmetic, order, rounding and bounds intact; backend compatibility adapters
delegate to them. Pure hit calculation/RNG also moved into that assembly,
retaining its namespace and behavior.

A new authenticated development `GET /api/v1/dev/character/session-bootstrap`
projects character, catalog calculation inputs, owned items, equipment and
effective parity assertions from one read-only REPEATABLE READ transaction.
The persisted preview uses that coherent bootstrap to initialize `GameSession`
and its original playable preparation world. Opening/closing the initialized
inventory and inspecting items use memory, without HTTP.

Equipment remains **confirmed** in B.2: existing PUT/DELETE, then a fresh
bootstrap, then atomic confirmed session replacement. No speculative command,
queue, autosave, receipt table or combat-policy change was introduced. Inventory
still pauses the encounter and equipment remains preparation-only.

## 2. Approval, baseline and preservation

Read the approved architecture audit and inspected current source before edits.
Read-only Git inspection confirmed branch
`feature/milestone-09d-loot-inventory-equipment`, with extensive existing modified
and untracked 09D work. No material contradiction with the audit was found.
Existing changes were preserved; no index, branch or Git history write occurred.

No PostgreSQL connection, SQL execution, live API connected to a database,
catalog operation, schema/migration change, secret-file read, character change
or inventory grant/removal occurred. Neither `ashenfall_dev` nor
`ashenfall_09b3_test` was accessed. Their current state was not inferred from
historical reports. Existing owner API processes were not stopped or contacted.

The approved target architecture remains local single-player authority, shared
rules, immutable session inputs, one intended writer and checkpoint catalog
reconciliation. Combat swapping, automatic off-hand displacement, attack-start
profile capture, non-pausing UI, 15-second dirty autosave, receipts, coalescing
and bounded shutdown synchronization remain **B.3**, not B.2 implementations.

## 3. Source changes

Created:

- `shared/Ashenfall.Domain/Ashenfall.Domain.csproj`.
- `shared/Ashenfall.Domain/RuleInputs.cs`: immutable character/progression/modifier
  inputs and shared stack invariant.
- `shared/Ashenfall.Domain/CharacterRules.cs`: the extracted rule implementation.
- `shared/Ashenfall.Domain/CombatDamageCalculator.cs`: the extracted pure hit
  algorithm and controlled RNG interfaces, retaining `Ashenfall.Combat` namespace.
- `shared/Ashenfall.Domain/GameSession.cs`: bootstrap records, strict domain
  coherence/parity checks, defensive collection freezing, pinned confirmed state
  and an equipment-intent validation boundary.
- `backend/Ashenfall.Api/Characters/CharacterSessionBootstrap.cs`: trusted
  projection factory, explicit V2 capability failure and transactional reader.
- `scripts/characters/PersistedCharacterClient.Session.cs`: required-field/duplicate
  key checks, typed decoding and domain validation through existing HTTP transport.
- `scripts/inventory/SessionInventoryProjection.cs`: immutable UI DTO projection.
- `backend/Ashenfall.Tests/GameSessionTests.cs` and
  `tests/fixtures/SessionFixture.cs`: non-database tests/synthetic response builder.
- This report. Godot generated `.cs.uid` companions during import; build outputs
  remain covered by existing bin/obj/.godot ignores.

Modified, preserving prior edits in each file:

- `Ashenfall.csproj`: domain reference and `shared/**/*.cs` compile exclusion.
- `backend/Ashenfall.Api/Ashenfall.Api.csproj`: domain reference.
- `backend/Ashenfall.Api/Characters/CharacterRules.cs`: compatibility adapters,
  including immutable input mapping; no second formula implementation.
- `CharacterCatalogCommands.cs` and `CharacterService.cs`: existing quantity/grant
  validation calls the shared stack invariant. Existing transaction/ownership/
  revision orchestration remains backend-owned.
- `CharacterEndpoints.cs`: additive route and controlled V1 capability response.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj`: links new transport/projection/
  fixture files and removes the old linked hit-calculation source.
- `CharacterEndpointSecurityTests.cs`: new route's gate/error coverage.
- `InventoryClientTests.cs`: explicitly selects the legacy composition for its
  existing inventory-view protocol tests; original assertions remain.
- `scripts/characters/PersistedCharacterClient.Inventory.cs`: distinguishes
  bootstrap capability rejection from equipment revision conflicts.
- `scripts/inventory/InventorySession.cs`: bootstrap-backed confirmed session,
  explicit initialization/reinitialization, catalog-change stop and legacy adapter.
- `scripts/characters/CharacterPersistencePreview.cs`: initializes from the
  bootstrap; an explicit encounter entry obtains a fresh bootstrap.
- `scripts/ui/InventoryWindow.cs`: removes implicit open refresh; explicit Refresh
  remains. Fresh encounter entry also remains available as safe retry.
- `scripts/combat/CombatDamageCalculator.cs`: compatibility-path comment pointing
  to the moved implementation; it no longer defines duplicate types/formulas.
- `tests/godot/InventoryUiValidation.cs`: synthetic bootstrap responses, request
  counts, cached/offline behavior and updated identity-based assertions.

No scene, art, health component, player/enemy scheduler, damage controller,
catalog hash implementation, publication workflow or database script changed.
`ActiveCatalogReader`, `EffectiveCharacterCatalog` and snapshot factories reuse
the shared rules through the existing `CharacterRules` facade without redesign.

## 4. Before/after dependency graph

```text
Before:
  Godot -> local hit-calculation source and inventory transport
  API -> EF/Npgsql + CharacterRules using persistence rows
  Tests -> API/Publisher + linked Godot hit-calculation source
  Publisher -> API; Balance CLI -> Publisher

After:
  Godot --------------------------> Ashenfall.Domain (net8.0, BCL only)
  API -> compatibility adapters --> Ashenfall.Domain
  Tests -> API/Publisher ----------> same domain assembly
        -> linked transport/projection/session adapter test sources
  Publisher -> API; Balance CLI -> Publisher (unchanged direction)
```

No Godot, ASP.NET, EF, Npgsql, HTTP, database entity or scene dependency exists
in the shared assembly. An assembly-reference regression checks that boundary.
Godot excludes shared library sources from recursive compilation and references
the built assembly instead. No new external package was introduced. Android
and other export targets were not certified in this desktop milestone.

## 5. Shared rule inventory and formula parity

`CharacterRules` now contains one implementation in the domain assembly:

- Contiguous progression, XP thresholds, derived level and attribute budget.
- Base + current-level bonus + allocated attributes as previously applicable.
- Flat/percent equipment aggregation and temporary modifier ordering:
  `(authored + flat) * (1 + percent / 100) + temporary`.
- Midpoint rounding away from zero; existing strict versus clamped modes.
- V2 minimum/maximum damage and additive critical percentage points; effective
  critical chance capped at 100 as before.
- Category/slot, quantity, one-/two-hand restrictions and stack limits.
- Hit-time inclusive damage roll, strict chance comparison, critical multiplier,
  rounding and controlled RNG seam in `CombatDamageCalculator`.

The backend still owns optimistic revision exceptions, trusted catalog/identity
resolution, EF mappings, transaction/advisory/row locks, persistence and SQL
constraints. Domain failures are ordinary rule validation errors, never EF or
HTTP types. SQL guards were neither weakened nor replaced.

The original 171 non-database regression cases remain passing. Existing
`CharacterAndCombatTests` exercise allocation, level/equipment/runtime ordering,
critical chances/bonuses, range endpoints, invalid RNG and rounding against the
shared implementation. New bootstrap parity tests assert known level-2 values
**105/27 unequipped** and **121/30 equipped**, with historical IDs resolved through
the existing backend mappings. These are synthetic fixture assertions, not
constants installed into gameplay or observations of the manual character.

## 6. Bootstrap contract and construction

Route: `GET /api/v1/dev/character/session-bootstrap`.

Existing Development/explicit enablement/loopback/private
`X-Ashenfall-Dev-Token` gate applies unchanged. Account/character selection is
server-derived. The reader uses one character context, one read-only REPEATABLE
READ transaction and existing `ActiveCatalogReader` full V1/V2 verification.
It loads character/owned/equipment state inside that transaction. Existing
inventory compatibility checks run before projection.

Fields include contract/ruleset version, character name/XP/allocations/revision,
historical/effective identities, class base/V2 combat inputs, complete selected
class progression, owned effective definitions and supported modifier inputs,
equipment, necessary mapping pairs and effective parity assertions. Nullable
authored base attributes retain the existing backend zero convention. Only
owned-item definitions are projected; unused global definitions, account IDs,
provider subjects and tokens are absent. `attack_speed` has no implemented
calculation and is not introduced as a supported bootstrap modifier.

404 means missing account/active character. V1-only capability returns controlled
409, without silently inventing V2 inputs. Database/provider failures retain
controlled 503 and invalid data 500 behavior. Existing inventory-view and
Gameplay Snapshot V1/V2 routes and response shapes remain unchanged.

Illustrative synthetic payload below: the `a...a` digest is a **synthetic marker**,
not a real catalog publication or a recomputed global hash. Actual backend
responses use the verified canonical V2 catalog hash.

```json
{
  "contractVersion": 1,
  "rulesetVersion": 1,
  "character": {
    "id": "11111111-1111-4111-8111-111111111111",
    "name": "Synthetic Dwarf",
    "historicalClassId": "22222222-2222-4222-8222-222222222222",
    "effectiveClassId": "22222222-2222-4222-8222-222222222222",
    "revision": 1,
    "values": { "experience": 100, "allocatedStrength": 0, "allocatedDexterity": 0, "allocatedVitality": 0 }
  },
  "catalog": {
    "releaseId": "33333333-3333-4333-8333-333333333333",
    "version": "synthetic-session-example",
    "hash": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
    "hashFormat": "ASHENFALL-CATALOG-CONTENT-V2"
  },
  "class": {
    "id": "22222222-2222-4222-8222-222222222222",
    "code": "dwarf_warrior", "visualKey": "dwarf_berserker",
    "baseHealth": 100, "fixedDamage": 25,
    "strength": 0, "dexterity": 0, "vitality": 0, "armor": 0,
    "minDamage": 25, "maxDamage": 25,
    "criticalChancePercent": 5, "criticalDamageBonusPercent": 100
  },
  "progression": [
    { "level": 1, "requiredTotalXp": 0, "healthBonus": 0, "damageBonus": 0, "attributePoints": 0, "minDamageBonus": 0, "maxDamageBonus": 0, "criticalChanceBonusPercent": 0, "criticalDamageBonusPercent": 0 },
    { "level": 2, "requiredTotalXp": 100, "healthBonus": 5, "damageBonus": 2, "attributePoints": 0, "minDamageBonus": 0, "maxDamageBonus": 0, "criticalChanceBonusPercent": 0, "criticalDamageBonusPercent": 0 }
  ],
  "definitions": [{
    "id": "44444444-4444-4444-8444-444444444444",
    "code": "guardian_sword", "displayName": "Synthetic Sword", "category": "weapon", "rarity": "common",
    "stackable": false, "maximumStack": 1, "equipSlot": "main_hand", "handRequirement": 1, "visualKey": "guardian_sword"
  }],
  "modifiers": [
    { "itemDefinitionId": "44444444-4444-4444-8444-444444444444", "statCode": "max_health", "modifierKind": "flat", "amount": 5 },
    { "itemDefinitionId": "44444444-4444-4444-8444-444444444444", "statCode": "max_health", "modifierKind": "percent", "amount": 10 },
    { "itemDefinitionId": "44444444-4444-4444-8444-444444444444", "statCode": "fixed_damage", "modifierKind": "flat", "amount": 3 }
  ],
  "classMappings": [], "itemMappings": [],
  "items": [{
    "ownedItemId": "55555555-5555-4555-8555-555555555555",
    "historicalDefinitionId": "44444444-4444-4444-8444-444444444444",
    "effectiveDefinitionId": "44444444-4444-4444-8444-444444444444",
    "quantity": 1, "itemRevision": 1
  }],
  "equipment": [],
  "effectiveStats": { "level": 2, "maxHealth": 105, "damage": 27, "strength": 0, "dexterity": 0, "vitality": 0, "armor": 0 },
  "combat": { "minDamage": 27, "maxDamage": 27, "criticalChancePercent": 5, "criticalDamageBonusPercent": 100 }
}
```

## 7. Validation, ownership and lifecycle

Client decoding requires every calculation field, including valid zero values
and explicitly nullable fields; duplicate keys, malformed types, unsupported
versions, invalid IDs/metadata/mappings/assignments and parity disagreement fail
closed. The domain calculates from raw class/character/progression/equipped
modifier inputs and compares every asserted effective stat. It does not subtract
old bonuses from rounded totals.

The filtered payload cannot recompute the complete global V2 hash. Backend
verification precedes projection; client validation checks metadata and subset
coherence, not an invented cryptographic inclusion proof. Historical compatibility
against actual source definitions remains a backend responsibility. The existing
canonical hash format is unchanged and checked against the shared format constant.

`GameSession` defensively copies and exposes read-only collections containing
immutable records. Character/catalog identity and calculation inputs are pinned.
Current confirmed database revision and local `StateVersion` are separate.
`AcceptConfirmed` validates a candidate entirely before publishing one state
reference. Failed validation leaves the previous reference untouched. Unchanged
revision/state does not advance local state version; unchanged revision with
changed state rejects. Existing owned IDs cannot silently change historical
definitions or regress item revisions.

`InventorySession` is the serialized HTTP adapter, not another mutable inventory
authority. Its production default uses `GameSession`; `Confirmed` creates a
read-only UI projection from that state. Controls hold display records, not an
editable second inventory. One operation gate prevents overlapping confirmed
requests. Idempotent initialization of an existing session performs no new HTTP.
No Godot objects, current HP, credentials or engine resources enter the domain.
`HealthComponent` remains the current-HP owner.

An explicit new encounter reinitializes from a fresh bootstrap and configures
health/damage before scene readiness. Once started, the accepted combat profile
and current HP remain independent of inventory display refreshes. Existing
movement, camera, enemy AI, attack timing and critical feedback are unchanged.

## 8. Request sequence and counts

```text
Before B.2:
  startup: gameplay-snapshot GET
  every open: inventory-view GET
  equip: PUT + inventory-view GET; unequip: DELETE + inventory-view GET

After B.2 (production preview):
  initialization: one session-bootstrap GET
  open / close / tooltip / repeated inspection: memory only (zero HTTP)
  explicit Refresh: one session-bootstrap GET
  equip: existing PUT + session-bootstrap GET
  unequip: existing DELETE + session-bootstrap GET
  explicit new encounter: one fresh session-bootstrap GET
```

Mutations still wait asynchronously for confirmation and refresh. They have not
become independent of backend latency. A successful write followed by a failed
bootstrap refresh remains an ambiguous/stale display case, not speculative
success. No automatic mutation retry was added.

## 9. Catalog changes, failure and stale behavior

Different release/version/hash, changed class/progression/definition/modifier/
mapping inputs or invalid parity cannot silently enter the pinned session.
A valid but different catalog-input set marks `RequiresReinitialization`, retains
the last confirmed state and blocks equipment commands. Explicit safe encounter
entry can obtain a newly validated session. Active encounters do not migrate.

The implementation conservatively requires reinitialization when the required
definition/mapping subset itself changes, even under the same catalog metadata.
Existing B.2 equip/unequip preserves that subset. Broader grants/deletion/loot
flows are not implemented here; no mutable catalog extension/cache was added.

An offline service does not prevent opening an initialized pack. Until an explicit
request fails, the client cannot know the backend is unavailable; cached state
is last confirmed data, not evidence of a new confirmation. A failed Refresh or
mutation marks it stale and preserves it. Recovery uses explicit Refresh or safe
reinitialization; initialization failure before any accepted bootstrap blocks
world startup with a visible error/retry and no demo fallback.

The legacy equipment endpoints still resolve the active catalog inside their
existing locks. They do not yet accept an expected catalog or durable operation
ID. Publication can therefore precede a command despite the client's old pinned
inputs; the subsequent bootstrap detects the mismatch instead of applying it
locally. B.2 does not promise historical-release write authorization or durable
idempotency. Those changes belong to B.3.

## 10. Automated results and executed builds

Final complete non-database .NET run: **204 passed, 0 failed, 17 skipped; 221 total**.
This includes the prior 171 passing cases, new session/bootstrap/transport/
performance cases and expanded authentication route coverage. Skips remain the
database/publisher/transactional live cases; all database opt-ins were disabled.

New coverage includes coherent projection and parity, historical class/item
mapping, unsupported/missing/duplicate/malformed inputs, version/metadata bounds,
V1 capability rejection, deep immutability, atomic/no-op confirmed replacement,
failed mutation/failed confirmation, catalog-change stop/reinitialization,
encounter restriction, shared stack/hands validation and infrastructure-free
assembly dependencies. Real loopback redirect tests for the new transport cover
301/302/303/307/308 and relative, same-origin and cross-origin locations, proving
no destination request. Existing successful authenticated transport tests remain.

| Build/check | Result |
| --- | --- |
| Godot C# project including domain reference | 0 warnings, 0 errors |
| Backend API, publisher and test projects, isolated output | 0 warnings, 0 errors |
| Balance CLI including API/publisher/domain references | 0 warnings, 0 errors |
| Godot headless editor import | Exit 0 |
| `InventoryUiValidation.tscn`, headless | Passed |
| Same integration scene, actual Compatibility/OpenGL renderer | Passed |
| Read-only `git diff --check` | No whitespace errors; normal CRLF/LF notices only |

During development, the first build caught a local variable scope collision;
it was corrected. The first session test used object identity across a fresh
deserialization rather than comparing the actual retained state; it now captures
the state immediately before the failed confirmation and asserts that exact
reference is retained. The UI probe also assumed unsorted fixture index zero;
it now resolves stable owned IDs. Finally, the new stale initialization status
initially disabled the inventory's entry retry; entry now remains available
because it always performs a fresh validated bootstrap. Final runs pass without
weakening mutation, catalog or combat restrictions.

## 11. Gameplay, UI and standalone evidence

The actual scene test uses an in-memory synthetic server over loopback TCP, not
a PostgreSQL-connected ASP.NET process. It verifies one bootstrap on startup,
zero extra reads for open/close/hover, actual movement and camera presence,
modal pause/resume, right-click and native drag equip/unequip, 45/85-item overflow,
scroll reachability, empty inventory display, snapshot failure/retry, catalog
mismatch rejection and cached/offline behavior. After taking damage, refreshing
or disconnecting does not heal or change pinned damage; an actual interrupted
attack and subsequent hit still work. Five confirmed fixture mutations remain
the only equipment writes to its synthetic in-memory server.

The empty-window compatibility probe explicitly exercises the legacy adapter;
the playable preview and other session interactions use the new bootstrap path.
Screenshot output is now opt-in with test-only `--capture`; this run did not
overwrite the owner's existing 09D.3/09D.3A images.

All ten standalone headless regression scripts exited 0:

- `validate_standalone_isolation.gd`: actual **100/100 HP and 25 fixed damage**,
  no catalog endpoint configured.
- `validate_persisted_offline.gd`: no world without accepted session data.
- `validate_mouse_navigation.gd`: click/held movement, WASD cancellation, camera.
- `validate_player_melee.gd`: targeting, hit timing, attack interruption.
- `validate_bidirectional_combat.gd`: damage both ways and HUD.
- `validate_health_damage_death.gd`: health/death and Guardian bar lifecycle.
- `validate_combat_feel.gd`: intentional dodge/retreat and interruptions.
- `validate_counterattack.gd`: four successful counters, Guardian defeated with
  player HP unchanged at 100.
- `validate_variable_damage.gd`: deterministic normal/critical impact and numeric
  feedback, including yellow critical numbers.
- `validate_dwarf_playable.gd`: presentation, movement, camera and original F5 scene.

No new manual Godot or live database acceptance is claimed from those runs.

## 12. Performance measurements and limits

Measured in the non-database desktop test process, 200 samples per inventory
size; samples include full domain validation/parity calculation. Fixtures have
distinct definitions and supported modifiers, with no equipped items. These are
microbenchmarks, not frame-time or live database/network benchmarks.

| Owned items | p50 ms | p95 ms | p99 ms |
| --- | ---: | ---: | ---: |
| 0 | 0.017 | 0.026 | 0.063 |
| 4 | 0.034 | 0.045 | 0.069 |
| 45 | 0.252 | 0.363 | 1.080 |
| 85 | 0.654 | 1.025 | 1.601 |

With a pending synthetic Refresh delayed by 250/2000/5000 ms, 100 cached UI
projections/tooltip inspections took **3.306/0.772/1.120 ms total**, respectively,
and issued **zero additional HTTP requests**. The existing request timeout may
terminate the 5-second delayed request; cached inspection does not wait for it.
These timings are observed samples and not cross-machine guarantees. The Godot
scene independently checks request counts across actual I/close/hover events.

No p95 rendered frame-time budget, allocation profile, export-platform performance
or real PostgreSQL cost is certified. Explicit refresh still performs backend
catalog loading/hashing; no unmeasured cross-request cache redesign was added.
Presentation projections allocate read-only display records on demand, not a
second mutable inventory; optimize only if measured UI costs justify it.

## 13. Reproducible non-database commands

Run at the repository root. These commands do not load `.env.local`, supply real
credentials, enable live tests or start a database-connected backend:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
$env:ASHENFALL_CATALOG_API_URL = $null
$env:ASHENFALL_CHARACTER_API_URL = $null
$env:ASHENFALL_CHARACTER_ID = $null
$env:ASHENFALL_CHARACTER_DEV_TOKEN = $null
$env:ASHENFALL_RUN_DB_TESTS = $null
$env:ASHENFALL_09B5_LIVE = $null
$env:ASHENFALL_09C3_PUBLISHER_LIVE = $null
$env:ASHENFALL_09C4_WRITE_TESTS = $null
$env:ASHENFALL_09D2B_ACCEPTANCE = $null
dotnet build Ashenfall.csproj
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj `
    "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B2/" `
    --logger 'console;verbosity=detailed'
dotnet build backend/Ashenfall.BalanceCli/Ashenfall.BalanceCli.csproj `
    "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B2Cli/"
$godot = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --editor --path . --import --quit
& $godot --headless --path . res://tests/godot/InventoryUiValidation.tscn
& $godot --path . --rendering-method gl_compatibility `
    res://tests/godot/InventoryUiValidation.tscn
$checks = @('validate_standalone_isolation','validate_persisted_offline',
    'validate_mouse_navigation','validate_player_melee','validate_bidirectional_combat',
    'validate_health_damage_death','validate_combat_feel','validate_counterattack',
    'validate_variable_damage','validate_dwarf_playable')
foreach ($check in $checks) {
    & $godot --headless --path . --script "res://docs/$check.gd"
    if ($LASTEXITCODE -ne 0) { throw "Failed: $check" }
}
```

Isolated output avoids replacing binaries owned by an existing API. The rendered
fixture exercises real Godot and TCP with **synthetic backend responses**; it is
not real ASP.NET/PostgreSQL HTTP acceptance. No mock response is substituted for
a claimed live database result.

## 14. Security, compatibility and rollback

The production preview retains the caller-owned HTTP client and lifetime
cancellation. Bootstrap uses the existing token header, explicit HTTP loopback
URL validation, five-second timeout, bounded 1 MiB response and
`AllowAutoRedirect=false`; no manual redirect following exists. Errors do not
surface credentials/provider detail. Neither UI nor domain connects to PostgreSQL.
The backend remains independently authoritative for persisted values.

`useBootstrap:false` is a **temporary compatibility composition**, explicitly
used by legacy inventory-view tests and the isolated empty UI probe. It is not
an automatic fallback if bootstrap fails; production defaults to true. It holds
only legacy confirmed DTOs, not another copy of the formulas. Remove it when
legacy composition/tests are intentionally retired after acceptance. Backend
`CharacterRules` adapters remain while API/publisher callers require those public
signatures. The old hit-calculator path is a comment, not a parallel implementation.

Rollback requires no database action. Selectively restore the prior preview
composition to its snapshot request and construct the legacy confirmed inventory
adapter; explicitly initialize/refresh that adapter before presentation. Keep
the shared formula assembly/adapters, so rollback does not reintroduce duplicated
rules. The additive bootstrap route may remain unused or be removed separately.
Do not reset whole files containing existing owner changes, delete inventory,
restore private backups or roll back catalog releases. Owner manages Git.

## 15. Classification, B.3 prerequisites and acceptance gate

**Implemented and tested:** shared rules, compatible backend delegation,
bootstrap factory/JSON/parity, immutable session, cached inventory presentation,
confirmed mutation flow, catalog stop behavior, security gates/redirects, builds,
synthetic UI/TCP integration and standalone/gameplay regressions.

**Implemented but not live-validated:** the new reader's actual PostgreSQL
REPEATABLE READ/read-only execution and authenticated positive bootstrap through
ASP.NET against the manual character. Source uses existing proven patterns, but
no new live transaction/isolation/ownership result is claimed. Existing 17 live
tests remain skipped and a live bootstrap consistency/concurrent-update acceptance
case must be added/executed under separate authorization.

**Deferred:** all B.3 combat swapping, attack-start profile capture, non-pausing
inventory, expected-catalog command envelope, operation receipts, ordered async
persistence/coalescing, autosave and bounded shutdown sync. No schema, leases,
journal, multiplayer, loot/reward/XP issuance, armor/speed formula, new items or
weapon art changes were introduced.

**Blocked:** no technical/execution-policy blocker was encountered. Live access
was excluded by the task, not attempted and then described as a failure.
**Assumptions:** trusted development bootstrap, one intended local writer, no
multiplayer security claim. Cached confirmation is not a claim of server liveness.

Owner acceptance now can rerun the synthetic rendered scene above without a
database. After **separate authorization for live PostgreSQL acceptance**, restart
the already verified test-only API with the newly built backend and domain DLL,
then launch a fresh editor with matching private process configuration. The
existing `backend/Start-AshenfallInventoryPreview.ps1` is the prior supported
test-only setup (default 127.0.0.1:5097); **it was not run here** and performs its
own native DB preflight. Do not reuse an unverified listener or an old API lacking
the new route. Never display/copy the token or point tests at the protected DB.

In that authorized live acceptance:

1. Open `res://scenes/world/CharacterPersistencePreview.tscn`, build C# and press
   F6. Expect the original visible preparation world, dwarf, camera/HUD and closed
   inventory after one bootstrap. Use the existing manual character; do not reset
   its current equipment or revision to an old report's baseline.
2. Open/close repeatedly with I and Close, inspect tooltips/scroll. Verify no
   extra GET on these gestures. Move/target as before when the pack is closed.
3. In preparation, equip/unequip through existing gestures. Expect confirmed
   PUT/DELETE plus bootstrap GET, asynchronous wait, then updated UI/revision.
   Do not expect local/offline equipment changes in B.2.
4. Stop only your known test API, then open the initialized pack: cached data
   remains available. Explicit Refresh reports failure/stale state. Closing
   returns control without resetting HP. Reconnect and explicitly refresh.
5. Enter an encounter: a new bootstrap is required. Inventory still pauses the
   simulation and blocks equipment changes. Test movement, dodge, attack timing,
   critical feedback and health loss. Refresh must not overwrite current HP or
   active combat values.
6. Do not publish a catalog to test this milestone; mismatch/reinitialization is
   already exercised synthetically. No manual-test character cleanup is required.

**GO for B.2 implementation review and separately authorized live acceptance.**
The source/non-database completion gate is satisfied. Do not claim live
persistence acceptance or start B.3 until owner feedback and its separate gate.
