# 09D.4.6 — sword animation and socket interaction polish

2026-12-07. **GO for owner manual acceptance. 09D.4 remains OPEN.**

The owner accepts the 09D.4.5 equipment icons, gem colors, drag insertion/
extraction and visible weapons/shield. Those implementations are preserved.
This follow-up changes one-handed presentation and the extraction affordance.

## Guardian reference and sword/shield poses

Inspected the actual `FallenGuardianV3Generator.cs`,
`FallenGuardianV3SwordAttack.tres`, `FallenGuardianV3GuardLocomotion.tres` and
`EnemyAnimationController.cs`. The Guardian's sword descends forward from its
wrist; its attack has a slow shoulder/elbow preparation, a short strike,
torso counter-rotation, follow-through and recovery. The authored clip's
principal stages are approximately 0.6, 0.72, 0.82 and 1.6 seconds. Its runtime
driver separately maps AI phases onto that clip.

`DwarfSwordMotion` retargets that staged motion to the dwarf's shorter, wider
anatomy. It does **not** copy the enemy's gameplay timing:

- The low resting guard points the blade forward/down rather than sideways.
  Wrist orientation and weapon attachment use the same grip axis, maintaining
  contact with the existing hand geometry.
- The sword hand rises beside the shoulder for a readable wind-up. The torso
  coils, then turns through a rapidly accelerating one-handed strike. The
  elbow pole keeps the arm bent naturally. Follow-through crosses forward of
  the body, followed by a smooth return.
- Preparation ends at 76% of the accepted player impact time. The strike
  reaches its authored impact pose at that exact supplied time; follow-through
  occupies the first 24% of the remaining recovery. These are visual mappings,
  not changes to cadence, damage, range or hit validation.
- Walking blends the shield down beside the left arm with an outward-facing
  orientation. Idle and attacking use a separate relaxed guard. Movement,
  recovery and interrupted attacks blend over 0.18 seconds instead of snapping.
  No shield-blocking behavior was added.

The current rig's optional torso-pose adapter isolates this one-handed motion.
The accepted lower-body/locomotion system remains in use. Two-handed equipment
retains the original null arm/torso overrides and approved axe animation path.
Committed attacks still freeze their weapon presentation; pending equipment
appears after the current attack, preserving captured offense and intent.
Movement cancellation remains immediate and does not issue an early impact.

## Compact extraction control

Each occupied `GemSocketTarget` now contains a small, flat 24-pixel X control
in its upper-right corner, with an explicit extraction tooltip. Empty sockets
have no X. The separate Extract button/row was removed; icon, attribute border,
name, socket compatibility and drag extraction remain intact.

The X activates on completed button activation, not on mouse press. Moving
more than six pixels while holding it cancels that activation; the X region
cannot start a parent gem drag. A one-shot activation latch plus the existing
operation guard prevents rapid clicks from creating duplicate commands.

The action calls the same authoritative `extract` operation with the original
host, gem, socket and revision values. All socket customizations are disabled
while saving. A read-only projection of the existing customization journal also
keeps them disabled after an unconfirmed outcome; Retry remains available.
There is no new journal format, confirmation dialog or gem recreation.
Confirmed responses refresh occupancy, inventory and effective statistics.
Rename text is captured before refreshing the disabled controls, preserving
the existing rename interaction.

## Actual validation

| Check | Result |
| --- | --- |
| Focused .NET transport/domain regressions | **104 passed, 0 failed, 0 skipped** |
| Extended Godot polish harness, actual Vulkan render | **59 checks passed** |
| Extended Godot polish harness, headless | **59 checks passed** |
| Existing advanced gameplay | **32 checks passed** |
| Physical combat / attack intent | **36 / 26 checks passed** |
| Existing inventory UI harness | Passed: native gestures, visible world, modal input isolation, scroll, retry, local equipment and no healing |
| Approved axe animation script | Exit 0, zero failures; exact guard recovery, grips, blade continuity and repeated-attack behavior retained |
| Combat-feel script | Exit 0, zero failures; voluntary movement/ground-click interruption retained |
| Godot build and headless import | Passed; build zero warnings/errors |
| Documentation/image links and scoped diff integrity | Passed; no index mutations |

The 104 focused cases cover advanced transport, generated equipment integrity,
equipment synchronization, inventory decoding and physical combat rules. A full
backend/CLI/database revalidation was intentionally not repeated: their runtime
implementations, schemas, catalog and contracts did not change.

New focused checks exercise native X clicks, rapid duplicate activation,
dragging from the X and cancelling, ordinary drag extraction, target
highlighting, exact gem generation preservation, confirmed modifier removal,
and movement/attack input isolation. A synthetic lost acknowledgment commits
the first extraction but withholds success: controls stay disabled, the original
journal is retried, and receipt replay restores one gem without another revision
or receipt. Inventory reload and existing journal regressions remain covered.

Animation checks cover sword-only and sword/shield attacks, actual movement,
outward shield orientation, grip-axis agreement, acceleration, finite
above-ground poses, smooth cancellation before impact, safe mid-attack equipment
changes, scene reload and the original two-handed path.

## Rendered evidence

These are actual renders of the real preview against an explicit synthetic
loopback session. Normal-camera views are retained; detail views adjust camera
size only inside validation tooling. The gameplay camera was not changed.

![Forward/down resting sword](images/09D4_6_sword_detail.png)
![Sword-only preparation](images/09D4_6_sword_only_windup_detail.png)
![Sword-only strike/follow-through](images/09D4_6_sword_only_strike_detail.png)
![Side-carried walking shield](images/09D4_6_shield_side_carry_detail.png)
![Compact occupied-socket X](images/09D4_6_sockets.png)

Normal-camera evidence: [sword guard](images/09D4_6_sword_gameplay.png),
[walking with shield](images/09D4_6_shield_side_carry.png),
[sword-only attack](images/09D4_6_sword_only_strike.png),
[sword/shield wind-up](images/09D4_6_shield_attack_windup.png),
[sword/shield attack](images/09D4_6_sword_attack_gameplay.png),
[two-handed axe](images/09D4_6_axe_gameplay.png).

The snapshots show stages of running attacks, not a claim that GPU capture lands
on an exact millisecond. Deterministic pose tests verify the impact anchor.

## Files and limits

- New `scripts/characters/DwarfSwordMotion.cs` and Godot UID sidecar.
- `EquipmentPresentationController.cs` and `DwarfBerserkerPresentation.cs`:
  one-handed arm/torso sampling and transitions; no combat-authority changes.
- `GemSocketTarget.cs`, `AdvancedEquipmentPanel.cs`, `InventoryWindow.cs`:
  compact extraction, input guards and pending customization presentation.
- `EncounterRewardCoordinator.cs`: read-only journal-pending UI projection.
- Existing `AdvancedGameplayValidation.cs` / `EquipmentVisualValidation.cs`:
  focused polish modes, assertions and captures.
- This report, milestone status and `images/09D4_6_*.png`.

These are provisional procedural-rig poses, not final authored animation assets.
The Guardian's choreography was adapted rather than copied joint-for-joint.
Future Blender/glTF replacement still requires a presentation rig/animation
adapter. No persistence or domain redesign is required. Final comfort, wrist
appearance and clipping from all gameplay orientations require owner acceptance.

No database, live API, catalog, schema, balance, credentials or backup were
accessed or changed in this task. No Git mutations occurred. Live gameplay and
restart acceptance are not claimed by synthetic render/transport tests.

## Exact launch and manual acceptance

Close the previous launcher-owned editor first; F8 alone leaves its API alive.
Then run:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` and press F6. This
reuses the existing prepared inventory character. The optional existing
`-Training` switch allows longer combat inspection with rewards disabled.

1. Equip a sword alone; inspect resting grip, walking, wind-up, swing and return.
2. Equip the shield; walk/stop and attack. Verify side carry while moving and a
   coherent return to guard. Cancel an attack with voluntary movement.
3. Switch equipment during an attack; check captured visuals finish safely.
   Unequip the shield before selecting the two-handed axe and verify its
   previously accepted animations remain intact.
4. Insert a gem, extract with X, insert again and drag it back out. Confirm the
   same gem returns once and its modifiers update after confirmation. Try rapid
   clicks and starting a drag near the X; cancel outside a valid target.
5. Wait for save confirmation, stop/restart F6, then restart the launcher/editor
   and verify equipment, gem identity/occupancy and visuals remain correct.

**Stop at owner manual acceptance. Do not close 09D.4.**
