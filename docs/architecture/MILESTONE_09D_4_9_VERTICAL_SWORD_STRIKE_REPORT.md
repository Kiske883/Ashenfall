# 09D.4.9 ? natural vertical sword strike

**Ready for owner manual acceptance. Milestone 09D.4 remains OPEN.**
Validated 2026-12-07. No database, catalog, balance, mesh/material, inventory,
gem or Guardian changes. No credentials, real API, owner character or backup
were accessed; no Git mutations were performed.

## Root cause and baseline correction

The sword's local **Y** is its length, **?X** its edge direction and **?Z** its
broad-face normals. The old attachment aligned the cylindrical handle with the
procedural fist but inherited the axe's blade indexing. Its resting cutting
edges pointed mostly sideways. The 09D.4.8 correction operated only during an
already rejected lateral attack; alignment against that path did not establish
a correct forward-facing edge in guard or walking.

The baseline now puts the blade in the forward/up plane, with broad faces
outward. The handle's longitudinal mounting is calibrated against the accepted
natural resting fist: handle axis, center and finger contact are preserved.
The wrist is not forced through an arbitrary global roll to compensate. The
forward/up blade direction remains `(0.060, 0.859, -0.509)` in character-local
coordinates. Walking retains its accepted grip offsets, step clock, blade
oscillation and shield targets; its blade roll stays coherent with the guard.

During implementation, actual palm/forearm measurement caught excessive wrist
folding when roll was forced through the old attachment. Correcting the mounting
and coordinating the elbow solved this. Guard palm bend matches the accepted
resting fist at 51.07 degrees; the sampled complete attack stays within 60 degrees
in this procedural rig. These are presentation checks, not anatomical guarantees.

## New attack

The previous Guardian-derived attack and attack-only roll curve are **not
sampled**. Their assets remain unchanged; only the accepted resting bind data
is reused. The Guardian remains a visual reference in the development harness.

The replacement has four simple phases:

- **Wind-up:** raise the grip from about 0.856 m to 1.20 m and bring the blade
  toward upright, with restrained torso preparation.
- **Descending cut:** move through a fixed sword-side vertical plane. The blade
  accelerates toward the already captured impact; the torso inclines slightly
  forward. The elbow follows the hand while avoiding excessive wrist folding.
- **Follow-through:** continue downward, with the hand drawing back slightly.
  There is no rightward sweep or longitudinal wrist spin.
- **Recovery:** blend smoothly back to the corrected forward/up guard or the
  current accepted walking pose.

Wind-up ends at 70% of the captured impact time. Continuous position/angular
velocities cross the actual impact; follow-through uses 28% of the remaining
recovery. The existing attack-entry and interruption blends remain intact.
No animation event applies damage; cadence, impact, range, mobility and captured
attack intent remain owned by the unchanged combat controllers.

The actual rendered tip descends **1.791 m**, with **0.694 m** front/back span
and no lateral sweep at the displayed precision. Actual mesh vertices and
triangle normals?not only declared joint axes?verify the cutting plane. At
impact the measured moving edge aligns essentially 1.0 with transverse cutting
motion, with negligible face-leading movement. Direction is not evaluated at
the stopped follow-through endpoint, where velocity normalization is undefined.

## Rendered evidence

Complete 30 fps clips use the final runtime pose implementation, with both
sword-only and sword-and-shield configurations:

| View | Sword only | Sword and shield |
| --- | --- | --- |
| Gameplay camera | [Video](images/09D4_9/gameplay_sword.mp4) | [Video](images/09D4_9/gameplay_shield.mp4) |
| Front | [Video](images/09D4_9/front_sword.mp4) | [Video](images/09D4_9/front_shield.mp4) |
| Side | [Video](images/09D4_9/side_sword.mp4) | [Video](images/09D4_9/side_shield.mp4) |

[Side sequence](images/09D4_9/side_sequence.png),
[front sequence](images/09D4_9/front_sequence.png),
[front guard](images/09D4_9/front_sword_guard.png),
[walking guard](images/09D4_9/gameplay_shield_walk.png), and
[impact diagnostic](images/09D4_9/impact_high.png) show the actual geometry.
Walking clips: [sword](images/09D4_9/walk_sword.mp4) /
[shield](images/09D4_9/walk_shield.mp4).

Actual synthetic gameplay preview: [wind-up](images/09D4_9_sword_only_windup_detail.png)
and [strike](images/09D4_9_sword_only_strike_detail.png).

The front/side sequences, guard and impact renders were inspected. Full-motion
files are supplied for owner playback; automated checks do not certify visual
quality. Close camera clips use physical elapsed time with a short guard hold.
The side-by-side Guardian comparison uses equivalent named phases, without
requiring the dwarf to reproduce the Guardian's trajectory. Raw frames remain
in `.godot/09D4_9_frames`; existing FFmpeg encoded the clips without installation.

## Validation and changed files

| Executed check | Result |
| --- | --- |
| Final Godot C# build | 0 warnings, 0 errors |
| Headless editor import/startup | Passed, exit 0 |
| Rendered comparison/geometry harness | Passed, 4,562 checks; complete multi-view captures |
| Final headless geometry suite | 4,564 passed, including stricter actual-impact checks; no screenshots claimed |
| Final rendered equipment/gameplay harness | 65 passed |
| PhysicalCombatValidation / AttackIntentValidation | 36 / 26 passed |
| Approved axe animation / combat-feel validators | 0 failures in each |
| Focused .NET EquipmentSynchronizationTests / PhysicalCombatTests | 49 passed, 0 failed, 0 skipped |

Coverage retains grip reachability, actual geometry edge/face orientation,
monotonic descent, bounded lateral travel, wrist/elbow continuity, preserved
walking/shield behavior, walk-to-attack and recovery transitions, interruption,
safe queued equipment changes, existing inventory/gem interactions, damage and
standalone 100 HP / 25 fixed damage. The old trajectory-equality assertion was
replaced by the newly authorized vertical-motion requirements; meaningful
combat and equipment assertions were retained.

An early short Vulkan wrist-diagnostic run reported its measurements but did
not exit within its bound; the runner terminated it. The temporary early-exit
branch was removed; wrist validation remains in the full harness, whose rendered
and headless runs completed.

One intermediate build retried a DLL copy while an owned test process was
finishing; it succeeded. The final build was clean. Authoring wrist checks led
to the corrections described above. No unresolved final test failure remains.
Inherited `ASHENFALL_*` configuration was cleared in validation processes;
gameplay harnesses used synthetic loopback responses. Live database and real
API acceptance were not run for this presentation-only task.

Changed files:

- `scripts/characters/DwarfSwordMotion.cs`: corrected baseline indexing,
  preserved walking motion and new descending cut.
- `scripts/characters/EquipmentPresentationController.cs`: use the calibrated
  sword attachment; equipment synchronization logic is unchanged.
- `tests/godot/SwordComparisonValidation.cs`: real mesh, palm/forearm, elbow,
  guard/walk and vertical-trajectory checks; front/side/gameplay full-cycle capture.
- `tests/godot/EquipmentVisualValidation.cs` and
  `tests/godot/AdvancedGameplayValidation.cs`: vertical-sword validation switches
  and revised pose expectations.
- This report, `MILESTONE_STATUS.md`, new evidence and import sidecars.

No existing animation resources or equipment geometry were modified.

## Owner launch and acceptance

Reuse the existing training environment. Close the prior launcher-owned editor
first; F8 alone leaves its API available. Run:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance -Training
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press **F6**.
The launcher was not run against the real environment during this task.

1. Equip the sword alone; inspect the forward/up guard and forward-facing edge.
2. Walk, stop and turn; verify the accepted arm movement and coherent blade roll.
3. Attack repeatedly: raised wind-up, vertical descending cut, downward
   follow-through and smooth recovery. Inspect wrist comfort from several facings.
4. Repeat with the shield; confirm its accepted side carry and safe transitions.
5. Cancel before/after impact, change equipment during a committed attack and
   recheck the accepted two-handed axe. Mobility must remain unrestricted.

The existing harness can reproduce evidence without backend/database:

```powershell
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe' --path 'C:\Propio\Proyectos\Ashenfall' --rendering-driver vulkan 'res://tests/godot/SwordComparisonValidation.tscn' -- --vertical-cut --capture
```

Remaining limitations: prototype rigid procedural hands/arms, a rectangular
blade without a modeled sharpened bevel, view-dependent foreshortening and
subjective animation quality pending owner acceptance. Future visual replacement
needs its own grip/presentation adapter; domain and persistence remain unaffected.
No new gameplay features or subsequent milestone were started.

**GO for owner manual acceptance; keep 09D.4 OPEN.**
