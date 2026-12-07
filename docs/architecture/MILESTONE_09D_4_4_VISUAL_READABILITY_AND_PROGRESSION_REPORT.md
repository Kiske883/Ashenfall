# 09D.4.4 — visual readability and character progression

2026-12-07. **GO for owner manual acceptance; 09D.4 remains OPEN.**
The owner provisionally accepted the previous inventory, rarity statistics,
equipment progression, gems and ground-loot workflow. This change retains that
layout and those mechanics. No graphical overhaul was undertaken.

## Confirmed cause and correction

Fresh read-only PostgreSQL inspection confirmed that the active class had only
level 1 at 0 XP and level 2 at 100 XP. The HUD deliberately rendered a full bar
at the last authored level. Characters at 225/500 accumulated XP were therefore
already at its cap; their XP was saved correctly. The bar also used low-contrast
default styling. It now has a dark background and amber fill.

`CharacterExperienceProgress` projects the authoritative bootstrap thresholds
in the shared domain. The HUD displays level, total accumulated XP, progress
within the current level, XP remaining, and an explicit maximum-level state.
Confirmed reward reconciliation reports character level-up alongside existing
item level-ups. It does not heal current HP or rewrite saved XP.

## Published progression

Only `ashenfall_09b3_test` was accessed, on verified loopback PostgreSQL 18,
port 5432, cluster `7708337984335018212`. Existing pgpass authentication was used;
no passwords or persistent authentication tokens were retrieved or exposed.

- Active release: `a4d44000-0000-0000-0000-000000000001`.
- Version: `character-progression-20-09d4-v3-20261207`.
- Integrity format: `ASHENFALL-CATALOG-CONTENT-V3`.
- Canonical hash: `972a7f780ce07d1518ada5e335588f4c877da693018c013943cb59a68f027c36`.

Levels 1 and 2 retain every authored value. For levels 3–20, total XP threshold
is `50 × level × (level − 1)`. Cumulative HP bonus is `5 + 3 × (level − 2)`;
cumulative fixed-damage bonus is `2 + floor((level − 2) / 2)`.
Existing min/max-specific bonuses, critical bonuses and allocation-point values
remain zero. No attribute formula, equipment statistic, rarity weight, combat
timing or enemy balance was changed. These are authored catalog rows; the game
does not calculate XP costs using a hardcoded curve. Existing versioned catalog
authoring and canonical validation continue to govern later changes.

| Level | Total XP | Base-class HP including level bonus | Base-class damage including level bonus |
| --- | ---: | ---: | ---: |
| 1 | 0 | 100 | 25 |
| 2 | 100 | 105 | 27 |
| 3 | 300 | 108 | 27 |
| 4 | 600 | 111 | 28 |
| 5 | 1,000 | 114 | 28 |
| 10 | 4,500 | 129 | 31 |
| 15 | 10,500 | 144 | 33 |
| 20 | 19,000 | 159 | 36 |

Equipment, generated properties and gems still contribute through existing
authoritative calculations. Accumulated XP above an old cap is retained and now
resolves against the extended thresholds. XP can continue accumulating at level
20; the HUD then shows maximum level.

## Catalog, policy and persistence compatibility

A rolled-back rehearsal used the actual publisher, then a fresh connection
confirmed the candidate was absent and the original release was still active.
The subsequent real publication used `V2CatalogPublication` and its normal
validation, exclusive publication synchronization and atomic transaction. It
cloned the definitions and explicit historical mappings and added 18 level rows.
There was no migration, rebuild, trigger bypass or direct character XP update.

Publication-time fingerprints matched for all persistence tables, including
policies, generated instances, sockets, encounter runs, drops and receipts.
The original release remains retired with its original canonical hash
`ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159`.

Existing reward policies pin their original catalog hash. Without a correction,
a pending historical encounter would reject rewards after publication.
The backend now independently loads and rehashes the exact historical manifest,
validates the immutable policy against it, resolves every generator through
explicit compatible item mappings, and authorizes only that policy hash against
the active catalog. Missing, ambiguous or incompatible references still reject.
Historical definitions, policies, generated properties and encounter outcomes
are never rewritten. Active snapshot readers still require an active release.

Two equivalent successor policies were published for new acceptance encounters:

| Policy | ID | Canonical hash |
| --- | --- | --- |
| `09d4.4-ordinary-v1` | `a4d44000-0000-0000-0000-000000000002` | `38b98ba7ea80753001dd6aa648a07839d7914d79514f566c95548ec90a4b35e3` |
| `09d4.4-guaranteed-v1` | `a4d44000-0000-0000-0000-000000000003` | `a6fa1c39cc20915d5fb0282a6e6e34cd96df951225fcd4c064abf4af7d21775c` |

Only policy/catalog identities and mapped definition IDs differ; reward amounts,
generator ranges, rarity balance, gem compatibility and equipment XP are retained.
Independent audit verified all **33 policies and 61 instance records**. All
**26 database guards** remain enabled. The original owner character remains at
100 XP, revision 65, with its historical class ID, inventory, equipment and
equipment receipts unchanged; all four scoped preservation fingerprints match.
The original private backup remains untouched and its SHA-256 was reverified.

## Presentation palette

`ItemVisualIdentity` centralizes presentation metadata; display names are never
parsed to determine gem attributes. Known gem tags or an unambiguous supported
base modifier determine the family. Unknown legacy gems remain neutral.

| Rarity | Color | Supported gem family | Color |
| --- | --- | --- | --- |
| Normal | `#E5E7EB` | Strength | `#FF4141` |
| Magic | `#3399FF` | Vitality | `#398CFF` |
| Extraordinary | `#C05CFF` | Critical chance | `#2CDB70` |
| Legendary | `#FFBC38` | — | — |

Rarity colors cover equipment glyphs, borders, names, tooltip frames, inspection,
ground-loot labels and pickup feedback. Gem glyphs, socket occupancy and details
use attribute colors; rarity borders/names remain independent. Rarity and gem
attribute text remains visible. Reserved presentation conventions are resistance
white, intelligence purple, dexterity yellow; no such gameplay families were added.

## Executed validation

| Check | Actual result |
| --- | --- |
| Final backend regression suite | **469 passed, 0 failed, 36 skipped**; database opt-ins disabled |
| Focused palette/progression/compatibility tests | 16 cases included in the backend total |
| Installed PostgreSQL rollback suite | Final **38 passed, 0 failed, 2 phase-inapplicable skips** |
| First installed-suite run | 37 passed, 1 failed, 2 skipped; policy-publication fixture still pinned the old catalog. Corrected the fixture to resolve current definitions/hash; no guard or assertion was weakened |
| Publication rehearsal | Successful transactional activation, complete rollback, independently verified candidate absence |
| Existing encounter compatibility | 8 acceptance characters read; 4 pending defeats executed and rolled back; all persistence fingerprints unchanged |
| Near-threshold service test | Real 275 → 300 XP reward, authoritative level 2 → 3 and item-XP processing; complete rollback preserved the manual fixture |
| Actual loopback API | Two separately started API processes: authenticated bootstrap contract 2/ruleset 2, inventory, advanced state, physical snapshot; anonymous 401; fresh-process persistence and unchanged fingerprints |
| Actual launcher, `-NoEditor` | Progression, existing guaranteed inventory, and existing ordinary inventory modes passed exact preflight and HTTP checks; owned APIs stopped after testing |
| Launcher synthetic/lifecycle tests | 56 control-flow passes, 2 native stand-in lifecycle passes |
| API, domain, publisher, administration, Balance CLI and Godot builds | Passed, zero warnings/errors |
| Godot headless import | Exit 0 |
| Godot advanced gameplay | 32 checks passed |
| Godot physical combat / attack intent | 36 / 26 checks passed |
| Godot inventory interaction harness | Passed, including actual visible-world initialization, input isolation, equipment, scroll, failure/retry and no healing |
| Standalone health/death, dwarf playable, combat feel scripts | All exit 0, zero failures, no persistence configuration |
| Rendered Forward+ captures | 1024×768, 1280×800, 1600×900 layout; supported gem colors, rarity identity, XP progress and visible level-up inspected |
| Rendered palette pixels | All seven requested colors present in actual viewport data; 480–5,261 matching pixels per color (two-channel-unit tolerance) |

The installed suite includes real concurrency, rollback, reward idempotency,
socket/ownership integrity and pending-drop publication compatibility checks.
Private before/after evidence and logs are stored outside the repository. No
database-dependent skip is represented as an executed pass.

## Rendered evidence

These are actual Godot Vulkan Forward+ renders of the real preview using an
explicit **synthetic HTTP fixture**, not screenshots of the live database.
They demonstrate presentation and the real reward/HUD integration independently
of the live PostgreSQL/API tests above.

![Rarity and independent gem colors](images/09D4_4_inventory_1280x800.png)
![Gem attribute inspection](images/09D4_4_gems.png)
![XP progress at 275 total XP](images/09D4_4_gameplay_xp.png)
![Character level-up and unchanged current HP](images/09D4_4_level_up.png)

Additional captures cover smaller/larger windows, socket controls, comparison and
tooltips under `images/09D4_4_*.png`.

## Exact manual launch and acceptance

Run in PowerShell; no token needs to be pasted or displayed:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -ProgressionAcceptance
```

This verifies the exact new catalog, restricted app role, session contract 2,
ruleset 2 and policy before opening Godot. It uses private per-launch process
authentication, disables redirects/proxies and verifies listener ownership.
Normal writable equipment persistence is enabled. No provisioning occurs at launch.

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press F6.
Acceptance character **Ember Pilgrim**, `cfa2026f-1657-468f-8534-137baf8f6a1f`,
starts at level 2, **275 total XP, 175/200 level progress, 25 XP remaining**,
revision 36, 11 saved items and one equipped weapon. It earned its XP/items
through normal reward/pickup services. Initial verified physical snapshot:
105 HP, 48–50 damage including its generated weapon, 5% critical chance,
+100% critical damage bonus. Equipment changes may legitimately change these.

1. Inspect gem colors and rarity text/borders, tooltips and sockets. Close the
   inventory and enter the encounter. Movement remains available.
2. Defeat the Guardian once: expect 300 total XP, level 3, 0/300 progress and
   visible character level-up feedback. Collect the saved ground loot.
3. Check equipment XP and modifiers, socket insertion/extraction and a custom
   name; wait for confirmation. Current HP must not refill from a stat refresh.
4. Stop with F8, rerun F6 and confirm XP, level, items, names, sockets and saved
   equipment. Close/relaunch the editor/API and repeat to accept restart persistence.

For the owner's existing four-rarity showcase, use `-InventoryAcceptance`;
add `-OrdinaryLoot` for its separate ordinary-drop character. Both now validate
the new active catalog and their exact immutable historical encounter policies.
Those characters' existing XP/history was preserved. The showcase already had
500 XP before this task and now legitimately resolves to level 3.

Keep the launcher session open. F8 leaves the API available. Closing its launched
editor allows the existing bounded save grace, then shuts down only its owned API.
The near-threshold character is intentionally left persisted for acceptance.

## Files and limitations

- Presentation: `scripts/inventory/ItemVisualIdentity.cs`, `InventoryView.cs`,
  `SessionInventoryProjection.cs`; `scripts/ui/InventoryItemSlot.cs`,
  `AdvancedEquipmentPanel.cs`; `scripts/loot/GroundLootMarker.cs`,
  `EncounterRewardCoordinator.cs`.
- Shared projection/compatibility: `shared/Ashenfall.Domain/CharacterExperienceProgress.cs`,
  `AdvancedGameplay.cs`; backend `ActiveCatalogReader.cs`,
  `EffectiveCharacterCatalog.cs`, `Advanced/AdvancedPersistence.cs`.
- Explicit tooling: new `ProgressionAcceptance.cs`, its `Program.cs` dispatch,
  and `Start-AshenfallInventoryPreview.ps1`.
- Regression/captures: `VisualProgressionTests.cs`, test-project linkage,
  `AdvancedEquipmentLiveTests.cs`, `InventoryUiValidation.cs`,
  `AdvancedGameplayValidation.cs`, nine captures, Godot-generated UID sidecars,
  this report and milestone status.

The level-20 curve is provisional balance, not a fully paced twenty-level
adventure. No new allocation-point economy was introduced. Legacy unknown gem
families intentionally remain neutral. Existing prototype art and gem management
UX remain artistic debt. Legacy launch modes pinned to older catalogs still fail
closed; use the explicit modes above. A Python image-library probe was unavailable;
no dependency was installed. Rendering validation uses Godot itself.

Rollback must be a validated forward catalog publication, retaining historical
references and all accumulated XP. Do not delete published rows, remove high-level
rules while characters depend on them, reset character data or restore the old
pre-migration backup over newer gameplay state. There is no schema rollback.
No `ashenfall_dev` access, Git mutations or unrelated gameplay work occurred.

**Owner visual/gameplay and restart acceptance remains required. Do not close 09D.4.**
