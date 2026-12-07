# 09D.3C.3C — final V3 publication and live acceptance

Date: 2026-11-29. **Overall acceptance: GO. C.4 manual gameplay acceptance readiness: GO; C.4 has not started.**

## Decisions

| Gate | Actual result |
| --- | --- |
| Pre-publication readiness | PASS |
| Exact approved plan validation | PASS |
| Persistent V3 publication | COMMITTED |
| Historical receipt replay | PASS |
| Synthetic fixture cleanup | PASS |
| Actual authenticated HTTP acceptance | PASS |
| Original-data preservation | PASS |
| Overall C.3C acceptance | GO |
| Readiness for separately authorized C.4 manual acceptance | GO |

These are execution results, not a publication proposal. Only the authorized committed-transition path ran, once. Normal CLI apply, additional publications, migrations, schema rollback, backup restoration and live Godot gameplay were not executed. No protected/other database was accessed, no original player data was mutated, and no Git mutation was performed.

## Readiness, target and backup

Read-only preflight verified PostgreSQL 18.7, localhost/`::1:5432`, database `ashenfall_09b3_test`, cluster `7708337984335018212`, administrative role `postgres`, expected schema marker and EF history, 14 enabled catalog guards and effective role permissions. There were no unexpected sessions, drafts, physical-content rows or V3 manifests. The sole active source was `a5897962-2202-4fe1-b7bb-99a12597ab5d`, V2 hash `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`. The original character had XP 100, revision 54, four owned items and its existing axe equipped; 23 original receipts existed.

Private evidence is outside the repository in `%LOCALAPPDATA%\Ashenfall\Acceptance\09D3C3C-final-20261129-185502-834c738f`. This ACL-protected directory retains the backup, dumps, raw synthetic ledger, phase records, TRX results, probes and preservation comparisons. Do not publish its raw contents.

Fresh `before.dump`: 82,630 bytes; SHA256 `eda6465255f093fb1c9dd0ab152c595f89204fc59f20d9047909068317f0ca2a`. Archive listing and complete local decoding succeeded. No restore was attempted. Schema and all 18 table data sections were captured before mutation.

## Exact approved plan

The existing private `publication-plan.json` was neither regenerated nor modified. Its SHA256 was checked before mutation and again after completion:

`df17ba6fa7edc2e134ec95d896160060734f4c82a86b864942f7c4a49dab7b26`

Read-only CLI validation against the fresh database confirmed the source identity/hash, candidate signature, mappings, structural changes, reference profiles and manual-character projection. Approved profiles matched: unarmed 105 HP/27–27/1700 ms/940 ms; sword 105/35–40/1400/774; sword and shield the same offense with armor 20; axe 105/50–70/2000/1106. Crit remained 5%, bonus 100%, physical mitigation K 100. No enemy or progression balance was changed beyond the exact approved candidate.

## Permitted real HTTP mechanism and implementation corrections

The previously rejected procedure remains quarantined and was not retried or edited. The reviewed native Windows contracts were used: `WindowsAcceptanceChild`, `AcceptanceEnvironment`, `AcceptanceLifetime` and `ReadOnlyAcceptance`. A fresh run-local token was generated in memory; existing real development tokens/passwords were not retrieved. Database authentication reused private pgpass without displaying it.

Minimal changes completed observable real-process acceptance:

- `backend/Ashenfall.Api/Safety/AcceptanceApiBootstrap.cs`: acceptance-only empty host builder, cleared configuration sources and explicit allowlisted process settings. Normal startup retains its existing builder. Ambient JSON and user-secret configuration are excluded from acceptance startup.
- `backend/Ashenfall.Api/Safety/AcceptanceProbeEvidence.cs`: exclusive private evidence-file initialization and redacted connection/transaction observations, with absolute-path/root/link checks.
- `backend/Ashenfall.Api/Safety/ReadOnlyAcceptance.cs`: optional validated probe evidence sink.
- `backend/Ashenfall.Api/Safety/AcceptanceEnvironment.cs`: allowlisted evidence setting.
- `backend/Ashenfall.Api/Program.cs`: acceptance bootstrap/evidence initialization.
- `backend/Ashenfall.Tests/AcceptanceApiBootstrapTests.cs`, `AcceptanceProbeEvidenceTests.cs`: four database-free regression tests.
- `backend/Ashenfall.Tests/PhysicalReadOnlyHttpLiveTests.cs`: explicitly opted-in native API acceptance, independent PostgreSQL session observation and before/after full-data fingerprint checks.
- This report and `MILESTONE_STATUS.md`.

An initial bootstrap test found that the empty builder retained a chained configuration source. Explicitly clearing sources corrected the defect; the relevant 39-test run then passed. No security policy was changed or bypassed.

Before any database mutation, the real V2 HTTP readiness test passed. It started owned API PID 7944 on exact IPv4 loopback port 5093, used application role `ashenfall_app`, observed backend PID 28620 and associated 36 independent PostgreSQL observations with that run. Two actual API probes confirmed read-only connection settings and a read-only repeatable-read snapshot transaction. The authenticated response passed typed validation; the full database data fingerprint was unchanged. The owned process and temporary inputs were disposed before publication.

## Committed transition, replay and cleanup

`PhysicalCommittedReceiptLiveTests` ran exactly once: **1 passed, 0 failed** (`committed-transition.trx`). It persisted the synthetic ledger before mutation, committed its isolated fixture and published the approved candidate through the existing transactional publisher. Result: **Published**, timestamp `2026-11-29T17:56:34.270696+00:00`.

Durable phases: Prepared → FixtureCommitPending → FixtureCommitted → PublicationCommitPending → PublicationCommitted → ReplayVerified → CleanupCommitPending → **Complete**. No uncertain commit occurred and no retry or repair was required.

The historical V1 receipt was replayed using a fresh context after publication. Its complete serialized outcome and canonical request hash matched the saved original. Reusing its operation ID with a changed payload raised `EquipmentSetConflictException`. This was actual committed-transition replay, not a mocked receipt response.

Synthetic ledger identities were account `32efe319-8e63-4ba7-875d-a3933d9f93cb`, character `68f5c9e6-5875-405e-9243-7321bfc25bff`, owned item `b4cddb52-f540-4dac-a21b-8ff735ce4972`, operation `5df5217c-f135-4c30-8aad-8497dc0dac63`. Cleanup verified relationships and affected counts, deleting exactly one synthetic equipment row, receipt, owned item, character and account. Fresh final read-only queries independently found none of those identities. No original character was selected for mutation.

## Active catalog and actual HTTP result

| Field | Verified result |
| --- | --- |
| Release | `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c` |
| Version | `reviewed-initial-physical-v3` |
| Integrity | `ASHENFALL-CATALOG-CONTENT-V3` |
| V3 canonical hash | `48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a` |
| Core V1 hash | `372eec26f3fcc8507a7c95162946129a6920a3eca0d789133e14f439782cc14a` |
| Snapshot / combat ruleset | 3 / 2 |

Exactly one release is published; the source is retired and remains identifiable. Historical hashes remain intact. CLI status/history verification independently reloaded and validated canonical content.

The post-publication live HTTP test passed: **1 passed, 0 failed** (`actual-http-v3.trx`). A separate native API process PID 7440 owned `http://127.0.0.1:5093`; its application-role backend PID 13548 matched 38 independent PostgreSQL session observations. Actual API probes confirmed `transaction_read_only=on`, `default_transaction_read_only=on` and `repeatable read` inside the snapshot transaction (connection baseline isolation was read committed). Pooling was disabled; no administrative API connection or fallback database was used.

Authenticated `GET /api/v1/dev/character/gameplay-snapshot` returned HTTP 200. The validated typed representation is retained privately in `http-v3/snapshot.json`; it is not a raw header/token log. It confirmed:

- Character `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`, historical class `90000000-0000-0000-0000-000000000002`, revision **54**, level **2**.
- Exact active release/version/V3 hash above, schema **3**, ruleset **2**.
- Maximum HP **105**; actual offensive damage **50–70**; compatibility fixedDamage **27**.
- Critical chance **5%**, critical damage bonus **100%**, armor **0**, mitigation K **100**.
- Cycle **2000 ms**, impact **1106 ms**, recovery **894 ms**.

XP **100** and unchanged axe equipment were independently verified from persistence/CLI evidence; XP is not a snapshot response field. Redirects and proxies were disabled in the typed HTTP transport. Native listener ownership, bounded waits, retained private job and cleanup were checked. Both API processes stopped; temporary environment/input objects and HTTP resources were disposed. Final inspection found no port-5093 listener or acceptance process.

## Independent preservation

Fresh post-cleanup/post-HTTP connections verified the same database/cluster, one published target, no drafts, 14 enabled guards and zero other sessions. Original player fingerprint remained:

`39ccdcd72ae6d192ff62a4cbf67bda9729113f2018cc2df8af21472aea25e5be`

All 18 table COPY sections were compared. Accounts 1, characters 1, owned items 4, equipment 1 and receipts 23 remained byte-identical, as did EF history (2) and the physical schema marker (1). Original catalog rows/hashes were preserved, with only the authorized source status transition. Expected additions were one release, one manifest, one class, one enemy, four item definitions, two level rules, five modifiers, four class mappings, sixteen item mappings, one physical rules row and two weapon timing rows. Schema exports, including grants and guard definitions, matched after removing only pg_dump's randomized restrict/unrestrict markers. Private `final-table-preservation.json` records each table comparison.

## Regression evidence and limitations

| Execution | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Pre-publication real HTTP readiness | 1 | 0 | 0 |
| Single committed-transition acceptance | 1 | 0 | 0 |
| Post-publication real V3 HTTP | 1 | 0 | 0 |
| Final safe suite, mutation opt-ins disabled | 377 | 0 | 25 |

Final safe suite total: 402 (`safe-regression.trx`). Skips are explicit live/opt-in tests; they are not counted as passing. The committed test and previous rollback publication suite were not rerun. Final sequential builds of backend tests/API, Balance CLI and Godot C# all completed with **zero warnings/errors**, using existing dependencies. A preceding overlapping build hit Windows testhost assembly-copy retry warnings; after tests finished, clean sequential builds resolved that scheduling issue. `git diff --check` returned success; Git printed existing CRLF-normalization notices, not whitespace errors.

No live Godot session was started. Visual balance, human movement/combat acceptance and C.4 remain for separately authorized owner review. Managed strings cannot guarantee cryptographic erasure of every transient copy; inputs were ephemeral, references disposed, native environment buffers disposed, and API processes terminated. Private backups/evidence must remain protected and retained for investigation. This localhost acceptance does not certify production deployment, remote transport or multiplayer security.

## Recovery and next gate

The V3 commit is confirmed and remains active. Do not rerun publication, cleanup or migration scripts. Do not restore the backup, reactivate a retired release or roll back schema with dependent V3 content. Any future balance reversal requires a separately reviewed and authorized forward publication; backup restoration requires separate explicit scope and recovery review. Preserve private ledgers/phase evidence if investigating an incident.

No unresolved mandatory acceptance gate or required owner intervention remains for C.3C. Await owner review before beginning C.4. Mechanics are implemented; balance values are configured. Restrict attack frequency, never player mobility.
