# 09D.4.12 - final wind-up refinement

2026-12-07. The owner accepts nine of ten animation criteria. Only the offline
candidate-3 wind-up is refined here. **Ready for visual acceptance; 09D.4 OPEN.**

The shoulder pitch delta increases from 46 to 58 degrees and elbow flexion from
8 to 12 degrees. Other wind-up channels remain unchanged. The sword hand rises
from **1.263 to 1.341 m**, approximately another **8 cm**, reaching around head
height in the rendered model. The hand remains offset beside the head. The
local wrist stays fixed and the sword retains its calibrated attachment.

The existing smooth joint curve automatically adapts the adjacent transitions
to the revised key; no interpolation algorithm or weapon correction was added.
All other 14 static keys are unchanged. Duration remains **1.400 s**, impact
**0.774 s**, and wind-up time **0.5418 s**. Runtime attacks are untouched.

## Actual checks and evidence

- C# build: **0 warnings, 0 errors**.
- Existing isolated Godot validation: **261 checks passed**, no failed checks.
  The wind-up height check now compares against the accepted 09D.4.11 key.
- Constant wrist/attachment and joint continuity passed. Maximum sampled joint
  step: 3.56 degrees per 1/120 s; grip step: 0.0403 m.
- Cutting edge leads the flat face across 114 moving blade samples; impact
  alignment remains 1.0000. Late follow-through remains oblique, as previously
  documented. Minor FK grip retreat remains 3.5 mm.
- Rendered sword-only and shield cycles from gameplay and side cameras; inspected
  the wind-up images and full-cycle sequence sheets. Visual approval remains
  the owner's decision.
- Preservation comparison confirmed only key 11 (candidate-3 wind-up) changed;
  the joint interpolation file and sampled runtime rig/motion files match their
  initial SHA-256 digests. No database/API access or Git mutation occurred.

[Gameplay video](images/09D4_12/gameplay_sword.mp4) / [side video](images/09D4_12/side_sword.mp4).

[Gameplay sequence](images/09D4_12/gameplay_sword_sequence.png) /
[side sequence](images/09D4_12/side_sword_sequence.png).

[Gameplay wind-up](images/09D4_12/gameplay_1.png) /
[side wind-up](images/09D4_12/side_1.png).

## Launch

```powershell
& 'C:\Propio\Proyectos\Ashenfall\tests\godot\Start-SwordKeyPosePreview.ps1'
```

Click **Single attack**, or enable **Loop** and click **Play**. Review at 1x and
0.25x, from gameplay and side cameras, with optional shield. Existing pause,
scrub and static-pose controls remain available. No API or database is needed.

Changed files: `SwordKeyPoseCandidates.cs` (one key),
`SwordKeyPoseAnimationPreview.cs` (previous-key height regression reference and
new evidence destination), `SwordKeyPosePreview.cs` (milestone label/evidence
destination), this report and `MILESTONE_STATUS.md`. Evidence is stored separately
under `images/09D4_12`, preserving prior captures. The launcher is unchanged.

No runtime integration, balance changes or new gameplay validation is claimed.
Stop here for owner visual acceptance.
