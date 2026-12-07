# 09D.4.5 — equipment visual consistency and interaction

2026-12-07. **GO for owner manual acceptance. 09D.4 remains OPEN.**

The owner considers equipment functionality satisfactory and requested minimum
visual coherence, not an artistic overhaul. The existing inventory layout,
catalog, statistics, progression, combat authority and persistence contracts
are preserved.

## Gem interaction and presentation

Gem glyphs, slot borders, tooltip frames, inspection, occupied sockets, ground
loot and pickup feedback now use the primary attribute color:

| Attribute | Color |
| --- | --- |
| Strength | `#FF4141` |
| Vitality | `#398CFF` |
| Critical chance | `#2CDB70` |

`ItemVisualIdentity` remains the central metadata-based palette. The existing
`critical` gem tag resolves through its supported `critical_chance` modifier.
Names are not parsed. Gem rarity remains textual in inspection/tooltips;
non-gem rarity colors remain unchanged.

Dropdown insertion has been removed. Select equipment and drag a loose gem
onto an empty socket. Compatible sockets highlight green; incompatible drops
show the forbidden cursor and compatibility feedback. Occupied sockets show
the colored gem, its identity/name, and an Extract alternative. Drag an occupied
gem onto any pack cell to extract. Right-clicking a loose gem inserts it into
the selected compatible item's first empty socket as a contextual alternative.
Releasing outside a valid target cancels without sending a command.

Operations use the existing typed commands, expected character/item revisions,
journals, receipts and reconciliation. The extraction target derives the host
and socket from the current session, not from an untrusted drag payload. A
confirmed response refreshes the same authoritative statistics and inventory.
No gem is reconstructed during extraction.

Fixed an interaction conflict: selecting a gem on mouse press replaced the
equipment inspector before dragging began. Gem inspection now occurs after a
completed click; a drag retains the selected equipment's socket targets.

## Icons and equipment presentation

Nine original replaceable SVG resources in `assets/icons/equipment/` provide
`sword`, `axe`, `shield`, `head`, `chest`, `hands`, `legs`, `feet` and `gem`
silhouettes. `EquipmentIconLibrary` uses a fixed whitelist of presentation keys
and caches textures. Unknown types retain a generic fallback. There is one
asset per type, not per rarity. Equipment icons use neutral metal/leather
colors with rarity borders; gems use attribute tint and attribute borders.

The confirmed model problem was the procedural `BattleAxe` geometry and its
two hand-grip constraints: no equipment-to-presentation binding existed.
`EquipmentPresentationController` now consumes the accepted `GameSession`
equipment state and effective definitions. It does not calculate statistics,
change equipment, initiate HTTP or command the player.

- `dwarf_battle_axe` retains the original mesh and exact approved two-hand IK
  path and animations.
- `guardian_sword` attaches `scenes/equipment/GuardianSword.tscn` to the right
  hand grip, hiding the original axe.
- The existing shield has a null catalog visual key. An explicit presentation
  mapping from its stable `test_shield` code selects `warden_shield`, attaching
  `WardenShield.tscn` to the left hand without changing the catalog.
- Unarmed state hides both weapon representations. A two-handed main-hand
  weapon suppresses the shield. Mesh instances are reused, not duplicated on
  each update.

Sword/unarmed poses use independent wrist targets and elbow poles; the left
hand no longer follows an invisible axe grip. A sword attack moves the right
arm through a provisional slash while the shield stays in a separate guard.
The accepted body/locomotion animation clock is reused, with explicit visual
phase sampling from the committed attack elapsed time and duration. Existing
two-handed hand placement is unchanged. The attack hint reflects the visible
weapon. Death releases the alternate arm solver to the existing defeat pose.

An equipment swap during a committed attack queues its visual change until
that attack ends. The old weapon/shield presentation stays with the captured
offense; the next configuration appears afterward. Damage, impact validation,
cadence, target intent and interruption remain owned by existing combat rules.
Weapon scenes contain no collision or hit-authority nodes.

A fast reload test exposed a second issue: an unchanged session version could
skip binding after a world replacement. Each new world now explicitly resets
the presentation-application cache and binds equipment immediately, including
camp-to-encounter transitions and resumed encounters.

## Replaceability and remaining coupling

The sword's grip is its scene origin with blade along local +Y. The shield
uses the left-hand attachment and a local forward face. Both are native
replaceable scenes; their geometry/materials can be replaced by GLB instances.
Hand attachments and head/chest/pelvis armor anchors are exposed at the current
rig boundary. They introduce no persistence or combat dependency on a mesh.

The procedural rig still knows its own node names, original axe markers,
gauntlets and boot vertices. A future skeleton/animation replacement needs a
presentation adapter and retargeted clips/IK, not a domain or database redesign.
Full modular armor, final weapon animations, rarity-specific world models and
final material/lighting quality remain deferred. The shield is a simple
provisional faceted model; sword grip/poses still need owner visual acceptance.
Normal-camera occlusion and dark prototype lighting can hide a far-side hand;
detail captures supplement, rather than replace, normal-camera inspection.

## Actual validation

| Check | Result |
| --- | --- |
| Backend regression suite | **469 passed, 0 failed, 36 database-dependent skips**; write opt-ins disabled |
| New Godot equipment/interaction harness | **38 checks passed**, rendered and headless |
| Existing advanced gameplay harness | **32 checks passed** |
| Physical combat / attack-intent harnesses | **36 / 26 checks passed** |
| Inventory UI harness | Passed: visible world, modal input isolation, scroll, native equipment dragging, failure/retry, local synchronization and no free healing |
| Standalone health/death, dwarf playable, combat feel, counterattack scripts | Exit 0, zero failures; original two-handed grip and four-hit zero-damage counterplay preserved |
| Real API reads and restart | Two owned loopback API processes, authenticated session/inventory/advanced-state/physical snapshot GETs; anonymous 401; unchanged before/after persistence fingerprints |
| Builds | Godot and affected backend/acceptance tooling passed, zero warnings/errors |
| Godot import/render | Import exit 0; actual Vulkan Forward+ captures inspected |
| Documentation/diff integrity | Relevant `git diff --check` and image-link/whitespace checks passed; no index changes |

The new harness executes actual native gem drag gestures: invalid drop,
cancellation, compatible-target highlighting, insertion, immediate modifier
refresh, extraction with exact generation hash preservation, and no movement
or attack from inventory dragging. It also checks unarmed/axe/sword/shield
transitions, walking, reload, queued mid-attack visuals and captured cadence.
Its backend is explicitly synthetic HTTP; it does not mutate PostgreSQL.
Early harness runs corrected a stale test actor reference and waiting for
Approach rather than committed Attack. The actual reload binding defect above
was then reproduced headlessly and corrected; final checks passed.

No live mutation test is claimed in this milestone. Live gem/equipment mutation
and visual persistence after a complete owner gameplay restart remain manual
acceptance tasks. The 36 backend skips are not counted as executed passes.

## Before and after evidence

The before image is the archived 09D.4.4 synthetic preview capture. New images
are actual renders of the real preview against an explicit synthetic session,
with unchanged gameplay-camera orientation. Detail views change camera size
only inside validation tooling; idle captures turn the test actor toward the
camera. No runtime camera settings were changed.

![Before: old inventory glyphs](images/09D4_4_inventory_1280x800.png)
![After: recognizable icons and attribute-colored gem borders](images/09D4_5_inventory.png)
![Gem socket interaction](images/09D4_5_sockets.png)
![Original two-handed axe](images/09D4_5_axe_detail.png)
![One-handed sword](images/09D4_5_sword_detail.png)
![Sword and shield](images/09D4_5_sword_shield_detail.png)

Normal-camera evidence: [axe](images/09D4_5_axe_gameplay.png),
[sword](images/09D4_5_sword_gameplay.png),
[sword and shield](images/09D4_5_sword_shield_gameplay.png),
[walking](images/09D4_5_sword_walk.png),
[attack](images/09D4_5_sword_attack_gameplay.png),
[attack detail](images/09D4_5_sword_attack_detail.png),
[unarmed](images/09D4_5_unarmed.png).

## Live acceptance preparation and launch

Read-only inspection verified PostgreSQL 18, loopback port 5432, database
`ashenfall_09b3_test`, cluster `7708337984335018212`. The active release remains
`a4d44000-0000-0000-0000-000000000001`, version
`character-progression-20-09d4-v3-20261207`, canonical hash
`972a7f780ce07d1518ada5e335588f4c877da693018c013943cb59a68f027c36`.

Reuse the existing inventory acceptance character:
`8874c5f8-277a-4da1-9546-8aaa208f1275` (500 XP, level 3, revision 88).
It already has **20 owned items**, including four sword rarities, two generated
two-handed axes, shields, chest pieces and supported gems. Five gems are loose
(critical chance/vitality); strength is available in existing sockets for
extraction. Compatible hosts have 1–4 sockets. No new grants were necessary.

Examples for identification in private diagnostics, not required in the UI:

| Item | Existing owned ID |
| --- | --- |
| Legendary axe | `3aeb9ec2-cb5e-4436-b801-a5207da34bff` |
| Legendary sword | `30d48209-eff4-46de-859a-c384d7342900` |
| Legendary shield | `eb4f4868-1840-4e9e-bb88-5efbbcd4aedb` |
| Loose critical gem | `2c83c500-9a2e-4762-8fb3-feba5e7a0adb` |
| Loose vitality gem | `cb0e0840-94b3-4891-9a78-1ff13a4024a7` |

Run in PowerShell:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press F6.
The existing launcher verifies the catalog, restricted role, authenticated
contract 2/ruleset 2 and historical policy. No credentials need to be displayed.
For prolonged visual combat testing, the existing optional `-Training` switch
raises preview Guardian HP and disables rewards; it does not alter the catalog.

1. Inspect sword/axe/shield/armor icons and the red/blue/green gem borders.
2. Select equipment with an empty socket. Drag a compatible loose gem into it;
   check the saved stat change. Drag it back to a pack cell; verify the same gem
   returns once. Try an invalid target and cancel a drag outside the inventory.
3. Equip a sword, then a shield. Close the pack and inspect idle, movement and
   attacks. Unequip the shield before equipping a two-handed axe, preserving
   existing slot rules. Unequip both hands to inspect unarmed presentation.
4. Swap equipment during an attack. The committed visual finishes before the
   new weapon appears; subsequent attacks use the accepted new profile.
5. Wait for save confirmation, stop with F8, rerun F6, then close/relaunch the
   editor/API. Verify gear, gems, names and visible equipment persist. F8 keeps
   the owned API available; closing the launched editor performs bounded shutdown.

## Changes and preservation

- New `scripts/ui/EquipmentIconLibrary.cs`, nine SVGs/import settings, two
  `scenes/equipment/` resources and `EquipmentPresentationController.cs`.
- Updated `InventoryItemSlot`, `GemSocketTarget`, `AdvancedEquipmentPanel`,
  `InventoryWindow`, gem tooltip copy in `InventoryView`, and loot presentation.
- Updated the dwarf rig/presentation adapter and preview world binding.
- New `tests/godot/EquipmentVisualValidation.cs` partial harness and dispatch;
  existing metadata regression assertion extended for the real `critical` tag.
- Explicit read-only `equipment-http` acceptance-tool mode reuses existing API
  startup/ownership/redirect protections. No production API code was changed.
- This report, milestone status, captures and Godot UID sidecars.

No PostgreSQL writes, grants, fixtures, migrations or publications occurred.
The original owner character remains at 100 XP/revision 65; its preservation
fingerprints and original backup were checked. No credentials were exposed,
no protected database was accessed, and no Git mutations were performed.

Rollback is selective presentation/tooling reversal only. Preserve all prior
milestone changes; no database rollback or backup restoration is needed.
**Stop at owner manual acceptance; do not close 09D.4.**
