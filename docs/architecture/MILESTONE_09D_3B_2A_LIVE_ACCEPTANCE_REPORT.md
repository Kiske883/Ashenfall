# 09D.3B.2A — live session bootstrap, read-only acceptance

Date: 2026-11-28. **GO for the completed read-only live acceptance scope.**
The actual ASP.NET Core API, production character client, shared domain and
Godot persisted preview were exercised against `ashenfall_09b3_test`.
No synthetic response replaced a live result in this acceptance.

**204 non-database tests passed, 0 failed, 17 live/write-dependent tests skipped.**
All 14 protected table fingerprints and the schema/grants fingerprint match
before/after. The manual character remains at revision **31**, XP **100**, with
its original four owned items and sword/shield equipment unchanged. B.3 was not
started. No application defect or production-code correction was required.

## 1. Identity and safety verification

Before reading application rows, a native psql metadata-only read verified:

- Database: `ashenfall_09b3_test`; endpoint `localhost:5432`, actual address `::1`.
- PostgreSQL **18.7**, cluster system identifier **7708337984335018212**.
- Administrative identity `postgres`, default and actual transaction read-only
  settings **on**. Subsequent administrative connections repeated identity checks.
- Runtime `ashenfall_app` is a login role without superuser, CREATEDB, CREATEROLE,
  replication or BYPASSRLS; public schema USAGE, no schema CREATE/table ownership.
- SELECT on the 13 runtime domain tables; no catalog INSERT/UPDATE/DELETE.
  Runtime does not need migration-history SELECT; the admin fingerprints that
  fourteenth table separately. Existing player-write grants were not changed.
- All **12** expected integrity/mutation guards enabled and the unique
  `catalog_one_published` index valid. Permissions and definitions are included
  in the independent metadata fingerprint.

The prior inventory launcher was inspected but **not executed**: it deliberately
sets `default_transaction_read_only=off` for manual equipment gestures. This run
used a private acceptance launcher with an explicit `ashenfall_app` connection
to the test database and `Options=-c default_transaction_read_only=on`.
No database/role/global configuration was changed. The actual reader additionally
sets its transaction read-only. GET was the only application HTTP method used.

Port 5097 already belonged to PID **3400**. It was not contacted, reused or stopped.
A fresh acceptance API used **127.0.0.1:5108**, verified free beforehand and owned
by each newly launched process. Every listener of the owned API was checked for
that exact loopback address/port before a token was sent. Its tagged
`ashenfall_app` database session was independently observed on the verified
cluster. Existing pgpass authentication was reused; no password file was created
and `.env.local` was not loaded or exposed.

## 2. Actual initial baseline

These values were captured anew, not assumed from older milestone reports:

| Field | Actual value |
| --- | --- |
| Character | `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` |
| Revision / XP / level | **31 / 100 / 2** |
| Allocated strength/dexterity/vitality | **0 / 0 / 0** |
| Historical class | `90000000-0000-0000-0000-000000000002` |
| Effective class | `27236f97-17f3-7116-589c-d61632ced62f` |
| Equipment | Guardian Sword main hand; Test shield off hand |
| Effective maximum HP | **121** |
| Legacy fixed damage / V2 range | **30 / 30–30** |
| Critical chance / critical damage bonus | **5% / +100%** |
| Effective strength/dexterity/vitality/armor | **0 / 0 / 0 / 0** |

The current equipped baseline correctly differs from the earlier unequipped
105-HP/27-damage example and grant-time revision 5. Nothing was reset to those
historical values.

| Owned ID | Item | Quantity | Item revision | Assignment |
| --- | --- | ---: | ---: | --- |
| `423fc9ca-af0a-4a60-ad92-326fd165df8a` | Test stack | 3 | 1 | Unequipped |
| `7e68a246-066b-426d-bac3-9e49ce67c647` | Guardian Sword | 1 | 1 | main_hand |
| `7ecb4861-4f97-4d3c-9370-6e6443de629a` | Test shield | 1 | 1 | off_hand |
| `8c6e5e4b-b7e6-418e-acf9-04023cc4cc4f` | Training Battle Axe | 1 | 1 | Unequipped |

Four entries, six total units. Historical/effective item-definition IDs are equal
for these already-active-release items. In the same row order they are
`b1128c9e-4a85-d793-390f-82d2c88d00d8`,
`4ed135c8-e4a3-c0c3-8350-dddd4e35e456`,
`4c62b914-d2a4-3b6e-7c2d-1f172f3bcae0`,
`7d603e3c-803d-29dc-3d1a-88d785b75c55`.

## 3. Active catalog and newly built API

- Release **a5897962-2202-4fe1-b7bb-99a12597ab5d**.
- Version **critical-validation-restored-20261125**.
- V1 hash **aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9**.
- V2 hash **af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e**.
- Format **ASHENFALL-CATALOG-CONTENT-V2**; exactly one active release.

The actual API and domain projects were built to a new private isolated output
directory, **0 warnings / 0 errors**, and the real `Ashenfall.Api.dll` entry point
was launched as a separate dotnet process. No production startup replacement,
diagnostic endpoint, automatic migration or seeder was added.

Executed API DLL SHA-256:
`E6955360F334AC3851122B560CAC9B08F347061EB95F59FAC6E4FC2A4433244A`.
Executed domain DLL SHA-256:
`362132EE10077AC75EED46D8F7174396B8A3564ACFB7DED9388DC3BF56B16349`.

The private launcher inherited the existing Windows user development token into
the owned API/Godot processes without printing or writing it. Process arguments
contained binary/scene paths, not secrets. HTTP clients disabled automatic
redirects. Neither PostgreSQL service nor unrelated API/editor processes were
stopped. All owned acceptance API processes were stopped at completion; port
5108 is free. The original port-5097 PID 3400 remained present.

## 4. Live bootstrap and domain parity

Actual authenticated request:
`GET http://127.0.0.1:5108/api/v1/dev/character/session-bootstrap` → **HTTP 200**.

- Contract version **1**, ruleset version **1**.
- Exact character/revision/class/catalog identity above.
- Two complete progression levels, four owned definitions and three supported
  modifier rows. One explicit historical class mapping; zero item mappings are
  needed for these active-definition-owned items.
- Class base HP **100**, fixed/range base damage **25**, critical chance **5%**,
  critical bonus **100%**. Level 2 at XP 100 adds HP **5**, damage **2**.
- Equipped sword contributes max-health flat **5**, max-health percent **10**,
  fixed-damage flat **3**; shield has no effective stat modifiers.
- Effective HP: `(100 + 5 + 5) × 1.10 = 121`; damage: `25 + 2 + 3 = 30`.

The production `PersistedCharacterClient.LoadBootstrapAsync` retrieved the actual
response, strict decoding passed, and a real `GameSession.Initialize` accepted
the inputs and parity assertions. A separate invocation of the actual backend
`CharacterSessionBootstrapReader` against the restricted role returned the same
bootstrap. No fixture response or mocked catalog was used.

The production active-catalog path recomputed/verified full active V1/V2 content
before projection. The client checked the subset and domain parity; it did not
claim to recompute the complete global hash from four owned definitions.
Unrelated global catalog entries, account IDs, provider subjects and authentication
tokens were absent from the bootstrap contract. Raw character-name-containing
responses are retained privately rather than copied into this report.

## 5. Cross-contract comparison

All existing endpoints returned authenticated 200 and matched overlapping fields:

| Contract | Verified overlap / intentional differences |
| --- | --- |
| session-bootstrap | Complete calculation inputs, XP/name/allocations, pinned provenance and parity assertions; contract/ruleset version 1. |
| inventory-view | Exact character/revision, historical/effective class, release/version/hash, owned IDs/definition IDs/quantity/revision, item category/rarity/slot/hands/visual key/modifiers, equipment and all effective stats. Its outer schemaVersion remains 1 and it includes presentation/applied-modifier flags. |
| gameplay-snapshot | Exact schemaVersion 2, character/historical class/revision/catalog and all effective combat/HP fields; no complete inventory/base inputs. Its response also equals inventory-view's nested snapshot. |
| stats | Level, max health, legacy damage and strength/dexterity/vitality/armor match. It intentionally lacks V2 range/critical fields and provenance. |

The calls were **sequential independent HTTP requests**, not one atomic
cross-endpoint transaction. Each aggregate uses its own transaction. Before/after
fingerprints and unchanged identities establish preservation for this run, not
concurrency isolation under a writer. No concurrent database mutation was made.

## 6. Actual transaction observations and limits

A private, test-only EF command interceptor was attached to a context invoking
the **production bootstrap reader**, using the real restricted connection. Before
each of nine EF reader commands it queried settings/snapshot identity through
that command's **same connection and transaction**. All nine observations were:

- Database `ashenfall_09b3_test`, role `ashenfall_app`, port 5432.
- `transaction_isolation = repeatable read`.
- `transaction_read_only = on` and `default_transaction_read_only = on`.
- One backend PID **452**, one MVCC snapshot **2388:2388:**.
- `DbTransaction.IsolationLevel = RepeatableRead`.

This is runtime observation, not an inference solely from source. Account,
character, catalog and owned/equipment EF reads remained in that transaction;
the production active reader also uses its caller's connection/transaction for
raw catalog-extension reads. Full integrity validation and projected parity
succeeded against those real values.

**Limit:** the interceptor ran on a separate direct invocation of the actual
reader, not injected into the HTTP request pipeline. The fresh HTTP API used
the same production reader and explicitly read-only connection configuration,
with its tagged runtime session independently correlated to this cluster, but
its individual HTTP transaction settings were not separately intercepted.
No production diagnostic endpoint or interceptor modification was introduced.
The concurrent-update isolation test remains pending separate write authorization.

## 7. HTTP security and compatibility

- Missing header: **401**; invalid synthetic header: **401**; existing private
  valid header: **200**.
- Supplying unrelated random `accountId`/`characterId` query values still returned
  the server-configured manual character. No client account selector was honored.
- OS listener verification proved only **127.0.0.1:5108** was bound by the owned
  API. No external/nonlocal listener existed. Nonlocal rejection inside the
  production endpoint filter remains covered by the non-database HTTP suite;
  no remote-host TCP acceptance claim is made here.
- **Zero redirect responses** were observed. Client redirect following stayed
  disabled; real-loopback redirect rejection cases remain in the passing suite.
- API stop produced sanitized unavailable/stale feedback without provider or
  credential detail. No PostgreSQL outage or permission fault was injected;
  controlled 500/503 classifications remain covered by non-database regressions.
- API logs across all owned runs contained **16 GET arrivals, zero mutation
  arrivals**, and no redirect responses. Failed offline attempts do not appear
  as server arrivals. No PUT/POST/DELETE/PATCH endpoint was invoked.

## 8. Actual Godot live acceptance

Added only the explicit test scene/script
`tests/godot/LiveSessionReadOnlyAcceptance.tscn/.cs` and its Godot UID metadata.
It instantiates the actual `CharacterPersistencePreview.tscn`, uses the verified
real API and private baseline for comparison, and issues only I/close/hover/scroll,
Refresh and encounter-entry gestures. It never calls equipment mutation methods.
HTTP diagnostic instrumentation records only method/path/count; never headers.
The test is debug-only and requires private acceptance configuration.

Actual Compatibility/OpenGL rendering (Godot 4.7.2 .NET, 1280 × 800, GTX 650)
verified:

- Live bootstrap parity, visible original world/dwarf/camera and correct 121/121
  health HUD; inventory closed initially.
- Real four-entry inventory, sword/shield assignments, level/revision/stats,
  tooltip and scroll control inspection without additional requests.
- Five repeated I open/close cycles and the close button; normal movement resumes.
- WASD displacement and camera orientation preserved.
- Explicit encounter entry obtains a fresh bootstrap and initializes 121 HP,
  30 damage; equipment remains restricted and inventory still pauses B.2 AI/simulation.
- Guardian damage reduces runtime HP to **111**; Refresh leaves it at 111 and
  retains the maximum/profile. Current HP changes are runtime-only, not saves.
- A real player impact in the final run applied an unforced **60-damage natural
  critical** using the live 30-damage/5%/+100% profile. Controlled shared-rule
  calculations from those actual inputs also yielded normal 30 and critical 60.
  An earlier rendered probe observed a noncritical hit; no separate normal-hit
  delta was recorded in that earlier probe. Current normal/critical renderer
  regression separately passed, without changing live character/catalog values.

![Actual persisted preparation](images/09D3B2A_CAMP.png)

![Actual four-entry inventory and tooltip](images/09D3B2A_INVENTORY.png)

![World retained after closing](images/09D3B2A_CLOSED.png)

![Cached inventory after explicit offline refresh](images/09D3B2A_OFFLINE.png)

Four real entries do not require overflow scrolling. The live test verified the
scroll container and retained contents, not reachability of an 85-entry live
inventory; overflow remains covered by existing synthetic/non-database tests.
No new persistent items were created to manufacture that case.

## 9. Requests, latency and outage/recovery

Final Godot run's outgoing-request observer recorded **five GET attempts**, all
to session-bootstrap:

| Action | Attempts |
| --- | ---: |
| Initial session initialization | 1 |
| Five opens/closes, hover, scroll inspection | **0** |
| API unavailable: cached open/inspection | **0** |
| Explicit Refresh while unavailable | 1 failed connection |
| Explicit Refresh after restart | 1 successful |
| Explicit encounter entry | 1 successful fresh bootstrap |
| Refresh during paused encounter | 1 successful |
| Equipment changes | **0** |

Only the owned acceptance API was stopped/restarted. The private parent controller
verified PID/start-time/binary ownership for stop and exact fresh listener binding
for start. PostgreSQL and the unrelated port-5097 API remained running. Cached
state stayed available offline; failed Refresh marked it stale without replacing
the accepted state. A successful explicit refresh after restart cleared stale
status and preserved unchanged confirmed state. There is no hidden auto-refresh,
fallback, autosave or speculative mutation in this milestone.

Live measurements (not the prior synthetic B.2 microbenchmarks):

- First cold bootstrap HTTP/body read: **1473.440 ms**, including server cold
  startup/JIT/connection/integrity work; not a steady-state latency estimate.
- Actual response body: **3988 bytes**.
- `GameSession.Initialize` after parsing that actual body: **0.244 ms**; excludes
  network time and the decoder's earlier validation.
- Five input-to-rendered-inventory-frame samples: **77.392, 23.939, 25.611,
  23.998, 24.912 ms**. Warm four-sample mean **24.615 ms**. They include engine
  frame scheduling/UI rendering, not just pure calculation.

No 60-FPS frame-time guarantee, network-independent equipment application or
equipment-switching benchmark is claimed. No equipment command was measured.

## 10. Regression and build evidence

- API + shared domain + private read-only runner isolated build: **0 warnings,
  0 errors**.
- Godot C# build including the test-only live scene: **0 warnings, 0 errors**.
- Final complete non-database suite: **204 passed, 0 failed, 17 skipped; 221 total**.
  Historical database-write/publisher opt-ins stayed disabled.
- `validate_standalone_isolation.gd`: exit 0, actual **100/100 HP and 25 fixed
  damage** with persistence/catalog environment unset.
- `validate_variable_damage.gd`: exit 0, deterministic normal/critical impacts,
  numeric feedback and yellow critical styling preserved.
- Actual live Godot scene: assertions passed and final **native exit code 0**.

The first test wrapper could not observe the native exit code after process
exit; its assertions/results were saved, but that wrapper run was not accepted
as an exit-status pass. Retaining the native process handle corrected the private
PowerShell harness. A subsequent wrapper attempt safely refused a duplicate start
from a stale control-file request because its own port was already occupied; it
stopped only its owned processes. The harness now marks old control requests as
already handled before spawning Godot. Fresh identity/fingerprint checks passed
before the final rerun. These were acceptance-wrapper issues, not production
defects; no guard or application assertion was bypassed or weakened.

## 11. Independent final preservation evidence

Fresh guarded read-only connections captured the final state after owned APIs
stopped. Each table uses the existing count + SHA-256 of canonically ordered
`jsonb_agg(to_jsonb(row))`; the metadata digest includes columns, relations,
constraints, indexes, enabled triggers, function definitions/owners/ACLs,
database/schema/default grants, memberships and runtime role flags.

All following **before and after values are identical**:

| Protected table | Rows | SHA-256 |
| --- | ---: | --- |
| accounts | 1 | `233933893592570b41eaa228ae8095454533546b0da49f3e892a87cc82ab2521` |
| player_characters | 1 | `c1c41c2a6e656120c3ca0e561bb8c63378f5c2a7fb3d6cb8d815e87e383674ff` |
| owned_items | 4 | `5911b0ae8a414a5a5f9625517e677520230dca6593f061a050dae36d6a198766` |
| character_equipment | 2 | `b2452303bfdd82c58de99159b6022affd74991c3afb0731d90dc11438aa21f4b` |
| catalog_releases | 4 | `e82cb29a80cc3587be0cc985931272fa89dcfcfa1c9d29f509785856757665a6` |
| character_classes | 4 | `d6426bafde7f13a5aaec339032a31baaa19e8705ea34c74ad46b9e50b52c7cf2` |
| enemy_definitions | 4 | `b2126c1eba4aa1fd72339f6f01b1fed778cce1e2c7dd1953d77e11ffe13a4612` |
| item_definitions | 16 | `8dae1e356b75f67d9b793d47d43f4b9c061dde0f93646edfd368056114e55a6d` |
| class_level_rules | 8 | `363d139b9bafad6e3414103092ad4bed41c972ad9df61090c1bf1c3cd36e6662` |
| item_stat_modifiers | 12 | `811a10de250cee5497ecc41f297926fe55eae51ccdad421aabdf113d2bc4d348` |
| catalog_v2_manifest | 3 | `96ce30f369ce63741f4cebe3abe8466a62e7342bafd9424a4824cd31deaf0fee` |
| catalog_class_successors | 6 | `0cc05f9d9e04b541bd5f1e870fefb66420358e7b5da5ae3317dcc39e26c576a6` |
| catalog_item_successors | 24 | `7fed0a974da0c9c7f680b66ed681a207dc844cf1e4ad9d9de095a90c2c611d7c` |
| __EFMigrationsHistory | 1 | `3b6a6500c1b540dad9a7d5b30f6d186819757f29a163965701fd80dacf9db15c` |

Schema/grants digest before = after:
`c3e3d41755075b7943b280e1047cf3b16df28d5ebc87b29c6de4a8afe80f57a9`.

The complete captured manual-character/catalog baseline also compared equal,
including revision 31, XP 100, allocations, historical class, four quantities/
item revisions and both equipment assignments. Active V1/V2 hashes remained
unchanged, as did historical catalog rows. This is logical row/metadata
preservation, not a claim that PostgreSQL physical files/statistics/hint bits
never change during SELECT. No cleanup or corrective write was necessary.

## 12. Evidence, instrumentation and remaining acceptance

Repository additions are this report, the explicit live Godot test script/scene
and UID, and four new `09D3B2A_*.png` viewport captures. No production source was
refactored. Private runner/interceptor/launcher/controller, builds, raw responses,
fingerprints and process logs are under a protected per-run
`%LOCALAPPDATA%\Ashenfall\Acceptance\09d3b2a-*` directory. ACL inheritance was
removed and owner/SYSTEM access retained. No credentials/password files/backups
were copied into repository deliverables. No Git write operation occurred.

Pending separate authorization:

- Concurrent writer versus bootstrap reader isolation on the actual HTTP path.
- Any persistent equip/unequip, grant/quantity/delete, allocation or publication
  race acceptance. None of the 17 historical live tests were enabled here.
- Optional HTTP-pipeline transaction interception if required beyond the observed
  real reader transaction and actual HTTP parity.
- Owner-operated visual acceptance of the same scene/renderer on their normal
  editor setup. The automated live run used Compatibility; other renderers were
  not certified by this acceptance.

No technical application blocker was discovered. Do not interpret GO for this
read-only scope as approval to start B.3 or perform write/concurrency tests.

## 13. Manual acceptance and reproducibility

The public test scene is **not a general launcher**: it requires the private
verified read-only setup and parent stop/restart controller. Running it alone
without that configuration fails safely. The private evidence directory retains
`Acceptance.csproj`, `Program.cs`, `Launch.ps1` and `RunGodot.ps1`; tokens are
loaded locally from the existing Windows user variable and never passed as
command arguments. Repeating the automated acceptance must first recapture a
fresh guarded baseline, validate the owned API/HTTP results, then run the scene
through its parent controller, and finally recapture/compare fingerprints.
Do not reuse old baseline JSON after the owner changes equipment.

For the owner's subsequent visual **read-only** review:

1. Use a newly verified test API with explicit `ashenfall_09b3_test`, restricted
   role and read-only connection settings. Do not reuse the ordinary writable
   inventory launcher unchanged or an unverified local listener. Port 5097 was
   occupied during this run; the acceptance API on 5108 has now been stopped.
2. Launch a fresh Godot editor inheriting the known private character API URL,
   character GUID and matching user token. Keep catalog autoload URL unset.
   Open `res://scenes/world/CharacterPersistencePreview.tscn` and press F6.
3. Verify world/dwarf/HUD and initially closed inventory. For the unchanged
   recorded baseline, expect level 2, revision 31, HP 121, damage 30–30,
   critical 5%/+100%, sword and shield equipped, four owned entries.
4. Open/close with I and Close; hover and inspect/scroll only. **Do not right-click
   equipment or drag/drop items** in this read-only acceptance. Observe zero
   additional HTTP requests attributable to these gestures.
5. Stop only your owned verified API, inspect the cached pack, then explicitly
   Refresh to see stale/unavailable status. Restart that same verified setup and
   Refresh to recover. Do not stop PostgreSQL or unrelated processes.
6. Enter an encounter explicitly; verify one fresh bootstrap, existing combat,
   paused inventory and reduced runtime HP remaining reduced across Refresh.
   Do not mutate persistent equipment. Repeat final fingerprints afterward.

Non-database regression commands used:

```powershell
Set-Location 'C:\Propio\Proyectos\Ashenfall'
'ASHENFALL_RUN_DB_TESTS','ASHENFALL_09B5_LIVE','ASHENFALL_09C3_PUBLISHER_LIVE',
    'ASHENFALL_09C4_WRITE_TESTS','ASHENFALL_09D2B_ACCEPTANCE' | ForEach-Object {
    Remove-Item ('Env:' + $_) -ErrorAction SilentlyContinue
}
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore `
    "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B2ARegression/"
dotnet build Ashenfall.csproj --no-restore
# In a separate non-live regression process, unset character/catalog configuration.
$env:ASHENFALL_CATALOG_API_URL = $null
$env:ASHENFALL_CHARACTER_API_URL = $null
$env:ASHENFALL_CHARACTER_ID = $null
$env:ASHENFALL_CHARACTER_DEV_TOKEN = $null
$godot = 'C:\Propio\tools\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
& $godot --headless --path . --script res://docs/validate_standalone_isolation.gd
& $godot --headless --path . --script res://docs/validate_variable_damage.gd
```

**Final recommendation: GO — live read-only bootstrap/session acceptance passed,
with the stated transaction-observation and concurrency limits. Await owner
feedback; no B.3 work or persistent mutation is authorized by this report.**
