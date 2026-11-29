# 09D.3A — inventory gameplay integration correction

Date: 2026-11-28. **GO for owner acceptance of the corrected integration.**
The actual persisted-preview scene was instantiated and rendered with synthetic,
authenticated loopback HTTP responses. The world, dwarf, camera, inventory
overlay, movement restoration and encounter entry were exercised together.
This is not a claim of a new live PostgreSQL or owner-operated acceptance run.
No PostgreSQL access, SQL, credential-file access, catalog change or Git
operation was performed. The manual character and its four inventory entries
were not accessed or changed. No 09D.4 work was started.

## Confirmed root cause

`CharacterPersistencePreview.tscn` still references the original
`AshenfallDwarfPlayableDemo.tscn`; neither the 3D world nor its camera had been
removed. The inspected 09D.3 `_Ready()` bound an inventory session and called
`SetOpen(true)`, but never called `LoadAsync()`. Only the inventory's encounter
button or retry action invoked the function that instantiated `AdventureScene`.
Closing the inventory merely hid its overlay. There was consequently no world,
player, camera or encounter in the scene tree, explaining the grey viewport.

The pre-inventory flow documented in the 09C.2B.2 implementation report loaded a
validated snapshot before instantiating the playable demo. The regression was
the new mandatory preparation UI replacing that automatic initialization.
This comparison used repository source and existing reports, not Git history.
The earlier inventory test even asserted an open pack and absent encounter at
startup; it did not assert a visible, controllable preparation world. It has
now been corrected to cover that missing integration requirement.

## Corrective implementation

The preview automatically fetches and validates a snapshot, configures health
and authoritative damage before `_Ready`, and instantiates the existing demo
world as preparation space. The inventory stays closed. The original player,
camera, navigation, presentation and HUD run normally. Configuration, HTTP or
snapshot failure still blocks initialization with a visible error and retry;
demo statistics are never substituted.

Preparation uses the same authored environment, not a new map: only its Guardian
subtree and enemy damage processing are disabled, and its melee marker cannot
be targeted. This preserves the existing safe preparation boundary while
allowing normal player movement. The Guardian remains visible and inactive.
Equipment commands remain available in this state.

The existing **Enter encounter** action requests a new valid snapshot and builds
a fresh, normally active demo instance. The old preparation instance is removed
only after snapshot validation and candidate configuration succeed. A failed
entry retains preparation and allows retry. Player position and runtime HP are
initialized for the new encounter, as in the previous explicit entry workflow.
The encounter snapshot is pinned, equipment mutations become unavailable, and
later inventory refreshes do not heal the player or replace combat values.

I opens the inventory over the retained world and pauses its processing/input;
I, Escape or Close restores the prior process mode. Pending pointer orders are
cancelled using the existing controller method. Closing the old world's modal
before replacement prevents transferring its disabled process state to the new
encounter. The existing GUI event boundary, right-click and drag/drop remain.

The existing panel is inset and its background dimming reduced so the 3D world
is visible around the modal. Grid, slots, tooltips, scrolling and statistics are
unchanged. Preview status/entry controls sit below the existing demo title and
instructions instead of overlapping them. The health HUD is unchanged.

## Changed files

- `scripts/characters/CharacterPersistencePreview.cs`: automatic playable
  preparation initialization, fresh encounter transition and status placement.
- `scripts/ui/InventoryWindow.cs`: panel margins and dimming only.
- `tests/godot/InventoryUiValidation.cs`: actual scene integration assertions,
  movement/modal/encounter checks and screenshots.
- This report, three new `images/09D3A_*.png` captures and their Godot import
  metadata. The existing five `images/09D3_*.png` UI captures were also regenerated
  by the existing validation scene against the corrected integration.

No scene, combat controller, HTTP client, backend service, database script or
catalog definition was changed.

## Actual rendered evidence

Godot 4.7.2 .NET, 1280 × 800, Compatibility/OpenGL on NVIDIA GTX 650. Captures
come from the actual viewport after rendered frames, not mockups or an isolated
inventory-only scene. The synthetic actor/45-item fixture intentionally differs
from the owner's real character/four-item inventory.

Before opening: original world and dwarf, inventory closed, HP 105/105.

![Playable preparation before inventory](images/09D3A_GAMEPLAY_BEFORE.png)

Inventory opened with I over the same paused 3D world.

![Inventory over the world](images/09D3A_INVENTORY_OVER_WORLD.png)

After Close: world retained, inventory absent, actual WASD movement restored.

![Playable preparation after inventory](images/09D3A_GAMEPLAY_AFTER.png)

## Executed validation

All runs unset `ASHENFALL_CATALOG_API_URL`. Database test opt-ins were explicitly
disabled. No existing API was contacted; the Godot fixture binds its own random
loopback port and generates a synthetic token in memory.

| Check | Actual result |
| --- | --- |
| Godot C# build, `dotnet build Ashenfall.csproj --no-restore` | Passed; 0 warnings, 0 errors |
| Complete .NET suite, isolated build output | 171 passed, 0 failed, 17 skipped; total 188 |
| `InventoryUiValidation.tscn`, headless | Passed |
| Same test scene, actual Compatibility renderer | Passed; viewport screenshots above |
| Godot headless editor import | Exit 0 |
| `validate_standalone_isolation.gd` | Exit 0; actual 100/100 HP, 25 damage without API |
| `validate_persisted_offline.gd` | Exit 0; no world initialized without valid snapshot |
| `validate_mouse_navigation.gd` | Exit 0; 0 failures |
| `validate_player_melee.gd` | Exit 0; 0 failures |
| `validate_bidirectional_combat.gd` | Exit 0; 0 failures |
| `validate_health_damage_death.gd` | Exit 0; 0 failures |
| `validate_combat_feel.gd` | Exit 0; 0 failures |
| `validate_counterattack.gd` | Exit 0; four successful counters, player HP 100, Guardian HP 0 |
| `validate_dwarf_playable.gd` | Exit 0; 0 failures, camera/presentation and movement preserved |

The integrated test asserts current camera and visible dwarf presentation,
closed startup, actual WASD displacement before/after Close, no displacement
while modal, both I toggle directions, GUI pointer isolation, right-click and
native drag equip/unequip, scrolling through 85 items, empty/stale states,
snapshot failure/retry and normal Guardian timing after entry. Its accepted
equipped fixture initializes actual health 121/121 and damage 30. After taking
10 damage, a refreshed 200-HP/40-damage view leaves gameplay at max 121,
current 111 and damage 30. API loss also retains that profile. A real logical
attack can still be interrupted by movement; a subsequent attack applies the
pinned 30 damage (60 if its existing critical roll succeeds), without healing.
These are synthetic fixture values, not new gameplay constants.

The 17 skipped tests require PostgreSQL/publisher/transactional acceptance
opt-ins. They were deliberately not enabled. The first default-output .NET
build failed with MSB3027/MSB3021 because an existing API process held its
apphost. That process was left running; the full suite then built and passed
with `-p:BaseOutputPath=$env:TEMP/Ashenfall09D3A/`. No owner process was stopped.
During expansion of the combat test, an initial probe disabled the target's
whole process subtree, which also removed its collider and made line-of-sight
fail. The test now disables only target physics processing; both final Godot
runs passed with real collision/hit validation intact. No combat change was
made to accommodate the probe.

Reproduce the synthetic scene without any database or real API:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
$env:ASHENFALL_CATALOG_API_URL = $null
dotnet build Ashenfall.csproj --no-restore
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe' `
    --path . --rendering-method gl_compatibility `
    res://tests/godot/InventoryUiValidation.tscn
```

The fixture's equipment requests modify only its in-memory synthetic server.
It never uses PostgreSQL, `.env.local` or real authentication secrets.

## Exact owner acceptance procedure

1. Stop the old F6 game and rebuild the Godot C# project. Keep the previously
   verified manual API/editor configuration if already available. Do not point
   the preview at an arbitrary local listener.
2. For a fresh configured editor/API, the existing launcher remains available:
   `& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1'`.
   It uses port 5097 by default and the existing private Windows user token.
   It performs its own test-database preflight; **this launcher was not executed
   in this task**, whose validation used synthetic HTTP exclusively. If 5097
   is occupied, preserve the existing listener and use a separately verified
   setup/free port rather than stopping an unrelated process.
3. Open `res://scenes/world/CharacterPersistencePreview.tscn` in the configured
   editor and press F6. After snapshot loading, expect the original visible 3D
   road, dwarf, camera and health HUD, with the inventory **closed**. Move using
   WASD and ground clicks. The visible Guardian is inactive during preparation.
4. Press I: verify the pack overlays the world. Inspect the existing four
   inventory entries, scrolling/tooltips and accepted equipment gestures.
   Equipment writes are owner-operated manual acceptance, not actions performed
   by this task. Current revision may already exceed the grant-time revision 5.
5. Close with I; reopen and close with the close button. Confirm movement resumes
   and UI clicks do not issue ground movement or attacks.
6. Choose **Enter encounter** from the pack or the world entry button. A fresh
   validated snapshot initializes the new encounter. The Guardian now behaves
   normally. Check movement, targeting, retreat, attack cancellation, combat
   feedback, health loss and victory/defeat. I remains available for inspection,
   but equipment changes are disabled and combat pauses while the pack is open.
7. During the encounter, disconnect only your known test API and inspect/close
   the pack: last confirmed data becomes stale, but runtime HP/damage remain
   pinned. A new scene/encounter requires the API again. Do not delete or reset
   the manual character or its inventory to repeat this test.

## Limits and rollback

Owner-operated F6 acceptance with the actual persisted inventory remains pending.
This run did not verify current database state, live equipment persistence or
the owner's embedded-editor renderer. Actual rendering used Compatibility;
the project's configured Forward Plus path was not independently certified.
The preparation state deliberately reuses the same world with an inactive
Guardian; entering an encounter replaces that instance and resets spawn/runtime
HP. This is the existing new-encounter boundary, not a new camp/map system.

Rollback should selectively remove this task's preview/UI/test changes and
associated evidence only, preserving unrelated work. Reverting the startup
correction restores the reported blocking behavior, so it is not recommended
as a functional fallback. No database rollback or inventory cleanup is needed
or authorized by this task. **Await owner acceptance before further milestones.**
