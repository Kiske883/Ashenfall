# 09D.3B.3 — final closure

Date: 2026-11-28.

**CLOSED — GO WITH DOCUMENTED LIMITATIONS**

The owner explicitly accepts Dynamic Equipment & Asynchronous Persistence after
successful manual functional acceptance, including real rendered Godot sessions
with equipment request delays of 0, 250, 2,000 and 5,000 ms. That decision
supersedes the previous overall milestone NO-GO caused by missing automated
graphical performance evidence. It does **not** turn unexecuted measurements
into passing tests or waive newly discovered security/regression problems.

The final safe regression passed, and no new implementation/security blocker was
identified in this closure review. Repository staging and commit remain the
owner's responsibility. **09D.3C: NEXT — AWAITING OWNER AUTHORIZATION.**

## 1. Evidence and supersession

Historical reports were reviewed and preserved unchanged:

| Report | Historical contribution |
| --- | --- |
| [B.1 architecture audit](MILESTONE_09D_3B_1_GAME_SESSION_ARCHITECTURE_AUDIT.md) | Local session/shared-rule architecture, eight owner decisions, proposed roadmap and limits |
| [B.2 implementation](MILESTONE_09D_3B_2_SHARED_DOMAIN_SESSION_IMPLEMENTATION_REPORT.md) | Shared pure domain, coherent session bootstrap and owner's approval of all eight decisions |
| [B.2A live acceptance](MILESTONE_09D_3B_2A_LIVE_ACCEPTANCE_REPORT.md) | Read-only live bootstrap/parity and preservation evidence |
| [B.3 implementation](MILESTONE_09D_3B_3_DYNAMIC_EQUIPMENT_IMPLEMENTATION_REPORT.md) | Dynamic equipment, ordered persistence, profile capture, receipts and synthetic rendering |
| [B.3A live acceptance](MILESTONE_09D_3B_3A_LIVE_ACCEPTANCE_REPORT.md) | Authorized migration forward/rollback/reapply, real PostgreSQL transactions and separate-process TCP acceptance |
| [B.3B acceptance](MILESTONE_09D_3B_3B_FINAL_ACCEPTANCE_REPORT.md) | Proxy compilation resolution, 244-test regression, domain performance measurements, fresh database preservation and automated-startup restriction |

Their original NO-GO statements remain accurate records of the evidence and
authorization available at the time. This report is the current consolidated
acceptance decision; [the status index](MILESTONE_STATUS.md) points here.

Evidence categories remain distinct throughout this report:

- **Historical agent-executed:** the earlier authorized DB/HTTP/migration and
  synthetic Godot runs recorded in those reports.
- **New agent-executed:** this closure's safe builds, non-DB regression, repository
  review and arithmetic recomputation of the supplied latency samples.
- **Owner-reported:** the real manual gameplay sessions and supplied proxy-log
  measurements. The agent did not independently run or inspect those sessions.
- **Unexecuted/uncertified:** the complete automated rendered latency harness and
  its missing graphical timing/stress distributions.

## 2. Delivered scope and architecture

The existing playable persistence preview now supports immediate equipment
changes in preparation, exploration and combat. Equipment/stat transitions are
local and atomic; persistence confirms them asynchronously. Inventory inspection
uses the initialized session rather than an HTTP request per interaction.

| Architectural boundary | Preserved implementation |
| --- | --- |
| Pure rules | `shared/Ashenfall.Domain`, net8.0, shared by Godot/backend; no second equipment/stat formula in UI |
| Runtime state | In-memory `GameSession`, immutable publications, separate desired state and confirmed baseline/revision |
| Local transitions | Full-set validation, automatic incompatible off-hand removal for two hands, no implicit shield restoration, preserved owned identities/quantities |
| Synchronization | One ordered worker and one unresolved operation; immutable dispatched ID/payload, coalesced unsent desired state, acknowledgement without replacing newer choices |
| Persistence boundary | Authenticated `PUT /api/v1/dev/character/equipment-set`; server independently validates ownership, catalog, rules and optimistic revision |
| Transactions | Shared publication advisory lock before character row lock; atomic equipment/revision/receipt commit; changed set increments once, no-op does not |
| Idempotency | Durable character-scoped operation receipts and canonical request fingerprints; identical replay returns original outcome; changed payload rejects |
| Catalog | Pinned release/hash and explicit historical class/item resolution; original character class and owned definition identities remain intact |
| Reads | Coherent bootstrap and snapshot reads retain transaction-consistency guarantees |
| Combat | Offensive profile captured at attack start; later swaps do not change the committed impact, sequence, timing or recovery |
| Health | Existing current-HP authority; max increase does not heal, decrease clamps, defeat does not revive |
| Input/UI | Inventory overlays the live world, suppresses movement/new attack orders and consumes pointer input; committed attacks and enemy simulation continue |
| Compatibility | Existing development authentication, ownership, redirect rejection, legacy endpoints, standalone movement/camera/combat and 100 HP / 25 fixed damage retained |

No architecture redesign, dependency, gameplay formula, balance adjustment,
catalog edit or persistence behavior change was made during closure.

## 3. Historical automated, PostgreSQL and HTTP acceptance

The B.3A report records actual separately authorized execution of:

- Receipt schema forward deployment, controlled rollback and reapplication.
- Atomic sword/shield → two-handed equipment persistence and derived statistics.
- Durable receipts and replay after revision advancement.
- Lost-response-after-commit resolution using the same operation ID.
- Concurrent duplicate operations, different-payload rejection, stale revisions,
  catalog precondition rejection and deterministic no-op outcomes.
- Injected transaction failure leaving original equipment/revision and no receipt.
- Concurrent bootstrap reader/writer consistency with read-only REPEATABLE READ
  settings and a stable database snapshot.
- Publication advisory-lock serialization and character/inventory preservation.
- Separate-process authenticated TCP requests against the authorized test API.

These are historical executed results, not operations repeated during closure.
The earlier successful live test is separate from the non-DB regression count;
overlapping focused test runs are not added into a misleading unique-test total.

B.3B preserved **244 passed, 0 failed, 18 skipped**, successful latency-proxy
regression and standalone/synthetic Godot checks. It also documented all 15
then-current database fingerprints restored after exact disposable-fixture cleanup.
Real receipt replay across an actual committed catalog activation was not
live-tested and remains an accepted limitation.

## 4. Final regression and builds — newly executed

This closure explicitly cleared the historical DB write opt-ins and ran:

```powershell
dotnet test backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B3Closure/" --logger 'trx;LogFileName=closure-regression.trx' --results-directory "$env:TEMP/Ashenfall09D3B3ClosureResults"
dotnet build backend/Ashenfall.Tests/Ashenfall.Tests.csproj --no-restore "-p:BaseOutputPath=$env:TEMP/Ashenfall09D3B3Closure/"
dotnet build Ashenfall.csproj --no-restore
```

| New closure validation | Actual result |
| --- | --- |
| Full safe backend regression | **244 passed, 0 failed, 18 skipped**, 262 total; unchanged from B.3B |
| Shared domain / backend / Balance CLI / latency proxy / tests build graph | Success, **0 warnings, 0 errors** |
| Godot C# build | Success, **0 warnings, 0 errors** |
| `docs/validate_standalone_isolation.gd`, headless | Success: **100/100 HP, 25 fixed damage**, no persistence/catalog endpoint dependency |
| `tests/godot/InventoryUiValidation.tscn`, headless synthetic server | Success: movement/modal/native gestures, inventory presentation, live simulation, local transitions, captured attacks, no healing and defeat protection |
| Migration/code/SQL static consistency | Passed within the suite; no SQL executed |
| Repository whitespace check | `git diff --check` passed; line-ending normalization warnings only |

The 18 skipped DB-dependent tests were not enabled: four development publisher,
five historical character live, four V2 publication, two Balance live, two
09D.2B acceptance and one B.3 live test. The passing suite covers the shared
domain, synchronization, persistence contracts, catalog integrity, inventory,
equipment, authorization, redirect protection and latency-proxy behavior.

The headless synthetic check does not establish new rendered latency evidence.
No API connected to PostgreSQL, new graphical latency session, SQL command or
database query was started for this closure. Test servers use isolated synthetic
loopback responses. Builds used existing dependencies with `--no-restore`.

## 5. Owner manual functional acceptance

The owner personally reports satisfactory actual Godot/API/PostgreSQL behavior:

- Equipment changes during active combat and immediate effective-stat updates.
- Atomic one-hand/shield ↔ two-hand transitions, automatic shield removal and
  preservation of the final selected set.
- Correct maximum-HP clamping with no unintended healing.
- Continued enemy activity while inventory is open; suppression of movement and
  new attack orders, with responsive inventory interaction.
- Dirty autosave, save on inventory close and persistence across scene restart.
- Continued local gameplay during a real API outage, then synchronization after
  API restart without restarting Godot.
- Pending persistence on normal native window closure.
- Consecutive local changes while persistence is pending, with the final choice
  retained after confirmation and restart.

These are owner-reported **manual functional acceptance**, not automated timing
measurements or an unconditional durability guarantee.

## 6. Complete owner-supplied real latency evidence

The owner used the guarded latency launcher in four separate real rendered
Godot sessions, through the proxy to the actual ASP.NET Core development routes
and PostgreSQL test environment. The proxy applies one **asynchronous
request-side delay to equipment-set PUTs before forwarding**. Session-bootstrap
GETs are undelayed. This is not a full round-trip network simulation.

The owner reported no perceptible gameplay interruption or functional problem
in any scenario. The following measurements were supplied directly by the owner
from the actual proxy logs; the agent did not independently execute those
sessions or verify their raw logs/operation-ID list.

| Injected request delay | GET | PUT | HTTP 200 | Minimum PUT ms | Maximum PUT ms | Mean PUT ms | Max simultaneous PUTs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 0 ms | 5 | 2 | 7/7 | 41.3765 | 304.5273 | 172.9519 | 1 |
| 250 ms | 2 | 3 | 5/5 | 295.3765 | 599.7236 | 397.2282 | 1 |
| 2,000 ms | 2 | 2 | 4/4 | 2037.5147 | 2361.5872 | 2199.55095 | 1 |
| 5,000 ms | 3 | 4 | 7/7 | 5029.1309 | 5339.2387 | 5114.7827 | 1 |

Raw PUT durations, in the supplied order, **milliseconds**:

| Delay | Complete supplied samples |
| --- | --- |
| 0 ms | `304.5273, 41.3765` |
| 250 ms | `599.7236, 296.5845, 295.3765` |
| 2,000 ms | `2361.5872, 2037.5147` |
| 5,000 ms | `5339.2387, 5043.9689, 5029.1309, 5046.7923` |

Aggregate owner-supplied evidence:

- **23 requests, 23 HTTP 200 responses, 0 failed responses**.
- **12 session-bootstrap GETs and 11 equipment-set PUTs**.
- **11 distinct observed equipment operation IDs**, as reported by the owner.
- All recorded equipment requests reported `simultaneousEquipmentRequests = 1`.
- Maximum observed equipment request duration: **5339.2387 ms**.
- Owner-reported perceptible gameplay interruptions: **none**.

The agent independently recomputed the minima, maxima, arithmetic means and
request-count sums from the supplied values using decimal arithmetic; they
match. This checks arithmetic, not the provenance/completeness of the raw logs.
For each row, mean = sum(raw PUT durations) / number of PUT samples. GET counts
sum to 12, PUT counts to 11 and HTTP totals to 23. No samples were dropped.

The small sample is accepted by the owner for functional closure. It is not a
statistically significant performance benchmark, a percentile certification or
proof of a guaranteed frame rate.

## 7. Explicitly accepted measurement and architectural limitations

The complete automated rendered latency harness remains **unexecuted** because
of the previously encountered environment execution-policy restriction. It was
not retried or bypassed in this closure. Owner manual acceptance supersedes its
absence as an overall milestone closure gate; it does not certify:

- Automated input-to-visible-render latency distributions.
- Automated frame-time distributions for all four real latency configurations.
- Rendered sustained-intent/burst stress tests at the proposed rates.
- Guaranteed 16.7 ms frame-budget compliance under concurrent load or 60 FPS.
- Full automated synchronization completion-time distributions.

Historical synthetic-domain results remain visible and are not replaced by the
manual visual judgement:

| B.3B synthetic domain workload | Historical p95 ms | Historical maximum ms |
| --- | ---: | ---: |
| 4 items, 300 intents in 30,014.400 ms | 0.4273 | 6.8826 |
| 0 items, 100 rejected intents | 0.0357 | 0.0727 |
| 4 items, 100 accepted intents | 0.1181 | 1.7141 |
| 45 items, 100 accepted intents | 0.5352 | 7.3185 |
| 85 items, 100 accepted intents under concurrent load | **2.6580 — missed the proposed 2 ms target** | 15.7765 |

The historical isolated repeat for 85 items had p95 **0.8829 ms**, maximum
**3.6471 ms**. Both results remain valid observations; the repeat does not erase
the contention-related miss. These are synthetic domain timings with no HTTP/DB,
not graphical timings. Full original data remain in the unchanged B.3B report.

Accepted architectural limitations:

- Local gameplay is a trusted prototype simulation, with one intended writer;
  multiplayer server-authoritative combat and enforced session leases are absent.
- Unconfirmed changes have no durable local journal. Abrupt termination may lose
  them; bounded shutdown is not an unconditional persistence guarantee.
- Exhausted retries may require explicit recovery. Automatic prolonged reconnect
  retry improvements remain possible future work.
- Revision/catalog conflicts can leave speculative outcomes non-bankable; they
  cannot always be safely reversed. No reward/XP/currency banking was added.
- Receipt replay after a real committed catalog activation was not live-tested.
- Receipt retention/cleanup policy and broader EF persistence scaffolding remain
  future review items; rollback must not discard unresolved replay history.
- The inventory's expandable presentation does not establish a persistent
  capacity rule. UI cell counts are not a server inventory limit.
- The compiled live graphical harness has not received complete execution
  coverage. Historical B.2 read-only/pause assertions describe the earlier policy.

The owner explicitly accepts deferring these limitations/measurements for this
milestone. They remain risks and future validation work, not passing tests.

## 8. Deferred 09D.3C balance register

| ID | Deferred issue |
| --- | --- |
| BAL-001 | Training Battle Axe provides no effective additional damage over unarmed combat. |
| BAL-002 | Basic Guardian Sword has provisional maximum-health modifiers to review/remove from basic weapon design. |
| BAL-003 | Test shield lacks effective armor protection. |
| BAL-004 | Armor-based incoming damage mitigation is not implemented. |
| BAL-005 | Weapon-dependent attack speed and attack-cycle balancing need design, implementation and validation. |

Owner design direction to carry forward: equivalent-tier two-handed weapons
should deal more per hit; one-handed weapons should generally attack faster;
shields should offer meaningful defense. Basic weapons should primarily define
damage/speed, and basic armor/shields defensive stats. Advanced/magical modifiers
should be intentional authored item design. Balance should remain configurable
through the catalog/PostgreSQL rather than hardcoded gameplay constants.

**No formula, numeric value, catalog change or 09D.3C implementation is authorized
by this closure. NEXT — AWAITING OWNER AUTHORIZATION.**

## 9. Read-only repository readiness review

Verified branch: `feature/milestone-09d-loot-inventory-equipment`; no discrepancy.
At initial review: **18 tracked modifications, 101 untracked files, 0 staged**,
119 total pending candidate files. Final verification found **18 tracked
modifications, 103 untracked files, 0 staged**, or 121 pending candidates after
adding this report and the new status index. SHA-256 comparison verified that
all 119 pre-existing candidate files, including historical reports and source,
remained unchanged by closure.
The tracked diff stat is **426 insertions / 401 deletions across 18 files**;
that stat excludes untracked implementations, tests, scenes, images and metadata.
It must not be presented as the complete proposed commit size.

`git diff --check` passed with no whitespace errors. Git emitted informational
CRLF→LF normalization warnings for four existing modified C# files. No mass
normalization or other correction was made. The index was empty; this review
did not change it.

Required references were confirmed: Godot and API reference `Ashenfall.Domain`;
Godot excludes backend/shared source from direct compilation to avoid duplicate
definitions. Tests reference API/publisher/proxy and link the client/session
fixtures. The proxy adds no package dependency. Shared rule tests confirm the
domain has no engine/database/HTTP infrastructure dependency.

Reviewed forward/rollback SQL matches the EF receipt migration; the passing
static test checks the schema operation bodies, exact test DB/cluster guards,
restrictive FK, app SELECT/INSERT grants and empty-receipt rollback precondition.
No migration or SQL was executed during closure.

A content scan of **79 candidate text files** checked password assignments,
literal token assignments, known key shapes and private-key markers. Three
token-literal matches were inspected and classified as synthetic test-only
credentials, without reproducing their values here:

- `backend/Ashenfall.Tests/CharacterEndpointSecurityTests.cs:44`.
- `backend/Ashenfall.Tests/InventoryClientTests.cs:16`.
- `backend/Ashenfall.Tests/LatencyProxyTests.cs:11`.

Environment-variable references, synthetic fixtures/placeholders, GUIDs and
catalog hashes are not real credentials. No confirmed real secret or unexpected
private/generated artifact was found among the pending candidates. This is a
scoped repository review, not a guarantee against every possible secret format.
The ignored private `.env.local` contents were not opened.

Ignore rules cover `.env`/`.env.*` except `.env.example`, private appsettings,
`.godot/`, `**/bin/`, `**/obj/`, editor caches, logs and temporary files, plus
`.png.import` metadata. Normal script `.uid` sidecars and referenced PNG evidence
are intentional reviewable assets. No private dump, backup, session ledger,
raw-response file or temporary proxy binary appeared in the candidate list.
Backup/session formats are not all generically ignored, so keep the explicit
exclusions below and avoid blind staging of arbitrary filesystem additions.

No current standalone roadmap/status index was found. The architecture audit's
roadmap is historical evidence and was not edited. `MILESTONE_STATUS.md` was
created as the small current status index.

**Repository recommendation:** ready for owner review and selective staging;
no newly discovered regression/security/integrity blocker. The large accumulated
working tree is not yet a staged or committed deliverable. Owner functional
acceptance and repository staging readiness are separate conclusions.

## 10. Database and security preservation for this closure

No database connection, SQL execution, write, migration, restore, fixture or
catalog publication was performed. Neither database was accessed. In particular
`ashenfall_dev` was never accessed, and the manually validated character was
not read or modified through PostgreSQL/API by the agent.

The B.3B record's revision-43 character/fingerprint snapshot is historical; owner
latency acceptance may legitimately have advanced state afterward. No current
revision/equipment state is inferred or reset here. Owner-supplied log counts
are not used to invent a final database revision or a new preservation fingerprint.

No live API/proxy startup or previously blocked harness was attempted. Existing
authentication/loopback/redirect protections, catalog values and balance remain
unchanged. No credential, private session, backup or sensitive configuration was
copied into the new documentation. No dependency was introduced.

## 11. Recommended staging scope — owner only

Only the two documentation files in this closure were created now. The remaining
119 candidate files are accumulated validated implementation/evidence from
earlier tasks. Review and stage the complete dependent source set together:

1. Root `Ashenfall.csproj`; API/test project files; shared domain `.csproj`,
   rule/session/protocol/synchronization sources and associated `.uid` files.
2. Changed/new backend character/catalog-reader/bootstrap/equipment-set sources,
   publication synchronization helper and existing publisher lock adjustment.
3. Receipt EF migration plus both matching reviewed forward/rollback SQL files.
   These are deployment artifacts, not permission to execute them again.
4. Added/changed backend regression and opt-in acceptance tests, linked fixtures
   and transport tests. Keep live tests gated and preserve their historical limits.
5. Latency proxy **source/project only** and both reviewed PowerShell launchers.
6. Godot persistence transport/session/projection, player/combat changes,
   inventory scripts/scenes/theme and their source `.uid` companions.
7. `tests/fixtures` and `tests/godot` source/scene/UID validation deliverables.
8. The pending public 09D implementation/acceptance documents and images actually
   referenced by them, plus this closure report and `MILESTONE_STATUS.md`.

Do **not** stage:

- `backend/.env.local`, other real secret-bearing `.env`/appsettings files,
  Windows pgpass, user-secret data or authentication token values.
- Private `AppData\Local\Ashenfall\Acceptance` / `LatencyPreview` directories,
  backups/dumps, decoded backup SQL, session/PID ledgers, raw responses or logs.
- `.godot`, bin/obj, DLL/EXE/PDB outputs, test-result TRX files, editor caches,
  `.png.import` cache metadata or temporary acceptance runners/proxy binaries.
- Unrelated owner changes without separate owner review.

Do not delete unexpected files or rewrite historical reports to simplify staging.
No staging, unstaging, commit, branch or other Git mutation was executed.

Suggested consolidated commit message:

```text
feat(session): add dynamic equipment and idempotent async persistence

Share domain/session rules, integrate inventory with live combat, and persist
atomic equipment sets through ordered synchronization and durable receipts.
Add guarded latency tooling and close 09D.3B.3 with owner-accepted limitations.
```

## 12. Final decision and next gate

**09D.3B.3: CLOSED — GO WITH DOCUMENTED LIMITATIONS.** This follows explicit
owner acceptance plus preserved historical integration evidence and the new safe
244/0/18 regression. No new regression/security/repository blocker was found.
Missing automated graphical measurements and the documented performance risks
remain visible; manual acceptance does not certify those numerical targets.

**09D.3C: NEXT — AWAITING OWNER AUTHORIZATION.** No further implementation was
started. Closure changes are documentation only; all historical reports and
validated implementation work remain intact.
