# 09D.4.7 ? sword animation quality pass

**Implemented and rendered; owner manual acceptance pending. Milestone 09D.4 remains open.**
Validation date: 2026-12-07. The owner-accepted shield locomotion, axe, socket X,
gem operations, inventory presentation and equipment synchronization are retained.
No database, catalog, balance, credentials or backup were accessed or changed.
No Git mutations were performed.

## Confirmed causes and changed approach

The previous `DwarfSwordMotion` explicitly used guard blade direction
`normalize(0.08, -0.78, -0.62)`: negative Y made the blade point downward.
Its four hand-position/blade-direction targets approximated the Guardian's
milestones but discarded its articulated shoulder/elbow trajectory and wrist
roll. A shortest-arc grip rotation could align the blade without retaining the
source's full hand orientation. This was an approximation, not retargeting the
successful animation.

The actual reference is `FallenGuardianV3AttackPresentation.tscn`, including
`FallenGuardianGuardGrip`, `FallenGuardianV3GuardLocomotion.tres` and
`FallenGuardianV3SwordAttack.tres`. The mesh recipe alone is misleading: the
Guardian's grip script rebinds the handle, then the articulated arm raises it.
Sampling its real posed hierarchy gives guard blade direction approximately
`(0.692, 0.715, -0.099)`?upward and outward, with a small forward component.
The dwarf uses a calibrated forward/up bind `(0.060, 0.859, -0.509)`, rather
than copying the Guardian's lateral orientation or rotating the sword alone.
The actual gameplay hierarchy independently verified this same blade direction.

The development baker now samples the real Guardian joint transforms every
20 ms. Shoulder and elbow rotations relative to their guard bind are applied
to the dwarf's 0.30 m upper/lower arms. It reconstructs a reachable wrist target
and elbow plane; full sword orientation determines the hand orientation through
the existing handle mount. The hand, wrist and weapon rotate together. The
native animation resource retains the source's coil, descending acceleration,
follow-through, torso twist and scaled pelvis shift. The dwarf's existing
leg/grounding solver is retained; this is a presentation adapter for the current
procedural rig, not a general skeleton importer.

Guard comparison in character-local coordinates (Y up, -Z forward):

| Direction | Actual Guardian | Calibrated dwarf |
| --- | --- | --- |
| Upper arm | `(0.117, -0.993, 0.014)` | `(0.224, -0.953, -0.206)` |
| Forearm | `(0.108, -0.057, -0.992)` | `(0.020, 0.349, -0.937)` |
| Blade | `(0.692, 0.715, -0.099)` | `(0.060, 0.859, -0.509)` |

The dwarf elbow is flexed with a slightly raised forward forearm; the hand
orientation includes the bind correction and the Guardian's subsequent wrist
motion. The existing sword attachment transform is unchanged. This avoids
reversing the blade on a separately rotated mesh while leaving the hand behind.

The Guardian's source coil at 0.60 s, strike at 0.72 s and recovery through
1.60 s are transferred. Runtime maps the source strike to the already captured
combat impact and the remaining recovery to the captured cycle. No hit event,
range, damage, cadence or captured intent was changed. Motion blends from the
current walking/guard pose into preparation, blends the last 0.18 s toward the
current resting/locomotion pose and retains a 0.18 s interrupted-attack return.
The accepted left-hand/shield targets and side-carry yaw retain their existing
calculation. Sword-only body overrides are cleared for axe/unarmed/defeat/exit;
normal locomotion retains its original body offset.

## Changed files

- `scripts/characters/DwarfSwordMotion.cs`: native joint-retarget sampling,
  complete wrist orientation, elbow plane and visual timing adapter. The old
  interpolation remains only to preserve the accepted left-arm/shield motion.
- `scripts/characters/EquipmentPresentationController.cs`: right-arm retarget,
  current-pose attack entry, recovery/cancellation blending and sword body shift.
- `scripts/characters/DwarfBerserkerPresentation.cs`: optional body presentation
  callback; null preserves the existing axe path.
- `resources/animations/DwarfGuardianSwordRetarget.tres`: baked Guard/Attack
  presentation tracks; no gameplay or method-call tracks.
- `tests/godot/SwordComparisonValidation.cs` / `.tscn` and Godot-generated UID:
  development-only baker, real Guardian/dwarf comparison and pose assertions.
- `tests/godot/EquipmentVisualValidation.cs` and
  `tests/godot/AdvancedGameplayValidation.cs`: updated upward-guard expectation,
  actual gameplay-rig assertion and dedicated 09D.4.7 capture/check switches.
- This report, `MILESTONE_STATUS.md`, and evidence under `images/09D4_7*`.

No inventory/gem implementation, equipment mesh, Guardian animation, combat
controller, backend, schema or catalog file was changed.

## Comparative rendered evidence

The comparison uses the actual Guardian animation scene and actual dwarf rig,
with the gameplay camera's orthographic 45-degree inclination/azimuth and closer
comparison framing. Actors are aligned at ground height without rescaling their
anatomy. Both display equivalent source phases, with and without a shield.

- [Full sword-only comparison video](images/09D4_7/comparison_sword.mp4).
- [Full sword-and-shield comparison video](images/09D4_7/comparison.mp4).
- [Sequence contact sheet](images/09D4_7/motion_contact_sheet.png).
- [Guard](images/09D4_7/shield_guard.png),
  [wind-up](images/09D4_7/shield_windup.png),
  [impact](images/09D4_7/shield_impact.png),
  [follow-through](images/09D4_7/shield_follow.png),
  [recovery](images/09D4_7/shield_recovery.png),
  [side-view guard diagnostic](images/09D4_7/side_guard.png).
- Actual synthetic gameplay preview: [sword guard](images/09D4_7_sword_detail.png),
  [sword wind-up](images/09D4_7_sword_only_windup_detail.png),
  [sword strike](images/09D4_7_sword_only_strike_detail.png),
  [shield attack](images/09D4_7_shield_attack_windup_detail.png),
  [accepted shield carry](images/09D4_7_shield_side_carry_detail.png),
  [axe regression](images/09D4_7_axe_detail.png).

Full rendered sequences were captured at 30 frames/s, including preparation,
strike, follow-through and recovery. Raw comparison frames are kept in `.godot/09D4_7_frames`, not as hundreds of
imported documentation assets. The two MP4s were encoded with the already
available FFmpeg; no dependency was installed. Static images and sequential contact frames
were inspected; rendered full-motion files are supplied for owner playback.
The video uses the source comparison clock, not a claim that the player's
physical attack lasts 1.60 seconds. A sword aimed toward the isometric camera
is foreshortened; the side diagnostic and model-space test distinguish that from
a downward blade. Final quality and comfort are for owner manual acceptance,
not certified by automated assertions.

## Executed validation

| Check | Actual result |
| --- | --- |
| Godot C# project build, .NET 8 / Godot 4.7.2 | Passed; 0 warnings, 0 errors |
| Headless editor import/startup | Passed, exit 0 |
| Rendered Guardian/dwarf comparison | 1,452 assertions passed; both shield configurations, 10 ms continuity, reachable grips, actual rig orientation and parity with every baked source key |
| Equipment/gameplay harness, headless and Vulkan rendered | 60 checks passed in each final run; actual forward/up blade, acceleration, wind-up, full-cycle finite/above-ground poses, cancellation, side carry, deferred mid-attack swaps, reload and existing gem regressions |
| PhysicalCombatValidation | 36 checks passed; captured impact/cycle, movement cancellation, armor/damage, no duplicate impact, offline continuity and standalone 100 HP / 25 damage |
| AttackIntentValidation | 26 checks passed; approach, interruption, cadence and captured equipment |
| Approved axe animation validator | 0 failures; exact approved anchors, continuous joints, grounded feet and unchanged mesh/materials |
| Combat-feel validator | 0 failures; Guardian timing, movement/retreat, click cancellation and damage |
| Focused .NET regression suite | 104 passed, 0 failed, 0 skipped |

Task-scoped `git diff --check` passed with no whitespace errors; Git emitted
line-ending normalization warnings for two existing files. New task text and
all 15 report evidence links were independently checked.

The .NET filter included AdvancedTransportTests, AdvancedEquipmentTests,
AdvancedIntegrityHardeningTests, EquipmentSynchronizationTests,
InventoryClientTests and PhysicalCombatTests. All validation processes cleared
inherited `ASHENFALL_*` configuration; gameplay harnesses supplied their own
synthetic loopback backend. No live database-dependent tests or real API launch
were performed. Those are outside this animation-only change.

## Reproduction and owner acceptance

Development comparison (no backend or database needed):

```powershell
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64.exe' --path 'C:\Propio\Proyectos\Ashenfall' --rendering-driver vulkan 'res://tests/godot/SwordComparisonValidation.tscn' -- --capture
```

The development-only `--bake-retarget` option regenerates the native resource
from the real source rig; it is never invoked by gameplay. It requires a Godot
project build after changing the baker. The comparison otherwise only reads the
resource and writes evidence when `--capture` is selected.

For normal owner gameplay acceptance, close the previous launcher-owned editor
first (F8 alone leaves its API alive), then run the existing launcher:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance -Training
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press F6.
The existing optional training mode keeps the Guardian alive for repeated hits
and disables rewards. This command is supplied for the owner; it was not run
against the real environment during this task.

1. Equip only the sword. Face several directions, idle, walk and stop. Confirm
   forward/up guard and natural grip from the normal gameplay camera.
2. Attack repeatedly; inspect preparation, fast descending strike, follow-through
   and recovery. Attack after walking; cancel before/after impact with movement.
3. Equip the shield; repeat. Check the accepted side carry while walking and
   natural return without a weapon/arm snap. Confirm mobility is unrestricted.
4. Change equipment during a committed attack: its visuals must finish safely
   before the queued equipment appears. Recheck the accepted two-handed axe.
5. Confirm the already accepted inventory and socket interactions remain usable.

Remaining limitations: prototype procedural anatomy, possible view-dependent
foreshortening/occlusion and no general-purpose imported-skeleton retargeter.
Human evaluation of wrist comfort, clipping and complete motion in live gameplay
remains pending. Restart/persistence was exercised with the synthetic harness,
not against the real owner's character in this task.

Rollback must selectively remove this task's sword retarget integration,
optional body callback, native animation resource and development tooling while
preserving the pre-existing 09D.4.6 work. Do not reset whole files or restore
historical database/catalog state. No database rollback is needed.

**Recommendation: GO for owner manual animation acceptance; 09D.4 remains OPEN.**
