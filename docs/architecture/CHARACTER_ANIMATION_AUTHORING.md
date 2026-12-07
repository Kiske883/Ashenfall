# Character and weapon animation authoring

The 09D.4.10-13 sword workflow establishes the provisional authoring process.
Current procedural art is replaceable; animation binding remains a presentation
adapter, independent of RPG domain state and persistence.

1. Author natural local shoulder, elbow and torso key poses using the actual rig
   and a constant calibrated hand/weapon attachment. Check the rig's bind frames
   when interpreting wrist angles. Do not use weapon-tip goals as anatomical
   acceptance criteria.
2. Obtain owner visual acceptance of the static poses from gameplay, side and
   front views, including wrist/grip close-ups where useful.
3. Author continuous transitions through those poses. Controlled preparation,
   accelerated strike and smooth recovery must fit the existing combat timing.
4. Review the complete motion in an offline animated preview with pause, slow
   motion, loop and scrubbing. Obtain owner acceptance of the animated result.
5. Integrate the shared approved implementation into runtime presentation.
   Preserve poses and curves; keep runtime synchronization and transition binding
   separate from authoring data. Verify preview/runtime equivalence and safe
   equipment changes.
6. Obtain final gameplay acceptance. Geometric checks support this process but
   do not replace the owner's judgment of anatomy, movement or artistic quality.

## Approved sword source and runtime boundary

`scripts/characters/DwarfApprovedSwordAnimation.cs` holds the exact accepted
09D.4.12 candidate-3 keys and shape-preserving Hermite curve. Its 1.400 s / 0.774 s
reference describes presentation. Runtime sampling maps the **captured** attack
cycle/impact onto that reference; it does not configure combat timing or emit
hits. `tests/godot/SwordJointPreviewAnimation.cs` is a development-only facade,
and the candidate selector obtains candidate 3 from the same approved key list.

`DwarfSwordJointRig` binds those controls to this procedural model. It captures
the accepted resting joint frames once, then applies local FK transforms. The
sword remains on its calibrated grip. No attack hand-target IK, global wrist
orientation target or independent weapon correction participates in this path.
This adapter is model-specific artistic debt; future glTF skeletons should
replace it without altering the domain or combat controller.

`EquipmentPresentationController` observes the existing committed attack and
holds equipment visuals until it ends. `DwarfBerserkerPresentation` bypasses arm
IK while the approved joint attack owns those arms; the existing leg path is
retained. A short local entry-offset fade bridges accepted locomotion into the
guard-relative curve. Interruption/completion blends back to the existing
resting/locomotion adapter. These boundary blends do not change authored keys,
the strike or recovery curve. The axe keeps its original presentation path.

The offline tool remains launchable without networking:

```powershell
& 'C:\Propio\Proyectos\Ashenfall\tests\godot\Start-SwordKeyPosePreview.ps1'
```

The preview clears inherited API configuration in its child process. It is not
a gameplay debug mode and never changes catalog or persistence data.
