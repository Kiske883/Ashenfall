# 09D.3B.3B — final live gameplay acceptance

Date: 2026-11-28. **NO-GO for final closure: mandatory rendered latency
acceptance remains unexecuted because automatic execution review blocked live
proxy startup.** Compilation is resolved, owner manual acceptance is recorded,
regression passes, and the database is restored to its fresh baseline through
exact fixture cleanup. No schema migration or catalog publication was executed.

## 1. Owner-reported acceptance

The owner reports successful real Godot/API/PostgreSQL acceptance of:

- Initial character/inventory loading and dynamic equipment during combat.
- Enemies attacking with inventory open; automatic shield removal for two hands.
- Immediate local statistics and no unintended healing.
- Autosave while inventory stays open and persistence on dirty inventory close.
- Equipment surviving gameplay restart.
- Continued local gameplay/equipment during a real API outage and synchronization
  after API restart without restarting Godot.
- Pending equipment persistence on native game-window close.

These are **owner-reported manual results**, not newly automated measurements.
They close the earlier manual workflow gaps. Artificial latency during actual
rendered gameplay remains the outstanding acceptance category.

## 2. Compilation resolution and blocked operation

The old private runner referenced the API/test dependency graph and invoked the
fully qualified `Microsoft.Extensions.Logging.LoggingBuilderExtensions` type.
That name was present in two referenced assemblies, producing CS0433.

The reusable proxy is now a separate, framework-only .NET 8 Web project,
`backend/Ashenfall.LatencyProxy`. It uses the normal instance extension call
`builder.Logging.ClearProviders()` and has no API, test, EF or PostgreSQL
dependency. It built independently with **zero warnings/errors**. Ten focused
proxy tests passed, including actual loopback HTTP forwarding, authentication,
request delay and all five redirect status codes.

Compilation, API startup and proxy startup were separate operations. The isolated
fixture API started successfully as PID 25640 on `127.0.0.1:5219`. Its listener
ownership was verified by the startup script. The subsequent command containing
an authenticated fixture bootstrap check, runtime-session verification and
separate proxy startup on port 5220 was rejected **before execution**:

`Rejected ... blocked by policy`

The review returned no further reason. None of that rejected command executed;
therefore its HTTP check, proxy process, and rendered Godot run are not claimed
as executed. No alternate tool, shell, script or launcher was used to retry that
live startup. The new owner launcher was syntax/guard-checked, not used as an
alternative automated launch.

The agent then stopped only its recorded API, cleaned its fixture and verified
database preservation. Owner API/Godot processes were not stopped or reused.

## 3. Environment and fresh preservation baseline

Server-side read-only queries verified:

- Database `ashenfall_09b3_test`, PostgreSQL **18.7**, server `::1:5432`.
- System identifier **7708337984335018212**.
- Restricted `ashenfall_app` permissions, enabled catalog/persistence guards,
  valid single-published-release index and intact catalog integrity.
- Receipt permissions: SELECT/INSERT allowed; UPDATE/DELETE denied to the app.

Fresh manual character baseline, **not the old revision-31 assumption**:

| Field | Before and after acceptance preparation |
| --- | --- |
| Character | `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988` |
| Historical class | `90000000-0000-0000-0000-000000000002` |
| Revision / XP | **43 / 100** |
| Allocations | 0 / 0 / 0 |
| Equipment | Original Guardian Sword in main hand; no off-hand equipment |
| Owned inventory | Original four entries, six total units, item revisions 1 |
| Existing receipts | **12**, all preserved byte-for-byte by row fingerprint |

Active catalog remains `a5897962-2202-4fe1-b7bb-99a12597ab5d`, version
`critical-validation-restored-20261125`:

- V1: `aa3e1558ea6c96397f70cc2f957d9e1143756cbde9683c7e51a0408c2176cee9`.
- V2: `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`.

`ashenfall_dev` was never accessed. No cluster configuration, role, schema,
migration history or catalog value changed.

## 4. Backup, fixture and cleanup evidence

A new private directory with current-user/SYSTEM-only ACL was created:
`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09d3b3b-35cefa9529594efaaf417ad164567505`.

The fresh custom-format backup `before-latency-acceptance.backup` is **73,452
bytes**, SHA-256
`3219d970cbe11aad6a37d43ec29712e48c12b55da96651d3ef2d94aa27117d04`.
Native `pg_restore --list` and full decode to a private SQL file succeeded.
Restore tools/administrator prerequisites were verified; **no restore occurred**.
No old backup was overwritten or restored.

All **15 current public-table fingerprints**, including receipts and migration
history, and the schema/grants fingerprint were captured before writes. A second
capture after backup matched before fixture creation. The reused probe retains
a legacy console label saying “14”; its actual manifest includes and compared
15 tables, independently counted during this acceptance.

One isolated fixture was prepared through existing CharacterService methods:

| Record | Exact identifier |
| --- | --- |
| Account | `829308d8-eb38-4dfb-9705-c27833746944` |
| Character | `b8ac1321-f6c1-4e07-9931-a1a458e84b29` |
| Owned sword | `d8509dbf-f67a-4dad-9a16-80203b4c16f0` |
| Owned axe | `1dd2f970-9e02-4a96-81e0-0de39f91855f` |
| Owned shield | `938ee33d-54c2-4ec1-aa30-8ec496cd1460` |
| Owned stack | `232b99b2-60ed-46bf-ae91-b8e73f6b799e` |

The random `09d3b3-<uuid>` subject and complete ledger are private. It contained
four entries/six units, level 2 and no initial equipment. No direct SQL item
insert bypassed persistence rules. The render harness did not run, so no
equipment-set operation or receipt was created for this fixture.

After the startup rejection, its stack was removed through CharacterService,
then the existing guarded exact-fixture cleanup verified account/subject/item
relationships and removed only its dependent rows. Fresh independent captures
confirmed **all 15/15 fingerprints and schema/grants exactly equal** to the new
baseline. No acceptance accounts remain; the owner's 12 receipts remain.

Selected full preservation fingerprints (count:SHA-256):

- Character: `1:b4e426effe7ecc5c3eb9112b626e427fae50279ff86a430f4c599d74f4f3b05f`.
- Owned items: `4:5911b0ae8a414a5a5f9625517e677520230dca6593f061a050dae36d6a198766`.
- Equipment: `1:9a99c1626618e22a7757bc29f6360eac2e9314465c11dc5e6fa1ee290626504c`.
- Receipts: `12:c53214c738f419be3e5d2f6fd19aa1a06136c28b411daa96e0da07df8825e167`.
- Schema/grants: `07c8d36cb9900c9d0557958e85d741abbebcfddf35cdca0673fc4aab13459141`.

Full before/after manifests, private backup and ledgers remain outside the repo.
No acceptance API or proxy is left running.

## 5. Latency methodology and instrumentation

The proxy binds a literal loopback address and forwards only the required
development character GET routes and equipment-set PUT. Both endpoints must be
explicit literal loopback HTTP URLs with different ports. Unsupported paths,
methods and query strings are rejected. Authentication uses the existing
`X-Ashenfall-Dev-Token`; no Bearer authentication is introduced.

Configured latency is **one asynchronous request-side delay on equipment-set
PUTs, before forwarding**. It is not a response delay, not added on both legs,
and not a guaranteed total round-trip duration. Bootstrap/inspection GETs remain
undelayed, avoiding conflict with the existing five-second bootstrap timeout.
Equipment command timeout remains unchanged at eight seconds.

Redirect following and system proxy use are disabled upstream. Upstream 3xx is
returned as sanitized 502, without Location forwarding. Only the expected token
is sent to the fixed loopback upstream. Logging providers are cleared. Optional
private JSONL metrics record method/path, synthetic operation ID, request delay,
elapsed request time/status and simultaneous equipment requests—never headers,
tokens, bodies or connection strings.

The existing live Godot scene now includes planned 0/250/2000/5000 ms cases,
native right-click-to-next-draw timing, local publication/calculation samples,
physics-tick checks, frame distributions, pending-write movement/camera/animation,
enemy attacks through inventory, attack-profile preservation, atomic hands,
30-second 10 Hz load, 100-intent bursts, acknowledgement preservation and final
authenticated bootstrap comparison. Long load samples reposition the test actor
outside aggro after proving combat; they do not disable AI or alter health/balance.
The scene is **compiled but unexecuted**, and must not be treated as validated.

## 6. Mandatory rendered latency results

| Configured equipment request delay | Rendered real Godot/API/DB | Measurements |
| --- | --- | --- |
| 0 ms | Not executed: startup policy block | N/A |
| 250 ms | Not executed: startup policy block | N/A |
| 2,000 ms | Not executed: startup policy block | N/A |
| 5,000 ms | Not executed: startup policy block | N/A |

There are no new live-render screenshots, frame distributions, input-to-visible
numbers, HTTP/sync durations, request counts, maximum unresolved-operation
measurements or final confirmed fixture revision for these scenarios. No
previous synthetic or TCP-only result is substituted for them.

The separate PostgreSQL transactional acceptance from B.3A remains historical
evidence. It was not blindly rerun: its revision-31 manual-character assertion is
incompatible with the owner's legitimate revision-43 baseline.

## 7. Executed synthetic-domain performance and target assessment

These measurements use synthetic domain inputs with **no HTTP or DB constructed**.
The 30-second case performed 300 intents in **30,014.400 ms** (approximately
9.995 intents/s). No samples/outliers were suppressed.

| Domain workload | p50 ms | p95 ms | p99 ms | Maximum ms |
| --- | ---: | ---: | ---: | ---: |
| 4 items, 10 Hz for 30 s | 0.1848 | 0.4273 | 1.8306 | 6.8826 |
| 0 items, 100 rejected intents | 0.0142 | 0.0357 | 0.0646 | 0.0727 |
| 4 items, 100 accepted intents | 0.0732 | 0.1181 | 0.4092 | 1.7141 |
| 45 items, 100 accepted intents | 0.2729 | 0.5352 | 2.7814 | 7.3185 |
| 85 items, 100 accepted intents | 0.7664 | **2.6580** | 9.7982 | 15.7765 |

The 85-item p95 **missed the 2 ms target** in the full regression run, which
overlapped headless Godot regression. A targeted repeat after those processes
finished recorded the following; it does not erase the first result:

| Isolated 100-intent burst | p50 ms | p95 ms | p99 ms | Maximum ms |
| --- | ---: | ---: | ---: | ---: |
| 0 items, rejected | 0.0117 | 0.0216 | 0.0302 | 1.1032 |
| 4 items | 0.0520 | 0.0849 | 1.8179 | 3.9157 |
| 45 items | 0.2246 | 0.2748 | 0.8816 | 2.7961 |
| 85 items | 0.5710 | 0.8829 | 3.2297 | 3.6471 |

Shared bootstrap validation/calculation p95 for 0/4/45/85 items in the full run
was 0.009/0.020/0.464/1.311 ms respectively (200 samples each). These have a
different measurement boundary from an equipment publication and are reported
separately. The empty-inventory burst verifies safe rejection, not accepted equips.

The four-entry domain target was met in these samples. Contention sensitivity
at 85 items remains a performance risk; no runtime optimization was introduced
in this validation milestone. No conclusion about network-induced rendering
stalls or guaranteed 60 FPS is possible without the blocked rendered runs.

## 8. Regression and build results

- Full backend suite: **244 passed, 0 failed, 18 skipped**, versus previous
  229/0/18. The +15 consists of ten proxy tests and five domain load cases.
- Proxy-focused run: 10 passed, 0 failed, 0 skipped; included in the full total.
- Targeted isolated burst repeat: four passed; overlaps the full total.
- Shared domain, backend, proxy and Godot C# builds: zero warnings/errors.
- Standalone headless isolation confirmed **100/100 HP and 25 fixed damage**.
- Player melee and variable-damage/critical-feedback regressions passed.
- Existing headless synthetic inventory/gameplay regression passed, including
  input suppression, local changes, attack capture, no healing and defeat.
- Both PowerShell launchers parsed successfully. Two fail-closed checks passed:
  equal ports reject before startup; a stop ledger outside the private launcher
  directory rejects before process inspection. Full launcher startup/stop was
  not executed because that would retry the blocked live operation.

All 18 database-dependent cases remained skipped during regression. They include
four development publisher, five historical character, four V2 publication,
two Balance, two 09D.2B and one B.3 live test. No historical write opt-in was
enabled for the regression suite.

## 9. Changed deliverables and hygiene

New:

- `backend/Ashenfall.LatencyProxy/Ashenfall.LatencyProxy.csproj` and `Program.cs`.
- `backend/Start-AshenfallLatencyPreview.ps1`.
- `backend/Ashenfall.Tests/LatencyProxyTests.cs`.
- `backend/Ashenfall.Tests/EquipmentLatencyLoadTests.cs`.
- This report.

Modified:

- `backend/Start-AshenfallInventoryPreview.ps1`: optional new isolated build
  directory and returned API binary path. Default behavior is preserved; the
  latency launcher uses a unique directory to avoid locking/replacing owner API
  binaries.
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj`: references the proxy for tests.
- `tests/godot/DynamicEquipmentGameplayValidation.cs`: latency cases and metrics.

No game, combat formula, domain rule, backend business logic, migration or
published catalog source changed. No credentials, backups, proxy binaries,
raw responses or per-run evidence directories were added as deliverables.
Private-artifact filename scan found none in the repository. Read-only Git
checks found no whitespace errors in affected tracked files. No Git write occurred.

## 10. Owner launcher and exact manual instructions

The launcher reads the existing private Windows user token without displaying
or persisting it. Existing pgpass and the inventory launcher's database/cluster/
role/catalog/character checks are reused. API/proxy ports are checked before
startup; existing listeners are not reused or stopped. Each run builds into a
new private directory, records PID/start time/binary hash, verifies loopback
listener ownership and offers targeted stop. The launcher itself grants nothing,
publishes nothing, migrates nothing and changes no equipment.

From a normal PowerShell session permitted by local execution policy:

```powershell
$launcher = 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallLatencyPreview.ps1'

# Choose ONE case. Omit -NoEditor for the interactive Godot editor.
$run = & $launcher -LatencyMilliseconds 0    -ApiPort 5111 -ProxyPort 5112
# $run = & $launcher -LatencyMilliseconds 250  -ApiPort 5111 -ProxyPort 5112
# $run = & $launcher -LatencyMilliseconds 2000 -ApiPort 5111 -ProxyPort 5112
# $run = & $launcher -LatencyMilliseconds 5000 -ApiPort 5111 -ProxyPort 5112

# After testing, close that game's/editor's windows and stop only this run:
& $launcher -Stop -SessionFile $run.SessionFile
```

For transport-only startup, append `-NoEditor`; no editor environment is then
configured for an already running Godot process. The ordinary interactive mode
launches a new editor with the correct inherited token/URL/character. The script
resolves paths independently of the working directory. If either port is busy,
choose two free ports explicitly—do not stop an unrelated listener.

In that new editor open `res://scenes/world/CharacterPersistencePreview.tscn`
and press F6. Enter the encounter; verify movement/camera/animation, then open I.
Change sword/shield/axe during combat. Incoming attacks must continue; movement
and new attacks must be blocked while the pack is open. Statistics should change
locally immediately. Close dirty inventory and reopen during Saving; additional
equipment changes must remain possible, and the final choice must eventually
show Saved. Repeat with each delay after stopping the prior run. The 5-second
case delays each equipment PUT once; total save time can exceed five seconds
when an older in-flight state and a newer coalesced state both need persistence.

The private `proxy-metrics.jsonl` next to the run's `session.json` contains
sanitized HTTP measurements. Do not share tokens, backups or raw private data.
Interactive verification alone does not supply all automated frame/local timing
evidence; the guarded live harness still needs a fresh disposable fixture and
an authorized successful startup. The fixture from this attempt has been removed.
Do not point that harness at the manual character or reuse an old backup as a
future preservation baseline.

**Required owner action:** run the reviewed launcher locally if permitted by
normal local policy, or arrange approval for the separately reviewed proxy
startup so the agent can rerun guarded rendered acceptance. Do not use an
execution-policy bypass. The execution tool returned no finer-grained rejection
reason to remedy automatically.

## 11. Remaining risks, deferred balance and recommendation

Mandatory missing evidence: rendered 0/250/2000/5000 ms scenarios, input-to-visible
and frame distributions, HTTP/sync completion timing, request/coalescing counts,
maximum unresolved operations and final DB-backed revisions from those runs.
The live harness has only compile coverage and may require test-only corrections
when first executed. Native launcher end-to-end behavior likewise remains unrun.
The retained B.3A implementation and its crash/journal/receipt-retention
limitations are unchanged.

Deferred explicitly to 09D.3C:

- BAL-001: axe lacks an effective damage increase.
- BAL-002: test sword grants maximum health.
- BAL-003: shield has no armor modifier.
- BAL-004: armor mitigation is absent.
- BAL-005: weapon-dependent attack speed is absent.

No fixes to those issues, new items/rarities, rewards, currency, multiplayer or
new persistence architecture were introduced.

**Final recommendation: NO-GO for B.3B/full milestone closure.** Owner manual
workflow acceptance and regression are positive, and the test database is
preserved. The remaining mandatory rendered latency evidence is absent because
startup was blocked, not because a rendered test passed or failed. Stop here;
09D.3C is not authorized or started.
