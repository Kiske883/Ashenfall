# 09D.4.3 — inventory UX, equipment balance and acceptance

2026-12-07. **GO for renewed owner manual acceptance. 09D.4 remains OPEN.**
Technical persistence acceptance did not constitute gameplay/UX acceptance. This
continuation addresses the owner's reported problems without changing combat
timing, damage/mitigation formulas, mobility or historical generated properties.
Only `ashenfall_09b3_test` was accessed.

## Pending operation: confirmed cause and resolution

Found one actual Godot journal for the previous playable character
`6c6b978d-bde1-4a9a-8023-ffd6d9a37155`: a custom `insert` operation,
`8b6e34a8-8d21-4fab-aa25-4670215e742f`, at character revision 56. It targeted
socket 0, already occupied by another gem. There was no receipt for that command.
Replaying the **exact original command** through the real transactional backend
returned `incompatible_or_occupied_socket`. A fresh read confirmed occupancy and
receipt absence. Archived the original journal privately, then acknowledged only
that definitively rejected operation. No uncertain command was deleted and no
item/socket was changed to make the request succeed.

The client previously retained definitive rejections as pending. Attempting a
different customization cleared its rejection flag before noticing that another
command was pending, leaving an opaque two-step retry/discard workflow. The
coordinator retried defeat journals periodically but not ordinary/custom journals
after initialization. Pending custom commands blocked further customization and
explicit encounter advancement; initialization could also remain incomplete,
delaying an early observed defeat until reconciliation. Independent local
equipment gestures were not universally disabled by that journal.

Corrections:

- Definitive rejection is reconciled against fresh authoritative state before
  acknowledging the rejected journal. Unknown/lost-response outcomes retain their
  exact operation ID and payload for replay. Payload-identity conflicts are not
  automatically discarded.
- If authoritative refresh fails, the rejected journal remains. Two focused
  client regressions cover successful reconciliation and refresh failure/recovery;
  existing lost-acknowledgement/restart tests still pass.
- Automatic recovery now services defeat, ordinary and custom journals. Errors
  explain reconnect/retry or occupied/incompatible sockets in player language.
- Occupied sockets expose extraction, not another insertion action. Compatible
  loose gems are filtered; drag targets reject incompatible/socketed items.
- Real authenticated HTTP reproduced the occupied-socket **409** code and
  verified unchanged revision after rejection.

The owner-facing instruction is **Retry save**, not an internal operation-state
message. All acknowledgement paths still preserve transactional/idempotent rules.

## Loot investigation and feedback

The previous playable character actually reached 400 XP/revision 56. Its ordinary
encounter history contains four persisted no-drop rolls: **8012, 4625, 5725,
6910**, all above the configured 3000/10000 threshold. These histories and the
stored 25-XP defeat receipts demonstrate registered rewards and valid no-drop
outcomes; they do not prove an RNG defect. Two consecutive no-drops have 49%
probability under independent 30% drops.

Confirmed victory feedback now distinguishes character XP, equipment XP, item
level-ups, a dropped item and an explicit no-drop result. Pickup confirms that
the item was saved. Ground loot has a taller emissive rarity-colored marker and
a readable friendly label with a click-to-collect instruction. The existing
movement/approach/pickup flow is preserved. The top-level button is now clearly
named **New encounter**; unclaimed loot and unresolved saves explain what must
be completed before advancing.

## Inventory redesign

Replaced the overlapping `PopupPanel` with a permanent, independently scrolling
selected-item inspector beside the equipment column and inventory grid. The
window retains its dark charcoal/gold Ashenfall theme. Equipment, belongings
and inspection have separate bounds; the grid adapts its column count and each
long column can scroll.

- Rarity-colored borders, names and quick tooltips; distinct sword/axe, shield,
  armor and diamond gem marks. These remain replaceable procedural UI assets.
- **All belongings / Equipment / Loose gems** filters. Socketed gems are excluded
  from loose inventory; extraction returns their original identity.
- Selected item level/XP/potential and progress bar appear directly under its
  name. Equip/unequip, rename/reset and comparison are in the same pane.
- Comparison uses the existing shared `GameSession.Calculate`, with green
  increases/red decreases for damage, armor, health, criticals and attributes.
  It does not introduce a UI stat formula or silently equip the comparison item.
- Each socket shows occupancy, extraction or compatible gem selection/insertion.
  Gems can also be dragged onto an empty compatible socket. Compatibility and
  missing-gem reasons are visible. Ordinary drag/drop and right-click equipment
  interactions remain.
- Removed ordinary display of IDs, revisions and generation/policy hashes.
  Technical inspection is available only under the existing explicit combat
  diagnostics flag. Catalog prototype codes receive friendly presentation names.
- Typing **I** in a custom-name field no longer closes the inventory. Modal
  movement/attack isolation, Escape/I close and normal control afterward remain.

Character level, authoritative total XP and next-level progress are continuously
visible in gameplay. Item XP reads immutable persisted generation curves through
the existing shared progression functions, including next requirement and maximum
potential state. Gems correctly state that they do not gain equipment XP. HUD
reward text and XP are hidden while the inventory is open to avoid covering it.

### Rendered inspection

Rendered with Vulkan **Forward+** on the existing GTX 650 and inspected the
actual PNGs. Synthetic authenticated gameplay data was used for UI captures;
the images are not claimed as screenshots of the live PostgreSQL characters.
Scripted bounds checks passed at 1024×768, 1280×800 and 1600×900. Inspected text,
separate panels, socket scrolling, gem visibility, tooltip placement and damage
comparison. Small windows still require scrolling; no phone-sized layout is
claimed.

![Inventory and embedded inspection, 1280×800](images/09D4_3_inventory_1280x800.png)

- [1024×768](images/09D4_3_inventory_1024x768.png)
- [1600×900](images/09D4_3_inventory_1600x900.png)
- [Loose gem filter](images/09D4_3_gems.png)
- [Socket controls](images/09D4_3_sockets.png)
- [Equipment comparison](images/09D4_3_comparison.png)
- [Quick tooltip](images/09D4_3_tooltip.png)
- [Playable world and XP HUD](images/09D4_3_gameplay_xp.png)

## Rarity generation and actual balance

Previously every rarity sampled the same `BaseStats`. Only enchantments, sockets
and maximum potential distributions varied; armor/health enchantments could
therefore leave normal and legendary damage equal. This was the implemented
policy behavior, not a floating-number or critical-hit calculation problem.

Added optional, configurable `RarityPolicy.BaseQualityPercent`. New generation
scales independently sampled base values with integer percentage quality, rounds
away from zero, and orders the two damage endpoints to retain min ≤ max. Quality
is a **generation rule**, not a runtime damage multiplier. Immutable generated
values/provenance remain frozen. Provenance validation checks scaled ranges.

The optional field is omitted when null, preserving the original canonical bytes
and hashes of all historical policies. A read-only audit verified **31 published
policy hashes and 39 stored instance generation hashes** with the updated code.
No published policy or historical generated property was rewritten.

New policy anchors are sword 20/20 damage, two-handed axe 40/40 damage and armor
20. Independent quality rolls provide variation within every rarity; some
individual weapons can still roll equal min/max. These provisional anchors keep
ordinary sword/axe DPS close despite their unchanged 1.4/2.0-second cycles.

| Rarity | Quality | Sword base band | Axe base band | Enchantments | Sockets |
| --- | --- | --- | --- | --- | --- |
| Normal | 100–115% | 20–23 | 40–46 | 0 | 0–1 |
| Magic | 120–140% | 24–28 | 48–56 | 1–2 | 0–2 |
| Extraordinary | 145–170% | 29–34 | 58–68 | 2–3 | 1–3 |
| Legendary | 180–220% | 36–44 | 72–88 | 3–4 | 2–4 |

Adjacent base bands do not overlap at the same item level. All new equipment
starts at level 1, has potential level 5, required character level 1 and the same
existing 0/10/30/60/100 XP curve. Rarity does not alter those requirements or
progression. Added supported numerical enchantment choices for strength, vitality
and critical chance alongside armor/health, with five distinct exclusion groups;
3–4 legendary effects need no duplicate or unsupported spell. Four sockets are
within the existing limit of eight.

At the existing level-2 base contribution of 27 damage, normal sword damage is
47–50 with a 1.4 s cycle (about 33.6–35.7 damage/s before criticals/armor). Normal
axe damage is 67–73 at 2 s (33.5–36.5 damage/s). Higher rarity is intentionally
stronger. Critical, mitigation and attack timing formulas were not changed.
These are provisional development values requiring owner balance acceptance.

Actual persisted/HTTP-verified comparable level-1 swords on the guaranteed
character:

| Rarity | Base min–max | Item XP |
| --- | --- | --- |
| Normal | 21–22 | 9 |
| Magic | 24–27 | 0 |
| Extraordinary | 32–32 | 0 |
| Legendary | 41–44 | 0 |

## Publication and acceptance characters

No new catalog release, migration or schema change was necessary. The active V3
release remains `a4d40000-0000-0000-0000-000000000001`, version
`advanced-equipment-09d4-v3-20261207`, canonical hash
`ffb5a13870090927ed4c40480ae3e9072ed33a22ffc0d32df864a2c404490159`.

Published **11 new versioned immutable policies**, bringing the total to 31:

| Mode | Policy ID | Version / hash |
| --- | --- | --- |
| Ordinary 30% | `a4d43000-0000-0000-0000-000000000001` | `09d4.3-ordinary-v1` / `c803193ab9fe1618b19b82ca75c621b11998c7b6c80f1cbc294bfd3f031dd20d` |
| Guaranteed 100% | `a4d43000-0000-0000-0000-000000000002` | `09d4.3-guaranteed-v1` / `16af080f452501074243eb7f8c2ef5a488125271db12b9e4de4b46768121aa4c` |

The other nine are deterministic sword-rarity, shield/chest and gem preparation
policies, listed with their canonical hashes in private `ux-policies.json`.
Publication uses `AdvancedPolicyProvisioner`, actual catalog IDs and real hashes.
No runtime forced-loot mode was introduced; guaranteed loot is an explicit policy.

Created two separate characters so changing launch mode never mislabels an
already registered encounter's policy:

- Guaranteed: `8874c5f8-277a-4da1-9546-8aaa208f1275`, subject
  `acceptance-09d4-3-ux-v1`, 225 character XP, revision 43 after HTTP tests.
- Ordinary: `6198f860-aeb5-4dd7-b24a-02166e1dbef0`, subject
  `acceptance-09d4-3-ordinary-v1`, 225 character XP, revision 31.

Each has nine owned entries: four comparable swords, shield, chest and three
gems. One critical gem occupies legendary socket 1; socket 0 is empty. Strength
and vitality gems are loose. Eight entries are visible in the ordinary pack
because the occupied gem is represented in its socket. A supported preparatory
reward awarded 9 equipment XP to the equipped normal sword, leaving it one XP
short of level 2. Generation, rewards, pickup, equipment and socket operations
used the existing services; no direct generated-item/XP SQL insertion was used.

Two additional disposable characters were provisioned for rollback-only SQL
regression, separate from both acceptance characters and the original owner.
Fixture histories/receipts are intentional persistent test data; they are not
purged through broad DELETE or represented as a zero-delta provisioning run.

## Actual validation and corrections

| Executed check | Result |
| --- | --- |
| Full backend suite, unrelated DB opt-ins disabled | 453 passed, 0 failed, 36 skipped; 489 total |
| New focused coverage | Quality boundaries, non-overlap, rounding, 100 seeded samples per rarity, provenance, legacy serialization, hidden diagnostics/gem projection, rejected-journal refresh/recovery |
| Fresh installed PostgreSQL matrix | 38 passed, 0 failed, 2 phase-gated skips |
| Installed read-only baseline | Passed; `b6ace89279014ddd325851c68d78548cf263680e16a18c7fc96cc50f7cbd9940` |
| Real authenticated UX API | GET/new policy and profile validation; 401 missing auth; rename/reset; insert/extract; occupied-socket 409 with unchanged revision; restart; original gem identity and frozen properties preserved |
| Real launcher | Both guaranteed and ordinary `-NoEditor` startup/contract/policy validation passed; only owned APIs stopped |
| Launcher synthetic/lifecycle regression | 56 passed; two harmless native process lifecycle checks passed |
| Godot/API/publisher/CLI/administration builds | Passed; zero warnings/errors |
| Godot headless editor import | Exit 0 |
| Rendered UI | Vulkan Forward+, three sizes and gem/socket/comparison/tooltip/gameplay captures; bounded nonoverlapping panels |
| Advanced gameplay harness | 32 checks passed; synthetic transport, real preview/input, compatible gem drop target and unowned-gem rejection |
| Inventory UI harness | Passed, including 45/85-item scrolling, right-click/drag, modal input and no-free-healing |
| Physical combat / attack intent | 36 / 26 checks passed |

The PostgreSQL matrix included real independent-connection blocking and rollback,
five injected save failures, idempotency, policy/provenance guards and publication
compatibility. Complete before/after fingerprints matched its dedicated fixture
baseline. No original owner mutation test was used.

Validation initially exposed a legacy status-display regression, now corrected,
and the headless UI test's reliance on a removed 300-pixel minimum. The fixture
now explicitly supplies a bounded scrolling viewport and retains its last-item
reachability assertion. One new provenance test incorrectly compared collection
references; it now compares canonical progression content. The real HTTP frozen
property comparison was made deterministic by sorting by owned identity: physical
row-order changes after updates are not item-property changes. Final checks pass.
These corrections did not relax backend integrity rules or overwrite snapshots.
Task-file whitespace/Markdown checks and `git diff --check` passed; Git emitted
only existing working-copy CRLF-to-LF normalization warnings. The index was not
changed.

The original owner `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` remains at 100 XP,
revision 65, with the original inventory/equipment/receipt fingerprints preserved.
The original private backup remains unchanged. No protected-database access,
credential disclosure, role weakening or Git mutation occurred.

## Exact launch commands

Guaranteed-loot acceptance, recommended first:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
.\backend\Start-AshenfallInventoryPreview.ps1 -InventoryAcceptance
```

Ordinary gameplay with 30% loot, using its separate prepared character:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
.\backend\Start-AshenfallInventoryPreview.ps1 -InventoryAcceptance -OrdinaryLoot
```

Open `res://scenes/world/CharacterPersistencePreview.tscn` in the launched editor
and press **F6**. Keep the PowerShell window open. The launcher checks the exact
database/cluster/catalog/character, contract/ruleset and selected policy version
and probability before opening Godot. It uses the restricted application role,
ephemeral process-local authentication and disabled redirects/proxy forwarding.
F8 leaves the API available; close that editor to stop its owned API after the
save grace period. No acceptance API was left running by automation.

### Manual checklist

1. Open I: verify equipment, grid and inspection are separate. Resize the window,
   scroll each long panel, hover items and select a weapon.
2. Compare the four level-1 swords. Check rarity colors, base damage, green/red
   comparisons, the equipped sword's 9 XP and its nearly full item XP bar.
3. Use Equipment/Loose gems filters. Inspect strength/vitality shards, select the
   legendary sword, insert into empty socket 0, extract and reuse. Socket 1 starts
   occupied. Check incompatible/occupied interactions give a clear reason.
4. Rename an item using a name containing I; verify the window stays open. Reset
   the name. Test right-click and drag/drop equipment, then restore the normal
   sword before the near-threshold XP check.
5. Close the pack, enter the encounter, defeat the Guardian. Confirm character XP,
   equipment XP and the normal sword's level-up feedback. Guaranteed mode must
   show a colored ground drop every defeat.
6. Click the marker to approach/collect. Verify pickup feedback, then use New
   encounter. No-drop feedback is expected sometimes in ordinary mode.
7. Test disconnect/retry and F8/F6/editor/API restart. Verify equipment, names,
   socket identities, XP and loot persist without duplicate rewards. Inventory
   refresh or equipment changes must not grant free healing.

## Limitations, rollback and changed files

- Balance remains provisional and requires owner playtesting. Strong legendary
  criticals can defeat this prototype Guardian quickly. Training remains optional
  for repeated-hit inspection; it does not grant rewards.
- The catalog currently authors character levels 1–2. These prepared characters
  are level 2, so the character HUD correctly shows the maximum-level state.
  Item progression is independently demonstrable from 9/10 XP.
- Historical items retain their original damage, sockets and provenance. The new
  quality rules apply to newly generated equipment only.
- Images use synthetic gameplay fixtures; live database/API validation is
  separate. Owner usability/gameplay acceptance is still required. No mobile
  layout, new map, enemy, quest, spell, art overhaul or HP-persistence system was
  added. New-encounter initialization retains its existing full-HP policy.
- Once new policies/items/history exist, do not remove the schema or rewrite old
  rows as rollback. Preserve data and the backup; any future rollback must retain
  support for quality-bearing immutable policies/items. Never restore over later
  owner progress automatically.

Modified/new source areas:

- `shared/Ashenfall.Domain/AdvancedEquipment.cs`: backward-compatible quality
  policy field, generation, bounds/rounding and provenance.
- `scripts/inventory/InventorySession.cs`, `InventoryView.cs`,
  `SessionInventoryProjection.cs`: reconciliation, friendly projection/diagnostics
  and gem kind.
- `scripts/ui/InventoryWindow.cs`, `AdvancedEquipmentPanel.cs`,
  `InventoryItemSlot.cs`, new `GemSocketTarget.cs`: integrated responsive inspector,
  filters, selection, comparison, gestures, naming and sockets.
- `scripts/loot/EncounterRewardCoordinator.cs`, `GroundLootMarker.cs` and
  `scripts/characters/CharacterPersistencePreview.cs`: XP/reward/loot feedback,
  retry service and ordinary HUD terminology.
- `backend/Ashenfall.AdvancedAcceptance/Program.cs`, new `UxAcceptance.cs`:
  explicit isolated provisioning, audit, reconciliation and real HTTP checks.
- `backend/Start-AshenfallInventoryPreview.ps1`: two pinned UX preview modes.
- `backend/Ashenfall.Tests/RarityQualityTests.cs` and `AdvancedTransportTests.cs`;
  `tests/godot/AdvancedGameplayValidation.cs`, `InventoryUiValidation.cs`:
  focused regressions and rendered capture tooling.
- Eight `docs/architecture/images/09D4_3_*.png` captures, this report and status.

Private commands, evidence, original rejected journal and API results remain
outside the repository under the existing owner-restricted evidence directory.

**Stop at owner manual acceptance. Do not close 09D.4.**
