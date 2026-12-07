# 09D.4.11 - joint-driven sword animation preview

2026-12-07. **Ready for owner animated-preview acceptance; 09D.4 remains OPEN.**
The owner accepted the three static sets and selected candidate 3, Open / steady
wrist, as the proposed baseline. This change animates that candidate in the
offline development tool only. The current gameplay attack is not replaced.

## Raised preparation and animation

Only candidate 3's wind-up key changed. Its shoulder delta from the accepted
guard is now `(46, -4, 6)` degrees, elbow flexion delta `+8`, forearm roll `+6`,
and torso delta `(3, -6, 0)`. Its local wrist delta remains zero. Compared with
the previous preparation, the sword grip rises from 1.135 to 1.263 m in model
coordinates, about 13 cm higher. The arm stays to the side of the head. All
other candidate-3 keys and both other static sets retain their authored values.

The curve interpolates local torso, shoulder and elbow controls with
shape-preserving cubic Hermite interpolation and continuous joint velocities.
All channels settle at the raised preparation before accelerating into the
descending cut. Recovery returns smoothly to the same guard, with zero endpoint
velocity for looping. Candidate 3's modest authored forearm roll is carried by
the elbow hierarchy; its wrist stays fixed in its accepted local frame.

The accepted guard is captured once using the existing presentation adapter.
Thereafter rig processing and attack IK callbacks are disabled. The animation
has no global hand/wrist targets, tip solver or independent sword correction.
The sword's calibrated local attachment is constant. Geometry measurements are
observations only and do not feed a corrective solver.

The offline physical-session fixture supplies the existing approved sword
reference: **1.400 s cycle, 0.774 s impact**. No live catalog is consulted and no
combat timing is changed.

| Key | Preview time (s) |
| --- | ---: |
| Guard | 0.00000 |
| Raised wind-up | 0.54180 |
| Impact | 0.77400 |
| Follow-through | 0.97432 |
| Recovery | 1.23098 |
| Guard | 1.40000 |

## Launch and review

From any PowerShell working directory:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\tests\godot\Start-SwordKeyPosePreview.ps1'
```

No API, token or database is required. The existing launcher builds incrementally
and strips inherited `ASHENFALL_*` configuration from the child process only.
Close the preview window to stop it.

1. Candidate 3 opens in static guard. Existing candidate/pose selectors and
   three-way static comparison remain available.
2. Click **Single attack** to play once, or **Play** with **Loop** enabled.
   **Pause**, or Space when the viewport has focus, freezes/resumes playback.
3. Select **0.5x** or **0.25x**, and scrub the candidate-3 timeline. Scrubbing
   pauses at the selected time. Selecting a static pose exits playback.
4. Inspect gameplay, side and front cameras; F1/F2/F3 also select them. Enable
   **Show shield** and **Grip / elbow close-up** as needed.
5. Review the higher preparation, descending cut, grip, follow-through and
   smooth return. Please accept or reject the complete motion before any runtime
   integration. Other candidates remain static; animation selects candidate 3.

## Rendered evidence

All clips are actual Vulkan Forward+ renders of the preview model, 1600x900,
30 fps, 67 frames (about 2.23 s), including short guard holds before and after
the 1.4 s attack. They sample the same joint curve used by interactive playback.
The overlay says Paused because each captured frame uses the scrub path.

- [Gameplay camera, sword](images/09D4_11/gameplay_sword.mp4)
- [Side camera, sword](images/09D4_11/side_sword.mp4)
- [Gameplay camera, sword and shield](images/09D4_11/gameplay_shield.mp4)
- [Side camera, sword and shield](images/09D4_11/side_shield.mp4)
- [Side full-cycle sequence](images/09D4_11/side_sword_sequence.png)
- [Gameplay shield sequence](images/09D4_11/gameplay_shield_sequence.png)
- [Raised wind-up](images/09D4_11/gameplay_1.png),
  [front impact](images/09D4_11/front_2.png),
  [side follow-through](images/09D4_11/side_3.png).

Rendered full-cycle sequence sheets and individual poses were inspected. The
blade clears the enlarged control panel, the higher preparation is visible,
and the sword follows the hand through extension and recovery. These checks do
not replace the owner's motion-quality judgment.

## Actual lightweight validation

- Godot C# project builds passed: **0 warnings, 0 errors**.
- Launcher PowerShell syntax parsing passed. Isolated headless `-Validate`
  passed **261 checks**, including the retained static checks and per-frame
  attachment assertions. No failed checks. These are harness assertions, not a
  claim of 261 independent test cases.
- Playback controls exercised: pause, 0.25x speed, scrubbing to impact, loop
  wrapping and single-play completion. Static selectors, cameras, close-up and
  optional shield checks also passed.
- At 120 Hz sampling: maximum joint step **3.36 degrees**, maximum grip step
  **0.0332 m**, fixed local wrist and sword attachment throughout. Follow-through
  grip retreat is **0.0032 m**: small FK drift, not a prescribed backward pull.
- Actual attached blade geometry sampled at three positions along its length:
  **114 moving samples** from preparation into follow-through. The transverse
  edge projection stayed ahead of the flat-face projection (minimum edge
  magnitude **0.7357**, maximum face **0.6774**); impact edge alignment was
  **1.0000**. Alignment is oblique late in follow-through, not perfectly planar.
- Child-only isolation sentinel check passed; the parent setting was preserved.
- Bounded headless Godot editor import exited successfully. Rendered capture
  completed successfully with sword-only and shield configurations.
- SHA-256 comparisons against this task's initial baseline confirmed six
  runtime/presentation/asset files unchanged, including runtime sword motion,
  rig, equipment presentation, sword geometry and approved axe animation.
  All **14 other static keys** were unchanged.
- No backend suite or database tests were run: no backend, domain or runtime
  combat code changed. No database/API access, catalog/balance change, credential
  retrieval or Git mutation occurred.

## Changed files and limitations

- `tests/godot/SwordKeyPoseCandidates.cs`: candidate-3 wind-up only.
- `tests/godot/SwordJointPreviewAnimation.cs`: development-only joint curve and
  timing reference; Godot-generated `.cs.uid` sidecar.
- `tests/godot/SwordKeyPoseAnimationPreview.cs`: playback controls, lightweight
  checks and deterministic rendered capture; `.cs.uid` sidecar.
- `tests/godot/SwordKeyPosePreview.cs`: playback hook, retained static review,
  expanded framing and controls.
- `tests/godot/Start-SwordKeyPosePreview.ps1`: optional `-CaptureAnimation` mode;
  validation/capture modes are mutually exclusive.
- This report, `MILESTONE_STATUS.md`, and evidence under `images/09D4_11`.

The preview freezes the body in its accepted standing reference. Locomotion
blending, actual hit events and runtime equipment transitions are deliberately
not integrated or newly validated here. The optional shield preserves the
existing preview presentation. Runtime attack, shield locomotion, axe,
inventory and gems remain untouched. Candidate acceptance and subsequent combat
timing integration require the separate owner-approved implementation step.

**Recommendation: GO for owner animated-preview review only.** Keep 09D.4 open.
