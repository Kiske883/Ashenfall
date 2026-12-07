# 09D.4.10 - sword key-pose review

**Three static candidate sets are ready for owner selection. No runtime attack
replacement or attack transitions were implemented. Milestone 09D.4 remains OPEN.**
Review date: 2026-12-07.

## Confirmed diagnosis

The existing implementation is goal-driven, not joint-authored:

- `DwarfSwordMotion.cs:85` prescribes grip coordinates and sword orientation.
  The impact grip is at Z -0.32 m, less forward than the accepted guard's
  -0.392 m. Follow-through pulls it back to -0.20 m. Its 140-degree blade
  angle means 50 degrees below horizontal (`:89-103`). These are explicit
  causes of the limited extension, backward hand pull and steep finish.
- It converts the desired sword orientation into a hand basis, then selects an
  elbow plane using the 60-degree palm/forearm condition (`:105-119`).
  `DwarfBerserkerPresentation.Solve` aligns the two segments to a target, but
  assigns the wrist's **global** basis separately (`:140-156`). Local wrist
  articulation and the elbow's movement are therefore outcomes of independent
  goals, not an authored shoulder/elbow/hand sequence. Recovery combines global
  orientation blending and a changing elbow solution. Numerical bounds did not
  establish a convincing articulation or rule out the observed wrist-like motion.

The 51.07-degree measurement is the angle between a forearm ray and the
wrist-to-grip ray. It is not a calibrated human wrist-flexion measurement.
`DwarfBerserkerGenerator.cs:281-325` sculpts an already-bent arm and fingers
around an oblique axe-handle axis. Zero joint Euler angles do not mean a straight
elbow or anatomically neutral wrist. Those bind directions must be respected.

## Changed authoring method

The new development preview captures the accepted guard once, including its
calibrated sword attachment. It then disables automatic rig processing and IK
callbacks. Poses B-E directly rotate **local** torso, shoulder, elbow and wrist
transforms. No hand position, blade direction, sword-tip target or corrective
weapon rotation is solved for those poses.

The elbow hinge comes from the actual guard upper/lower segment directions,
converted into the joint's parent frame. Forearm pronation uses the sculpted
forearm's own axis. Wrist values are small local changes **relative to the
accepted guard**, not anatomical angles. The sword remains a child of the hand
with one constant attachment. Guard A is identical in all three sets.

| Candidate | Intended difference | Impact elbow turn* | Wrist changes from guard | Finish below horizontal |
| --- | --- | --- | --- | --- |
| 1 - Compact | Moderate reach, compact preparation | 42.8 deg | 0-4 deg | 6.4 deg |
| 2 - Forward reach | Greater extension and reach | 27.8 deg | 0-10 deg | 8.4 deg |
| 3 - Open / steady wrist | Open shoulder; modest forearm pronation; wrist unchanged | 37.8 deg | **0 deg in every pose** | 6.4 deg |

*Elbow turn is measured between the actual bone directions; 0 means straight.
The accepted guard is 97.8 degrees. Impact grip forward distances are approximately
0.444 / 0.508 / 0.460 m from model origin, versus 0.392 m in guard. Follow-through
retains that reach without the prior deliberate backward pull. These are
presentation observations, not changes to gameplay range or quality certificates.

Each set contains Guard, Wind-up, Impact, Follow-through and an intermediate
Recovery. Candidate 2 offers the longest reach; candidate 3 isolates the effect
of keeping the wrist steady. No winner or individual pose is automatically approved.

## Rendered comparison

Each comparison image shows candidates **1, 2 and 3 from left to right**.
The side camera is on the sword-arm side, avoiding torso/shield occlusion.
The gameplay view retains the project's orthographic 45/45 camera orientation.

| Pose | Gameplay | Sword-arm side | Front |
| --- | --- | --- | --- |
| A - Guard | [Image](images/09D4_10/compare_gameplay_0.png) | [Image](images/09D4_10/compare_side_0.png) | [Image](images/09D4_10/compare_front_0.png) |
| B - Wind-up | [Image](images/09D4_10/compare_gameplay_1.png) | [Image](images/09D4_10/compare_side_1.png) | [Image](images/09D4_10/compare_front_1.png) |
| C - Impact | [Image](images/09D4_10/compare_gameplay_2.png) | [Image](images/09D4_10/compare_side_2.png) | [Image](images/09D4_10/compare_front_2.png) |
| D - Follow-through | [Image](images/09D4_10/compare_gameplay_3.png) | [Image](images/09D4_10/compare_side_3.png) | [Image](images/09D4_10/compare_front_3.png) |
| E - Recovery | [Image](images/09D4_10/compare_gameplay_4.png) | [Image](images/09D4_10/compare_side_4.png) | [Image](images/09D4_10/compare_front_4.png) |

Close-ups of the grip, wrist and elbow:

| Candidate | Impact | Follow-through |
| --- | --- | --- |
| 1 | [Image](images/09D4_10/grip_1_impact.png) | [Image](images/09D4_10/grip_1_follow.png) |
| 2 | [Image](images/09D4_10/grip_2_impact.png) | [Image](images/09D4_10/grip_2_follow.png) |
| 3 | [Image](images/09D4_10/grip_3_impact.png) | [Image](images/09D4_10/grip_3_follow.png) |

[Optional shield comparison](images/09D4_10/compare_shield_impact.png).
Rendered side, gameplay and close-up images were inspected. These are static
poses; there is no video, attack interpolation or claim of animated acceptance.

## Exact offline launch

From any PowerShell working directory:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\tests\godot\Start-SwordKeyPosePreview.ps1'
```

The launcher incrementally builds with existing dependencies (`--no-restore`),
then launches `res://tests/godot/SwordKeyPosePreview.tscn` in an isolated child.
It removes inherited `ASHENFALL_*` configuration from that child only, so the
project catalog autoload remains unconfigured. It does not read `.env.local`,
retrieve credentials, start an API or change the parent session. Use this launcher
rather than F6 in an editor carrying gameplay API configuration.

- Choose a candidate and pose with the dropdowns or five pose buttons.
- Keep **Compare 3** enabled for side-by-side review; the selected label is gold.
- Choose Gameplay, Side or Front. **Grip / elbow close-up** isolates the selected
  candidate. **Show shield** toggles the existing shield representation.
- Left/Right selects poses; Up/Down selects candidates; F1/F2/F3 selects cameras
  when the viewport has keyboard focus. Mouse controls remain available.
- Close the window to return to PowerShell. No API needs stopping.

Please select candidate 1, 2 or 3, or specify preferred poses from different sets.
Transitions and combat-clock integration require a separate approved step.

## Lightweight validation and preservation

- Godot C# build: **0 warnings, 0 errors**.
- Headless startup and rendered capture: **75 static/UI integrity checks passed**
  in each final run; 22 screenshots captured. Checks cover constant attachment,
  exact guard preservation, fixed bone offsets, finite poses, restrained local
  wrist changes, intended static edge orientation and working selectors/close-up.
- PowerShell syntax passed. The launcher was executed from outside the repository.
  A synthetic sentinel confirmed child configuration removal and unchanged parent
  environment. No execution-policy bypass or dependency installation was used.
- Headless editor import completed successfully.
- SHA-256 checks confirmed six protected runtime/asset files unchanged, including
  sword motion, equipment controller, rig, sword geometry, axe animation and
  player presentation. No combat/backend/database regression campaign was run:
  production behavior was deliberately left unchanged at this review gate.

Created only development tooling (`SwordKeyPoseCandidates.cs`,
`SwordKeyPosePreview.cs`, its `.tscn`, `Start-SwordKeyPosePreview.ps1` and generated
UID sidecars), this report and rendered evidence/import sidecars. Updated
`MILESTONE_STATUS.md` to record the rejected runtime attack and pending selection.
No database, catalog, balance, inventory, gem, equipment synchronization, guard,
locomotion or shield implementation was changed. No Git mutations occurred.

Limitations: candidate poses are intentionally unanimated. A downward-facing
static edge does not prove a future edge-leading trajectory. Timing, acceleration,
continuous wrist/elbow paths and recovery must be judged after the owner approves
the keys. The rigid procedural model remains prototype art. The normal gameplay
preview still uses the existing 09D.4.9 attack, as required until a selection is
approved.

**READY for owner key-pose selection; runtime replacement remains unapproved.
Keep 09D.4 OPEN.**
