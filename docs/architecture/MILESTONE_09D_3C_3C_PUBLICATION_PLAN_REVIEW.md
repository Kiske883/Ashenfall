# 09D.3C.3C — owner review of the first physical V3 plan

Prepared 2026-11-29. **Review only; persistent publication is NOT AUTHORIZED.** The executable plan exists privately outside the repository. No database draft, publication, retirement, restoration or gameplay mutation was performed.

## Exact candidate for approval

| Field | Exact reviewed value |
| --- | --- |
| Target database | `ashenfall_09b3_test`, local PostgreSQL 18.7, port 5432, cluster `7708337984335018212` |
| Source release | `a5897962-2202-4fe1-b7bb-99a12597ab5d` |
| Source version | `critical-validation-restored-20261125` |
| Source integrity | `ASHENFALL-CATALOG-CONTENT-V2` |
| Source canonical hash | `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e` |
| Proposed release / operation ID | `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c` |
| Proposed version | `reviewed-initial-physical-v3` |
| Target integrity / ruleset | `ASHENFALL-CATALOG-CONTENT-V3` / `2` |
| Plan schema / bytes | `2` / `10267` |
| **Plan-file SHA256** | **`df17ba6fa7edc2e134ec95d896160060734f4c82a86b864942f7c4a49dab7b26`** |
| **Predicted V3 catalog hash** | **`48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a`** |
| Candidate configuration signature | `9B02646691BA16CB4CF72D7DD3691BF4284003C497815122188C2EA123D6CD4D` |
| Candidate core V1 hash | `372eec26f3fcc8507a7c95162946129a6920a3eca0d789133e14f439782cc14a` |
| Real read-only CLI validation | PASS; candidate regenerated from current PostgreSQL state, signature/hash/profiles/mappings/inventory validated |

Exact private plan path:

`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3C-preparation-20261129-122711-dd5e5c76\publication-plan.json`

The plan-file digest identifies the exact bytes to approve. The predicted catalog hash identifies different canonical content, not the plan file. Recreating the plan with another operation ID changes definition IDs and hashes and requires new review. Offline `show-plan` alone was not treated as validation.

## Complete proposed authored balance changes

There are no routine `--set` numeric edits; all requested changes are explicit structural preparation in a detached candidate.

| Component | Source V2 | Proposed V3 |
| --- | --- | --- |
| Sword modifiers | fixed damage flat +3; max-health flat +5; max-health percent +10 | Remove those exact three rows; add min-damage flat +8 and max-damage flat +13 |
| Sword timing | No item timing row | Cycle 1400 ms, impact 774 ms, derived recovery 626 ms |
| Axe modifiers | None | Min-damage flat +23; max-damage flat +43 |
| Axe timing | No item timing row | Cycle 2000 ms, impact 1106 ms, derived recovery 894 ms |
| Shield modifiers | None | Armor flat +20 |
| Release physical rules | Absent | Ruleset 2, mitigation K = 100 |

Class base/progression/XP thresholds, critical chance 5%, critical bonus 100%, Guardian authored values and scene behavior, consumable stack behavior, item categories/rarities/hand requirements and all unrelated content are preserved. No item or class is added. The four current item codes remain sword, two-handed axe, shield and stackable test item. V3 uses fresh definition IDs and explicit historical links, not name-based identity inference.

| Definition | Active source ID | Proposed definition ID |
| --- | --- | --- |
| Sword | `4ed135c8-e4a3-c0c3-8350-dddd4e35e456` | `dea825cf-93f7-c20d-ca44-9bba251ca754` |
| Axe | `7d603e3c-803d-29dc-3d1a-88d785b75c55` | `77af42a1-9a70-b18f-b49f-f8cf5fa2c957` |
| Shield | `4c62b914-d2a4-3b6e-7c2d-1f172f3bcae0` | `fa4eaa5b-46a4-f432-77d2-0f5dc2e2b235` |
| Stackable item | `b1128c9e-4a85-d793-390f-82d2c88d00d8` | `d1bdee31-0016-84a9-fc2c-3f3787e37b31` |

Four historical class links and sixteen item links are validated. The original manual class `90000000-0000-0000-0000-000000000002` resolves to proposed class `b8b548f4-5e4e-0353-6f17-c9afd3e153ca`. All original class IDs, owned-item IDs and historical item-definition references remain unchanged. Exact complete mappings are in private `candidate-review-with-source.json`; no persistent character migration is required.

## Derived reference comparison

The actual level-2 source and candidate inputs were evaluated through the existing shared rules, using hypothetical owned-equipment sets without issuing equipment commands.

| Configuration | V2 HP | V2 damage | V2 cycle/impact/recovery ms | V3 HP | V3 damage | V3 cycle/impact/recovery ms | V3 armor |
| --- | ---: | --- | --- | ---: | --- | --- | ---: |
| Unarmed | 105 | 27–27 | 1700/940/760 | 105 | 27–27 | 1700/940/760 | 0 |
| Sword | 121 | 30–30 | 1700/940/760 | 105 | 35–40 | 1400/774/626 | 0 |
| Sword + shield | 121 | 30–30 | 1700/940/760 | 105 | 35–40 | 1400/774/626 | 20 |
| Two-handed axe | 105 | 27–27 | 1700/940/760 | 105 | 50–70 | 2000/1106/894 | 0 |

Removing provisional sword health modifiers intentionally removes its old 121-HP projection. The reference HP becomes 105 in every proposed configuration.

The following V3 values are theoretical, before enemy armor, misses, movement and lost counterattack opportunities. They are not measured gameplay DPS. Expected damage includes 5% critical probability and +100% critical damage bonus.

| Configuration | Mean normal damage | Mean including crits | Attacks/s | Theoretical DPS | Armor | Theoretical physical reduction |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Unarmed | 27 | 28.35 | 0.588235 | 16.676471 | 0 | 0% |
| Sword | 37.5 | 39.375 | 0.714286 | 28.125 | 0 | 0% |
| Sword + shield | 37.5 | 39.375 | 0.714286 | 28.125 | 20 | 16.666667% |
| Axe | 60 | 63 | 0.5 | 31.5 | 0 | 0% |

The axe's theoretical offensive DPS is **12%** above the sword. Shield mitigation uses `incoming * 100 / (100 + armor)` before final rounding. No blocking, elemental damage or mobility restriction is introduced.

## Actual manual character

Character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` remains XP 100, revision **54**, level 2, four owned entries and its existing axe equipped. Current V2 projection is HP 105, damage 27–27, armor 0. Proposed projection for that **unchanged existing equipment** is HP 105, damage **50–70**, cycle/impact/recovery **2000/1106/894 ms**, armor 0, crit 5%/+100%, K 100. The unarmed row above is hypothetical, not a claim that the owner is currently unarmed.

No existing character, inventory, equipment or receipt was changed. All eighteen current database tables and the complete schema matched fresh before/after evidence.

## Restoration and acceptance choices

Any later restoration must be a new validated release. Retired releases cannot be reactivated. Schema rollback refuses dependent V3 content and is not catalog restoration. V3-to-V3 restoration is supported; historical V2-to-V3 restoration requires explicit K, every weapon timing and modifier decisions. It can recover chosen numeric profiles but must not be described as restoring old mechanics/binaries. No restoration plan against the nonexistent future active release was generated.

The future publication must choose **one** path: normal CLI publication, or the separately approved committed-receipt acceptance path. Do not run both. The latter intentionally commits a unique temporary actor and a catalog transition, writes its ledger first, uses fresh replay connections and exact-ID/count cleanup, and leaves V3 active. It remains disabled and unexecuted; cleanup-count hardening this phase is source-reviewed/compiled only. Unknown commit outcomes require ledger-based investigation, never a blind retry or automatic restore.

## Decisions required

1. Review/approve or reject the exact plan ID, version, file digest and predicted catalog hash above. Such approval must be explicit and is not inferred from this document.
2. Review and authorize a permitted OS-backed process/listener adapter and private-secret lifetime for future HTTP verification. The rejected procedure remains quarantined; it is not an execution path. The opt-in API read-only guards and synthetic tests do not prove actual authenticated API-to-PostgreSQL behavior.
3. Once those gates are satisfied, separately authorize one publication path, fresh backup/preflight and actual HTTP verification. The preparation backup is not a substitute for a new pre-publication backup.

**HTTP preparation: PARTIAL. Plan preparation: PASS. Persistent publication: NOT AUTHORIZED.** No C.4 gameplay acceptance or C.3C publication was performed.
