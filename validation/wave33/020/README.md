# Wave 33 / 020 — SQLite M2 data schema initialization

Compared `staged/M2Engine/SqliteM2DataDB.cs` with `GameOfGeeM2/M2Engine/SqliteM2DataDB.pas`, focusing on `TSqliteM2DataDB.DoInit`.

The Delphi new-database path wraps the entire `SQLITE_CREATE_M2DATA_TABLES` script in a transaction, rolls it back and reports the database error on failure. The C# path previously executed the semicolon-split statements independently, leaving earlier tables behind when a later statement failed. C# now executes every statement inside the same provider transaction, rolls back on failure, and sends the failure to the host logger.

The canonical schema constant also contains a historical double-quoted `"version"` string literal. Some current SQLite providers disable SQLite's legacy double-quoted-string compatibility and treat that token as a column name. The C# schema executor now normalizes only this `VALUES` literal to a single-quoted string. Identifiers and all other SQL remain unchanged.

The focused Release check verifies that a malformed schema leaves none of its earlier DDL behind, that the failure is logged, and that the known historical version literal is normalized by the C# schema executor before a successful insert. This check does not independently configure or prove the provider's behavior with DQS disabled. Existing item persistence, legacy migration, and manifest validators were also run.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave33/020/SqliteM2DataSchemaTransaction.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_038/Port.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/078/SqliteM2Migration078.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_066/Manifest066.Check.csproj -c Release -p:NuGetAudit=false
```

All four checks passed. Tests use unique temporary SQLite files. No user data or production database is opened.
