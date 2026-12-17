# Wave 39 / 027 - MySqlM2DataDB persistence parity

Compared `M2Engine/MySqlM2DataDB.pas`, `Common/Grobal2.pas`,
`Common/MySqlCreateTableSql.pas`, and
`Component/MySqlWrap/MySqlDataBase.pas` with
`staged/M2Engine/MySqlM2DataDB.cs`. Only that staged production file was
changed. The validator compiles the real staged file against a local fake
ADO.NET provider and copies the four Pascal sources into its output for source
anchors. It does not connect to MySQL or use any external package.

## Production fixes

- **Request timestamps after successful I/O:** Delphi calls `OnRequest` from
  `TMySQLDataBase.Exec`/`Query`, `TMySqlStatement.Step`, and
  `TMySqlStatement.Query` only after the MySQL call succeeds. The adapter now
  updates its idle timestamp after successful `ExecuteNonQuery`,
  `ExecuteReader`, and keepalive execution instead of before the command.
  Failed reads, writes, and pings leave the previous timestamp unchanged.
- **Signed dressing-effect parameter:** Delphi passes
  `dwHeroM2DressEffect` to `OrderBindParamInt`, whose binding uses
  `MYSQL_TYPE_LONG` with `IsUnsigned = 0`. The adapter now binds
  `unchecked((int)item.HeroDressEffect)` so values with bit 31 set retain the
  same signed 32-bit wire type as the Pascal implementation.
- **Migration transaction boundary:** every Delphi `UpdaeDB_n` calls
  `StartTransaction` before entering `try`, and its `except` calls `RollBack`
  without a nested handler. The C# migrator now begins the transaction outside
  the step `try`, lets begin and rollback failures escape, and still disposes
  the transaction in `finally`. Statement, version-update, and commit failures
  remain rolled back, logged, recorded, and followed by later independent
  steps.
- **Zero-initialized add-data text:** Delphi initializes every `TUserItem` with
  `FillChar` before loading, leaving the two `string[20]` add-data slots empty.
  A new `MySqlM2Item` now initializes `AddDataText` with two non-null empty
  strings instead of two null entries.
- **Connection ownership and failure cleanup:** public database operations are
  serialized on the single shared `DbConnection`, matching the intended
  single-owner Delphi database object while preventing overlapping ADO.NET
  commands. `Initialize` clears stale report state, disposes a connection if
  open/configuration/migration initialization fails, and rejects a second
  initialization until `Final` is called. `Dispose` is idempotent and clears
  the connection reference before disposal so a throwing provider cannot leave
  a stale disposed reference. Duplicate-initialization rejection and
  idempotent `Dispose` are defensive C# adapter contracts rather than literal
  Delphi behavior.

## Validation coverage

`Program.cs` checks the compiled production type with fake connection,
transaction, command, parameter, and data-reader implementations:

- Delphi source anchors for the five schema versions, current version
  `20200916`, signed `HeroDressEffect` binding, transaction placement,
  post-execution request notification, `TUserItem` declarations, and the bulk
  flute item-type quirk.
- DTO array sizes, non-null string defaults, fixed child queries, and packed
  Byte/Word/ShortString narrowing.
- Exact migration plans, `ReadVersion` behavior for numeric strings, NULL,
  `DBNull`, and malformed text, exact migration SQL, one transaction per step,
  version replacement inside each transaction, and statement, commit, begin,
  and rollback failure boundaries.
- Exact 30-column base insert SQL and `@p0..@p29` mapping, indexed child gates
  and values, signed dressing effect, ShortString truncation, and text NULL or
  empty handling. The tests confirm that `SaveItem` emits no explicit
  transaction, child cleanup, update, or replace and that a later child failure
  leaves earlier inserts executed.
- Bulk and single-load base/child column lists, predicate order, parameters,
  sort option, NULL defaults, out-of-range value indexes, Word/Byte narrowing,
  high-bit DWORD preservation, and the `ItemFlute` bulk-load `ItemType = 0`
  behavior versus the single-load requested type.
- Ten-minute keepalive boundary, unsigned tick wrap, exact `select 1` probe,
  and timestamp changes on successful versus failed operations.
- Concurrent loads proving at most one fake command is active at a time.
- Failed open/configure/migration cleanup, duplicate initialization rejection,
  `Final` followed by reinitialization, idempotent `Dispose`, and rejected
  post-dispose operations.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/027/MySqlM2DataDB.Persistence.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

The project targets `net10.0` and sets `TreatWarningsAsErrors=true`. Expected
output:

```text
Wave 39/027 MySqlM2DataDB SQL, transaction, NULL, failure, and concurrency checks passed.
```

## Remaining boundaries

- This is a fake-provider contract test. It validates SQL, parameters,
  transactions, order, and exception propagation at the ADO.NET seam, not a
  real MySQL server, driver type inference, cursor behavior, collation,
  character-set conversion, SQL mode, or server error codes.
- MySQL implicitly commits many DDL statements such as `ALTER TABLE` and
  `DROP TABLE`. The code mirrors Delphi's per-step `BeginTransaction`/`Commit`/
  `RollBack` calls, but those calls cannot make real MySQL DDL atomic.
- Delphi intentionally swallows each failed migration step after rollback and
  continues with later steps. `MigrationReport` exposes that outcome, while
  `Initialize` still succeeds just as Delphi continues initialization. For
  the same reason, `SaveItem` has no enclosing transaction or compensating
  cleanup, and real failures can leave partial inserts.
- `HeroM2DressEffect` stores a Delphi `DWORD` in an `INTEGER` column via a
  signed bind. The test verifies the signed `Int32` parameter and read-back
  reinterpretation, but server column width/mode and provider conversion of
  unsigned values remain host concerns.
- ShortString conversion depends on `LegacyShortStringEncoding`, which
  defaults to the Windows ANSI code page on Windows and falls back to
  `Encoding.Default` elsewhere. Tests exercise CP932 multibyte truncation; the
  deployed server code page and Delphi executable's ANSI encoding must match
  for byte-for-byte legacy string compatibility.
- Connecting, setting the equivalent of Delphi's `CharacterSetName = 'utf8'`,
  schema provisioning before `Upgrade`, and converting between game records
  and `MySqlM2Item` remain host/provider responsibilities.
