# 09D.3C.3C — HTTP safety finalization

Date: 2026-11-29. Scope: source review, implementation, synthetic Windows/HTTP/configuration tests and builds. **No PostgreSQL access, real-secret access, real API launch or publication.**

## Decisions

| Decision | Result | Boundary |
| --- | --- | --- |
| HTTP safety preparation | **PASS** | Implementation/design and synthetic acceptance; not live API-to-PostgreSQL acceptance |
| Native process/listener adapter | **PASS** | Actual Windows native handles/jobs/listener tables and disposable fixtures exercised |
| Private-secret lifecycle | **READY** | Owner-controlled input contract, explicit child environment and cleanup tested with synthetic credentials; real use needs authorization |
| Committed-transition implementation review | **READY** | Source reviewed/hardened; orchestration tested without a database; live committed test remains unexecuted |
| Existing V3 plan integrity | **PRESERVED** | Exact bytes verified before and after; no regeneration |
| Persistent publication | **NOT AUTHORIZED** | Owner must choose and authorize one path; no C.4 acceptance started |

These preparation decisions do not resolve the previous execution-policy rejection or authorize its retry. The old HTTP procedure remains quarantined and unchanged.

## Baseline and immutable plan

Verified branch `feature/milestone-09d3c-combat-balance`, HEAD `f71ed52`, with read-only Git inspection. Preserved all accumulated unstaged C milestone work. Read project rules, milestone status, C.3C preparation/review documents and the actual API, client, lifecycle, publisher and committed-test sources. Historical reports and accepted migration bytes remain unchanged.

| Plan field | Preserved value |
| --- | --- |
| Version | `reviewed-initial-physical-v3` |
| Operation/release ID | `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c` |
| Exact plan SHA256, before = after | `df17ba6fa7edc2e134ec95d896160060734f4c82a86b864942f7c4a49dab7b26` |
| Predicted V3 canonical hash | `48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a` |

Existing private plan:

`C:\Users\lalsi\AppData\Local\Ashenfall\Acceptance\09D3C3C-preparation-20261129-122711-dd5e5c76\publication-plan.json`

No Balance CLI database command, plan generation/materialization against PostgreSQL, backup, schema inspection or fingerprint collection was performed in this task. Database values in preceding reports remain historical acceptance evidence, not newly verified state. A future authorized execution must repeat fresh preflight and must not reset legitimate owner changes.

## Concrete Windows adapter

Implemented `WindowsAcceptanceChild` behind the existing `IAcceptanceChild` contract. It performs no token-store access, configuration-file read, SQL or automatic API startup. Explicit launch supports the named synthetic fixture or a separately supplied, validated read-only API profile. No arguments other than the quoted executable path are accepted.

Safety properties:

- Requires an existing absolute local executable and rejects UNC/device-network paths and reparse-point file/directory paths.
- Captures actual process/thread handles from `CreateProcessW`; validates native PID, creation FILETIME and `QueryFullProcessImageNameW` against the expected executable. It never reopens a PID to terminate it.
- Creates an unnamed job with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`, no breakaway and no inherited handles. `PROC_THREAD_ATTRIBUTE_JOB_LIST` assigns membership atomically at process creation. The child starts suspended and resumes only after handle/identity capture, avoiding a pre-assignment orphan window.
- Queries IPv4 and IPv6 owner-PID listener tables through `GetExtendedTcpTable`. Any pre-existing listener on port 5093 prevents launch. After launch, exactly one listener must belong to the retained child at **IPv4 127.0.0.1:5093**. Wildcard/IPv6, wrong owner, ambiguous or uncertain observations reject before an authenticated request.
- Existing `AcceptanceLifetime` supplies bounded startup/listener and shutdown waits with cancellation. Shutdown terminates only the private job, then waits boundedly on the retained process. Disposal closes only that job/process and is idempotent. There is no fallback `Process.GetProcessById(...).Kill()` or unrelated-listener termination.
- Native errors fail closed with sanitized operation/error-code diagnostics. Unsupported Windows facilities have no weaker fallback. The adapter does not change Windows execution policies or global settings.

The job closing test actually terminated a live synthetic child. Kernel kill-on-last-job-handle-close also protects against controller handle loss; a forcible kill of the test controller itself was not separately performed. Normal shutdown, startup timeout, early child exit, verification failure and cancellation were exercised. Deadline bounds cover the managed waits; they are not hard real-time guarantees for a stalled kernel/local-filesystem call.

## Native validation evidence

Added a no-package .NET 8 console fixture, `Ashenfall.AcceptanceFixture`, with no API/database/gameplay references. It exits unless explicitly marked synthetic, binds only loopback, accepts no arguments, and returns only test booleans. Its temporary credential is never echoed. It is built/copied into test output, not registered in normal API/game startup.

`WindowsAcceptanceTests`: **13 passed** on this Windows machine:

1. Actual retained handle, executable and native start identity agree with an independent process observation; exact listener owner/address verified; successful synthetic TCP HTTP response.
2. An injected verification failure cleans up only the owned job.
3. A no-listener child hits the bounded startup deadline and is cleaned up.
4. A child exiting before listening never reaches verification and releases owned resources.
5. An actual IPv6-loopback listener is rejected with the ownership/endpoint diagnostic and cleaned up.
6. A listener claimed by the test controller after child launch is rejected; the unrelated listener remains alive.
7. A pre-existing controller-owned listener prevents child launch and is not terminated.
8. Closing the private job disposes/terminates its live child.
9. Cancellation during verification still closes the owned child and temporary configuration.
10. Temporary secret references are cleared even when the nested child shutdown operation throws.
11. Secret names cannot be ordinary settings; PATH and password inheritance are rejected.
12. A future API profile is validated with synthetic inputs only, requiring the restricted/read-only configuration; no API is launched.
13. The native Unicode block contains only the three supplied synthetic/bootstrap entries, no parent PATH, and cannot be reused after disposal.

Every native case checks fixture/listener cleanup. Tests use a nonparallel collection; they do not stop an owner's listener to obtain a passing result. The post-launch ownership race is detected, not prevented by the point-in-time preflight. No authenticated request is issued until ownership passes.

## Private-secret lifecycle and owner interaction

Implemented `AcceptanceEnvironment` as an explicit owner-input lease. It never enumerates/copies the controller environment, reads `.env.local`, obtains Windows-user token variables, reads pgpass contents or prompts for real credentials. Ordinary settings and secret names have separate allow-lists. The launcher creates a complete explicit Unicode environment block instead of passing null or cloning parent variables. There are no global/user/persistent environment modifications.

Future owner-controlled design:

1. After separate authorization and policy review, prefer a fresh cryptographically random, run-local development token created in the approved controller's memory. Supply the same ephemeral value to the existing API development gate and the existing typed HTTP client. This preserves the current authentication mechanism and avoids reading a pre-existing token store. Alternatively an explicitly approved owner-local provider may supply a token directly; the agent must not invent permission to retrieve it.
2. Supply only the independently verified local-development account subject, password-free isolated app-role connection settings, explicit acceptance/run identity, Development flags and necessary Windows bootstrap/private pgpass location settings. Subject and token use the secret-input contract; neither is logged. No administrative API connection or database password environment variable is allowed. Existing private pgpass remains the provider's database-credential mechanism; do not create another password file.
3. Compose an outer `AcceptanceEnvironment.RunAsync` scope around the existing `AcceptanceLifetime.RunAsync` and concrete child adapter. Request-local headers/resources are disposed by the existing typed transport. The outer scope clears configuration even if startup, HTTP verification, cancellation, child stop or inner disposal fails.
4. Dispose/clear the owner's original input buffer/provider in its own finally. Do not place values in command arguments, source/reports, transcripts, plan/evidence JSON or user/global environment. A real provider/real launch remains separately authorized and subject to execution-policy review; do not use the quarantined instructions.

`AcceptanceEnvironment.Dispose` clears dictionary references. The native block is zeroed before free and the mutable character buffer is cleared on every outcome. CLR immutable strings, GC copies, the owner's original buffer, OS process-environment copies, page files and crash dumps cannot be reliably erased by this library. Child environment memory lasts until child termination. The native job bounds normal/interrupted ownership cleanup; this is not an OS sandbox or protection against a malicious executable running as the same Windows owner. The input contract and source-tested cleanup are **READY**; no real credential acquisition/use has been performed or approved here.

## Read-only API review and corrections

Confirmed the explicit mode is absent/disabled for normal gameplay. It requires Development, character enablement, exact loopback URL/run identity and only the isolated test DB/app role. It normalizes startup read-only options, disables pooling, rejects unsafe/unknown/secret-bearing connection options, and supplies no alternate target. No automatic migration/EnsureCreated path exists at runtime.

Both `CatalogDbContext` and `CharacterDbContext` receive the same connection and transaction interceptors. Before application reads, they verify server-reported database, current/session role, endpoint, PostgreSQL major version, cluster identifier, run/application name, effective default/transaction read-only state and role restrictions. Transaction verification requires repeatable read. Failures close the connection and expose only a fixed sanitized error. This code is tested with synthetic providers; actual API database connections remain unobserved in this task.

Access-path audit:

| Path | Acceptance protection |
| --- | --- |
| CatalogReader EF reads | Registered CatalogDbContext open hooks; explicit repeatable-read/read-only snapshot transaction where applicable |
| Character/stat/inventory/bootstrap/snapshot readers | Registered CharacterDbContext open/transaction hooks; existing transactional snapshot consistency preserved |
| ActiveCatalogReader raw commands | Reuse `db.Database.GetDbConnection()` and its already guarded current transaction; no independent raw connection |
| Equipment/character write endpoints | Acceptance middleware rejects non-read methods before endpoint execution; normal mode remains unchanged |
| CatalogDesignTimeFactory | No runtime registration, connection string or automatic migration; not an acceptance fallback |

No standalone runtime `new NpgsqlConnection` bypass was found in the API. External administrative publisher/test tooling is not hosted by these API contexts and is not authorized by enabling this mode. Direct arbitrary hostile code with runtime credentials is outside this trusted-code safeguard.

Found and corrected an acceptance-specific diagnostic gap: unexpected exceptions in Development could reach a developer page that reflects headers. The acceptance middleware now returns fixed 503 text (or aborts an already-started/canceled response), while retaining 405 for non-read methods. Acceptance EF options explicitly disable sensitive-data and detailed-error logging. Normal gameplay error behavior is unchanged. A database-free middleware test proves the delegate is not called for PUT and synthetic confidential exception text is absent from the GET error response.

Existing authenticated transport remains redirect-/proxy-disabled, initial-URL validated, response bounded, and request-timeout bounded. Existing actual synthetic TCP V3 success/redirect/destination-nonreceipt/timeout/error tests pass in the safe suite. The development header remains `X-Ashenfall-Dev-Token`, not Bearer authentication. No authentication requirement was weakened.

## Committed-transition implementation review

Reviewed the complete `PhysicalCommittedReceiptLiveTests` source; **did not execute it**. It retains independent explicit authorization gates, exact private plan-file SHA256 enforcement, active-source/ruleset/hash validation, full materialization/stale-plan checks, verified backup/spec/data fingerprints, pinned isolated identity and exact unique synthetic fixture IDs. The manual character cannot be selected. The original publisher remains the only publication implementation.

The test writes/flushed its exact fixture ledger before mutations. The ledger now includes the original request and canonical request hash; the original outcome is separately recorded after fixture commit acknowledgment. Replay uses a fresh context/connection and compares the original serialized outcome/hash, then rejects changed payload under the same operation ID. Cleanup retains exact local-development ownership, original item/equipment/receipt identities, operation/hash matching and one affected row for each DELETE in a single transaction. Mismatch aborts cleanup; no broad predicate or CASCADE is introduced.

The publisher result must be `Published`, not an `AlreadyApplied` result caused by the owner also running normal apply. The initial V2/fingerprint checks also prevent blind rerun after a prior transition/remaining fixture. The normal CLI and committed-transition paths remain mutually exclusive by explicit owner choice and baseline checks, not a claim of protection against arbitrary competing administrative writers.

### Defect corrected: uncertain commit followed by automatic cleanup

Previously, a single `fixtureCommitted` flag allowed finally-cleanup after a publication exception whose commit outcome might be unknown. That could remove the synthetic receipt needed to diagnose/replay the transition. Replaced it with `CommittedAcceptanceProgress` and immutable flushed phase records, persisted before commit attempts and after acknowledgments.

| Last durable phase | Required handling |
| --- | --- |
| Prepared, no fixture commit attempted | The owning transaction rolls back on failure; verify exact IDs after interruption before assuming absence |
| FixtureCommitPending | Outcome uncertain: preserve ledger, stop; independently determine whether actor/item/receipt committed |
| FixtureCommitted, publication not attempted | Only exact scoped fixture cleanup is eligible; no publication retry implied |
| PublicationCommitPending | Outcome uncertain: **no automatic cleanup or republication**; preserve the receipt/fixture and reconcile active release/hash and exact IDs |
| PublicationCommitted / ReplayVerified | New catalog is committed. On later replay/verification failure, do only the separately authorized exact fixture cleanup; retain V3 and report failure |
| CleanupCommitPending | Outcome uncertain: do not repeat DELETE; reconcile exact ledger IDs and fingerprints |
| Complete | Verify final state; never publish this plan again through the other path |

Evidence-write failure after a commit acknowledgment conservatively leaves the preceding pending phase. Phase files use exclusive creation and disk flush; they cannot silently overwrite a previous execution. An interruption before the acknowledgment record similarly requires reconciliation. Four new database-free tests prove pending-commit preservation, single publication intent, replay-failure cleanup eligibility, cleanup uncertainty and failed evidence persistence behavior. They do not certify PostgreSQL commit/replay/cleanup at runtime.

**Review readiness: READY for separate owner authorization and live acceptance.** Required current tests pass; the live committed-transition test remains disabled. Do not confuse review readiness with a successfully executed committed transition.

## Recommended publication path

For complete acceptance evidence I recommend the owner authorize the **committed-transition test path instead of normal CLI apply**, because it covers the still-unexecuted committed historical-receipt boundary with fresh connections and exact cleanup. It intentionally adds a disposable actor/receipt and therefore needs explicit fixture/publication/cleanup authorization.

Normal CLI publication has the smaller mutation scope and remains a valid alternative if the owner prefers it; it does not itself prove the missing committed receipt replay. This is a recommendation only. Neither path was selected or executed on the owner's behalf, and they must not both run against this plan.

## Future acceptance procedure — not authorized for execution here

1. Obtain explicit owner authorization for the exact unchanged plan and **one** publication path, plus real authenticated read-only HTTP verification through this reviewed adapter/input design. A successful synthetic test is not an execution-policy override.
2. Under that future scope, independently verify the actual isolated server/cluster/role/schema/session state; create and verify a new private backup, listing/full decoding and fingerprints. Check actual current owner state rather than resetting it. No migration reexecution should be needed.
3. Verify the plan-file digest again and revalidate the exact plan read-only against fresh state. Stop on drift, mismatch or changed projections; do not silently regenerate/rebase the reviewed plan.
4. Execute either the approved normal CLI publication **or** the separately gated committed path. Both use the existing transactional publisher. Before-commit failures require independent state checks; a pending/unknown commit must be reconciled before any further mutation. Do not infer rollback from a transport error.
5. Verify the new active release/hash, exactly one active release, immutable historical hashes, original character/inventory/equipment/receipt fingerprints and EF history on fresh independent connections. In the committed path, retain exact ledger evidence, replay the original receipt on the fresh connection, then commit only verified exact fixture cleanup and verify absence/preservation. Do not delete the owner's data.
6. After permitted owner-controlled input provisioning, launch only the approved API executable with no secret arguments, the explicit read-only profile and the native job/ownership adapter. Reject an existing listener; verify the retained handle/start/executable and native IPv4 endpoint before sending authentication. Use bounded waits and the existing secure typed transport.
7. Observe the **actual API** connection/transaction probe evidence and independently associate backend PID/run identity with the verified test cluster. Require restricted app role, read-only flags and snapshot repeatable read. Require a real schema-3/ruleset-2 response matching the active hash and preserved identity/revision. No mutation is necessary to obtain it.
8. Repeat independent final fingerprints and exact fixture checks; finally stop the retained owned job, dispose HTTP resources and clear temporary inputs, including after verification/shutdown failure. A failed HTTP check after a successful catalog commit **must not** trigger republication, retired-release reactivation, schema rollback or automatic database restoration.
9. Record actual results and stop before C.4 unless separately authorized. Any execution-policy rejection stops its affected operation; do not fall back to the quarantined procedure or another tool to reproduce it.

This is an operational design/checklist using reviewed library contracts, not a reformulation of the rejected token-retrieval/launch command. There is no automatic real-token provider, new login UI, unattended publication trigger or normal-startup acceptance launcher.

## Validation results

- Final focused safety/orchestration suite: **39 passed, 0 failed, 0 skipped** (13 lifecycle/environment, 22 read-only/lifetime/configuration, 4 committed-progress cases).
- Final safe backend suite: **373 passed, 0 failed, 24 skipped**, 397 total. All database opt-ins were removed in the child test process. The five C.3B mutation cases and committed-transition case stayed skipped; no database test ran. Existing auth/redirect/catalog/plan/receipt/combat/inventory regressions passed.
- Backend/tests, new fixture, Balance CLI and Godot C# builds: **0 warnings, 0 errors**. The new fixture has no package references; project restore used only a local source and existing SDK/cache, with no dependency downloads/installations or global changes.
- No live Godot session or new graphical/performance acceptance was run. Prior rendered/gameplay harness evidence remains historical. No combat formula, movement, Guardian timing, scene or HUD source was changed.
- Read-only whitespace checks and before/after exact plan digest verification passed. Native fixtures/listeners were disposed; unrelated listeners used as negative controls remained alive until the tests closed their own resources.

## Files changed

Created:

- `backend/Ashenfall.Api/Safety/WindowsAcceptanceChild.cs`, `AcceptanceEnvironment.cs`.
- `backend/Ashenfall.AcceptanceFixture/Ashenfall.AcceptanceFixture.csproj`, `Program.cs`.
- `backend/Ashenfall.CatalogPublisher/Balance/CommittedAcceptanceProgress.cs`.
- `backend/Ashenfall.Tests/WindowsAcceptanceTests.cs`, `CommittedAcceptanceProgressTests.cs`.
- This report.

Modified:

- `backend/Ashenfall.Api/Safety/ReadOnlyAcceptance.cs`, `backend/Ashenfall.Api/Program.cs` — acceptance-only exception/logging protection.
- `backend/Ashenfall.Api/Safety/AcceptanceLifetime.cs` — current contract comment.
- `backend/Ashenfall.Tests/ReadOnlyAcceptanceTests.cs`, `PhysicalCommittedReceiptLiveTests.cs`, `Ashenfall.Tests.csproj` — middleware regression, durable orchestration, fixture build/copy.
- `docs/architecture/MILESTONE_STATUS.md`.

Accepted SQL, the exact plan, quarantined procedure, historical reports and unrelated owner work were preserved. Corrections remain unstaged.

## Limitations, owner actions and compliance

Actual API-to-PostgreSQL read-only probes, actual authenticated V3 response, persistent publication and the committed-transition live test remain unexecuted. No fresh database-state claim is made in this database-free task. The native adapter requires supported Windows job-list/IP Helper APIs and fails closed elsewhere. Source identity validation is not code-signing attestation or protection from malicious same-owner filesystem/code changes. Deadline waits are bounded, not real-time OS guarantees. Abrupt controller termination was not separately injected; actual job-handle-close termination was tested.

The owner must explicitly authorize one publication path, the exact existing plan and future real API/private-input handling under permitted execution review. Favorable plan review is not publication authorization. The prior policy restriction remains unmodified; passing this new authorized synthetic implementation does not establish permission to retry the old operation.

No PostgreSQL connection/database access, protected-database access, database write, migration/rollback, schema/catalog/character/inventory/equipment/receipt change, real token/password access, real API launch, live committed test, plan modification/regeneration, dependency installation, execution-policy/global-role change, automatic restore or Git mutation occurred. Stop after HTTP safety finalization and await explicit owner authorization.
