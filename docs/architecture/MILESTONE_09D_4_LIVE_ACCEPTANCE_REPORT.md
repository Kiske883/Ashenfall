# 09D.4 — live integration and playable acceptance

**Later owner feedback:** technical acceptance did not constitute UX/gameplay
acceptance. [09D.4.3](MILESTONE_09D_4_3_INVENTORY_UX_AND_BALANCE_REPORT.md) records
the pending-operation correction, redesigned inventory, new rarity policies,
rendered evidence and replacement acceptance launch commands. Keep 09D.4 open.

2026-12-07. **GO for owner manual gameplay acceptance. Milestone remains OPEN.**
The owner's consolidated authorization superseded intermediate operational
approval gates. This report records executed work, not permission for another
milestone. Only `ashenfall_09b3_test` was accessed.

## Migration, authentication and preservation

- Resolved Npgsql authentication by using the existing `localhost` pgpass
  identity in `AdvancedEquipmentLiveTests.Open`. DNS must resolve exclusively
  to loopback before authentication; database, server address/port, PostgreSQL
  major version, current/session role and cluster are still checked afterward.
  No credential was read/copied/displayed, pgpass entry edited, or authentication
  weakened. Both admin and restricted app connections authenticated successfully.
- Reverified the existing custom backup and SHA-256
  `58793e16186e02104ff1526aa8a8306b048dafdf0e1fa3634b7a03c01f8d424e`.
  Its 84,539 bytes remain unchanged. It was never overwritten or restored.
- Fresh pre-mutation identity: PostgreSQL 18.7, `::1:5432`, cluster
  `7708337984335018212`, database `ashenfall_09b3_test`, postgres current/session
  roles, zero unexpected database sessions. Full captured preservation metadata
  matched the private Gate 2 evidence.
- Read-only baseline test passed with digest
  `6cb15b4b286d9e1497a8992b105a8230bfc2d136f020d8effa44a772de9a1fe4`.
  The new consolidated authorization permitted proceeding after validating that
  baseline against captured preservation evidence; no additional approval was
  inferred from the previous zero placeholder.
- Executed `ForwardFailureAndEmptyRollbackPreserveExactBaseline`: **1 passed**.
  This ran the actual forward/reverse/reapply artifacts inside caller-owned
  rollback, including injected failure, and fresh baseline equality checks.
- Executed `backend/MigrationReview/AdvancedEquipment09D4.Test.sql` against the
  verified isolated database: **exit 0, committed**. Marker:
  `20261206000100_AdvancedEquipmentAndLoot`, product version `8.0.11`.
- Final database has 24 public base tables, 26 enabled gameplay/catalog guards,
  and zero unvalidated public constraints. All original 14 guard definitions,
  original table ACLs/owners, role attributes/memberships and environment
  privilege observations matched the pre-migration capture.

New runtime privileges were inspected independently: policies SELECT only;
instances/runs/drops SELECT/INSERT/UPDATE; sockets SELECT/INSERT/DELETE;
receipts SELECT/INSERT. All six tables remain postgres-owned, and app TRUNCATE
is false throughout. No role, authentication or cluster configuration changed.

The protected owner character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` retains its
historical class, **100 XP, revision 65, four items, two equipment rows and 34
equipment receipts**. Fresh character/inventory/equipment/receipt hashes match
Gate 2 exactly. Original catalog definitions, modifiers, progression, manifests,
physical configuration and historical mappings also match their earlier hashes
when excluding the intentional successor additions. Fourteen historical/owner
data scopes passed final independent verification. No owner mutation test ran.

## Actual publication

The explicit test-only administration driver is
`backend/Ashenfall.AdvancedAcceptance/Program.cs`; it references the existing API
and publisher libraries and is never called by API startup. Every connection
verifies the isolated database/cluster and expected role. Publication uses the
existing exclusive publication advisory lock, detached candidate validation,
`StageCandidateInTransactionAsync`, and `V2CatalogPublication` in one transaction.
Policy publication uses `AdvancedPolicyProvisioner` and C# canonical hashing.

| Field | Published value |
| --- | --- |
| Release | `a4d40000-0000-0000-0000-000000000001` |
| Version | `advanced-equipment-09d4-v3-20261207` |
| Format | `ASHENFALL-CATALOG-CONTENT-V3` |
| Canonical hash | `ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159` |

Cloned the accepted V3 configuration with explicit historical mappings and
added only the proposed `acceptance_chest`, `acceptance_gem_strength`,
`acceptance_gem_critical` and `acceptance_gem_vitality` definitions. Existing
sword/axe/shield/stack definitions, combat rules, timings, class/progression
values and modifiers were preserved. No historical definition was edited.
Exactly one release is active. The five historical releases remain identifiable;
the previous V3 release is retired with its original canonical hash intact.

Published **20 immutable policies**: one ordinary mixed/randomized policy and
19 deterministic acceptance policies covering the proposal's equipment
archetypes/rarities and three gem types. All policies were adapted to real active
definition IDs and the real canonical catalog hash, then validated/published
through the provisioner. The synthetic repeated-`a` marker was never published.

| Policy | ID | Canonical hash |
| --- | --- | --- |
| Ordinary randomized | `a4d40000-0000-0000-0000-000000000002` | `cb341274bf564c4d00fc594626383cf7c86c0a814ca0d0aec2f8d22c2935b9b4` |
| Deterministic host | `a4d40000-0000-0000-0000-000000000003` | `6f58e43e0d3ae811a99ea4c3ca83b1245c854e1b0f7c958d75064a7136f71064` |
| Deterministic strength gem | `a4d40000-0000-0000-0000-000000000004` | `c4e68b4c8a95968b7cd35e505956593cd1d84b947ce26c5d4fb2d1a34c8ce839` |

The other 17 policy IDs/hashes are in private `additional-policies.json` and the
database. The ordinary policy retains the proposal's 25 character XP, 10
equipment XP and 30% drop probability, with seven equipment/gem choices. It is
the policy used by the playable encounter. Deterministic policies are separate
fixture histories, not runtime forced-rarity/debug overrides. Replaying the
three initial policy publications returned validated no-ops.

## Fixtures and executed PostgreSQL tests

Created two dedicated acceptance characters and a third playable character via
`CharacterService`. Generated items were obtained through registered encounters,
defeat and pickup services, with ordinary socket/equipment commands. No generated
item was granted by direct SQL. Initial legacy axe/shield items for the playable
character used `CharacterService.GrantItemAsync`.

The installed fixture's pre-test fingerprint was
`a7a5de7bbff2e1cde724cbb09e4266d569603d89a28225c17ff2df88c0c31c39`.
The installed live matrix ran **38 passed, 0 failed, 2 phase-gated skips**.
The skips were the separately executed read-only and migration-phase methods.
Every installed test checked its complete before/after fingerprint.

Executed cases include malformed/duplicate generation metadata, ownership,
quantity/revision drift, policy/run integrity, socket compatibility and ownership,
occupied-host protection, app publication denial, populated rollback refusal,
canonical policy publication/no-op, pending-drop successor publication, receipt
replay, equipment/character XP and five injected SaveChanges failures. Four
independent app-connection tests observed actual PostgreSQL blocking for defeat,
pickup, insert and extract; both transactions rolled back. This proves actual
serialization/rollback, not a committed cross-connection reward race.

The HTTP phase subsequently committed intentional fixture-only mutations.
Therefore that earlier installed evidence is a historical test baseline, not a
current reusable baseline. Do not rerun mutation tests by replacing its hash
alone: reprepare appropriate live/defeated fixture states and capture a fresh
baseline first. Immutable fixture policies/runs/drops/receipts are retained.

## Real TCP, API and persistence results

Executed the administration driver's `http` mode using separately running real
API processes on `127.0.0.1:5099`, configured for the restricted application role
and exact test database. Tokens were generated in memory and supplied only via
child process environment and `X-Ashenfall-Dev-Token`. Clients disabled proxy use
and redirects. Verified listener PID ownership before sending authentication;
only retained owned processes were stopped, with bounded completion time.

Actual checks passed:

- Authenticated advanced-state GET and session contract/ruleset 2, matching the
  active V3 release. Missing authentication returned 401.
- Committed defeat: **25 character XP and 10 generated-weapon XP**, with one
  persisted drop outcome. The sampled weapon remained level 2 after that award;
  level changes follow its actual authored threshold, not every hit/award.
- Saved the exact command through the existing `AdvancedJournal`; deliberately
  discarded the successful HTTP response body after headers, stopped/restarted
  the API, loaded the journal and replayed the identical command concurrently.
  Both outcomes matched; character XP/revision did not change again. This is a
  committed response-loss simulation, not an unobserved mid-commit network cut.
- Sent a fresh rename command concurrently: one logical change/receipt, identical
  duplicate outcomes. Checked exactly two receipts for the defeat and rename
  operation IDs together.
- Inserted a compatible loose gem through real authenticated HTTP, restarted the
  API, loaded the persisted socket, then extracted it successfully.
- The separate `http-inventory` mode passed actual inventory GET, generated-item
  equip, API restart with equipment preserved, unequip, authenticated physical
  snapshot schema 3 validation against effective state, pickup/exact replay with
  one owned item, and rename/reset-to-null persistence.
- Completed three actual API restart cycles in `http` mode and one in
  `http-inventory` mode. No real API was left running.

The separate real `-NoEditor -AdvancedEquipment -AdvancedAcceptance` launcher
run passed database/catalog preflight and authenticated inventory, session and
advanced-state verification. Its verified owned process was stopped afterward.
That run observed five items/revision 18, before the later showcase expansion.

## Discovered defects and corrections

1. **Npgsql authentication host identity:** changed the advanced live harness to
   the existing localhost mechanism, preserving pre/post connection safeguards.
2. **New administration driver transaction omissions:** its first post-publication
   read and initial character class lookup attempted active resolution without an
   operation transaction. The existing resolver correctly rejected them. Added
   explicit read-only REPEATABLE READ scopes; reruns passed. The catalog had
   already committed on the first attempt; the resumed driver recognized and
   verified it instead of republishing or rewriting history. The initial fixture
   account was reused rather than duplicated. No runtime integrity check was
   relaxed. A temporary local-variable name collision in the additional HTTP
   driver branch was caught by compilation and corrected before execution.
3. **PowerShell omitted Guid parameter:** explicitly defaulted `AdvancedPolicyId`
   to `Guid.Empty`, so acceptance mode can reliably select its reviewed ordinary
   policy. Real launcher rerun passed.
4. Added acceptance-mode synthetic launcher coverage. An initial test-edit typo
   and stale synthetic catalog between scenarios were corrected; the final
   harness passed without relaxing launcher assertions.

No gameplay formula, timing, navigation or graphical implementation changed.

## Regression evidence

| Executed check | Result |
| --- | --- |
| Final backend suite, all database opt-ins disabled | 442 passed, 0 failed, 36 skipped; 478 total |
| Read-only baseline / migration rollback / installed-baseline methods | Each 1 passed |
| Installed PostgreSQL matrix | 38 passed, 0 failed, 2 phase-gated skips |
| Real TCP/persistence/restart driver | Passed, explicit assertions above |
| API/publisher/domain/acceptance driver build | 0 warnings, 0 errors |
| Godot C# build | 0 warnings, 0 errors |
| Launcher synthetic cases | 56 passed, 0 failed |
| Launcher actual harmless process stand-ins | 2 passed: editor shutdown grace and NoEditor independence |
| Real NoEditor acceptance launcher | Passed; owned API stopped |
| Godot headless import | Exit 0 |
| AdvancedGameplayValidation | 30 checks passed, synthetic transport with actual preview |
| PhysicalCombatValidation | 36 checks passed |
| InventoryUiValidation | Passed world/modal input, inventory, offline/frozen profile checks |
| Counterattack / dwarf playable | Both exit 0, zero failures; four-hit zero-damage counterplay and existing movement/camera/Guardian checks |
| AttackIntentValidation | 26 checks passed |

Headless scene checks used isolated synthetic transport, not PostgreSQL. They
are supporting gameplay integration evidence, not owner visual acceptance.
No FPS benchmark, new rendered screenshot or human-play acceptance is claimed.

## Playable owner acceptance

Dedicated character: `6c6b978d-bde1-4a9a-8023-ffd6d9a37155`, subject
`acceptance-09d4-20261207-play`. The original owner character is not selected.
Final observation: **325 XP, revision 44, 14 inventory entries, one equipped
item**, 14 registered encounter histories. Inventory includes normal, magic,
extraordinary and legendary generated items, generated sword/axe/shield/chest,
three gem types, and legacy axe/shield comparisons. Showcase items were earned
through separate deterministic fixture encounters; the current live Guardian
uses the ordinary randomized policy. No further automated reward is pending.

From a normal PowerShell window:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
.\backend\Start-AshenfallInventoryPreview.ps1 -AdvancedEquipment -AdvancedAcceptance
```

Keep the window open. The launcher creates an ephemeral private token, starts
the app-role API at `http://127.0.0.1:5097`, verifies authenticated catalog,
contract/ruleset and advanced state, and opens a new Godot editor inheriting
that configuration. Open `res://scenes/world/CharacterPersistencePreview.tscn`
and press **F6**. F8 stops gameplay while leaving this editor's API available.
Closing the launched editor allows the persistence grace period and stops its
owned API. No real API/editor is currently left running by acceptance tooling.
Do not use the legacy default launcher mode for this successor catalog: its
old catalog pin intentionally refuses the now-retired release.

Manual checklist:

1. Confirm visible world/player, working movement/camera, and inventory closed
   initially. Press I to inspect the prepared items over the world.
2. Inspect all four rarities, original/generated stats, requirements, item XP,
   level/potential, numerical enchantments and sockets. Compare sword/axe cadence
   and shield/chest equipment; confirm movement remains immediately available.
3. Rename an item, reset its name, insert a compatible free gem, extract it and
   reuse it. Check socketed gems are unavailable for conflicting interactions.
4. Defeat the Guardian with an eligible generated item equipped. Confirm the
   character XP and eligible item XP award once. A 30% loot chance permits no
   drop; explicitly advance/resume another encounter after collecting any drop.
5. Click ground loot to approach/pick up; check the same generated item appears
   in inventory. Equip it and inspect the authoritative updated profile.
6. Stop with F8, rerun F6, then close/relaunch the editor/API using the command
   above. Verify names, equipment, gem occupancy, XP, collected loot and encounter
   outcome persist; no duplicate reward/pickup. Inventory refresh/equipment
   operations must not provide free healing. New encounter initialization retains
   its existing full-HP policy.
7. Test disconnect/reconnect and retry/pending-operation behavior without
   deleting journals. Optional training uses the same command plus `-Training`;
   rewards must be disabled and normal reward journals must stay isolated.

Existing PowerShell execution policy is respected. No bypass flag is needed or
recommended. If the machine refuses a script/process, retain the exact error;
do not weaken policy or paste token values into commands/chat.

## Remaining limitations, recovery and files

**Owner visual/gameplay acceptance remains required.** Only levels 1 and 2 are
authored in this test catalog; XP above the level-2 threshold persists without
inventing additional levels. Generated equipment has its own authored progression
and maximum level. No new map, enemy, quest, armor art or graphical overhaul was
introduced. The project remains a local single-player prototype.
Current HP remains encounter runtime state; persistent current-HP save/resume
was not added by this milestone.

Persistent deltas are intentional: six advanced tables plus guards/grants/marker,
one successor catalog, 20 policies, three new disposable characters and their
inventory/encounter/reward/socket/receipt histories. Do not remove published
policies or immutable histories with broad cleanup. Empty-only schema rollback
now correctly refuses populated data. Recovery would require a fresh exact-target
and backup check and deliberate evaluation of all post-backup data; no restore
or compensation was needed/performed. Do not restore over later owner acceptance
progress automatically.

Private evidence/commands/results remain under
`C:\Users\lalsi\AshenfallPrivate\09D4_2A`, outside version control. The original
backup was unchanged; no credentials or real authentication tokens are in the
generated files. No Git mutation or protected-database access occurred.

Files changed in this continuation:

- `backend/Ashenfall.Tests/AdvancedEquipmentLiveTests.cs`: safe local auth host.
- `backend/Ashenfall.AdvancedAcceptance/Ashenfall.AdvancedAcceptance.csproj` and
  `Program.cs`: explicit target-pinned publication/provisioning/HTTP/play tooling.
- `backend/Start-AshenfallInventoryPreview.ps1`: explicit dedicated acceptance
  identity/catalog/policy mode and ephemeral per-launch authentication.
- `tests/validate_inventory_launcher.ps1`: acceptance-mode regressions and
  independent synthetic-state reset.
- This report, milestone status, and historical preflight/runbook/report links.

**Recommendation: GO for manual acceptance; keep 09D.4 OPEN until the owner
confirms the gameplay results. No subsequent milestone was started.**
