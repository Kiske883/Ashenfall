# 09D.4.2A — live preflight and private backup

**2026-12-07 continuation:** the owner's consolidated authorization superseded
the intermediate gates. Authentication was resolved with the existing localhost
mechanism; baseline, migration/rollback/install and subsequent live acceptance
executed successfully. See [actual consolidated results](MILESTONE_09D_4_LIVE_ACCEPTANCE_REPORT.md).
The NO-GO below is the historical Gate 2 stopping decision, not current status.

Gate 1: 2026-12-06. Gate 2 continuation: 2026-12-07. **Private backup completed
and verified. The documented read-only fingerprint test failed authentication;
no baseline candidate was obtained or approved. NO-GO for Gate 3.**
Milestone 09D.4 remains open. This report does not authorize or record a
migration, rollback, policy publication, fixture provisioning or writable API.

## Minor source corrections

- Both advanced forward/reverse SQL artifacts now require `session_user` and
  `current_user` to be `postgres`, before acquiring their mutation locks.
- Reverse SQL requires exactly the complete three-row migration marker set,
  including each `ProductVersion = '8.0.11'`, under its existing table locks:
  `20261115111756_InitialRpgCatalog`,
  `20261128000100_EquipmentOperationReceipts`, and
  `20261206000100_AdvancedEquipmentAndLoot`. A substitute marker/version cannot
  satisfy the check merely by preserving the row count.
- `AdvancedPolicyProvisioner.PublishInTransactionAsync` performs the existing
  runtime SELECT/no-DML privilege validation before the existing-policy branch,
  so exact duplicate/no-op publication also requires that boundary. Existing
  transaction ownership, catalog validation and publication locking remain.
- Four focused source regression cases cover these ordering/marker checks.
  These are source regression assertions, not claims that either SQL artifact
  or a policy publication was executed against PostgreSQL.

## Executed offline validation

All `ASHENFALL_*` environment variables were removed in the regression child
process; database opt-ins were disabled.

| Check | Actual result |
| --- | --- |
| Backend `dotnet test`, no restore | 442 passed, 0 failed, 36 skipped; 478 total |
| Balance CLI `dotnet build --no-restore -v minimal` | Passed; 0 warnings, 0 errors; includes API, publisher and domain dependencies |
| Godot C# project `dotnet build Ashenfall.csproj --no-restore -v minimal` | Passed; 0 warnings, 0 errors |

Task-scoped `git diff --check` passed, with only a CRLF-to-LF normalization
warning for the test project file. New-file whitespace/newline and Markdown
fence checks passed. These checks did not modify the index.

The December 6 suite's 36 skips include the database-dependent opt-in methods,
including all 11 advanced live methods. The December 7 targeted read-only test
attempts are reported separately below; that full offline suite was not rerun.
No migration test, installed-phase test, API process,
Godot scene or visual gameplay acceptance was run. No gameplay source changed.

## Gate 1 — actual live observations

Connections used existing pgpass authentication without reading credentials or
`.env.local`. `localhost` resolved only to loopback addresses; PostgreSQL reported
`::1:5432`. Read-only psql inspections used `-X -w -v ON_ERROR_STOP=1`, database
`ashenfall_09b3_test`, role `postgres`, and process-local
`default_transaction_read_only=on` with a statement timeout. Inspection queries
ran in read-only REPEATABLE READ transactions with identity/quiescence guards.
No migration or validation SQL file was executed.

| Identity/prerequisite | Verified result |
| --- | --- |
| Database | `ashenfall_09b3_test` |
| Server | PostgreSQL 18.7, loopback `::1`, port 5432 |
| Cluster identifier | `7708337984335018212` |
| Effective/session role | `postgres` / `postgres` |
| Transaction read-only setting | `on` |
| Other database sessions at guarded inspections | 0 |
| Original EF markers | Exactly InitialRpgCatalog and EquipmentOperationReceipts IDs above, each version `8.0.11` |
| Physical review marker | Exactly one `09D.3C.2.physical.v1` row |
| Advanced migration/tables | Absent |
| Public base tables / indexes | 18 / 31 |

Quiescence is an observation at each inspection, not an assurance about future
clients. No session was terminated. No protected database was connected to.

### Catalog identity and canonical verification

Exactly one release was published:

- Release: `8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c`.
- Version: `reviewed-initial-physical-v3`.
- Integrity format: `ASHENFALL-CATALOG-CONTENT-V3`.
- Canonical V3: `48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a`.
- V1: `372eec26f3fcc8507a7c95162946129a6920a3eca0d789133e14f439782cc14a`.
- Catalog schema 1, snapshot schema 3, combat ruleset 2.

The existing Balance CLI `status` operation was inspected before execution. Its
literal connection targets only the authorized test database; its status path
uses read-only REPEATABLE READ and canonical catalog verification. Running the
built CLI's `status` returned exit 0 and the identity/hashes above. PostgreSQL
JSON preservation digests below were **not** used as canonical gameplay hashes.

### Schema, guards and privileges

Compared the 18 table identities and 123 column names/types/nullability with
the reviewed initial catalog, test persistence, combat-stat, transition,
receipt and physical-combat SQL sources. Inspected 204 constraint definitions
(including PostgreSQL 18 NOT NULL constraints), all validated, and 31 index
definitions. The single-published-release partial unique index, ownership FKs,
equipment composite FK/slots, stack/quantity checks, combat bounds and V3
manifest-format extension agree with the reviewed definitions. No unexpected
public table, view or sequence was found.

Two automated type comparisons initially reported PostgreSQL aliases:
`char(64)` / `character(64)` and `varchar(64)` / `character varying(64)`.
These are equivalent type spellings, not schema differences. A local trigger
name parser initially excluded the digit in `catalog_v2_manifest_guard`; fixing
that inspection parser produced the complete expected 14-entry set. No database
change or relaxation of an expected guard was involved.

All 14 original trigger relation/function/event identities were checked, enabled
normally, with the expected row/BEFORE/event flags, no predicates/arguments or
constraint-trigger substitution. The underlying ten distinct PL/pgSQL functions
are postgres-owned security invokers. Their live bodies match the reviewed
`CREATE FUNCTION` source bodies after only line-ending normalization and outer
whitespace trimming. Fresh fingerprints supplement this source comparison;
they do not independently establish equivalence to a historical database dump.

All 18 public tables are postgres-owned. The app has no PUBLIC-inherited table
grants, catalog DML, schema/database CREATE, TEMP, table ownership, or table
TRUNCATE/REFERENCES/TRIGGER/MAINTAIN privileges. Its effective CRUD grants match
the reviewed per-table permissions, including SELECT/INSERT receipts and
SELECT/INSERT/UPDATE/DELETE inventory/equipment. CONNECT and schema USAGE are
present. App/publisher roles are login roles without superuser, CREATEDB,
CREATEROLE, replication or BYPASSRLS, and have no role memberships. Privileges
were inspected through catalogs/functions; no write/DDL permission probes ran.

### Newly captured preservation observations

The actual active manual character remains
`d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`, historical class
`90000000-0000-0000-0000-000000000002`, with **100 XP, revision 65, four owned
items and two equipment rows**. No character name, subject, raw inventory row or
receipt payload was printed. Historical revision-1 expectations were not used
to overwrite or reject this observed current state.

Captured hashes/counts for all 18 original tables, including all releases,
definitions, mappings, modifiers, player data and equipment receipts. A second
independent fresh read-only connection reproduced every table count and digest.
The database contains one account/character, four owned items, two equipment
rows, 34 equipment receipts, and five total catalog releases.

Interim preservation digests (new observations, not owner-approved baselines):

| Scope | SHA-256 |
| --- | --- |
| All original table summaries | `1abffc6d3dfa7f627f5a6c7cf1684986755a9913560818ac55f41d67f7572a38` |
| Catalog table summaries | `324b3ee813b0e5d974c922f328dd2aa781ba69540d9473f0ad65c730d01a554c` |
| Player persistence table summaries | `5316b19a98254066664cab47cda0d2b8a65d5809c5f0c905543f20dabafe2835` |
| Owner character row | `ec78f59f9677769f1aa850de6f7ed03a458f62a23f3419470c75add13a553da2` |
| Owner inventory | `a7fda566ecaf9f5b0b7bd1d26bda1b882342aa18a5d4df38240250b773af790d` |
| Owner equipment | `ea7a4ce7e34195053b253365f9f809d058cec25134c808f20be2431452898842` |
| Column metadata | `926dec2b3722d9cbe6d5f803d3b1c2cdb74abbe8e40085827d7dbd4a970d3560` |
| Constraint metadata | `882ac30af95edbbf1604cc080b45a010c7f137e39eeb54bd0ecf9fb096774a2b` |
| Index metadata | `04a3e3c25839bfc8b4cd2344888ce14e52bcd59adbef188209365cf819034e2e` |

Per-table row digests use SHA-256 of UTF-8 PostgreSQL `to_jsonb(row)::text`,
ordered by that text and joined by newline (empty input hashes the empty
string). Group digests hash compact sorted-key JSON arrays of the ordered
`name`, `rows`, `sha256` summaries. Metadata digests hash compact sorted-key
JSON arrays of their ordered catalog-query results. These interim digests are
not interchangeable with `AdvancedEquipmentLiveTests.Fingerprint`.

Independent historical row/DDL fingerprint files were unavailable. The above
is newly captured evidence plus reviewed-source comparison, not a claim that
all historical state is unchanged since a previous milestone. The December 7
continuation archived new preservation observations privately, as described below.

## Gate 2 — actual execution, 2026-12-07

The owner explicitly approved this exact destination:

`C:\Users\lalsi\AshenfallPrivate\09D4_2A\ashenfall_09b3_test_pre_09d4_20261206.dump`

The approved filename retains December 6; the archive was actually created on
December 7. Both new directories were created with protected inheritance and a
single owner-only FullControl ACE. Verified the current Windows identity owns
them, every existing path component is free of reparse points, the destination
is outside the repository and the archive did not exist. Rechecked owner-only
access on all nine resulting private files; no other identity has an allow ACE.
These are ordinary Windows ACL protections, not protection from an administrator
who deliberately takes ownership.

### Repeated live preflight and preservation

Immediately before backup, a fresh guarded read-only REPEATABLE READ connection
confirmed the exact database, PostgreSQL 18.7, `::1:5432`, expected cluster,
`postgres` current/session roles, read-only setting and zero other sessions.
All 18 table summaries and the column/constraint/index digests matched Gate 1.
The approved release/hash, 14 enabled guards and actual character revision 65
were unchanged. Captured full schema/guard/function/ACL/role metadata privately.

A second pre-dump capture matched the first in every captured field. A fresh
post-dump connection also matched that complete capture, including table data
digests, character state, catalog, migration markers, columns/defaults,
constraints/indexes, trigger/function definitions, table ownership/ACLs, role
attributes/memberships and environment privilege observations. No unexpected
client was terminated. Quiescence remains a point-in-time check, not continuous
exclusion of a later client.

### Backup and verification

Used PostgreSQL 18 `pg_dump -w -h localhost -p 5432 -U postgres
-d ashenfall_09b3_test --format=custom`, with the existing pgpass mechanism and
read-only process options. Its binary stdout was written into an exclusively
created archive (`xb`/create-new), rather than using a truncating `-f` open.
This prevents overwriting an existing file even if one appears after the initial
existence check. No credentials were retrieved, printed or added to arguments.

| Check | Actual result |
| --- | --- |
| Dump completion | Exit 0; no stderr warnings |
| Creation window | 2026-12-07 05:38:53 UTC (06:38:53 Europe/Madrid) |
| Archive size | 84,539 bytes |
| Custom archive magic | `PGDMP` |
| Archive SHA-256 | `58793e16186e02104ff1526aa8a8306b048dafdf0e1fa3634b7a03c01f8d424e` |
| `pg_restore --list` | Exit 0; all 18 expected TABLE DATA entries present |
| Private TOC listing SHA-256 | `31bbebfd2e6ace351fcb24c12b82a4f62c680d84e8a1eb7bae08e89ee76286f9` |
| Fresh post-dump preservation comparison | All captured fields matched |
| Later local archive size/hash recheck | Matched |

The archive and listing were not uploaded or printed. Archive listing verifies
TOC readability, not a successful restoration or complete replay of every data
block. No restore was attempted. This is a database backup, not a backup of
cluster-global roles, server configuration or external runtime files.

### Private evidence and fingerprint test — authentication failure

Created `read-only-evidence-candidate-20261207.json` in the same private
directory. It references the verified archive/digest, uses the documented schema
1, exact database/cluster, empty policy/fixture UUIDs and empty fixture strings.
Its `baselineHash` and `policyHash` remain 64-zero placeholders. It is an
**unapproved pre-schema evidence candidate**, not authorization for a migration
or installed-phase test.

Executed only this fully qualified test filter against the existing built test
assembly, with `--no-build --no-restore`:

`Ashenfall.Tests.AdvancedEquipmentLiveTests.ReadOnlyBaselineCandidateForOwnerReview`

The child environment cleared all unrelated `ASHENFALL_*` values and set only
the documented live flag, `rollback-only` authorization label, phase `read-only`
and private evidence path. Neither `migration` nor `installed` was enabled.
The existing method validates the archive/evidence before opening its database
connection and uses a read-only REPEATABLE READ transaction for fingerprinting.

The test reported FAIL. PowerShell 5.1's `ErrorActionPreference=Stop` interrupted
native stderr capture before the exception details were retained. One diagnostic
repeat of the identical read-only test, with stdout/stderr captured directly in
a private log, established the actual failure:

> Npgsql.NpgsqlException: No password has been provided but the backend requires
> one (in SASL/SCRAM-SHA-256).

Failure point: `AdvancedEquipmentLiveTests.Open`, line 55, during
`NpgsqlConnection.OpenAsync`, before the fingerprint transaction/queries.
The completed diagnostic run reports **0 passed, 1 failed, 0 skipped**, exit 1.
The first attempt also reported the same test as FAIL but did not retain a
complete test summary. There was no successful fingerprint run.

The test pins `127.0.0.1`; successful libpq backup/preflight used `localhost`
(reported server `::1`). Npgsql did not resolve an available password for its
connection. A host-specific credential-entry mismatch is possible but was not
verified: no credential file or value was inspected. No password was copied,
authentication bypassed, test target changed, or permission/security setting
relaxed. **Live work stopped once this concrete authentication failure was
established.** No additional database query followed that diagnostic failure.

No `AdvancedEquipmentLiveTests` fingerprint candidate was produced. The interim
Gate 1 preservation digests are retained as such and were not substituted for
the test's differently defined fingerprint. Rechecked locally that the evidence
still has its zero baseline placeholder; no baseline was automatically approved.

Private artifacts, all outside version control:

- The approved `.dump` archive.
- `gate2-before-20261207.json` and `gate2-after-backup-20261207.json`:
  preservation hashes and schema/guard/ACL/role observations, without raw owner
  inventory/receipt payloads.
- `backup-verification-20261207.json` and `archive-list-20261207.txt`.
- `read-only-evidence-candidate-20261207.json`.
- `read-only-fingerprint-test-20261207.log` (initial incomplete capture) and
  `read-only-fingerprint-diagnostic-20261207.log` (complete failing run).
- `baseline-review-status-20261207.json`: explicit unapproved/failed-candidate
  status and test result.

## Remaining prerequisites and recommendation

**NO-GO for Gate 3.** Backup creation/verification succeeded and preservation
comparisons passed. Gate 2's documented fingerprint candidate remains incomplete
because its existing Npgsql connection cannot authenticate. Gate 3 requires:

1. Owner review of the authentication failure and an approved existing private
   authentication mechanism for the test's pinned loopback connection. Do not
   send credential values in chat. No auth/configuration correction was made
   during this task.
2. Authorization to resume the read-only fingerprint step after that prerequisite
   is resolved, with fresh identity/quiescence/preservation checks and existing
   backup size/hash verification. Never overwrite this archive.
3. A successful actual read-only fingerprint candidate and independent owner
   approval of its baseline evidence; zero placeholders must not be interpreted
   as approved evidence.
4. Explicit owner authorization for the migration rollback test. Persistent
   installation, policies, fixtures and writable HTTP remain separate gates.

No database write, migration/rollback artifact execution, catalog/policy
publication, character change, API launch, credential retrieval, backup restore
or Git mutation was performed. No schema or runtime privilege was changed.

## Changed-file inventory

December 7 continuation: **only this repository report was modified**. The
private artifacts listed above are outside the repository. No application,
test or migration source was changed in this continuation; the December 6
source corrections and all unrelated work were preserved.

Cumulative December 6 source/report inventory:

- `backend/MigrationReview/AdvancedEquipment09D4.Test.sql`.
- `backend/MigrationReview/AdvancedEquipment09D4.Test.Rollback.sql`.
- `backend/Ashenfall.Api/Advanced/AdvancedPolicyProvisioner.cs`.
- `backend/Ashenfall.Tests/AdvancedPreflightSourceTests.cs` (new).
- `backend/Ashenfall.Tests/Ashenfall.Tests.csproj` (test-only source copy).
- This report (new).

Preserve all other pre-existing work. Reverting this task means selectively
removing these source/test/documentation edits; no database rollback is needed
or authorized. Gate 3 was not executed, and 09D.4 is not closed.
