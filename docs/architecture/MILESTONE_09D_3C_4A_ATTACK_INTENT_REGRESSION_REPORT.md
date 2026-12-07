# 09D.3C.4A — attack intent regression correction

Date: 2026-11-29. **Correction validated offline; GO for owner manual retest. C.4 remains open.**

## Confirmed causes and prior behavior

Read-only history inspection of `9b3960b` confirmed the previously accepted controller called `Actor.TrySetDestination(waypoint)` for automatic approach, without the new movement-command cancellation event. One enemy press created an Approach order, mouse release retained it, and that order started one attack on reaching range. Holding an enemy press was consumed as one command; continuous automatic attacks were not the accepted behavior.

The current physical-combat path added `MovementCommandAccepted` and subscribed `PlayerMeleeController.OnMovementCommand`. Every accepted navigation destination, including an automatic approach waypoint, invoked the event. The handler cleared `SelectedTarget` and changed Approach to Idle. The destination was then assigned, so the dwarf walked toward the enemy but had no remaining attack intent. In-range clicks avoided that navigation call and therefore worked. This is a regression in the physical movement-cancellation integration, affecting every weapon.

The new real-navigation harness reproduced the original failure: the first distant sword click/release timed out in **Idle**, without an attack. For this reproduction only, the previous call, arrival margin and cadence gate were temporarily restored; the complete corrected source bytes were restored in a `finally` block and rebuilt. No historical checkout/reset or Git mutation was used.

After separating automatic navigation from voluntary commands, a second boundary defect became visible: the player stopped at approximately **1.464 m**, outside the unchanged **1.45 m** melee range. The waypoint offset used `range - arrivalDistance + 0.02`, allowing final arrival tolerance to stop outside range. The harness then timed out in **Approach**. This margin existed in the earlier source too; it is a latent navigation boundary issue, separate from the new intent-clearing regression.

## Focused correction

- `scripts/characters/PlayerController.cs`: added an internal `TrySetAttackApproachDestination` entry point, using the same navigation validation/pathing and an explicit non-voluntary flag. Only voluntary destinations emit `MovementCommandAccepted`. Public terrain/projected navigation retains its existing cancellation behavior.
- `scripts/combat/PlayerMeleeController.cs`: automatic approach uses that internal entry point. Corrected the waypoint margin to `range - arrivalDistance - 0.02`, stopping slightly inside the existing valid radius. Melee range, arrival tolerance, speed and damage values are unchanged.
- Targeted commands may retain an Approach intent during an unavailable cadence; `BeginAttack` still commits only when the original cadence permits. Untargeted attacks remain rejected during cooldown, and commands cannot replace an attack already in progress. This covers entering range before recovery ends without creating an extra attack opportunity.

Attack-start immutable offense capture, full cycle consumption after cancellation, movement/impact ordering, weapon timing, damage/crit/armor formulas and persistence code were not changed. Mouse release does not cancel the accepted target order. Invalid/dead/removed targets, unreachable navigation, explicit movement, input suppression and the existing approach timeout still cancel it. No movement lock or delay was introduced.

## New transition regression

Added `tests/godot/AttackIntentValidation.cs` and `.tscn`. The explicit offline scene instantiates the actual playable world, camera, colliders, navigation agent, movement actor and melee controller. It pushes real camera-picked mouse presses/releases and waits for actual displacement, attack sequence and impact signals. Test-only synthetic sword, axe and unarmed profiles are configured; no authenticated backend, credentials or database are used.

At each physics rate, its 26 assertions cover:

- Single distant sword/axe/unarmed click, release before arrival, real approach-to-attack and exactly one impact per command.
- Held enemy press, moving target/repath, dead/removed target, terrain and WASD cancellation, input suppression, bounded timeout and unreachable target.
- Equipment profile change during approach, immutable profile during commitment, pre-impact movement cancellation with immediate displacement and full cadence retention after a slow-to-fast switch.
- Target intent during cooldown, waiting in range, automatic attack after the original deadline, immediate post-impact movement, no duplicate impact and an already-in-range click.

The existing `PhysicalCombatValidation` additionally exercises the real persistence-preview wrapper with synthetic session fixtures and its own loopback server, actual inventory opening during combat, local equipment updates/synchronization, same-tick movement interruption, physical outgoing/incoming damage, current defense, lethal clamping, API loss and standalone isolation. The inventory GUI harness covers the real modal/UI and synthetic equipment transport.

## Actual validation results

Godot 4.7.2 .NET, headless:

| Executed validation | Result |
| --- | --- |
| Original implementation reproduction, new transition harness, 60 Hz | Expected failure: distant-click transition timed out in Idle |
| Intent separation alone | Failed at outside-range arrival boundary; margin corrected |
| New attack-intent harness, 30 / 60 / 120 physics Hz | 26 checks passed at each rate; no errors |
| Existing physical combat harness, 30 / 60 / 120 physics Hz | 35 checks passed at each rate; four synthetic HTTP requests per run |
| `validate_mouse_navigation.gd`, 30 / 60 / 120 physics Hz | Zero failures at each rate |
| `validate_player_melee.gd` | Zero failures |
| `validate_counterattack.gd` | Zero failures, including zero-damage Guardian defeat |
| `validate_combat_feel.gd` | Zero failures |
| `validate_bidirectional_combat.gd` | Zero failures |
| `validate_health_damage_death.gd` | Zero failures |
| `validate_dwarf_playable.gd` | Zero failures |
| `InventoryUiValidation.tscn`, synthetic HTTP | Passed |
| Safe backend suite, database opt-ins disabled | **377 passed, 0 failed, 25 skipped**, 402 total |
| Godot C# and backend test/API builds, existing dependencies | **Zero warnings, zero errors** |

An initial accelerated physical-60 run and accelerated inventory UI run timed out at synthetic HTTP startup, before world creation. Rerunning with `--max-fps 120` rather than accelerated `--fixed-fps` allowed real asynchronous startup time; physical 60/120 and inventory passed. The physical-30 accelerated run had already passed. No assertions, production code or timeout values were weakened to obtain those passes. A preliminary new fixture also lacked physical target defense; adding synthetic defense to the test fixture corrected that setup error.

Reproduction commands (repository root, no real API):

```powershell
dotnet build Ashenfall.csproj --no-restore
$godot = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
# In an isolated test shell, leave ASHENFALL_CATALOG_API_URL unset.
& $godot --headless --path . --fixed-fps 120 res://tests/godot/AttackIntentValidation.tscn -- --physics=60
& $godot --headless --path . --max-fps 120 res://tests/godot/PhysicalCombatValidation.tscn -- --physics=60
& $godot --headless --path . --max-fps 120 res://tests/godot/InventoryUiValidation.tscn
```

Repeat physics arguments at 30/120 where listed above. Logs for this execution are under the existing Windows temporary directory (`Ashenfall-intent-*`, `Ashenfall-physical-*`, `Ashenfall-inventory-ui-*`, and `Ashenfall-validate_*.log`). They contain synthetic/offline evidence, not production tokens. No dependency installation, database access, balance/catalog/plan change, real credential retrieval, real API startup or Git mutation occurred. No live latency acceptance harness was run, since it requires PostgreSQL.

## Owner manual retest and limits

Use the already prepared V3 launcher in the existing permitted PowerShell session, then F6 `res://scenes/world/CharacterPersistencePreview.tscn`. Enter the encounter. For sword and axe, click the distant Guardian once and release: the dwarf must approach and attack without another click. Repeat with a held press and while already in range. Move with WASD or click terrain during approach and pre-impact: movement must respond immediately and the pending impact must cancel. After impact, retreat immediately. Switch weapons during approach and commitment: the next attack uses the new profile, while the committed swing and its original deadline remain unchanged. Open/close inventory during approach/combat and verify no stale attack or unintended ground command resumes. Wait for equipment synchronization before exiting.

Owner-reported V3 equipment/stat acceptance and revision 54→55 are historical manual evidence, not newly queried database state in this task. No persisted data was inspected or changed. Headless rates validate physics behavior, not rendered frame rate or subjective feel. The scene is ready for manual acceptance, but **C.4 is not closed**.

Modified files are the two gameplay scripts, the two new test files, this report and `docs/architecture/MILESTONE_STATUS.md`. All prior working-tree changes were preserved. Any rollback must selectively remove only this correction; do not replace whole files containing earlier milestone work. No database rollback is needed.

Mechanics are implemented. Balance values are configured. Restrict attack frequency, never player mobility.
