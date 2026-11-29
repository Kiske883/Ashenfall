# Milestone 09D.3 — visual inventory and equipment

Subsequent owner-authorized preparation: the existing manual character now has
four unequipped catalog item entries. See [manual acceptance setup](MILESTONE_09D_3_MANUAL_ACCEPTANCE_SETUP.md)
for actual grant IDs, backup, revision changes, targeted rollback and the
write-capable manual API launcher. The original implementation evidence below
remains unchanged; its read-only startup example is not suitable for equipment writes.

Date: 2026-11-27. **Implemented and validated with synthetic responses and actual
Godot rendering. GO for owner visual acceptance; live PostgreSQL/manual equipment
acceptance remains pending separate authorization.** No 09D.4 work was started.

No PostgreSQL connection, fixture, SQL execution, database test opt-in, migration,
catalog publication, private credential-file read or Git operation occurred.
The accepted 09D.2B database baseline is historical evidence, not newly inspected
state. Existing database records were not accessed or modified by this task.

## Visual design and components

The persisted preview now contains an original charcoal/aged-metal modal with
bronze edging, a serif title, restrained rarity colors, readable aligned statistics,
an equipment silhouette and reusable vector item marks. The existing health HUD
is unchanged; the new Theme is scoped to the inventory, not installed globally.

- `scenes/ui/InventoryWindow.tscn` and `scripts/ui/InventoryWindow.cs`: modal
  layout, loading/error/empty states, statistics, refresh, camp entry and I/Escape.
- `scenes/ui/InventoryItemSlot.tscn` and `scripts/ui/InventoryItemSlot.cs`: reusable
  inventory/equipment cell, tooltip, right-click and native Godot drag/drop.
- `scripts/ui/InventorySilhouette.cs`: original vector paper-doll silhouette.
- `themes/InventoryTheme.tres`: reusable surfaces, bronze borders, button/focus
  states and tooltip styling. Georgia/Times are requested as installed system
  title fonts with platform fallback; no font files or external assets were copied.

The asset inspection found no existing 2D item icon set. Existing known visual
keys select original sword/axe marks; other entries use category marks. These
are presentation fallbacks, not new persistent icon mappings. No proprietary
artwork, large asset dependencies, UI particles or new gameplay systems were added.

Common/uncommon/rare/epic/legendary retain separate restrained colors. Equipped
owned items remain in the pack with a bronze marker and also appear in their
equipment slot: this is two presentations of one stable owned ID, not duplicated
ownership. Names and full details appear in tooltips and drag previews.

## Inventory and equipment interaction

The grid has eight columns and at least 40 cells. Additional owned items add
complete rows inside a vertical ScrollContainer. No capacity, inventory coordinate,
rearrangement, merge/split or stack-management rule is introduced. Nothing is
discarded when more than 40 items are returned.

The seven supported slots are head, chest, hands, legs, feet, main hand and off
hand. An equipped two-handed weapon visibly reserves the off hand. Right-click
equips an unequipped wearable or unequips a worn item. Dragging onto the authored
equipment slot equips; dragging a worn item onto a pack cell unequips. Consumable
and quest tooltips explicitly say they cannot be equipped. There is no use-item,
loot, grant, crafting or currency interaction.

Tooltips show name, rarity, category, available slot/hand requirements, relevant
quantity, equipped status, effective modifiers and visual key. Unequipped bonuses
are explicitly inactive. Informational attributes/armor are marked as having no
combat effect; the statistics panel also identifies them as reference values.
No level/class requirements or unsupported mechanics are invented.

## Backend client and state handling

`PersistedCharacterClient.Inventory.cs` extends the existing transport as a partial
class. Its existing constructor and `CreateHttpClient()` remain compatible.
`InventoryView.cs` contains typed client DTOs and strict decoding/validation.
`InventorySession.cs` owns the last confirmed view and one in-flight operation.
None depends on Godot or a database driver; tests compile the same client files.

Existing routes only:

| Operation | Request |
| --- | --- |
| Load/refresh | `GET /api/v1/dev/character/inventory-view` |
| Equip | `PUT /api/v1/dev/character/equipment`, JSON `{ ownedItemId, slot, expectedRevision }` |
| Unequip | `DELETE /api/v1/dev/character/equipment/{slot}?expectedRevision=...` |
| Fresh encounter | Existing `GET /api/v1/dev/character/gameplay-snapshot` |

No client account selector is sent. The backend still derives identity from its
configured subject; the client requires the exact configured character ID.
Historical/effective IDs are consumed as returned, never resolved locally.

Validation checks required fields, types, duplicate JSON properties, supported
schema, GUIDs, positive revisions, provenance/hash shape, statistics bounds,
item ownership identifiers, quantity/equipment consistency and agreement with
the nested Gameplay Snapshot V2. Unknown additive fields are tolerated; missing,
malformed, inconsistent or unsupported data is rejected as a whole.

An atomic busy gate prevents overlapping reads/commands. Pending commands keep
the last confirmed appearance and show feedback. The client does not optimistically
move equipment. After HTTP 204 it reloads the view and requires an advanced
character revision. A failed/old refresh keeps the prior confirmed view marked
stale and blocks further changes until a successful explicit refresh.

HTTP 409 triggers one authoritative GET and informs the player to choose again;
the mutation is never retried automatically. Timeouts/network failures can have
an uncertain server outcome, so the same stale/read-back policy applies. Empty
inventory is a real successful empty response, never an offline substitute.

## Camp boundary and frozen combat profile

The demo has local player/enemy states but no trustworthy global combat-state
boundary suitable for enabling equipment writes between attacks. No proximity,
cooldown or enemy-state heuristic was invented.

**Explicit safe scope:** the persisted preview starts at camp. Inventory loads
first; the player can change equipment there. `Enter encounter` fetches a fresh
validated gameplay snapshot, then initializes the existing encounter before
adding it to the tree. Snapshot failure blocks startup visibly and allows retry.
There is no silent demo-stat fallback. This is a bootstrap interaction change,
not a new combat/progression system.

After entry, equipment commands are disabled for the entire encounter. The pack
can still be opened and refreshed. New displayed stored statistics apply only
to a future encounter; they do not replace the pinned combat profile or heal
the current player. F6/new scene instance starts a new camp/encounter flow and
requires a new valid snapshot. No automatic current-HP persistence was added.

While the pack is open, the encounter subtree's process mode is suspended and
restored on close. This pauses the whole local encounter, including enemies,
rather than granting selective invulnerability. The header says it is paused.
Combat timings/formulas are unchanged and resume after closing the pack.

## Input isolation and lifecycle

The modal fills the viewport, controls stop relevant mouse events, and a final
post-GUI unhandled-input boundary consumes native drag events that controls may
leave unaccepted. It preserves the GUI's own drag handling while preventing
world unhandled movement/combat callbacks.

I toggles the pack and Escape closes it; repeats and Ctrl/Alt/Meta chords are ignored.
Focus is released on transitions. Closing while a drag is active waits for its
release. `PlayerController.CancelPointerOrders()` clears only queued/held pointer
orders before suspension, preventing an old held-click order from leaking out
of the modal. Existing movement/combat methods and camera code were not refactored.

Scene-owned cancellation stops pending work on exit. UI continuations resume on
Godot's context and check object/tree lifetime before rendering. Only the stored
view changes after refresh; the active player's health/damage are never written
by inventory rendering or equipment callbacks.

## Security and standalone isolation

The new methods use the existing redirect-disabled HttpClient factory and reject
all 3xx before consuming data. No manual redirect following is implemented.
Loopback HTTP base URL, no user-info/query/fragment/path, explicit character and
private token checks remain. Invalid control characters in tokens are rejected
before constructing a request. Authentication uses `X-Ashenfall-Dev-Token`, not
Bearer. Tokens remain process memory and are not placed in scenes/logs/assets.

Requests have linked cancellation and a five-second timeout. Inventory bodies
are bounded to 1 MiB including streamed bodies without Content-Length. An oversized
inventory produces a clear error and preserves prior data; it is not truncated.
The backend continues to enforce ownership, revision, slots and quantities.
This local development token/camp boundary is not production authentication,
multiplayer authority or an anti-cheat mechanism.

The inventory is instantiated only by the explicitly configured persisted preview.
The standalone demo does not instantiate it or issue character API requests.
No project autoload, main scene, catalog configuration, backend contract or
server endpoint changed. No database package was added to Godot.

## Actual validation

| Check | Actual result |
| --- | --- |
| Complete non-database .NET suite | **171 passed, 0 failed, 17 skipped; 188 total** |
| New inventory client/session cases | **21 passed** within that suite |
| Database opt-ins | All disabled; original 15 plus 2 acceptance tests skipped |
| Godot C# build | Zero warnings/errors |
| Backend build | Zero warnings/errors, isolated output |
| Balance CLI build | Zero warnings/errors, isolated output |
| Godot headless editor import | Passed |
| Synthetic Godot UI integration, headless | Passed |
| Actual Windows/OpenGL GUI scenario at 1280×800 | Passed; rendered captures inspected |
| Standalone isolation | 100/100 HP and 25 fixed damage, no catalog endpoint |
| Persisted offline | No encounter starts without valid configuration/snapshot |
| Player melee foundation | Zero failures |
| Combat feel | Zero failures; interruption, retreat, Guardian timings preserved |
| Counterattack, standalone | Zero failures; four hits defeat Guardian with player HP 100 |

New .NET cases cover decoding/malformed identity/data, empty/40/41/80 items,
tooltips/informational modifiers, request headers/method/body/revisions, successful
equip/unequip read-back, duplicate prevention, encounter read-only scope, conflict
refresh without mutation retry, offline/stale state, old post-command response,
HTTP errors and unsafe URLs/tokens.

The new real TCP redirect cases exercise 301/302/303/307/308 for inventory GET,
equip PUT and unequip DELETE, with relative, same-origin and cross-origin targets:
45 controlled requests across five theory cases. Destination and source listeners
receive no subsequent redirected request. These are synthetic credentials and
isolated local listeners, not database/API acceptance against PostgreSQL.

`tests/godot/InventoryUiValidation.tscn` is an explicit debug-only validation scene,
not an autoload or production fallback. It starts its own synthetic loopback
HTTP listener and exercises the actual persisted preview and normal UI. It proves:

- 45 items render 48 cells; 85 render 88 and the last item is reachable by scrolling.
- Native right-click and native Godot drag/drop equip/unequip through the client.
- Pack/equipment pointer events do not reach a world unhandled-input witness.
- Camp does not automatically start gameplay; failed snapshot startup and retry work.
- The new encounter starts with its synthetic equipped 121 HP / 30 damage profile.
- A later response showing 200 HP / 40 damage changes only the panel: actual player
  remains maximum 121, current 111 after a hit, and damage 30. No healing occurs.
- Active-encounter equipment writes remain blocked. Offline refresh preserves
  visibly stale last-confirmed data; I closes and restores encounter processing.

Development failures were corrected and not counted as passes: the initial focused
run had 13 passes/1 failure because a malformed-fixture string replacement changed
nothing; the fixture was corrected. Initial GUI runs exposed event injection/layout
synchronization issues and the real post-GUI drag event leak, which was fixed.
The dummy headless display is taller than the real window; its scroll test now
uses a bounded pack viewport while retaining the scroll/reachability assertions.
Final rendered and headless validations passed. No live database validation or
human/manual acceptance is claimed.

## Rendered screenshots

All images are actual Godot viewport captures of the synthetic test scene at
1280×800, not mockups. They contain no real account data or credentials. The
200/40 profile in later images is deliberately synthetic test data demonstrating
display-versus-encounter separation, not a published balance change.

![Camp inventory](images/09D3_INVENTORY.png)

![Item tooltip](images/09D3_ITEM_TOOLTIP.png)

![85 items and scrolling](images/09D3_OVERFLOW.png)

![Empty inventory](images/09D3_EMPTY_INVENTORY.png)

![Backend unavailable, last confirmed data](images/09D3_BACKEND_UNAVAILABLE.png)

## Changed repository files

Modified:

- `scripts/characters/CharacterPersistencePreview.cs` — camp bootstrap and modal binding.
- `scripts/characters/PlayerController.cs` — targeted pointer-order cancellation method.
- `scripts/characters/PersistedCharacterClient.cs` — partial declaration/documentation;
  existing authentication/redirect factory remains unchanged.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj` — compile the same pure client files.

Created:

- `scripts/inventory/InventoryView.cs`, `InventorySession.cs`.
- `scripts/characters/PersistedCharacterClient.Inventory.cs`.
- `scripts/ui/InventoryWindow.cs`, `InventoryItemSlot.cs`, `InventorySilhouette.cs`.
- `themes/InventoryTheme.tres`.
- `scenes/ui/InventoryWindow.tscn`, `InventoryItemSlot.tscn`.
- `backend/Ashenfall.Tests/InventoryClientTests.cs`.
- `tests/godot/InventoryUiValidation.cs` and `.tscn`.
- This report and the five rendered PNGs above.
- Godot-generated `.cs.uid` metadata for the seven new Godot-side C# files.

No backend production, schema, seed, catalog publisher, credential, Godot main-scene
or project configuration change was made. Task-owned rendering processes exited;
their synthetic HTTP listeners were disposed. Only ordinary build caches and
sanitized task output remain in the local temporary directory. An intermediate
task-created layout PNG was removed; unrelated owner work was preserved.

## Manual acceptance plan — subsequent authorization required

Do not execute database acceptance or persistent equipment changes on the basis
of this implementation report alone. No PostgreSQL access is authorized by this
implementation task. First obtain approval for read-only manual acceptance on
`ashenfall_09b3_test`; obtain separate fixture/mutation approval for equipment tests.

### Offline visual/input acceptance now

Open `res://tests/godot/InventoryUiValidation.tscn` in Godot .NET and F6 for the
automated synthetic scenario. It uses only its own loopback test double, exits
after validation and cannot run as a release-build fixture. The PNGs provide
static inspection. Use the real preview below for sustained player acceptance.

### Proposed read-only setup after owner approval

1. Independently verify the exact local database/cluster identity, guards, active
   release/hash and manual character against 09D.2B. Stop on drift; do not repair.
2. Use a new private PowerShell session. Do not load `.env.local` or the ordinary
   development startup helper, which may select a different database.
3. Build a fresh API into isolated output. Choose a free port and require the
   listener to belong to the process just started before sending a private token.
4. Use explicit read-only connection defaults for this first phase; this prevents
   accidental persistent equipment writes even if a gesture is attempted.

Proposed configuration, not an execution log:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
$manualPort = 5097
if (Get-NetTCPConnection -LocalPort $manualPort -State Listen -ErrorAction SilentlyContinue) {
    throw 'Port occupied; stop rather than reuse an unverified API.'
}
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = "http://127.0.0.1:$manualPort"
$env:ASHENFALL_DB_CONNECTION = 'Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app;Options=-c default_transaction_read_only=on'
$env:ASHENFALL_CHARACTERS_ENABLED = '1'
$env:ASHENFALL_DEV_IDENTITY_SUBJECT = 'manual-09c2b1-d9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
$env:ASHENFALL_DEV_IDENTITY_TOKEN = [Environment]::GetEnvironmentVariable('ASHENFALL_CHARACTER_DEV_TOKEN','User')
if ([string]::IsNullOrWhiteSpace($env:ASHENFALL_DEV_IDENTITY_TOKEN) -or $env:ASHENFALL_DEV_IDENTITY_TOKEN.Length -lt 32) {
    throw 'Existing private user token is unavailable; do not print or replace it blindly.'
}
$env:ASHENFALL_CHARACTER_DEV_TOKEN = $env:ASHENFALL_DEV_IDENTITY_TOKEN
$env:ASHENFALL_CHARACTER_API_URL = "http://127.0.0.1:$manualPort/"
$env:ASHENFALL_CHARACTER_ID = 'd9a62a3c-4996-4276-8ab8-2c4d6f2ec988'
Remove-Item Env:ASHENFALL_CATALOG_API_URL -ErrorAction SilentlyContinue
$manualBuild = Join-Path $env:TEMP 'Ashenfall09D3Manual'
dotnet build backend/Ashenfall.Api/Ashenfall.Api.csproj --no-restore `
    "-p:BaseOutputPath=$manualBuild/" -p:UseAppHost=false
if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
$manualDll = Join-Path $manualBuild 'Debug\net8.0\Ashenfall.Api.dll'
$manualApi = Start-Process dotnet -ArgumentList @(('"' + $manualDll + '"')) `
    -WorkingDirectory (Get-Location).Path -WindowStyle Hidden -PassThru
$owned = $false
for ($attempt = 0; $attempt -lt 50; $attempt++) {
    if ($manualApi.HasExited) { throw 'Isolated API exited during startup.' }
    $listeners = @(Get-NetTCPConnection -LocalPort $manualPort -State Listen -ErrorAction SilentlyContinue)
    if ($listeners.Count) {
        if (@($listeners | Where-Object { $_.OwningProcess -ne $manualApi.Id }).Count) {
            throw 'Listener ownership mismatch; do not send the token.'
        }
        $owned = $true
        break
    }
    Start-Sleep -Milliseconds 200
}
if (-not $owned) { throw 'API readiness timeout; stop and inspect this task-owned process.' }
# Launch a fresh editor so it inherits these variables:
Start-Process 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe' `
    -ArgumentList @('--editor','--path','C:\Propio\Proyectos\Ashenfall')
```

Listener ownership is a mandatory checkpoint: every OwningProcess must equal
`$manualApi.Id`; stop if startup exits or the listener never appears. Existing
private pgpass supplies PostgreSQL passwords.
Do not echo tokens, record transcripts or send tokens in command arguments.

Read-only F6 checklist:

1. Open `res://scenes/world/CharacterPersistencePreview.tscn` in the new editor.
   Camp opens first. Confirm the real empty inventory if the approved baseline
   remains unchanged: 40 cells, level 2, maximum HP 105, range 27–27, 5% critical
   chance and +100% bonus. No items should be invented to populate this screen.
2. Check I/Escape/close, focus, tooltips where real items exist, loading, empty
   state, resizing/readability and no accidental world input.
3. Enter the encounter; verify actual HUD/player initial 105/105 HP and existing
   combat behavior. Open the pack: the encounter pauses and equipment is read-only.
4. Take damage, open/refresh/close: no healing, damage override or revision write.
   Check WASD, held-click release, targeting, camera and dodge after closing.
5. Stop only `$manualApi` after verifying its identity. Refresh should show last
   confirmed/offline state; closing the pack should resume the pinned encounter.
   Restart the same isolated process and refresh; do not reuse another listener.
6. Restart/F6 again and confirm a new valid snapshot is required. Test missing
   character/wrong token/offline by explicit process configuration changes and a
   new editor process, without exposing tokens or changing database records.

### Equipment acceptance after separate mutation approval

Use a new uniquely identified synthetic account/character and compatible owned
items, not the owner's existing manual character. Before setup, approve backup,
exact fixture IDs, privileges, mutation scope and dependency-ordered cleanup;
verify database/cluster and all baseline fingerprints. Do not publish a catalog.

Then use an explicitly configured fixture API/editor with approved write capability:
exercise right-click, both drag directions, occupied-slot replacement, two-hand
restrictions, quantity display, stale revision via an independent approved client,
request failure/read-back and duplicate gestures. Verify backend revisions and
view/stats/snapshot agreement; start a fresh encounter to apply accepted changes.
After the owner's tests, clean only ledger-owned fixtures and independently verify
all baseline fingerprints and preserved catalog/manual character. No fixture
creation or cleanup commands were executed or authorized here.

Stop only task-owned processes and close the private shell/editor after testing.
No database rollback is needed for the current implementation. Never automatically
restore a backup or broaden cleanup on an unexpected difference.

## Limits, rollback and recommendation

No new live PostgreSQL/UI end-to-end result is claimed. Human visual/manual
acceptance, alternate resolutions/DPI, localization and broader accessibility
remain owner review items. Current item marks are original fallback drawings,
not a finished authored icon library. Very large inventories may need measured
virtualization later; the current bounded response fails clearly rather than
silently hiding data. Older positive GDScript scripts assuming automatic preview
startup/V1 fixed-only damage were not executed; the new engine fixture exercises
the actual camp, V2 startup and frozen-profile flow instead.

The pause/camp policy is deliberately conservative: no changing equipment even
after an enemy dies within the same encounter. Relaxing it requires a separately
designed trustworthy encounter-state boundary. Updated inventory statistics are
not a live combat refresh or production authorization boundary.

Source rollback must selectively remove the new UI/client/session/test resources,
restore only the preview's prior bootstrap, remove the targeted pointer method,
partial extension and test compile links, preserving all unrelated owner work.
Do not reset entire files or perform database rollback/migrations.

**GO for owner acceptance of the implemented prototype and separately authorized
manual testing. NO-GO for claiming live equipment acceptance or starting 09D.4
without further owner approval.**
