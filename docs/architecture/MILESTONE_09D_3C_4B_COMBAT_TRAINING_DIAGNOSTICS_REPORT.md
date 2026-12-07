# 09D.3C.4B — combat training and damage diagnostics

## Owner acceptance addendum ? 2026-12-06

The project owner confirms that all C.4B manual acceptance tests were satisfactory and accepts the current combat implementation. The pending manual gate is satisfied; **09D.3C.4 is CLOSED ? GO**. See the [final closure and functional RPG assessment](MILESTONE_09D_3C_4_FINAL_CLOSURE_AND_RPG_ASSESSMENT.md).

The implementation evidence below is retained unchanged as historical reporting. Its pending-manual/C.4-open statements are superseded by this addendum. No new runtime or database validation occurred during closure. Acceptance does not establish a new technical cause for the earlier constant-36 observation or erase documented limitations.

Date: 2026-11-29. **GO for owner training/diagnostic retest. C.4 remains open.** The owner accepted automatic approach, voluntary cancellation and natural sword/axe animation timing. This task did not repeat live database acceptance or inspect the owner's character.

## Findings: reported constant sword damage

The constant-36 result was **not reproduced** with the existing synthetic session fixture and actual persisted-character preview, attack controller, impact resolver, health component and floating-number renderer. No RNG, balance or damage formula correction was justified or made. The exact cause of the owner's live observation remains unconfirmed without a live diagnostic trace; it must not be attributed to sampling as an established fact.

Source inspection found inclusive `Random.Shared.Next(minimum, maximum + 1)` sampling once per resolved physical hit, followed by one critical roll. The immutable attack-start profile feeds `PhysicalCombat.Resolve`. Current defender armor is read at impact. Health loss is clamped by current HP, and `DamageApplied` passes that actual loss to floating feedback. No constant 36, averaging operation, second damage roll in feedback or inference of critical status from damage amount was found.

Final production-RNG measurement, 120 real attacks per weapon, synthetic armor 0 and effective critical chance 5%, bonus 100%:

| Weapon | Normal-hit roll counts | Critical rolls (count) | Total criticals |
| --- | --- | --- | --- |
| Sword | 35:12, 36:16, 37:21, 38:24, 39:16, 40:27 | 35:1, 37:1, 38:2 | 4/120 |
| Two-handed axe | 50:7, 51:5, 52:3, 53:7, 54:3, 55:7, 56:4, 57:3, 58:5, 59:4, 60:3, 61:2, 62:5, 63:8, 64:6, 65:3, 66:9, 67:5, 68:5, 69:9, 70:10 | 51:1, 58:1, 60:1, 61:1, 63:1, 64:1, 67:1 | 7/120 |

Every normal sword value 35–40 and axe value 50–70 occurred. The sword produced actual critical numbers 70, 74 and 76; the axe produced 102, 116, 120, 122, 126, 128 and 134. All diagnostic records, actual HP losses and actual Label3D texts agreed. The different critical counts are observations, not a promised frequency or a replacement for the configured 5%. An earlier independent sample also varied across the complete normal ranges (10 sword and 9 axe criticals); final counts above are from the final validation run.

Controlled test-only random inputs additionally exercised both inclusive damage endpoints and critical units 0, 0.049999, 0.05 and 0.999999 against the real 5% profile. Values below 0.05 were critical, the boundary and larger values were not. The configured +100% bonus doubled incoming damage. Current armor 100 produced the expected mitigation, and a deliberately lethal isolated sample distinguished calculated damage from HP loss/floating value 3. Normal colors and yellow critical labels were checked directly. Test injection uses reflection inside the explicit synthetic harness only; there is no forced-critical runtime option.

## Preview-only training

`CharacterPersistencePreview` accepts two independent development-process opt-ins:

- `ASHENFALL_PREVIEW_TRAINING=1`: sets only FallenGuardian's maximum HP to **100,000 before scene-tree initialization**, so `HealthComponent._Ready` initializes current HP to 100,000 too. Applies to fresh preview camp/encounter instances. It does not repeatedly heal or mutate an active encounter.
- `ASHENFALL_PREVIEW_COMBAT_DIAGNOSTICS=1`: enables hit diagnostics in that preview's player damage controller.

Both are disabled by default and ignored by the preview in non-debug builds. Standalone scenes do not consume either setting. The normal demo retains Guardian HP 100 and player HP/damage 100/25. Training does not change Guardian armor, offense, AI, movement, range or timing. The synthetic measurement harness explicitly disables enemy AI only while collecting repeated hits so that the player survives; this is not part of training mode. Manual training still contains a fully dangerous Guardian.

The preview status visibly identifies training. No scene resource, catalog value, database value or backend snapshot is overwritten. The existing health property's editor range hint is not changed; its runtime setter already supports the requested temporary HP value.

## Diagnostics implementation

One `COMBAT_DIAGNOSTIC` JSON line appears in Godot Output for each successfully rendered player hit, containing:

`Sequence`, captured `Weapon` definition code, `Minimum`, `Maximum`, actual `Roll`, `Critical`, `BeforeMitigation`, current defender `Armor`, `CalculatedDamage`, actual `HpLost` and actual `FloatingValue`.

The weapon label is captured at attack start alongside the existing profile. Equipment changes during a committed attack do not relabel that attack. `PhysicalHit.BeforeMitigation` exposes the **existing** incoming amount from the resolver; it does not recalculate it or alter mitigation. The impact controller records the result after applying health loss. Floating feedback fills `FloatingValue` only after constructing the actual damage label, after its existing validity/duplicate checks. No new random input is consumed and critical status remains the resolver's result. This adds diagnostic metadata only; no HTTP/snapshot contract or formula changes.

Diagnostics are local console output, not a persistent database record or a new UI. They contain no account subject, token, connection string or credentials. Misses/cancelled attacks emit no successful-hit line. With diagnostics disabled, no diagnostic records/logs are produced; ordinary visual feedback is unchanged.

Example for an ordinary unmitigated sword hit:

```json
{"Sequence":1,"Weapon":"guardian_sword","Minimum":35,"Maximum":40,"Roll":36,"Critical":false,"BeforeMitigation":36,"Armor":0,"CalculatedDamage":36,"HpLost":36,"FloatingValue":36}
```

For a new live constant-value trace, compare endpoints/weapon first, then Roll, BeforeMitigation, Armor/CalculatedDamage, HpLost and FloatingValue. This separates profile selection, randomness, critical scaling, mitigation, lethal clamping and presentation. Do not change formulas based on a short observation alone.

## Editor-owned API lifetime

The launcher now retains both its own API and launched Godot editor process objects/native handles. With the editor enabled it stays in the foreground and waits only for that retained editor to exit, polling at 250 ms. F8 stops the game without ending the editor, so it does **not** stop the API. After editor exit the API remains available for a bounded **3-second grace** (configurable `-ShutdownGraceSeconds`, 0–10), then only the retained API is killed; exit confirmation is bounded at five seconds. It never looks up a replacement PID or kills Godot/unrelated processes. Existing restricted-role, catalog, listener ownership and authenticated bootstrap guards remain intact.

`-NoEditor` returns immediately and does not arrange automatic shutdown. Startup/preflight failures still stop only this launcher's owned API. All preview switches are explicitly set to 0 unless requested and parent environment values are restored on success/failure, including when HTTP disposal fails. No script execution-policy setting is changed.

The grace allows the preview's existing two-second bounded shutdown/save attempt to finish; it is not a guarantee that a remote failure, F8/forced game termination or unsaved mutation will persist. Watch synchronization status and save before stopping gameplay. Keep the launcher shell open for automatic editor monitoring. The launcher intentionally remains running until the launched editor closes; do not expect an assignment of its output to finish while that editor is open.

## Actual validation

| Executed check | Result |
| --- | --- |
| Repeated training attacks, actual preview plus synthetic session server, 60 physics Hz | **1,591 checks passed**; 240 production-RNG hits, controlled boundary/critical/mitigation cases and lethal feedback; real label text/color verified |
| Training camp and encounter initialization | Both Guardian max/current HP 100,000; defense/offense/timing retained |
| Standalone under enabled training/diagnostic environment | Guardian HP 100; diagnostics disabled |
| Normal physical combat harness, 60 Hz | **36 checks passed**, including default Guardian HP 100 and standalone player 100/25 |
| Attack-intent harness, 30/60/120 physics Hz | **26 checks passed at each rate** |
| Inventory GUI harness, synthetic loopback server | Passed: world, modal input isolation, equipment and offline behavior |
| Existing melee, counterattack, combat-feel, health/damage/death harnesses | Zero failures |
| PowerShell parser plus mocked launcher flow | **40 cases passed**, including training opt-ins/defaults, invalid preflight, environment restoration, editor suppression, F8-style editor-still-open polling, grace and NoEditor independence |
| Actual harmless Windows process stand-ins | **2 cases passed**: editor natural exit → API survives grace → owned API stopped; NoEditor → API remains running until explicit test cleanup |
| Backend suite, database opt-ins disabled | **377 passed, 0 failed, 25 skipped**, 402 total |
| Godot C#, backend/API/tests and Balance CLI builds | Zero warnings/errors, existing dependencies |

The Windows stand-ins were short-lived `powershell.exe` sleep processes, not an API, editor, SQL client or credential loader. The test executes a transformed in-memory launcher with synthetic token/database/HTTP seams. All stand-ins were cleaned up through their retained process objects. No real authenticated API, PostgreSQL connection or live editor was launched.

Initial accelerated training runs timed out before synthetic bootstrap finished. Training validation now yields a small wall-clock interval while waiting for async bootstrap, then accelerates only the synthetic measurement. No production timing or assertions were weakened. Final training run intentionally reduces the isolated Guardian to 3 HP for the lethal-clamping test and ends at zero; the production samples alone did not exhaust its training HP.

Temporary execution evidence: `%TEMP%\Ashenfall-training-sample-final.log`, `Ashenfall-C4B-intent-{30,60,120}.log`, `Ashenfall-C4B-normal-physical.log`, `Ashenfall-C4B-inventory.log` and `Ashenfall-C4B-validate_*.log`. These are local synthetic logs, not new catalog artifacts.

## Exact owner startup and training instructions

In the existing permitted PowerShell session:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
& .\backend\Start-AshenfallInventoryPreview.ps1 -Port 5097 -Training -CombatDiagnostics
```

Do not add execution-policy bypass flags. The launcher uses the existing private authentication mechanism; do not copy or display tokens. It opens a fresh editor with the preview switches inherited. Keep this shell open. Open `res://scenes/world/CharacterPersistencePreview.tscn`, press F6, confirm the TRAINING status and Guardian HP 100,000, and enter the encounter.

Equip sword, collect multiple hits while observing `COMBAT_DIAGNOSTIC` lines in Godot Output, then repeat with the axe. Normal sword rolls should vary within the accepted 35–40 profile and axe within 50–70; actual armor and lethal clamping can change final numbers. Crits use the existing 5% probability, so there is no guaranteed wait until a critical. Their incoming damage doubles and existing yellow feedback remains. Training does not grant invulnerability: dodge/retreat normally and restart a fresh encounter if defeated. Equipment changes retain normal persistence semantics; inspect save status before F8/exit.

F8 leaves the owned API available for another F6 run. **Close the editor started by this launcher** to end monitoring and stop its owned API after the grace. A different already-open editor does not inherit the new preview settings and is not monitored.

For normal preview, run the same launcher **without** `-Training -CombatDiagnostics`; both options become 0 even if inherited settings were enabled. Close the earlier editor first so its port is released. For explicitly independent API operation:

```powershell
$preview = & .\backend\Start-AshenfallInventoryPreview.ps1 -Port 5097 -NoEditor
# After manual testing, verify the recorded identity before an explicit stop:
$owned = Get-Process -Id $preview.ApiPid -ErrorAction SilentlyContinue
if ($owned) {
    $null = $owned.Handle
    if ($owned.StartTime.ToUniversalTime() -ne $preview.ApiStartTimeUtc) {
        throw 'Process identity changed; stop and inspect.'
    }
    $owned.Kill()
    if (-not $owned.WaitForExit(5000)) { throw 'Owned API exit not confirmed.' }
}
```

NoEditor configures the API only; it does not configure an already-running editor. The ordinary launcher is the supported one-command training route.

## Files, limits and decision

Modified `scripts/characters/CharacterPersistencePreview.cs`, `scripts/combat/MeleeDamageController.cs`, `scripts/world/AdventureCombatFeedback.cs`, `shared/Ashenfall.Domain/PhysicalCombat.cs` (observation metadata only), `backend/Start-AshenfallInventoryPreview.ps1`, `tests/godot/PhysicalCombatValidation.cs`, `tests/validate_inventory_launcher.ps1` and `docs/architecture/MILESTONE_STATUS.md`; added this report. All prior work was preserved.

No PostgreSQL access, data/schema/catalog/approved-plan changes, real-secret retrieval, real API startup, gameplay balance change, dependency installation, policy bypass or Git mutation occurred. No new production forced-roll configuration exists. The live constant-36 observation remains pending an owner trace; synthetic correctness does not certify every live configuration. Actual F8/editor-close behavior still needs owner acceptance in Godot, although control flow and real Windows process lifetime passed offline tests.

**GO for owner diagnostic/manual retest; C.4 remains open.** To remove this facility later, selectively remove preview flags, diagnostic observation hooks and launcher lifetime additions; do not reset whole files or alter catalog data. Mechanics are implemented. Balance values are configured. Restrict attack frequency, never player mobility.
