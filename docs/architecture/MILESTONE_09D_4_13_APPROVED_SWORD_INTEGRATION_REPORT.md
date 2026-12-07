# 09D.4.13 - approved sword animation runtime integration

2026-12-07. The owner fully accepts the 09D.4.12 offline animation, including
the final raised wind-up. It is the definitive provisional sword animation.
**Owner final combat visual acceptance: 8/8 PASS.** Formal milestone closure
remains with the owner after [consolidated review](MILESTONE_09D_4_FINAL_CLOSURE_REPORT.md).

Acceptance recorded 2026-12-07 from the owner's explicit confirmation:

- Runtime matches the approved offline preview.
- Attack strength and natural movement.
- Correct cutting-edge alignment.
- Smooth locomotion-to-attack transitions.
- Natural recovery and repeated attacks.
- Correct visual damage synchronization.
- Sword-and-shield combat.
- Two-handed axe regression.

The execution evidence below is historical; its pending gameplay checklist is
superseded by this acceptance for these eight criteria.

## Implementation and equivalence

`DwarfApprovedSwordAnimation` is the shared source of the five accepted keys
and original shape-preserving Hermite interpolation. The offline candidate-3
selector and preview facade now consume it. Preservation checks against the
pre-integration source confirmed all five keys and the original `Slope` and
`Sample(float seconds)` arithmetic unchanged, including the raised wind-up.

`DwarfSwordJointRig` shares the preview's local FK application between preview
and runtime. It calibrates once from the same accepted resting bind without
advancing animation clocks, and restores the caller's transforms afterward.
During sword attacks the presentation bypasses arm target IK and applies the
approved local torso, shoulder, elbow and steady wrist controls. The sword's
calibrated attachment is constant. Legs retain their existing path. The earlier
hand-target attack is no longer sampled by the runtime equipment controller.

The equipment adapter observes captured combat elapsed time, cycle and impact.
It maps these onto the approved **1.400 s cycle / 0.774 s impact** presentation
reference, with an identity path for that exact timing. It emits no hits and
changes no combat rules. No damage, range, cadence or captured intent changed.

At entry, a local offset from the current locomotion pose to the accepted guard
fades out over at most 0.12 s. This bridges locomotion without replacing the
approved curve. Completion/interruption blends back over the existing 0.18 s
release interval. The old late-recovery blend that would overwrite the approved
curve is not used. Equipment visuals remain deferred throughout the committed
attack. The axe retains its original animation/IK path. Rendered sword diagnostics
are kept separate from locomotion targets to avoid presentation feedback.

## Actual validation

| Executed validation | Result |
| --- | --- |
| Godot C# build | 0 warnings, 0 errors |
| Full isolated headless editor import | Passed, exit 0; a preliminary three-frame scan was cut short, then full `--import` completed cleanly |
| Offline preview validation after sharing implementation | 261 checks passed, 0 failed |
| Focused rendered runtime integration | 28 checks passed, 0 failed; four completed sword impacts, sword-only and shield |
| Preview/runtime local-joint comparison in final rendered run | 310 samples after entry; maximum summed basis-vector error 0.000009794, below 0.0001 tolerance |
| Existing equipment/gameplay harness, `--vertical-sword-checks` | 65 checks passed, 0 failed |
| PhysicalCombatValidation, 60 Hz | 36 checks passed, including standalone 100 HP / 25 fixed damage |
| AttackIntentValidation, 60 Hz | 26 checks passed, including approach, queued intent, cancellation and duplicate-impact prevention |
| .NET EquipmentSynchronizationTests / PhysicalCombatTests | 49 passed, 0 failed, 0 skipped; database opt-ins removed from child environment |

The integration test drives the actual preview scene, combat controller and
synthetic authenticated transport. Its independent reference binding retains
the original preview FK arithmetic. It checks joint equivalence throughout
strike/recovery, constant sword attachment, real target HP loss, impact timing,
repetition, movement entry/cancellation and pending shield/axe changes. Maximum
sampled movement-entry grip step was 0.0603 m. Axe timing is compared with the
actual synthetic fixture, not an assumed constant. Initial harness setup
assumptions about already-equipped items and cadence were corrected without
relaxing gameplay rules. All final checks passed.

Rendered gameplay views were inspected with and without shield:
[sword wind-up](images/09D4_13/sword_windup.png),
[sword impact](images/09D4_13/sword_impact.png),
[shield impact](images/09D4_13/shield_impact.png),
[shield follow-through](images/09D4_13/shield_follow.png).
Captures freeze the actual runtime pose briefly for diagnostic zoom; no
production camera change is made. Automated equivalence supports, but does not
replace, owner gameplay acceptance.

No database, catalog, credential or real API access occurred. All HTTP used the
existing isolated synthetic server. Sword geometry and the approved axe resource
retain their original SHA-256 digests. No Git mutations occurred.

## Changed files

- New `scripts/characters/DwarfApprovedSwordAnimation.cs` and
  `DwarfSwordJointRig.cs`, with Godot UID sidecars.
- `EquipmentPresentationController.cs` and `DwarfBerserkerPresentation.cs`:
  local-joint presentation hook, captured-time sampling and boundary transitions.
- `tests/godot/SwordKeyPoseCandidates.cs`, `SwordJointPreviewAnimation.cs`,
  `SwordKeyPosePreview.cs`, `SwordKeyPoseAnimationPreview.cs`: shared source and
  binding; offline controls retained.
- New `tests/godot/ApprovedSwordRuntimeValidation.cs` / UID and dispatch in
  `AdvancedGameplayValidation.cs`; runtime captures under `images/09D4_13`.
- Permanent workflow in `agents/PROJECT_RULES.md` and
  [character animation authoring architecture](CHARACTER_ANIMATION_AUTHORING.md),
  this report and `MILESTONE_STATUS.md`.

## Owner gameplay acceptance

Reuse the existing private training environment:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1' -InventoryAcceptance -Training
```

The existing launcher verifies its isolated catalog/role/authentication settings
and opens Godot. Build the Godot project if prompted, then open
`res://scenes/world/CharacterPersistencePreview.tscn` and press **F6**.

1. Equip the sword alone; inspect idle, locomotion, raised wind-up, cut and full
   recovery. Perform repeated attacks and compare with the accepted offline tool.
2. Equip sword and shield; repeat, including movement-to-attack and cancellation.
3. Change equipment during an attack; confirm the captured presentation completes
   before the pending weapon appears. Test the accepted two-handed axe again.
4. Confirm movement stays responsive and impact timing feels unchanged. Training
   uses the existing 100,000-HP Guardian and disables rewards.

F8 stops gameplay while retaining the launched editor/API. Closing the owned
editor triggers the launcher's existing bounded API shutdown. No launcher change
was needed or executed for this integration.

The offline launcher remains available. Final owner gameplay acceptance is still
required. The binding is specific to the current procedural rig; future visual
replacement belongs in that presentation adapter. Archived comparison tooling
still contains the rejected historical attack for historical diagnostics; it is
not the active runtime sword path. No inventory/gem or balance change is included.

**Recommendation: GO for owner final gameplay acceptance; keep 09D.4 OPEN.**
