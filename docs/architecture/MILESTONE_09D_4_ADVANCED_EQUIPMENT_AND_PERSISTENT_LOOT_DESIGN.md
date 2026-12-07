# 09D.4 — advanced equipment and persistent loot architecture

Date: 2026-12-06. Owner authorization covers architecture and immediate implementation with **offline/synthetic validation only**. No database access, migration execution, policy publication, credential retrieval or owner-character mutation is authorized. This document supersedes the earlier fixed-only/capacity proposal; it is not a request for another design-only approval round.

09D.4.1 source hardening is documented in the [integrity report](MILESTONE_09D_4_1_INTEGRITY_HARDENING_AND_ACCEPTANCE_PREPARATION_REPORT.md) and [gated live runbook](MILESTONE_09D_4_1_LIVE_ACCEPTANCE_RUNBOOK.md). Migration/rollback now lock protected tables before prerequisite/emptiness checks; generation identity is a required nonempty UUID, claim/instance/hash and both revision directions are deferred final-state constraints, socket lifecycle uses character locking, and runs require published policy/hash provenance. These remain unexecuted SQL artifacts.

## Approved decisions and scope

Implement four generated rarity IDs (`normal`, `magic`, `extraordinary`, `legendary`); preserve legacy rarity strings unchanged. Generated equipment has immutable creation properties, independently derived item level/XP, numerical enchantments, stable sockets, recoverable owned gems, custom names and independent required character level. Character XP, item XP, generation and pickup are atomic/idempotent. Non-numeric effect contracts are reserved and explicitly unsupported. No spell/mana/effect engine, new maps, crafting, durability or graphical overhaul.

Remove the old 100-instance capacity/discard proposal: **no new global inventory cap**, no bags or mandatory discard. Generated instances/gems are quantity-one nonstackable items; existing eligible non-equipment stack rules remain. Drop at a valid navigation-projected logical death position, bounded by the map; use the registered anchor as safe fallback. The backend accepts bounded locally reported positions, not authoritative combat/movement proof.

## Existing architecture reused

- `shared/Ashenfall.Domain/GameSession.cs`, `CharacterRules.cs`, `PhysicalCombat.cs`: one calculation engine, immutable attack profile and existing level/stat/mitigation rules. Advanced effective modifiers replace an individual generated item's definition-level modifiers; legacy items keep the definition modifiers unchanged.
- `CharacterSessionBootstrap`, `ActiveCatalogReader`, inventory DTO/projection and equipment-set services retain their roles. Optional `AdvancedEquipmentState` extends session contract 2 without changing combat ruleset 2 or historical fingerprints.
- Existing inventory/character rows remain the only ownership/equipment authority. New typed instance snapshots extend those rows; socket occupancy changes availability, never clones or deletes a gem.
- Existing publication advisory lock → character lock order, repeatable-read GETs, token/loopback gate and redirect-disabled transport remain.
- New `AdvancedGameplay` is a copy-on-write transaction body over the existing SessionBootstrap. PostgreSQL adapter commits its result in one existing DbContext/connection; offline fixtures exercise that same body without a database. This is not a second inventory or stat engine.

## Domain and generation

`EquipmentGenerationPolicy` pins definition structural identity, rarity weights, initial-level range, independent progression curve, original modifier ranges, enchantment weights/exclusions, socket ranges/tags, eligibility and weapon timing. `GeneratedItem` stores stable generation ID, source definition, policy hash, original values, rarity, initial/max level, fixed equip requirement, selected enchantments and socket count. `ItemInstanceState` stores only XP, optional name and revision; current item level derives from XP relative to its initial-level offset in the pinned threshold curve. There is no independently writable current level.

Pipeline: eligibility → 1..10000 drop roll → weighted definition policy → weighted rarity → initial/max level → base values → weighted numerical enchantments without replacement/exclusion conflicts → socket count → persist immutable outcome and ground position. Explicit `no_drop` and original roll are saved in the defeated spawn. Committed outcomes/IDs are replayed before RNG. No RNG call occurs on pickup, equip, rename, socket operation or ordinary progression.

Numerical values use only currently supported modifiers. `attack_speed`, active/passive/triggered spell/unique-effect behavior is not silently interpreted. Weapon timing is an explicitly captured supported `AttackTiming`, not a new speed formula. Imported visuals cannot select rarity or change timing. Generated endpoint combinations and progression are validated; a bad policy/result fails the transaction rather than repeatedly rerolling to hide it.

### Equipment XP snapshot

Eligibility is frozen at **death observation**, not at eventual HTTP processing. The request carries an owned, validated equipment intent copied at that instant. The reward transaction banks that intent, awards each eligible generated equipment identity its configured XP, and records recipient IDs, actual capped award and before/after item levels. Later local swaps are preserved/rebased after acknowledgement but cannot alter those recipients. This is distinct from the immutable offense captured at attack start: a weapon swap during a committed swing does not change that swing's damage/timing.

Per-enemy XP and optional absolute per-slot distribution are policy data. Character XP is never divided among items. Max-level items receive zero additional XP; accumulated item XP is capped at the pinned curve's maximum. Overflow is checked, multiple levels derive directly from total XP, and original base/enchant/socket/rarity data never changes. Legacy equipment with no instance progression policy remains non-progressing and retains accepted stats; no silent legacy conversion/randomization occurs.

## Gem and name lifecycle

Each socket is `(host owned ID, index)`; each gem ID occupies at most one socket. Gems stay in owned_items and are hidden from available inventory while socketed. Insertion/extraction update host/gem revisions and occupancy atomically with a receipt. They require ownership, quantity one, compatible tag, valid index and an empty socket; host may be equipped. Socketed modifiers apply only through the equipped host. Extract returns the same gem and its original properties, not a new rolled item. Occupied gems/hosts cannot be deleted through legacy mutation paths. No fees, fusion or destruction.

Custom names are optional NFC-normalized text, trimmed to 1–48 characters; controls, formatting/bidi controls and markup delimiters are rejected. Blank/null restores the definition display name. Names are not unique, do not become IDs and never select statistics/assets. Legacy equipment can be renamed without gaining generated stats.

## Persistence representation and ER diagram

Six new tables, no table-per-stat/rarity:

```mermaid
erDiagram
    PLAYER_CHARACTERS ||--o{ OWNED_ITEMS : owns
    OWNED_ITEMS ||--o| ADVANCED_ITEM_INSTANCES : extends
    ADVANCED_ITEM_INSTANCES ||--o{ ADVANCED_ITEM_SOCKETS : host
    ADVANCED_ITEM_INSTANCES ||--o| ADVANCED_ITEM_SOCKETS : gem
    ADVANCED_GAMEPLAY_POLICIES ||--o{ ADVANCED_ENCOUNTER_RUNS : pins
    PLAYER_CHARACTERS ||--o{ ADVANCED_ENCOUNTER_RUNS : resumes
    ADVANCED_ENCOUNTER_RUNS ||--o{ ADVANCED_GROUND_DROPS : generates
    PLAYER_CHARACTERS ||--o{ ADVANCED_OPERATION_RECEIPTS : replays
```

Policy and instance/run/drop snapshots are **typed bounded schema-1 records**, not arbitrary JSON bags. Required/unknown/duplicate fields, depth, byte limits and semantic invariants are checked by `AdvancedCodec` and domain validators. Canonical encoding is fixed camelCase property order with invariant decimal formatting, ordered policy arrays and SHA256; policy arrays are semantic ordering inputs. Snapshot hashes cover complete immutable generation properties, including progression and timing. Mutable XP/name/socket state is separate. App must validate every loaded snapshot and recompute generation/policy integrity.

Runs embed a bounded typed spawn collection because the transaction already serializes on the owner; separate spawn tables are unnecessary for this one-encounter slice. Defeat state includes explicit no-drop/drop result, roll and XP recipients. Drops contain the complete generated properties before ownership exists; generated ID becomes the owned item ID at pickup. Claimed drops/receipts remain after an owned item is subsequently removed. Receipts are append-only and scoped by character/operation. No existing item/catalog/character ID changes.

SQL includes additive JSON lifecycle/ownership/provenance/socket guards, unique occupancy/current-run/generated identities, existing-character FKs and least privileges. The reviewed SQL is a **not-executed artifact**; PostgreSQL syntax/transaction behavior still requires separately authorized validation.

## Transactions, recovery and catalog compatibility

All writes: explicit feature gate; reward commands additionally require normal rewards enablement; shared publication lock, character FOR UPDATE, then stable owned-item/socket mutation order. One transaction reads/validates actual active catalog/owner state and commits XP/items/gear/instance/run/drop/receipt together. No nested independent grant/save commits. Receipt lookup precedes today's revision/catalog/policy checks but never authentication or training gate. Same operation/different canonical body fails; distinct operations for an already defeated/claimed natural identity are no-op outcomes, not new awards. Read state uses read-only REPEATABLE READ.

Current run survives F6/F8/reload/restart; new run is only explicit after all spawns are defeated and all generated drops claimed. Archived history remains. Unclaimed drops do not expire. Initial preview binds one logical Guardian spawn; this is not full position/HP/world save. A crash before any death intent is durably journaled may respawn an unconfirmed enemy; committed rewards never disappear or reroll.

Reward, death and customization journals use separate bounded atomic local request files containing IDs/canonical commands only, no tokens or accepted item authority. Separating customization permits ordinary name/socket operations in training while normal reward commands remain quarantined. An unknown outcome retains its exact operation; a definitive revision rejection may rebase under a new operation with frozen death recipients. Other definitive rejections require explicit reconciliation; unknown outcomes cannot be discarded. Training does not initialize/replay normal reward journals. Keep endpoint/port stable for pending recovery; a different endpoint intentionally cannot adopt another endpoint's journal automatically.

Generated properties are frozen across catalog successors. Owned definition identity follows existing explicit resolution; source generation identity/properties remain intact. Pending drops require explicit compatible item successor mapping before pickup. New publication guard extends coverage to unresolved generated drops. New runs reject incompatible policy/catalog pins; unsupported changes never reset generation. Legacy items retain accepted catalog behavior. Existing methods that touch instance quantity/occupied gems must not bypass metadata/revision rules.

## Visual/client integration

The existing preview obtains optional advanced instance inputs through its normal bootstrap. Feature-off mode probes table existence without requiring the new schema; it rejects a character that already has advanced instance rows instead of silently substituting definition-only statistics. A legacy database/character retains its old calculations. One coordinator binds death/run state, reconstructs placeholder drop areas, consumes drop clicks before ordinary world picking and uses existing navigation. It validates the preview map identity/revision, captures deaths even during delayed initialization, and retries initialization visibly without locking player mobility. A crash before a run/death intent can be durably associated remains a stated limit. Placeholder mesh is a presentation child; range/identity come from logical state. Inventory adds an inspection/customization panel using current views, showing rarity, item level/XP, original values, enchantments, sockets/gems, optional name and effective modifiers. Existing movement, attack interruption, modal input suppression and health/death behavior remain.

Stat reconciliation banks the external baseline, then reapplies newer local equipment intents. No whole-scene reset or current-HP restore follows rewards/customization. Committed attacks remain unchanged. Current HP setters clamp only as already implemented. Effect integration points are declarative reserved contracts; unsupported non-numeric effects are rejected, not displayed as working powers.

## Synthetic configuration and operational gates

Offline fixture defaults (not published balance): Guardian character XP25; equipment XP10 per eligible equipped item unless per-slot override; sword drop30%, explicit no-drop70%; radius2/vertical0.75. Rarity weights60/25/12/3; independent synthetic curve0/10/30/60/100; initial item level1–2 and potential2–5; simple existing-stat enchantments; 0–2 sockets; one synthetic nonstackable ruby fixture. All values are policy data for owner review.

Runtime requires separately provisioned schema and published typed policy, `ASHENFALL_ADVANCED_ITEMS_ENABLED=1`, configured policy UUID and explicit `ASHENFALL_REWARDS_ENABLED=1` for normal rewards. Defaults are off. Training forces rewards off while customization/ordinary equipment persistence can remain enabled. No automatic migration or policy seed exists. The implementation task does not run any real launcher/database process.

`AdvancedPolicyProvisioner` provides explicit administrative draft/validate/readback/publish entry points, with canonical C# hashes and the existing exclusive publication lock. It is not a route or startup hook. Runtime retains policy SELECT only. PostgreSQL verifies structural/provenance/hash associations; it does not recompute the canonical digest from JSONB text. Caller-owned variants of provisioning and advanced commands support future rollback-only live tests, following existing equipment-set conventions.

Separate representative acceptance configuration covers sword, two-handed axe, shield, chest armor, all four rarities and strength/critical-chance/vitality gems using existing stat identifiers. Nineteen deterministic fixture policies are separate from the ordinary mixed random policy; no runtime forced-outcome switch exists. All IDs/values are synthetic proposals requiring real catalog/content/fixture approval. Legacy progression adoption remains a proposed schema-versioned origin distinction, not a conversion or fake generated-drop operation.

## Migration, rollback and acceptance

Forward/rollback artifacts: `backend/MigrationReview/AdvancedEquipment09D4.Test.sql` and `.Test.Rollback.sql`. Verify isolated database/loopback/PG18/cluster, existing14 guards and quiescence before future authorized execution; private backup and original-data fingerprints are separate gates. Retain all original catalogs/rows/markers. Reverse DDL is permitted only with all new tables empty; after feature data exists, disable writes and retain additive schema/history. Never subtract XP/delete items/receipts as rollback or restore a backup over legitimate later changes automatically.

Offline acceptance must cover generation bounds/all rarities/deterministic RNG, item XP snapshot/max/overflow, duplicate replay, gem/name operations, catalog/legacy safety, atomic clone-and-commit failure/concurrency, transport/journal recovery, full synthetic Godot loop and existing regressions. Offline repository tests are not PostgreSQL transactional proof. Live migration/constraints/locking/publication compatibility and owner UI acceptance remain explicit next-phase gates. See the implementation report for actual executed counts, failures and limitations.
