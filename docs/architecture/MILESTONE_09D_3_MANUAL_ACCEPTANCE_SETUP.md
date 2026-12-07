# 09D.3 — persisted manual inventory acceptance setup

Prepared on 2026-11-27 under explicit owner authorization. **Ready for the owner's
manual inventory/equipment testing.** Items remain persisted and unequipped.
No new catalog definitions/releases, database, schema, role, permission or gameplay
changes were made. No Git operations occurred and 09D.4 was not started.

## Verified environment and initial state

- Only database `ashenfall_09b3_test` at localhost:5432 was contacted.
- PostgreSQL **18.7**, server address **::1**, system identifier
  **7708337984335018212**. Administrative reads used `postgres`; grants used
  the existing restricted `ashenfall_app` identity and private pgpass authentication.
- Active release `a5897962-2202-4fe1-b7bb-99a12597ab5d`, version
  `critical-validation-restored-20261125`.
- Canonical V2 hash:
  `af01cb185a781e87a1619ca10d44f3550d841bdf904cb1c9de63c91f9fdd979e`.
- Manual character: `d9a62a3c-4996-4276-8ab8-2c4d6f2ec988`.
- Historical class: `90000000-0000-0000-0000-000000000002`.
- Initially revision **1**, XP **100**, level **2**, allocations **0/0/0**,
  maximum HP **105**, fixed/range damage **27 / 27–27**, critical chance **5%**,
  critical damage bonus **100%**, armor **0**.
- Initial inventory **0** rows; equipment **0** rows. No other database sessions
  were present at initial inspection. Subsequent write checks rejected unexpected writers.

Before/after evidence includes all 14 domain/history table fingerprints, actual
schema definitions and database-local ACLs. Initial character and inventory state
were captured privately before mutation. No credential configuration file was
opened or exposed. `ashenfall_dev` was never accessed.

## Verified private backup

Archive:

`C:\Users\lalsi\AppData\Local\Ashenfall\PrivateBackups\09d3-manual-inventory-02418e6af5e84fc0bed629c7d4085f34\ashenfall_09b3_test_20261127_174205.dump`

- PostgreSQL native custom-format backup, **69,203 bytes**.
- SHA-256:
  `3b952a6a9faee56ac2312b047862a5519e5502d02489851d3a11ea08e5714a22`.
- Created after identity/baseline verification and before any grant.
- Directory ACL inheritance disabled; current owner and SYSTEM only.
- `pg_dump` exit 0; `pg_restore --list` exit 0; full archive decoding with
  `pg_restore --file NUL` exit 0. No restoration or restore rehearsal occurred.
- Final checksum unchanged. Archive and diagnostic evidence remain outside Git.

The same private directory holds initial/final state, fingerprints, schema
captures, actual authenticated inventory JSON, the durable `grant-ledger.json`
and the scoped preparation tool source/build. They contain no saved token or
password. Account data in the native backup/state remains private.

## Actual granted items

The active catalog has exactly four relevant definitions, all **common** rarity.
Only those definitions were used; nothing was fabricated to fill missing slots.

| Item | Category / slot | Hands | Quantity | Owned item ID |
| --- | --- | ---: | ---: | --- |
| Guardian Sword (`guardian_sword`) | Weapon / main hand | 1 | 1 | `7e68a246-066b-426d-bac3-9e49ce67c647` |
| Training Battle Axe (`training_battle_axe`) | Weapon / main hand | 2 | 1 | `8c6e5e4b-b7e6-418e-acf9-04023cc4cc4f` |
| Test shield (`test_shield`) | Armor / off hand | — | 1 | `7ecb4861-4f97-4d3c-9370-6e6443de629a` |
| Test stack (`test_stack`) | Consumable / not equippable | — | 3 of max 5 | `423fc9ca-af0a-4a60-ad92-326fd165df8a` |

Definition IDs, also recorded in the exact grant ledger:

| Code | Published definition ID |
| --- | --- |
| guardian_sword | `4ed135c8-e4a3-c0c3-8350-dddd4e35e456` |
| training_battle_axe | `7d603e3c-803d-29dc-3d1a-88d785b75c55` |
| test_shield | `4c62b914-d2a4-3b6e-7c2d-1f172f3bcae0` |
| test_stack | `b1128c9e-4a85-d793-390f-82d2c88d00d8` |

**Unavailable:** helmet, chest armor, gloves, leg armor, boots and non-common
rarities. These slots/rarity variants cannot be tested with real existing catalog
items under this authorization. No new definition or publication was attempted.

## Grant mechanism and duplicate prevention

Four successful `CharacterService.GrantItemAsync` calls created the rows. No
direct SQL INSERT or new public grant endpoint was used. Existing catalog locks,
character row locks, published-definition checks, quantity limits, triggers and
revision handling remained active.

The private preparation caller checks the exact database/cluster/runtime role,
canonical catalog and character before proceeding. A scoped SaveChanges
interceptor additionally permits only one new owned row for this character and
the character's normal revision/timestamp update. It writes a durable owned-ID
intent before save, then records successful commit. It rejects unexpected entity
changes and checks for an already owned equivalent effective definition under
the service's existing character lock.

The initial read plan skips already owned active or explicitly mapped equivalent
definitions. The same grant command was repeated after completion: all four
were reported **already owned / skipped**, with no extra row or revision change
(**5 -> 5**). The launcher below never grants items, so restarting it is safe.

## Result and actual HTTP verification

Final state:

- **4 owned rows / 6 total units**, all owned-item revisions **1**.
- **0 equipped rows**; every new row is unequipped.
- Character revision **1 -> 5**, exactly one increment per grant. UpdatedAt
  changed normally. No attempt was made to reset a revision or timestamp.
- XP **100**, level **2**, allocations **0/0/0**, original identity/class/name/
  account/creation/deletion state unchanged.
- Effective maximum HP **105**, fixed damage **27**, min/max **27/27**, critical
  chance **5%**, critical bonus **100%** and existing statistics unchanged.
- Current in-game HP is not a database field; the owner's running game was not
  controlled or altered by this preparation.

The former 09D.2B revision-1/empty-inventory baseline is intentionally superseded
for this character by this authorized preparation. Do not blindly enable old
live tests that require that earlier baseline, or restore it automatically.

A fresh API was built and started on **http://127.0.0.1:5107** solely for task
verification. Its loopback listener ownership was checked before authentication.
The actual Godot `PersistedCharacterClient.LoadInventoryAsync` consumed a real
authenticated **HTTP 200** inventory-view response and validated the exact
character, revision 5, release/hash, four owned/effective definition IDs, quantities,
owned revisions, empty equipment and effective statistics against service reads.
The helper's tagged `ashenfall_app` API session was found on the independently
verified PostgreSQL cluster. No equipment mutation HTTP requests were sent.

The reusable launcher was also executed successfully from outside the repository
with `-NoEditor`, proving path-independent build/configuration/HTTP verification.
Both task-owned verification API processes were stopped; unrelated processes
were not reused or terminated. Port 5107 was free after validation. No editor
was opened automatically during this preparation.

Independent final captures confirm:

- Only `player_characters` and `owned_items` fingerprints changed, as authorized.
- The other **12** table fingerprints, including equipment/accounts/catalog/
  history, match the initial capture.
- Schema/ACL fingerprint remains
  `7e1db2987282bb57a9e56c59134b9e7e4a637ea62321650e8a0ed45caa502849`.
- Active/historical catalog data, guards, permissions and backup checksum remain
  unchanged. No existing owned rows were modified.

Logical fingerprints describe visible persisted contents; they do not claim an
absence of authorized transient writes, WAL, logs or database statistics activity.

## Start the correct API and Godot editor

The old 09D.3 read-only API example intentionally cannot support equipment writes.
Do not reuse an old editor/process expecting its environment to change.

In a new PowerShell session run:

```powershell
$preview = & 'C:\Propio\Proyectos\Ashenfall\backend\Start-AshenfallInventoryPreview.ps1'
$preview
```

This performs guarded read-only preflight, incrementally builds the API into
isolated temporary output, starts a fresh API on **http://127.0.0.1:5097**, verifies
its owning PID, authenticated inventory identity and actual runtime database
session, then opens a **new Godot .NET editor** with the matching configuration.
If 5097 is occupied, it stops rather than contacting that listener. Choose an
explicit free alternative, e.g. `-Port 5107`.

The API has the existing restricted application's normal write permissions and
an explicit session default `default_transaction_read_only=off`; this is needed
for the owner's equipment gestures. No role/database/global setting is changed.
The launcher itself sends only GET and performs no grants, automatic equipment
changes, migrations or publication. It never reads `.env.local` or prints tokens.

Configuration inherited by the new processes:

| Key | Value/source |
| --- | --- |
| ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT | Development |
| ASPNETCORE_URLS | Explicit loopback URL for selected port |
| ASHENFALL_DB_CONNECTION | Explicit existing test database and ashenfall_app; existing private pgpass |
| ASHENFALL_CHARACTERS_ENABLED | 1 |
| ASHENFALL_DEV_IDENTITY_SUBJECT | Existing manual character's configured local-development subject |
| ASHENFALL_DEV_IDENTITY_TOKEN | Existing private Windows user ASHENFALL_CHARACTER_DEV_TOKEN, read into memory |
| ASHENFALL_CHARACTER_DEV_TOKEN | Same private token, inherited by new editor |
| ASHENFALL_CHARACTER_API_URL | Same verified loopback API URL |
| ASHENFALL_CHARACTER_ID | d9a62a3c-4996-4276-8ab8-2c4d6f2ec988 |

No token is put in arguments, files, scenes or the returned startup object. Parent
process environment values are restored after child startup; the launched API
and editor retain their inherited private configuration. The unrelated catalog
API URL is cleared for these children. Do not record a transcript containing
private environment values or dump the environment.

### F6 checklist

1. Open **`res://scenes/world/CharacterPersistencePreview.tscn`** in the new editor
   and press **F6**. If already inside an encounter, stop and rerun F6: equipment
   changes are intentionally allowed only at the pre-encounter camp.
2. The pack should show four item entries, consumable quantity **3**, empty
   equipment slots and revision **5**, before any manual mutation. Existing cells
   remain a presentation layout, not a 40-item capacity.
3. Press **I** to open/close. Hover each item for its actual name, category,
   available slot, hands and modifiers. The consumable cannot be equipped.
4. At camp, right-click the sword or drag it to main hand. Check the authoritative
   reload, revision increment and statistics. Test unequip by right-click and by
   dragging the equipped item back to the pack.
5. Test sword + shield, then free both hands before equipping the two-handed axe.
   The off-hand reservation/rejection should be clear. Do not expect nonexistent
   helmet/chest/glove/leg/boot items or additional rarities.
6. Enter the encounter only after preparing equipment. The fresh snapshot starts
   that encounter; further pack views are read-only and pause the local encounter.
   Refreshing displayed data does not heal or replace the active combat profile.
7. Leave these granted items persisted while testing. No cleanup is automatic.

For API-only restart with an already correctly configured editor, use
`-NoEditor -Port <same port>`. To stop only the API started by the helper:

```powershell
$ownedApi = Get-Process -Id $preview.ApiPid -ErrorAction SilentlyContinue
if ($ownedApi -and $ownedApi.StartTime.ToUniversalTime() -eq $preview.ApiStartTimeUtc) {
    Stop-Process -Id $ownedApi.Id
}
```

Do not stop an unrelated process to free a port. A new editor is required when
URL/token/character environment configuration changes.

## Targeted rollback procedure — not executed

Keep the items until the owner confirms testing is complete and requests removal.
Do not restore the whole backup merely to remove these four rows.

1. Reverify the exact test database, cluster, catalog, target character and the
   ledger's four owned IDs/definition IDs. Inspect current ownership, quantity,
   item revision and equipment from fresh connections.
2. Stop on any mismatch, changed quantity/item revision, foreign ownership or
   equipped grant. Do not automatically unequip or remove an item the owner is
   actively using; request a separate decision for that case.
3. Using a guarded `CharacterDbContext` and existing `CharacterService`, call
   **`DeleteItemAsync(characterId, ownedItemId, expectedItemRevision, ct)`** for
   only these four rows. Before each call require the exact definition ID from
   the table above, quantity 1/1/1/3, owned revision 1 and no equipment reference.
   Create a fresh context per operation; do not bypass service validation with SQL.
4. Verify those four IDs are absent, unrelated inventory/equipment and catalog
   data are unchanged, and effective statistics/XP/level are preserved.

Authorized candidate calls for a future approved removal task, after all checks:

```csharp
var characterId = Guid.Parse("d9a62a3c-4996-4276-8ab8-2c4d6f2ec988");
await service.DeleteItemAsync(characterId, Guid.Parse("7e68a246-066b-426d-bac3-9e49ce67c647"), 1, ct);
await service.DeleteItemAsync(characterId, Guid.Parse("8c6e5e4b-b7e6-418e-acf9-04023cc4cc4f"), 1, ct);
await service.DeleteItemAsync(characterId, Guid.Parse("7ecb4861-4f97-4d3c-9370-6e6443de629a"), 1, ct);
await service.DeleteItemAsync(characterId, Guid.Parse("423fc9ca-af0a-4a60-ad92-326fd165df8a"), 1, ct);
```

These are a procedure, **not an executed or currently scheduled cleanup**.
Successful deletion increments the character revision again. Without other
operations, four removals would advance **5 -> 9**, not restore revision 1.
Never reset the revision/UpdatedAt with SQL; monotonic concurrency history remains.
If any call fails, stop and report exact affected IDs rather than widening removal.

## Files and validation scope

Created `backend/Start-AshenfallInventoryPreview.ps1` and this setup report; added
a pointer to the original 09D.3 report. No game/backend service code was changed.
The private preparation tool reused existing service/hash/client implementations
and compiled with zero warnings/errors. The launcher passed PowerShell parsing,
actual outside-workspace invocation, fresh isolated API builds (zero warnings/
errors), owning-listener checks, authenticated GET and runtime-session correlation.

The earlier 09D.3 171-test regression is historical evidence; a full regression
suite was not rerun for this data-only preparation/launcher addition. No mutation
endpoint was exercised, so manual human equipment acceptance is still pending.
**GO: the manual character is prepared; the four grants remain available.**
