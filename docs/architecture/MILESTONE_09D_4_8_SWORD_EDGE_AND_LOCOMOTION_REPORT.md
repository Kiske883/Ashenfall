# 09D.4.8 ? sword edge alignment and locomotion polish

**Ready for owner manual acceptance; 09D.4 remains OPEN.** Validated 2026-12-07.
Only sword longitudinal alignment and walking motion were changed. No database,
catalog, balance, Guardian, axe, shield, inventory, gem or authentication
implementation was changed. No real API, credentials, owner character or backup
was accessed; no Git mutations occurred.

## Root causes and targeted correction

The existing sword mesh uses **Y for its length, ?X for the cutting edges and
?Z for broad-face normals** (blade dimensions 0.075 ? 0.62 ? 0.025 m).
09D.4.7 preserved the Guardian-derived full wrist orientation but did not
calibrate its longitudinal roll against the dwarf's retargeted cutting path.
Before correction, the impact edge was 34.5 degrees off the transverse movement
plane: edge/velocity alignment 0.8243 and face/velocity alignment 0.5662. This was
an oblique cut with substantial face-leading movement, rather than a completely
perpendicular flat slap.

A separate native roll curve now follows the measured trajectory of a point
0.72 m along the blade. The development baker projects its velocity perpendicular
to the blade and aligns the nearest of the two cutting edges. Rotation prepares
smoothly during wind-up, tracks the cutting plane through strike/follow-through
and returns to zero in recovery. At impact the correction is approximately
36.34 degrees; it peaks near 55 degrees during preparation. It is **zero in the
accepted guard**, not a global mesh rotation.

The runtime composes this roll with the existing Guardian-derived orientation.
The existing hand-basis/handle binding then rotates the wrist and resolves the
forearm with the grip fixed; the sword child attachment is unchanged. The baked
09D.4.7 grip path, blade direction, torso, body shift, impact mapping and recovery
clock remain unchanged. Mesh geometry and materials are unchanged.

Walking previously translated the grip only 2 cm with **zero blade-angle
variation**, using a speed accumulator unrelated to the leg clip. The sword arm
now adds restrained grip oscillation, wrist rotation and elbow-plane motion.
The controller observes the existing `Combat/CombatWalk` animation clock,
holds its last phase during fade-out and never advances/replaces that clock.
The shield keeps its accepted targets and previous phase calculation separately.
Existing walking/guard/attack entry and recovery blends are preserved.

## Measured results

| Measurement | Result |
| --- | --- |
| Guard blade, character-local Y up / -Z forward | Unchanged `(0.060, 0.859, -0.509)` |
| Impact edge alignment with transverse cutting motion | 0.9995; face component 0.0324 |
| Minimum edge alignment across source strike 0.64?0.82 s | 0.9976; maximum face component 0.0694 |
| Edge alignment with complete impact tip velocity, including axial motion | 0.9622 |
| Walking blade variation, guard to quarter-cycle | 3.90 degrees |
| Maximum walking tip excursion from cycle start | 0.075 m |
| Walking shoulder / elbow / wrist orientation excursion | 7.16 / 4.47 / 3.91 degrees |
| Minimum upward blade component throughout walking | 0.826; forward direction retained |

Both sword-only and sword-and-shield configurations produced the same right-arm
measurements. Actual rig grip error stayed below 3 mm in the tested samples.
The old shield calculation was checked independently of sword phase. The runtime
sword gait follows the leg clock within one physics tick, without accumulating
phase drift. Metrics describe the current procedural rig and sampled trajectory;
they do not certify subjective animation quality.

## Rendered evidence

The existing Guardian/dwarf comparison harness was reused, with the orthographic
45/45 gameplay-camera orientation, additional close impact views and full
30-frame/s sequences. Frames are in `.godot/09D4_8_frames`; retained evidence is
under `images/09D4_8` and `images/09D4_8_*`. Existing 09D.4.7 evidence was preserved.

- Attacks: [sword only](images/09D4_8/sword_motion.mp4),
  [sword and shield](images/09D4_8/shield_motion.mp4),
  [sequential contact sheet](images/09D4_8/attack_sequence.png).
- Walking: [sword only](images/09D4_8/sword_walk.mp4),
  [sword and shield](images/09D4_8/shield_walk.mp4),
  [sequential contact sheet](images/09D4_8/walk_sequence.png).
- Impact: [front](images/09D4_8/impact_front.png),
  [side](images/09D4_8/impact_side.png),
  [high oblique](images/09D4_8/impact_high.png).
  Development-only lines show the edge (red), face normal (blue) and transverse
  cutting motion (amber); red and amber nearly coincide.
- Actual synthetic gameplay preview: [walking sword](images/09D4_8_sword_walk.png),
  [shield carry](images/09D4_8_shield_side_carry_detail.png),
  [sword impact](images/09D4_8_sword_only_strike_detail.png).

Rendered images, diagnostic views and sequential contact frames were inspected;
full motion files are supplied for owner playback. Comparison videos use the
source animation clock; runtime gameplay still uses captured combat timing.
MP4s were encoded with the already installed FFmpeg. No dependency was installed.

## Executed validation

| Check | Final result |
| --- | --- |
| Godot C# build (.NET 8 / Godot 4.7.2) | Passed, 0 warnings / 0 errors |
| Headless editor import/startup | Passed, exit 0 |
| Rendered comparison harness | 2,866 assertions passed |
| Equipment/gameplay harness | 65 checks passed headlessly and in the final Vulkan render |
| PhysicalCombatValidation | 36 checks passed |
| AttackIntentValidation | 26 checks passed |
| Approved two-handed axe validator | 0 failures; exact anchors, grip, grounding and mesh/material regression passed |
| Combat-feel validator | 0 failures; Guardian timing, movement/retreat and cancellation passed |
| Focused .NET EquipmentSynchronizationTests and PhysicalCombatTests | 49 passed, 0 failed, 0 skipped |

Coverage includes full wrist orientation without flips, measured cutting-edge
alignment, unchanged Guardian-derived attack trajectory, reachable grips,
shoulder/elbow/wrist walking articulation, preserved shield targets,
walking-to-attack and recovery-to-walking continuity, cancellation, deferred
mid-attack equipment transitions, existing gem interactions, reload and
standalone 100 HP / 25 fixed damage.

One intermediate equipment run timed out during the existing native gem-drag
setup, before reaching animation checks. Unchanged setup/assertions subsequently
passed in both headless and rendered runs; its intermittent cause was not
established. No gem/UI implementation or assertion was weakened. The first
roll-authoring attempt also exposed an unnormalized interpolated quaternion in
the new development baker; normalization and fail-fast exception handling were
added, then baking and validation passed. Runtime sampling already normalized
these quaternions.

Task-scoped `git diff --check` found no whitespace errors (one line-ending
normalization warning). New text and all 12 evidence links were verified.

All test processes cleared inherited `ASHENFALL_*` configuration; gameplay tests
used their own synthetic loopback backend. No live database tests or real API
startup were performed. There are no remaining failed final validation runs;
the intermittent native-input harness setup remains a test reliability limitation.

## Changed files

- `scripts/characters/DwarfSwordMotion.cs`: phased edge roll and restrained
  right-arm walking overlay.
- `scripts/characters/EquipmentPresentationController.cs`: observe the actual
  leg animation phase for the sword only.
- `resources/animations/DwarfSwordEdgeAlignment.tres`: new presentation-only
  longitudinal roll curve; original Guardian retarget resource unchanged.
- `tests/godot/SwordComparisonValidation.cs`: measured roll authoring,
  mesh-axis/trajectory/rig/locomotion checks, walking sequences and impact views.
- `tests/godot/AdvancedGameplayValidation.cs` and
  `tests/godot/EquipmentVisualValidation.cs`: dedicated capture/check switches,
  actual-clock and transition regression assertions.
- This report, `MILESTONE_STATUS.md`, and new rendered evidence/import sidecars.

## Launch and manual acceptance

Reuse the existing training environment. Close the prior launcher-owned editor
first; F8 alone leaves its API available. Then run:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance -Training
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press **F6**.
The existing optional training mode keeps the Guardian alive for repeated hits
with rewards disabled. The launcher was not executed in this task.

1. Equip the sword alone. Inspect the unchanged forward/up guard. Walk, stop
   and turn; check restrained step-related sword movement and a secure grip.
2. Attack repeatedly from several directions. Inspect wind-up, the cutting edge
   through impact, follow-through and recovery; check for wrist flips or snapping.
3. Walk into an attack; resume movement before/after impact. Confirm unchanged
   cancellation, attack frequency and unrestricted player mobility.
4. Equip the shield and repeat; check the accepted lateral walking carry.
5. Recheck the accepted two-handed axe and safe equipment switching during an
   attack. No inventory or gem acceptance needs redesign/reconfiguration.

Development comparison reproduction, without backend/database:

```powershell
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe' --path 'C:\Propio\Proyectos\Ashenfall' --rendering-driver vulkan 'res://tests/godot/SwordComparisonValidation.tscn' -- --edge-polish --capture
```

`--diagnose-edge` prints geometry/motion measurements; `--bake-edge` regenerates
only the new roll resource from the existing retarget. These are development
harness options, never gameplay overrides or startup steps. If source animation
or the sword mesh is replaced later, its presentation alignment must be
recalibrated. The current blade is a rectangular prototype without a modeled
sharpened bevel. View-dependent foreshortening and final motion comfort still
require owner evaluation.

**GO for owner manual acceptance. Keep 09D.4 open; no subsequent milestone begun.**
