# 09D.4 — advanced equipment and persistent loot implementation

**Live acceptance update, 2026-12-07:** see [consolidated executed PostgreSQL/API
acceptance and playable startup](MILESTONE_09D_4_LIVE_ACCEPTANCE_REPORT.md).
Historical unexecuted live gates below are superseded. 09D.4 remains open for
owner manual acceptance; original implementation evidence is preserved.

Continuation: [09D.4.1 integrity hardening and acceptance preparation](MILESTONE_09D_4_1_INTEGRITY_HARDENING_AND_ACCEPTANCE_PREPARATION_REPORT.md) records later source corrections, prepared live coverage and current gates. Results below remain the original 09D.4 execution record; no live migration/publication is implied.

Date: 2026-12-06. **CONDITIONAL GO for owner source/offline review.** Implementation and synthetic acceptance are complete within this task's scope. PostgreSQL installation, policy provisioning, real transactional/HTTP acceptance and owner gameplay acceptance remain separate gates. **09D.4 stays open.** No database connection, SQL execution, credential retrieval, real API launch, policy/catalog publication or Git mutation occurred.

The owner authorized architecture followed immediately by implementation. The [consolidated design](MILESTONE_09D_4_ADVANCED_EQUIPMENT_AND_PERSISTENT_LOOT_DESIGN.md) records the approved decisions and supersedes the older fixed-only/capacity proposal. C.4 closure and existing working-tree changes are preserved.

## Implemented behavior

- Generated items retain immutable creation identity, source definition/policy hash, rarity, original randomized base values, initial/max level, independent progression curve, equip requirement, numerical enchantments, socket count and supported weapon timing. Current level derives from item XP; it is not separately mutable. Legacy items keep their accepted catalog statistics and are never silently randomized.
- Configurable probabilistic defeat processing commits character XP, each eligible equipped item's own capped XP/level outcomes, recorded recipients, explicit no-drop or complete generated drop, position and receipt together. Eligibility is the validated equipment intent frozen when death is observed, independent of later asynchronous swaps or the offense captured at attack start.
- Durable current/archive run identity survives scene reload/restart. Begin resumes; advance is explicit and requires all registered enemies defeated and all drops claimed. Generation happens before pickup. Pickup creates the exact stored quantity-one item identity/properties and never calls RNG. Unclaimed loot has no expiry. No inventory cap or discard mechanic was added.
- Rename/reset and gem insert/extract use the same owned identities, ownership checks, revisions and durable receipts. Socketed gems remain owned but unavailable as loose inventory/equipment. Extraction returns the same gem. Names never select stats or visuals. Existing effective-stat calculations consume instance/level/enchantment/gem modifiers rather than a second calculation engine.
- Preview integration includes logical ground-loot click/approach/pickup, item inspection, names, gems, progression feedback and explicit encounter advancement. Separate reward/death/customization journals retain exact unknown operations and do not store secrets. Normal reward journals are not replayed during training. Training allows ordinary equipment/customization while awarding no character XP, item XP, loot or reward receipts.
- External confirmations adopt a coherent confirmed baseline and reapply newer local equipment intents. They do not reset the scene, heal/revive the player or change a committed attack profile. Terrain/WASD/modal cancellation and ordinary navigation remain in control. Restrict attack frequency, never player mobility.

## Backend, consistency and integrity

Existing `owned_items`, `character_equipment`, character progression, active-catalog resolution, explicit successor mappings, session contract 2, physical ruleset 2 and token/loopback authorization are reused. The new route group is beneath the existing authenticated development boundary:

| Route | Behavior |
| --- | --- |
| `GET /api/v1/dev/character/advanced/capabilities` | Explicit advanced/reward feature capabilities; no database mutation |
| `GET /api/v1/dev/character/advanced/state` | Complete current typed session, current run/drop state and pinned policy within one read-only REPEATABLE READ transaction |
| `POST /api/v1/dev/character/advanced/commands` | Schema-1 begin/advance/defeat/pickup/rename/insert/extract operation with UUID, expected character/item/gem revisions and catalog pin |

No command accepts client-supplied XP amounts, rarity, generated statistics or random results. Owner/account identity comes from the existing configured local subject, not a body parameter. Locally observed deaths, positions and captured equipment intents retain the accepted single-player trust limit; this is not server-authoritative combat or anti-cheat.

`AdvancedGameplayService.ExecuteAsync` begins the existing shared catalog-publication-lock transaction, verifies actual database/role/loopback/5432/PG18/cluster identity, then locks the active character. The publisher's exclusive advisory lock cannot interleave. Character locking serializes inventory/instance/socket/reward operations; the operation receipt is checked before current catalog/policy/revision reads. A mismatched duplicate body is rejected. Frozen run policies and generated hashes are revalidated when read.

The transaction loads active catalog definitions, original owned/equipped IDs, typed instance/socket state, current or requested historical run, associated drops and the requested receipt. It computes a copy-on-write result, persists parent/dependent rows in FK-safe phases, and commits once. Intermediate `SaveChangesAsync` calls do **not** commit. Archived-current flags are saved before inserting a new current run. Run parents are saved before drop dependents. Any failure disposes/rolls back the transaction. Real PostgreSQL verification of these guarantees is still required; the synthetic semaphore/clone store is not a PostgreSQL emulator.

Custom and reward endpoints sanitize errors, use bounded typed payloads, and never return provider details or Development exception pages. Legacy character/inventory GETs also sanitize the new mode-incompatibility failure. All authenticated transport uses the existing redirect/proxy-disabled factory; new real loopback redirect tests cover both advanced GET and POST. Unknown/duplicate/missing fields, unsupported versions, malformed responses, wrong identities, stale acknowledgements and hash mismatches fail closed. Stored run/drop validation cross-checks the registered spawn, recorded roll/no-drop outcome, recipients, pinned generator, rarity/ranges/enchantments/sockets and original progression/timing before backend or client acceptance.

Disabling advanced support after a character acquires instance metadata rejects that character's stat-dependent reads/commands; it cannot downgrade generated equipment to legacy definition modifiers. On a database without the new schema, a `to_regclass` metadata probe suffices and no new table is required. Standalone gameplay never creates this transport or database context.

## Data model and unexecuted SQL

Six additive tables extend existing ownership: policies, instances, sockets, encounter runs, ground drops and receipts. See [RPG data-model addendum](RPG_DATA_MODEL.md#09d4-implementation-extension--not-yet-installed-in-postgresql) and the design's ER/lifecycle diagrams. Typed schema-1 records and canonical SHA-256 snapshots have explicit required fields, depth/byte limits and domain validation. They are not arbitrary JSON property bags. Relational FKs, ownership keys, unique occupancy/current-run/generated identities and lifecycle triggers supplement the domain.

Artifacts, **review only, not executed**:

- `backend/MigrationReview/AdvancedEquipment09D4.Test.sql`: exact isolated DB/cluster/loopback/port/admin/PG18 guards, physical prerequisite marker, approved active V3 baseline, all 14 original guards, restricted role checks, quiescence, publication lock, additive schema/guards/minimal grants and one exact migration marker. No original table/definition rewrite or catalog publication.
- `backend/MigrationReview/AdvancedEquipment09D4.Test.Rollback.sql`: same target/quiescence/lock safeguards; refuses rollback unless **all six new tables are empty**. Removes only its new objects and exact marker; no CASCADE, global role change or automatic data compensation.

The new publication trigger requires explicit structurally compatible successors for unclaimed generated drops. Existing publication validators retain ownership/class/inventory compatibility; generated instance properties remain pinned. Actual publication/trigger enforcement after this extension has not been tested against PostgreSQL. SQL was source/static reviewed, not run through PostgreSQL or certified by a live SQL parser.

## Proposed configuration — not published balance

`tests/fixtures/advanced-gameplay-policy.synthetic-v1.json` is a strict, versioned **offline synthetic policy**, tested to have the same canonical policy hash as `AdvancedFixture`. Its catalog hash is an explicitly synthetic marker, not a real catalog attestation. Do not copy it into a live policy unchanged.

| Setting | Synthetic proposal |
| --- | --- |
| Guardian character XP | 25 |
| Eligible generated equipped-item XP | 10 each; optional absolute per-slot overrides |
| Sword / explicit no-drop | 30% / 70%; injectable deterministic RNG in tests |
| Pickup radius / vertical tolerance | 2.0 / 0.75 |
| Generated rarity weights | normal 60, magic 25, extraordinary 12, legendary 3 |
| Initial level / maximum potential | initial 1–2; maximum 2–5, legendary 3–5 |
| Item XP thresholds | 0, 10, 30, 60, 100, offset from generated initial level |
| Sword original modifiers | min_damage flat 8–10; max_damage flat 13–16 |
| Numerical enchantments | armor flat 1–3; max_health flat 2–5; rarity-specific counts/exclusions |
| Sockets | 0–2 by rarity; compatible ruby tag |
| Demonstration gem | One synthetic nonstackable ruby with armor flat 2–4 |

All values are provisional policy inputs, not new constants in combat calculations. The synthetic ruby and generated starting gear exist only in fixtures; no catalog definitions or owner inventory were created. Live gem generation requires a separately approved compatible definition/policy. The initial reward policy selects only the existing sword archetype. Non-numeric effects and `attack_speed` are rejected; supported weapon timing is explicitly pinned, with no new speed formula.

## Executed offline validation

All child test processes cleared `ASHENFALL_*` configuration before execution; no database write opt-ins were enabled. Existing controlled connection-failure tests use an unavailable synthetic endpoint rather than a PostgreSQL service. No real credentials were loaded.

| Validation | Actual result |
| --- | --- |
| Complete backend test project | **432 passed, 0 failed, 25 skipped**, 457 total. Database-dependent acceptance/publisher tests remain skipped |
| New focused advanced tests, included above | **55 passed**: generation, independent/capped XP, custom names, socket ownership/races, no-drop/replay, explicit advancement, legacy/requirements, successor pickup, >100-item inventory, clone rollback/concurrency, lost-ack restart, journal binding/corruption, malformed responses, training, SQL/typed-policy static checks, stored outcome/generator/curve provenance and ten real loopback advanced redirect cases |
| Godot project build | **0 warnings, 0 errors** |
| Backend/API/tests and Balance CLI builds | **0 warnings, 0 errors** |
| Godot .NET headless editor import | Exit 0 |
| `AdvancedGameplayValidation.tscn` | **30 checks passed**, own synthetic TCP backend, actual preview/attack/loot-click/equip/reload flow; no PostgreSQL |
| `PhysicalCombatValidation.tscn` | **36 checks passed**, 60 physics ticks/s; standalone 100/100 HP and 25 fixed damage explicitly verified |
| `InventoryUiValidation.tscn` | Passed visible-world composition, closed startup, modal input, right-click/drag/scroll, failure/retry, local gear/no-free-healing checks; headless, no rendered-image acceptance claim |
| `AttackIntentValidation.tscn` | **26 checks at each of 30/60/120 physics rates**, all passed; accelerated fixed render step, not human FPS/performance acceptance |
| Existing GDScript checks | standalone_isolation, player_melee, counterattack, health_damage_death, combat_feel, enemy_pursuit, bidirectional_combat, dwarf_playable: all exit 0, no failures |
| PowerShell launcher regression | **52 mocked control-flow cases + 2 harmless native process lifecycle checks passed**; includes rejected policy/map state, no real API/editor/database/credential access |
| Final SQL artifact recheck | **3 passed, 0 failed, 0 skipped** after the final SQL safeguards; this remains static/source validation, not PostgreSQL execution |
| Source/document integrity | 46 task text files checked for UTF-8, final newline, trailing whitespace and conflict markers; 54 local Markdown targets checked with code fences excluded, zero broken targets. No Git/index operation used |

The advanced Godot harness verifies actual generated-item equipment, independent sword/shield XP, no inventory-item XP, complete ground generation before pickup, same durable run/dead enemy after reload, one owned item per real world click, original generation hash, gem insertion/extraction and armor reconciliation without healing, item name/reset, persisted progression after reload, explicit advance, death during delayed initialization, and training isolation. Synthetic serialized restart/lost-response tests exercise journal recovery separately.

An initial Godot assertion incorrectly assumed nine items after pickup; the actual fixture starts with seven. It was corrected to assert initial count + one. Pickup itself succeeded. Final suites/harnesses pass. Final review also corrected read-policy transaction scope, policy/run integrity checks, FK save ordering, early-death observation, separate training-safe customization journals, and startup mode/XP safeguards before the reported final validation.

## Reproducible offline commands

Run from the repository root in a disposable PowerShell process with all `ASHENFALL_*` variables removed **from that process only**, so existing live opt-ins are not inherited. No execution-policy override is required or permitted.

```powershell
Get-ChildItem Env: | Where-Object Name -like 'ASHENFALL_*' |
    ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore
dotnet build Ashenfall.csproj --no-restore
dotnet build backend/Ashenfall.BalanceCli/Ashenfall.BalanceCli.csproj --no-restore
& .\tests\validate_inventory_launcher.ps1
$godot = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --path . --editor --import --quit-after 60
& $godot --headless --path . --max-fps 120 res://tests/godot/AdvancedGameplayValidation.tscn
& $godot --headless --path . --max-fps 120 res://tests/godot/PhysicalCombatValidation.tscn
& $godot --headless --path . --max-fps 120 res://tests/godot/InventoryUiValidation.tscn
foreach ($rate in @(30,60,120)) {
    & $godot --headless --path . --fixed-fps 120 res://tests/godot/AttackIntentValidation.tscn -- "--physics=$rate"
    if ($LASTEXITCODE -ne 0) { throw 'Attack-intent validation failed.' }
}
```

Tests log synthetic identifiers only. Local runner logs were written beneath the OS temporary directory; generated build/import products are normal local artifacts. New Godot `.uid` sidecars accompany new scripts; no unrelated generated/temp outputs were added as deliverables.

## Remaining live and manual gates

**Do not run the migration, publish a policy or start the real launcher under this task.** Obtain explicit owner authorization for the next phase. No current database/catalog/character state is claimed freshly verified here.

1. Independently verify test server/cluster/name, exact approved active V3 identity/hash, all original guards/privileges, no unexpected sessions, character/inventory/equipment/catalog fingerprints and a verified private backup. Stop on any difference; do not restore historical assumptions automatically. Never connect to the protected development database.
2. Review and execute only the isolated additive forward artifact. Test its failure rollback, deferred constraints, immutable snapshots, receipt uniqueness and restricted-role grants. Verify original fingerprints before provisioning anything. No runtime auto-migration exists.
3. Review actual catalog IDs, map/spawn positions, complete generation ranges/extremes and proposed reward/item policies. Use existing validators/canonical hashing to provision a draft policy and publish it transactionally under separate authorization. Runtime app has policy SELECT only. No live policy publisher/seeder was executed; the synthetic JSON is not a production seed. Do not invent/reuse a catalog hash or alter an immutable release to make it fit.
4. Add/run authorized PostgreSQL acceptance for atomic defeat/pickup/customization, injected failures between SaveChanges phases, independent concurrent connections, lost HTTP acknowledgement, restart, duplicate operations, slot/socket conflicts, compatibility publication with pending drops and feature-off rejection for upgraded characters. Use disposable synthetic characters, **not the owner's character**. Rollback tests alone do not prove environmental preservation: compare fresh-connection complete fingerprints and exact fixture ledgers afterward.
5. Test real authenticated HTTP with `X-Ashenfall-Dev-Token`, restricted app role, actual catalog/policy hashes and all enablement gates. No redirect following or secret-bearing logs. Verify training server refuses rewards while ordinary gear/name/socket operations remain possible.
6. Owner manually accepts the playable preview: start with visible world/closed inventory; defeat Guardian; verify character/item XP; observe both drop and no-drop across suitable runs; approach/pick up; inspect generated data; equip; rename/reset; insert/extract/reuse gems; swap while a reward is pending; verify no heal/revive or attack-profile change; reload and restart API/application without duplicates; explicitly advance; repeat in training with no rewards. Inspect readability and placeholder placement visually. No rendered screenshot review is claimed by this implementation task.

Future launcher use, **only after these provisioning/authorization prerequisites**:

```powershell
# Set this non-secret UUID to the separately reviewed, actually provisioned policy.
$reviewedPolicyId = [guid](Read-Host 'Approved advanced policy UUID')
& .\backend\Start-AshenfallInventoryPreview.ps1 -AdvancedEquipment -AdvancedPolicyId $reviewedPolicyId
# Open res://scenes/world/CharacterPersistencePreview.tscn and press F6.
# Training instead: add -Training -CombatDiagnostics. No reward-journal replay.
```

The existing launcher retains private Windows-user token loading, restricted app role, V3/catalog/runtime listener checks, redirect/proxy safeguards and API ownership/lifetime handling. It verifies authenticated advanced policy/state and preview map compatibility before opening the editor. It never creates a schema/policy. Advanced mode permits legitimate XP >=100 instead of insisting on the original XP100 baseline; legacy mode retains its original exact check. API stays alive across F8; closing its launched editor allows the existing bounded save grace then stops only the owned API. `-NoEditor` retains its existing independent lifetime and verified-PID stop procedure.

## Limitations, technical debt and rollback

- No real PostgreSQL syntax/transaction/permissions/trigger/publication or real-backend advanced TCP validation occurred. Offline concurrency uses the real shared transaction body with a copy/commit semaphore, not independent PostgreSQL connections. The 25 skips are intentional, not passes. Live provisioning/fixture tooling and exact reviewed policy IDs/hash values belong to the separately authorized next phase.
- Local death/equipment/position reporting is trusted single-player behavior. Navigation projection occurs client-side; server bounds/map/run policy checks cannot prove reachability or player proximity against a hostile client. The preview adapter supports one explicit Guardian binding on map `preview`, revision 1.
- Rewards persist runs/defeats/drops/items, not player/enemy partial HP, world location, exploration, quests or full adventure checkpoints. An in-memory early death is retained during delayed initialization, but a crash before any durable run/death association can still lose an unconfirmed observation. Committed outcomes do not reroll.
- Legacy equipment remains non-progressing unless separately migrated under an approved policy. Generated gems require compatible authored definitions; no such live definition was created. Initial rarity IDs are schema-1 validated; adding new effect kinds/rarity categories requires explicit schema/domain/UI compatibility work. No spells/passive-effect engine or attack-speed formula is implied.
- Payload/journal/depth/record bounds remain safety limits. There is no global inventory capacity, but pagination is future scaling work. Policy authors must test all permitted endpoint/enchantment/level combinations; an invalid generated result fails the whole transaction rather than silently rerolling it.
- Preview scene node paths/Guardian binding remain presentation-adapter coupling; RPG identity, progression and pickup do not depend on meshes/skeletons/materials. Placeholder visuals and direct single-encounter composition remain artistic/adapter debt, not a new domain dependency.
- Pending journals are bound to endpoint and character. Keep the port/endpoint stable for automatic recovery. Corrupt/mismatched journals are preserved for review. Unknown outcomes are never silently discarded; definitively rejected operations require explicit reconciliation.

Rollback before live provisioning: revert only the task-specific source/docs hunks and new files listed below; preserve all earlier work. No database rollback is needed because none was changed. After installation with all new tables empty, the separately approved empty-only reverse script can remove the additive extension. Once populated, stop advanced writes and preserve schema/policies/instances/runs/receipts; **do not** subtract XP, delete generated items/history or restore a backup over later legitimate changes. Feature-off is not a generated-stat fallback: upgraded characters fail closed until support is re-enabled or a separately designed rollback is approved. Do not reset whole shared files or alter historical catalogs.

## Changed-file inventory

New source/artifacts:

- `shared/Ashenfall.Domain/AdvancedEquipment.cs`, `AdvancedGameplay.cs`.
- `backend/Ashenfall.Api/Advanced/AdvancedPersistence.cs`, `AdvancedEndpoints.cs`.
- `backend/MigrationReview/AdvancedEquipment09D4.Test.sql`, `AdvancedEquipment09D4.Test.Rollback.sql`.
- `scripts/characters/PersistedCharacterClient.Advanced.cs`; `scripts/inventory/AdvancedJournal.cs`; `scripts/loot/EncounterRewardCoordinator.cs`, `GroundLootMarker.cs`; `scripts/ui/AdvancedEquipmentPanel.cs`.
- `backend/Ashenfall.Tests/AdvancedEquipmentTests.cs`, `AdvancedTransactionTests.cs`, `AdvancedTransportTests.cs`, `AdvancedArtifactTests.cs`, `AdvancedRedirectTests.cs`.
- `tests/fixtures/AdvancedFixture.cs`, `AdvancedSyntheticStore.cs`, `advanced-gameplay-policy.synthetic-v1.json`; `tests/godot/AdvancedGameplayValidation.cs`, `.tscn`; corresponding new Godot script `.uid` sidecars.
- This report and `MILESTONE_09D_4_ADVANCED_EQUIPMENT_AND_PERSISTENT_LOOT_DESIGN.md`.

Modified existing files (selective task additions; preserve their prior work):

- `shared/Ashenfall.Domain/GameSession.cs`, `PhysicalCombat.cs`: optional instance inputs, shared calculation/requirements, safe external reconciliation and pinned generated timing.
- `backend/Ashenfall.Api/Characters/CharacterDbContext.cs`, `CharacterEndpoints.cs`, `CharacterService.cs`, `CharacterSessionBootstrap.cs`, `EquipmentSetService.cs`; `backend/Ashenfall.Api/Program.cs`: additive mappings/services/routes, coherent instance reads, effective-stat integration, legacy mutation safeguards and fail-closed mode handling.
- `scripts/characters/CharacterPersistencePreview.cs`, `PersistedCharacterClient.Session.cs`; `scripts/inventory/InventorySession.cs`, `SessionInventoryProjection.cs`, `InventoryView.cs`; `scripts/ui/InventoryWindow.cs`, `InventoryItemSlot.cs`; `scripts/combat/PlayerMeleeController.cs`: additive preview/UI/transport/recovery hooks and reuse of existing attack-intent cancellation.
- `backend/Start-AshenfallInventoryPreview.ps1`, `tests/validate_inventory_launcher.ps1`: explicit feature/policy gates, training/env restoration, progression-compatible preflight and synthetic coverage.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj`, `CharacterMigrationStaticTests.cs`: linked offline fixtures/transport and mapping-to-reviewed-SQL checks.
- `docs/architecture/RPG_DATA_MODEL.md`, `MILESTONE_STATUS.md`, `MILESTONE_09D_4_PERSISTENT_ENCOUNTER_REWARDS_AND_LOOT_DESIGN.md`: current data model/roadmap and superseding decision record. No unrelated historical report was rewritten.

**Decision:** CONDITIONAL GO for owner implementation review and preparation of the separately authorized live phase. No current technical blocker was encountered for offline implementation. No execution-policy bypass was attempted. This report does not authorize migration/publication or close 09D.4.
