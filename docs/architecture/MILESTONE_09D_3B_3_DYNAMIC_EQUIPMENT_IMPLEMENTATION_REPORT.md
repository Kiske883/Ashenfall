# 09D.3B.3 — dynamic equipment and asynchronous persistence

Date: 2026-11-28. **NO-GO for full milestone closure.** The implementation,
non-database regression, rendered synthetic gameplay, PostgreSQL migration,
transaction tests and separate-process TCP tests were executed successfully.
The complete rendered Godot → API → PostgreSQL acceptance was not executed:
automatic execution review rejected the private live harness preparation/launch.
No alternative launch mechanism was attempted to bypass that rejection.

See [live acceptance evidence](MILESTONE_09D_3B_3A_LIVE_ACCEPTANCE_REPORT.md).
The receipt migration is applied; the original character/catalog are unchanged.

## Implementation and changed files

This work extends the existing session and client. It introduces no balance,
catalog, progression, animation, model, reward or multiplayer feature.

| Files | Responsibility |
| --- | --- |
| `shared/Ashenfall.Domain/GameSession.cs` | Atomic local equipment/stat publications; distinct immutable confirmed baseline; acknowledgement without overwriting newer choices |
| `shared/Ashenfall.Domain/EquipmentSetProtocol.cs` (new) | Versioned full-set request/outcome, validation and canonical request SHA-256 |
| `shared/Ashenfall.Domain/EquipmentSynchronization.cs` (new) | One worker, one unresolved immutable request, coalescing, bounded retry, autosave, shutdown and eligibility status |
| `backend/Ashenfall.Api/Characters/EquipmentSetService.cs` (new) | Transactional command and durable receipt replay |
| `CharacterDbContext.cs`, `CharacterEndpoints.cs` in the same directory | Receipt mapping and additive authenticated PUT route; legacy routes retained |
| `backend/Ashenfall.Api/Migrations/20261128000100_EquipmentOperationReceipts.cs` (new) | Explicit additive EF migration, pinned to the authorized test database/cluster |
| `backend/MigrationReview/EquipmentReceipts09D3B3.Test.sql`, `.Test.Rollback.sql` (new) | Reviewed deployment and empty-receipt rollback artifacts |
| `scripts/characters/PersistedCharacterClient.EquipmentSet.cs` (new) | Bounded authenticated transport, typed acknowledgement, sanitized failures, no redirects |
| `scripts/inventory/InventorySession.cs` | Immediate local gestures, synchronization triggers and explicit rejected-state reconciliation |
| `scripts/characters/CharacterPersistencePreview.cs` | Main-thread profile application, non-pausing input modal, defeat protection, autosave and bounded window-close handling |
| `scripts/combat/MeleeDamageController.cs`, `PlayerMeleeController.cs` | Capture offensive profile at attack start; suppress modal movement polling without cancelling committed attacks |
| `scripts/ui/InventoryWindow.cs` | Live local equipment and synchronization feedback; close saves only when needed |
| `backend/Ashenfall.Tests/EquipmentSynchronizationTests.cs`, `EquipmentSetTransportTests.cs`, `DynamicEquipmentLiveTests.cs` (new) | Domain/worker/transport and explicitly gated PostgreSQL acceptance |
| `GameSessionTests.cs`, `CharacterEndpointSecurityTests.cs`, `CharacterMigrationStaticTests.cs`, test `.csproj` | Update B.2 policy expectations, retain legacy/security coverage and include reviewed migration/transport |
| `tests/godot/InventoryUiValidation.cs` | Actual playable synthetic scene, native gestures/scroll, enemy damage, attack capture and defeat checks |
| `tests/godot/DynamicEquipmentGameplayValidation.cs`, `.tscn` (new) | Compiled live acceptance scene; **not executed** because its parent harness launch was blocked |
| `docs/architecture/images/09D3B3_SYNTHETIC_*.png` (new) | Nine actual synthetic rendered captures; previous milestone images preserved |

New Godot scripts also have normal engine `.uid` metadata. Existing unrelated
modified/untracked owner files were preserved. No Git write operation occurred.

## Local rules and single authority

`GameSession.State` is the local desired state. `GameSession.Confirmed` is the
last accepted persistent baseline. Both are immutable publications; inventory
DTOs are projections, not another mutable inventory store. Owned item identities,
historical definitions, quantities and item revisions are untouched by gestures.

- Sword/shield → two-handed axe replaces the main hand and removes the off hand
  in one local publication, followed by one full-set server transaction.
- Axe → sword does not restore a shield. A shield can then be explicitly equipped.
- Shield with a two-handed main hand is rejected atomically.
- Replacing a one-handed weapon retains a compatible shield.
- Unequip, invalid/missing IDs, invalid slots and out-of-bounds derived profiles
  use the same pure rules and leave the prior publication intact on rejection.

All statistics are recalculated by existing `Ashenfall.Domain.CharacterRules`.
The backend independently performs the same complete validation. No client
statistics are accepted as persistence inputs.

## Combat, health and input lifecycle

`MeleeDamageController` captures its current offensive damage profile and fixed
damage at `AttackStarted`, keyed to the logical sequence. Impact reads this
capture. Equipment changes affect subsequent attacks, including a change during
recovery, without changing the committed duration, impact fraction, target,
sequence, RNG formula or duplicate-hit protection.

`HealthComponent` remains current-HP authority. Its existing maximum setter
preserves HP on an increase and clamps on a decrease. Acknowledgements and
refreshes update no current-HP field. A fresh encounter still initializes full
HP before `_Ready`. Defeat immediately disables equipment changes; modal close
does not re-enable an actor that has been defeated or has completed the encounter.

Inventory no longer disables the adventure's process mode. It clears pointer
orders and disables player input while open. Existing attacks continue; WASD
polling does not interrupt them through a modal. Enemy simulation, incoming
damage, camera and animation continue. GUI pointer events remain consumed.
Closing restores eligible player input and requests synchronization. The
standalone scene keeps 100/100 HP and 25 fixed damage.

## Synchronization state machine and triggers

The coordinator exposes Saved, Pending, Saving, Offline and Conflict, along with
the confirmed revision, pinned catalog, local state version and immutable
in-flight operation. `Bankable` requires a clean, confirmed, non-conflicted state;
it is only a future eligibility seam. No reward persistence is implemented.

One worker sends at most one unresolved operation at a time. New unsent choices
coalesce in `GameSession`; there is no gesture queue. After acknowledgement the
baseline advances, newer local choices survive, and a remaining difference is
sent with the new revision. Returning locally to the original baseline does not
cancel an already dispatched operation whose commit outcome is unknown.

Transient failures retry the same request object/ID at most three times per
attempt, with 250/500 ms backoff and an 8-second transport timeout per request.
Exhaustion retains the unresolved request and stops automatic retries. Explicit
retry resolves that same operation. Revision/catalog/validation rejection stops
automatic persistence. Malformed acknowledgements remain unresolved and cannot
be silently discarded. Diagnostics never include headers, bodies or secrets.

Triggers are dirty inventory close, dirty autosave, safe encounter entry, explicit
retry and a bounded shutdown attempt. `EquipmentAutosaveSeconds` is exported on
the preview, defaults to 15 and accepts 1–300 seconds. Clean open/close and item
inspection issue no HTTP. Gestures return after local publication.

Normal window-close requests allow up to two seconds for confirmation before
quitting. Scene removal also makes a bounded best-effort attempt. Abrupt process
termination is **not crash-safe**: no durable local journal was introduced.

## HTTP command and receipt contracts

Additive route: `PUT /api/v1/dev/character/equipment-set`. The existing development
loopback/token gate applies, using `X-Ashenfall-Dev-Token`. Account and active
character are resolved on the server. No client character/account selector exists.

Illustrative synthetic request; identifiers and hash below are not live fixture data:

```json
{
  "contractVersion": 1,
  "rulesetVersion": 1,
  "operationId": "11111111-1111-4111-8111-111111111111",
  "expectedRevision": 42,
  "catalogReleaseId": "33333333-3333-4333-8333-333333333333",
  "catalogHash": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "equipment": [
    { "slot": "main_hand", "ownedItemId": "22222222-2222-4222-8222-222222222222" }
  ]
}
```

HTTP 200 returns `contractVersion`, server `characterId`, `operationId`, canonical
`requestHash`, resulting `revision`, `catalogReleaseId`, `catalogHash`, `changed`
and the full `equipment` set. The client validates every required field, duplicate
JSON keys, exact operation/identity/preconditions, expected revision arithmetic
and complete assignments. A changed operation increments once; a no-op does not.

The fingerprint uses a versioned fixed grammar, invariant integers/GUIDs and
ordinal slot sorting. It binds versions, operation ID, revision, catalog and
assignments. Reordering assignments does not change it. Conflict titles include
`revision_conflict`, `catalog_conflict`, `operation_payload_conflict`; other
failures expose generic validation/service diagnostics. Existing PUT/DELETE
equipment routes retain their response contracts.

## Transactions, idempotency and schema

`EquipmentSetService.ApplyAsync` uses the existing Read Committed command
transaction: shared catalog advisory lock first, then active character
`SELECT ... FOR UPDATE`. This follows publisher lock ordering. The shared lock
prevents publication changing catalog inputs during validation/application;
the character lock serializes trusted inventory/equipment commands. Bootstrap
reads retain read-only REPEATABLE READ.

Receipt lookup is scoped by authenticated character and operation ID, **before**
new revision/catalog checks. Same ID/fingerprint returns the stored original
outcome, including after revision advancement. A different fingerprint rejects.
New requests validate active catalog integrity, revision, ownership, mappings,
complete hand/slot invariants and derived bounds. The old equipment rows are
removed before inserts so immediate SQL hand/unique guards remain satisfied.
The complete assignment, revision increment and receipt commit together.

`equipment_operation_receipts` has composite primary key `(character_id,
operation_id)`, restrictive character FK, nonempty operation ID, lowercase
SHA-256 format check, JSON-object outcome and UTC timestamp. Its primary index
supports both scoped replay and character cleanup. Runtime has SELECT/INSERT
only, with no UPDATE/DELETE, no PUBLIC grant and no automatic retention job.

The explicit EF migration and reviewed SQL contain identical schema operations.
This follows the existing reviewed-SQL persistence deployment: CharacterDbContext
has no automatically scaffolded baseline snapshot. Do not auto-scaffold or run
database updates at startup. The additive migration is test-cluster-specific.
Rollback refuses nonempty receipt history. Client quiescence and resolution of
unknown outcomes are additional mandatory prerequisites; SQL cannot prove that
an offline client will never retry. No receipt retention period is promised.

## Catalog conflicts and explicit reconciliation

Local combat stays on pinned catalog inputs. Stale new writes reject; committed
receipts replay without applying another mutation. A changed-catalog refresh
marks reconciliation required and stops writes but preserves pinned local combat.
Unknown operations must first be resolved. A definitive rejection exposes an
explicit **Discard rejected changes / reconcile** action at camp; it does not
run during an active encounter. Only that explicit action replaces rejected
local choices with a coherent bootstrap. Maximum HP uses clamp/no-heal semantics.
Dirty or unresolved state blocks fresh encounter reinitialization.

## Executed validation and measurements

- Final non-database backend regression: **229 passed, 0 failed, 18 skipped**.
  Skips: four development publisher tests, five historical character live tests,
  four V2 publication live tests, two Balance live tests, two 09D.2B acceptance tests and this milestone's
  explicitly gated live test. They were not enabled indiscriminately.
- Separate B.3 live run: one PostgreSQL acceptance test passed; a combined
  targeted run with the then-current worker tests reported 12 passed, 0 failed,
  0 skipped. These counts overlap the non-database suite and must not be added
  as unique tests. See the live report for scenario evidence.
- Real command redirect tests cover 301/302/303/307/308 with relative,
  same-origin and cross-origin destinations; destination listeners received no
  request. Existing authentication, bootstrap redirect and legacy tests pass.
  Unexpected command exceptions are sanitized rather than exposing Development
  exception pages/request headers; wrapped database failures return 503. Two
  focused HTTP tests verify those error responses do not echo the synthetic token.
- Backend/test projects, Balance CLI and Godot C# build: zero warnings/errors.
- Ten standalone/headless scripts passed: isolation, player melee, bidirectional
  combat, health/damage/death, combat feel, counterattack, variable damage,
  playable dwarf, mouse navigation and offline persistence.
- Actual rendered `InventoryUiValidation.tscn` passed with synthetic responses:
  visible world, native right-click/drag, 45/85 entries and scroll, empty state,
  enemy attacks/damage through the modal, input suppression, local profile,
  captured old attack, next new attack, recovery, no healing and defeat protection.

| Measurement | Observed |
| --- | --- |
| Real TCP, artificial 250 ms transport delay: local publication | 4.2004 ms |
| Real TCP, artificial 2 s transport delay: local publication | 0.1397 ms |
| Real TCP, artificial 5 s transport delay: local publication | 0.1993 ms |
| Rendered synthetic update, latest measured run | 0.415 ms |
| Same update to next process frame | 22.178 ms |
| Observed process delta at that sample | 50.924 ms |

The TCP delay tests made two serialized requests per changing desired-state
sequence, preserving later choices. They delay the test transport before the
real request, not PostgreSQL execution. First-call/JIT cost is included. The
render sample is local command-to-profile/next-frame timing, not mouse-device
latency or a percentile benchmark. GPU: GTX 650, OpenGL compatibility. There is
no claim of a guaranteed frame rate, real DB latency benchmark or rendered
250/2000/5000 ms live-Godot delay acceptance.

## Rendered evidence

All images below are actual Godot renders with **synthetic** backend responses:

![Playable world](images/09D3B3_SYNTHETIC_09D3A_GAMEPLAY_BEFORE.png)

![Inventory while enemy attacks continue](images/09D3B3_SYNTHETIC_COMBAT_PACK_OPEN.png)

![World after inventory close](images/09D3B3_SYNTHETIC_09D3A_GAMEPLAY_AFTER.png)

## Reproduction and owner manual checks

Run builds/tests from the repository root; leave all database opt-ins unset:

```powershell
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B3/"
dotnet build Ashenfall.csproj --no-restore
dotnet build backend/Ashenfall.CatalogPublisher/Ashenfall.CatalogPublisher.csproj --no-restore "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B3Cli/"
& 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe' --headless --path . res://tests/godot/InventoryUiValidation.tscn
```

For owner-controlled manual testing, the existing
`backend/Start-AshenfallInventoryPreview.ps1 -Port 5097` verifies the test
cluster/catalog, builds an isolated API, reads the private Windows user token
without printing it and launches a new editor with inherited configuration.
It sends GET only; subsequent equipment gestures intentionally mutate that
selected test character. The agent did not run this against the owner's character.
Do not reuse an unrelated listener. Use a new editor, open
`res://scenes/world/CharacterPersistencePreview.tscn`, press F6.

1. Check current bootstrap values, closed inventory and movement/camera.
2. Enter an encounter. Open I near the Guardian: incoming attacks must continue.
3. Equip sword/shield, switch to axe, then sword: inspect atomic hands, immediate
   damage/max HP, and no free healing or implicit shield restoration.
4. Swap during windup/recovery: one old-profile impact; next attack uses new stats.
5. Close dirty inventory and observe Pending → Saving → Saved. Clean inspection
   must make no request. Wait dirty autosave without closing inventory.
6. Stop only the API launched for this test. Local changes remain responsive and
   non-bankable. Restart that verified API and explicitly retry the original
   operation. Confirm HP is not reset; restart a session only after Saved.
7. Confirm saved equipment survives restart. Do not broaden into rewards/09D.3C.

The separate live acceptance scene requires a private fixture/control runner;
its complete startup and outage/restart sequence remains unexecuted. Do not run
the historical B.2A read-only harness as a current B.3 policy test: it contains
pre-B.3 paused/restricted-equipment expectations.

## Security, hygiene, rollback and remaining gate

No database except `ashenfall_09b3_test` was accessed. Existing pgpass/user-token
mechanisms were reused; no `.env.local` values were displayed. The owned API
bound only 127.0.0.1:5109 and was stopped. Backup, raw responses, receipts, logs,
per-run project and ledger files remain in a protected private acceptance
directory outside the repository. A filename scan found none of those private
artifacts in repository deliverables. `.env.local` remains ignored. Existing
owner untracked milestone source, reports and captures were preserved.

Rollback code selectively: revert only these B.3 additions, restore confirmed-only
inventory/pause/profile behavior together, and retain earlier milestone work.
Database rollback requires stopping all relevant clients, resolving every
unknown operation and separately reviewing any retained receipt history. Do not
delete receipt history merely to satisfy rollback. The tested rehearsal used
only receipts belonging to disposable fixtures and verified an empty table.
Never reset files wholesale or restore the full backup automatically.

Deferred: durable local journal, reward banking, session leases, multiplayer,
receipt retention policy, balance, attack speed, armor and model replacement.
The remaining closure gate is actual rendered live Godot acceptance (delay,
autosave, real API outage/recovery and restart), plus owner gameplay acceptance.
Graceful native-window close is implemented and build-checked; its actual
process-level acknowledgement behavior still needs manual/live verification.

**Recommendation: GO for owner review of the implemented code and migrated test
environment; NO-GO for declaring B.3/B.3A fully accepted.**
