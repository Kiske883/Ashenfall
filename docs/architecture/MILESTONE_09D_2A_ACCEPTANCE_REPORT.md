# Milestone 09D.2A — minor hardening and read-only acceptance

Closure update (2026-11-27): [09D.2B](MILESTONE_09D_2B_FINAL_ACCEPTANCE_REPORT.md)
subsequently validated actual aggregate transaction settings, fixture mutations
and publication coordination. The read-only evidence and limits below remain
the historical record of 09D.2A itself.

Date: 2026-11-27. **GO for the completed read-only acceptance scope and owner
review. Phase B remains NO-GO until its fixtures, harness and write authorization
are separately approved.** One explicit observability limitation remains: actual
HTTP transaction settings were not instrumented; see below. No command/publication
concurrency acceptance is claimed.

## Hardening and failure-domain decision

`CharacterEndpoints.ReadSafe` now maps `InvalidOperationException` wrapping an
`NpgsqlException` or `TimeoutException` to the existing generic HTTP 503 response.
Direct provider/timeouts retain 503. Invalid catalog data and unrelated invalid
operations retain generic 500. Responses do not expose provider details.
The existing gameplay-snapshot handler was not refactored or changed.

`CharacterService.EffectiveStatsAsync` now performs its own read-only REPEATABLE
READ operation, loads the shared `ActiveCatalogReader` view and equipped historical
definition IDs on that same connection, and calls `view.Calculate`. It no longer
constructs the full inventory aggregate. Consequently unrelated unequipped item
mapping problems do not prevent effective stats or gameplay snapshots. There is
no fallback: invalid catalog integrity, class/progression or equipped references
still fail. `inventory-view` continues to reject invalid entries anywhere in the
inventory. No response fields, formulas, persistence identities or mutation paths
were changed.

## Automated validation

- Final complete non-database backend suite: **150 passed, 0 failed, 15 skipped,
  165 total**. All database write opt-ins were explicitly unset.
- Five new parameterized HTTP cases exercise direct provider failure, wrapped
  provider failure, invalid catalog, unrelated invalid operation and timeout.
  Each verifies `/stats` and `/inventory-view`, missing-token rejection, status,
  generic title and absence of synthetic provider detail in response bodies.
  The interceptor throws before opening a database connection.
- One new pure fixture case proves an unmapped unequipped item rejects the
  aggregate while shared stats/V2 remain valid; equipping that reference fails.
- The first full run found a timeout classification failure: **149 passed,
  1 failed, 15 skipped**. A focused rerun reproduced it (4 passed, 1 failed).
  EF's execution strategy wrapped the timeout. The filtered wrapper catch was
  extended to cover that actual case; the final full run above passed.
- Existing historical-ID, modifier consistency, ownership, revision, allocation,
  V1 compatibility and real TCP redirect-security tests remain in the passing
  suite. Redirect protection was not altered.
- Godot build and Balance CLI build: zero warnings/errors. The final isolated
  acceptance build rebuilt the modified API and publisher with zero warnings/errors;
  backend tests also compiled successfully.
- Actual headless `validate_standalone_isolation.gd`: initialized **100/100 HP,
  25 damage**, without a catalog endpoint. Persistence/catalog client environment
  variables were removed for that process. No Godot source or scenes changed.
- Fifteen skipped tests: four legacy publisher, five character/concurrency,
  four V2 publication and two balance live tests. None were enabled or executed.

Representative regression command (isolated output, opt-ins disabled):

```powershell
'ASHENFALL_09C4_WRITE_TESTS','ASHENFALL_09C3_PUBLISHER_LIVE',
'ASHENFALL_09B5_LIVE','ASHENFALL_RUN_DB_TESTS' | ForEach-Object {
    Remove-Item ('Env:'+$_) -ErrorAction SilentlyContinue
}
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore `
    "-p:BaseOutputPath=$env:TEMP\Ashenfall09D2A\" -p:UseAppHost=false --verbosity quiet
```

## Actual database/environment verification

Only `localhost:5432/ashenfall_09b3_test` was contacted. No protected development
connection, database mutation, permission change, schema-script execution,
publication, fixture creation or repair occurred. SQL consisted of read queries
and transaction/session controls; no DML/DDL, including rollback-only mutations.

- PostgreSQL **18.7**, server address **::1**, port **5432**.
- System identifier **7708337984335018212**; database identity and expected role
  checked on every independently opened administrative connection.
- Administrative reads used `postgres`, default_transaction_read_only=on,
  explicit read-only REPEATABLE READ for fingerprint captures. The initial psql
  preflight likewise verified actual read-only/repeatable-read settings.
- No other sessions were present at initial preflight. Capture checks rejected
  unexpected active sessions or transactions. No unrelated session was terminated.
- Runtime reads used `ashenfall_app`; a separate runtime probe verified actual
  database, user, loopback server/port and default_transaction_read_only=on.
  The probe backend PID **21300** and unique application name were found by an
  independently identity-verified administrative connection to the expected cluster.
- The API's tagged runtime sessions were also observed on that verified cluster
  after the HTTP requests. Both contexts are configured from the single explicit
  runtime connection; ordinary launch helpers and `.env.local` were not loaded.
  The API framework's standard Development configuration remains subordinate to
  the explicitly supplied process connection and identity settings.

## Catalog integrity and manual character

Active release before and after:

- ID: `a5897962-2202-4fe1-b7bb-99a12597ab5d`.
- Version: `critical-validation-restored-20261125`.
- V1 hash: `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9`.
- V2 hash: `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`.
- Format: `ASHENFALL-CATALOG-CONTENT-V2`; exactly one active release.

The temporary acceptance runner invoked the existing Balance service's read-only
`InspectAsync` with an explicitly read-only connection, then `Active.Verify()`
using the real canonical V1/V2 implementations. It also calculated an independent
expected aggregate from that detached catalog and compared the HTTP response.
No Balance apply/publication entry point or legacy pinned TCP script was run.
Historical catalog rows were preserved by the complete before/after fingerprints;
this does not claim a fresh recomputation of every historical release hash.

Manual character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` retained historical class
`90000000-0000-0000-0000-000000000002`, XP **100**, revision **1**, allocations
**0/0/0**, and active state. Effective class was resolved explicitly to
`27236f97-17f3-7116-589c-d61632ced62f`. Level **2**, maximum HP **105**, fixed/range
damage **27 / 27–27**, critical chance **5%**, critical bonus **100%**.
Inventory was inspected, not assumed empty: **zero owned items and equipment**.

## Schema, functions and permissions

Inspected actual public-schema trigger definitions and table associations:

| Table | Trigger | Function |
| --- | --- | --- |
| catalog_releases | catalog_release_guard | catalog_guard_release |
| character_classes | character_class_catalog_guard | catalog_guard_definition |
| enemy_definitions | enemy_definition_catalog_guard | catalog_guard_definition |
| item_definitions | item_definition_catalog_guard | catalog_guard_definition |
| class_level_rules | class_level_rule_catalog_guard | catalog_guard_derived_definition |
| item_stat_modifiers | item_modifier_catalog_guard | catalog_guard_derived_definition |
| player_characters | character_mutation_guard | character_guard_mutation |
| owned_items | owned_item_mutation_guard | owned_item_guard_mutation |
| character_equipment | equipment_mutation_guard | equipment_guard_mutation |
| catalog_v2_manifest | catalog_v2_manifest_guard | catalog_guard_v2_manifest |
| catalog_class_successors | catalog_class_successor_guard | catalog_guard_class_successor |
| catalog_item_successors | catalog_item_successor_guard | catalog_guard_item_successor |

All **12** triggers were enabled (`O`). All **9** PL/pgSQL function bodies matched
reviewed source after whitespace normalization: `InitialRpgCatalog.sql`,
`CharacterPersistence09C2A1.Test.sql`, `CatalogTransition09C3.Test.sql` and
`CatalogItemTransition09C3.Test.sql`. Guards were inspected, not mutation-tested.
No SQL file was executed. Captured **175** constraints (including PostgreSQL 18
NOT NULL constraints), all validated, and **27** indexes, including the valid
unique partial `catalog_one_published`, ownership composite foreign key,
equipment owned-item uniqueness and active-character indexes.

The runtime probe confirmed SELECT on all 13 domain tables, schema USAGE, no
schema/database CREATE, no superuser/CREATEDB/CREATEROLE/replication/BYPASSRLS,
and no INSERT/UPDATE/DELETE/TRUNCATE on catalog/extension/mapping/manifest tables.
Existing persistence DML grants were not used or altered. Role flags, membership
metadata, database/schema/table/function ACLs, owners and default ACL metadata
were included in the unchanged schema/grant capture. No role/password secrets
were queried.

## Real loopback HTTP acceptance

A fresh API process **PID 24448** bound **http://127.0.0.1:5099**. Port 5093 was
already occupied; it was never contacted, reused or stopped. Before token-bearing
requests, OS listener ownership was checked against the newly started process.
Only that task-owned process was stopped in `finally`; port 5099 was then free.

The local Windows user configuration actually contains the private client variable
`ASHENFALL_CHARACTER_DEV_TOKEN`; the guide's server-token user variable is absent.
The existing client token was read only into memory and supplied as the child
process's `ASHENFALL_DEV_IDENTITY_TOKEN` and the HTTP client's
`X-Ashenfall-Dev-Token`. These names are distinct. No token generation, decryption,
printing, CLI argument, secret file, `.env.local` read or persisted token occurred.
The child subject was the existing documented `manual-09c2b1-<character GUID>`.
No parent-process identity variables needed changing.

The runtime connection explicitly named the test database, restricted role,
unique application name and Npgsql `Options=-c default_transaction_read_only=on`.
API startup was inspected: no migrations/seeding/startup writes. The HTTP client
had AllowAutoRedirect=false. Only GET requests were sent.

| Route | Authorized | Missing token | Invalid token |
| --- | --- | --- | --- |
| inventory-view | 200 | 401 | 401 |
| stats | 200 | 401 | 401 |
| gameplay-snapshot | 200 | 401 | 401 |
| inventory | 200 | 401 | 401 |
| equipment | 200 | 401 | 401 |

A sixth authenticated GET supplied different `characterId`/`accountId` query
parameters: HTTP **200**, with the identical server-owned aggregate. Total live
checks: **16 requests passed, 0 failed** (6 authorized and 10 rejected).

The complete aggregate matched the independently calculated catalog view;
its effectiveStats matched `/stats`, its nested gameplaySnapshot matched the
standalone V2 endpoint, and legacy inventory/equipment matched stored owned rows.
Active item modifiers were loaded and canonical-hash verified, but this character
has no item rows, so positive item DTO/modifier contribution remains synthetic
coverage rather than live equipped-item acceptance.

### Sanitized actual inventory-view JSON

Only public test identifiers and calculated statistics are retained; no token,
request headers, account subject or secret-bearing connection string follows.

```json
{
  "schemaVersion": 1,
  "characterId": "d9a62a3c-4996-4276-8ab8-2c4d6f2ec988",
  "characterRevision": 1,
  "historicalClassId": "90000000-0000-0000-0000-000000000002",
  "effectiveClassId": "27236f97-17f3-7116-589c-d61632ced62f",
  "catalogReleaseId": "a5897962-2202-4fe1-b7bb-99a12597ab5d",
  "catalogVersion": "critical-validation-restored-20261125",
  "catalogHash": "af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e",
  "items": [],
  "equipment": [],
  "effectiveStats": {
    "level": 2,
    "maxHealth": 105,
    "damage": 27,
    "strength": 0,
    "dexterity": 0,
    "vitality": 0,
    "armor": 0
  },
  "gameplaySnapshot": {
    "schemaVersion": 2,
    "characterId": "d9a62a3c-4996-4276-8ab8-2c4d6f2ec988",
    "characterRevision": 1,
    "classDefinitionId": "90000000-0000-0000-0000-000000000002",
    "catalogReleaseId": "a5897962-2202-4fe1-b7bb-99a12597ab5d",
    "catalogVersion": "critical-validation-restored-20261125",
    "catalogHash": "af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e",
    "effectiveStats": {
      "level": 2,
      "maxHealth": 105,
      "fixedDamage": 27,
      "minDamage": 27,
      "maxDamage": 27,
      "criticalChancePercent": 5,
      "criticalDamageBonusPercent": 100
    }
  }
}
```

## Before/after preservation evidence

All 14 tables were captured in independently opened, identity-verified read-only
REPEATABLE READ connections before and after HTTP acceptance. For each table:
SHA-256 over UTF-8 `coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text)::text,
'[]')`, plus row count. The table below records the **identical before and after**
values. This is a logical-content fingerprint, not the catalog canonical hash.

| Table | Rows before/after | SHA-256 before = after |
| --- | --- | --- |
| accounts | 1 / 1 | `233933893592570b41eaa228ae8095454533546b0da49f3e892a87cc82ab2521` |
| player_characters | 1 / 1 | `ce94c10933b66dc900234007bce5300e57e0ed40da3c5f9f8b3ec0a4de9caaeb` |
| owned_items | 0 / 0 | `4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945` |
| character_equipment | 0 / 0 | `4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945` |
| catalog_releases | 4 / 4 | `e82cb29a80cc3587be0cc985931272fa89dcfcfa1c9d29f509785856757665a6` |
| character_classes | 4 / 4 | `d6426bafde7f13a5aaec339032a31baaa19e8705ea34c74ad46b9e50b52c7cf2` |
| enemy_definitions | 4 / 4 | `b2126c1eba4aa1fd72339f6f01b1fed778cce1e2c7dd1953d77e11ffe13a4612` |
| item_definitions | 16 / 16 | `8dae1e356b75f67d9b793d47d43f4b9c061dde0f93646edfd368056114e55a6d` |
| class_level_rules | 8 / 8 | `363d139b9bafad6e3414103092ad4bed41c972ad9df61090c1bf1c3cd36e6662` |
| item_stat_modifiers | 12 / 12 | `811a10de250cee5497ecc41f297926fe55eae51ccdad421aabdf113d2bc4d348` |
| catalog_v2_manifest | 3 / 3 | `96ce30f369ce63741f4cebe3abe8466a62e7342bafd9424a4824cd31deaf0fee` |
| catalog_class_successors | 6 / 6 | `0cc05f9d9e04b541bd5f1e870fefb66420358e7b5da5ae3317dcc39e26c576a6` |
| catalog_item_successors | 24 / 24 | `7fed0a974da0c9c7f680b66ed681a207dc844cf1e4ad9d9de095a90c2c611d7c` |
| __EFMigrationsHistory | 1 / 1 | `3b6a6500c1b540dad9a7d5b30f6d186819757f29a163965701fd80dacf9db15c` |

Schema/grant capture SHA-256 before = after:
`7e1db2987282bb57a9e56c59134b9e7e4a637ea62321650e8a0ed45caa502849`.
It includes relations/ACLs/owners, columns, constraints, indexes, triggers,
function definitions/ACLs, database/schema ACLs, default ACLs and role/membership
metadata. No logical data or inspected schema/grant difference remained.
A fresh post-check again recomputed active integrity and verified the manual
character baseline. All four catalog releases remained present.

## Transaction evidence and limits

Verified directly: admin read-only/repeatable-read transaction settings, Npgsql
runtime read-only connection default, actual runtime role/database/endpoint,
probe backend correlation to the verified cluster, and tagged API sessions.
Verified in source: `/stats`, inventory-view and V2 readers explicitly begin
REPEATABLE READ and execute SET TRANSACTION READ ONLY on their operation context.

**Not directly observed:** settings inside each actual HTTP transaction. No API
interceptor/hosting instrumentation was added. The separate runtime probe does
not prove the settings of the HTTP transaction. This is an explicit remaining
observability limitation, not a passed live isolation test. Instrumentation and
concurrent reads belong to separately reviewed Phase B work.

Logical before/after equality does not establish absence of all possible transient
writes. No mutation statements/requests were issued; read-only defaults and
explicit read-only transactions constrained the test paths. PostgreSQL statistics,
logs, WAL/background activity, connection counters and filesystem build outputs
are outside logical preservation guarantees.

## Changed files, cleanup and rollback

Modified only for this continuation:

- `backend/Ashenfall.Api/Characters/CharacterEndpoints.cs` — wrapper classification.
- `backend/Ashenfall.Api/Characters/CharacterService.cs` — equipped-only stats read.
- `backend/Ashenfall.Tests/CharacterEndpointSecurityTests.cs` — five HTTP cases.
- `backend/Ashenfall.Tests/ActiveCatalogConsistencyTests.cs` — failure-domain case.
- Created this report.

A temporary console acceptance runner outside the repository reused the existing
Balance and character code; no new package dependencies were introduced. Its
source, binaries and sanitized transient evidence remain in the task-owned local
temporary directory: automatic execution-policy review rejected the recursive
cleanup command before execution. No alternative deletion was attempted. The
directory is `%TEMP%\Ashenfall09D2AReadOnly-173fd2d49ffe4668806d9d37fee1e943`.
It contains no token, password or secret-bearing connection string. The source
reads the private token only into memory during execution. Standard isolated
regression build outputs contain no secrets
and remain build caches. HTTP clients were disposed, the task-owned API stopped,
and its inherited identity configuration died with it. No database cleanup was
needed, because no records were created or modified. No Git operation occurred.

Source rollback, if requested, must selectively remove these local additions
while preserving all prior owner work; do not reset whole files. No database
rollback, restoration, migration or catalog publication is needed or authorized.

## Phase B prerequisites and recommendation

Phase B is not implemented or executed. It requires separately approved harness
changes and exact-ID disposable fixtures; adapt obsolete source-version/hash
assumptions before enabling any old opt-in. Review committed setup and secondary
connection behavior explicitly: service-owned HTTP transactions cannot be rolled
back by an unrelated outer transaction. Authorize any committed fixture setup,
mutation and cleanup separately. Never use the manual character for mutations.

Required future evidence: real historical/active item modifier differences,
equip/unequip and quantity operations, allocation and stale revisions, invalid
mappings, aggregate repeatable-read instrumentation, shared-command/exclusive-
publisher locking, independent-character concurrency and failure rollback.
No persistent catalog transition is authorized by this milestone.

**GO for owner acceptance of the hardening and completed read-only HTTP/data
checks, with the transaction-observability limitation disclosed. NO-GO for claiming
Phase B PostgreSQL concurrency/mutation acceptance or proceeding to 09D.3 without
separate approval.** No new gameplay or schema work was performed.
