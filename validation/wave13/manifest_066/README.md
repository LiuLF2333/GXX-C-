# Wave 13 manifest task 066

Run `dotnet run --project Manifest066.Check.csproj -c Release` to validate the exact
task 066 Delphi-to-staged mappings and source-backed behavior for the M2 data,
storage and user-shop SQLite adapters, string-list loading, and struck-damage rules.
The SQLite checks use Microsoft.Data.Sqlite in shared in-memory databases and do not
require game assets or a Delphi compiler.

The user-shop update check preserves Delphi's literal `Step = SQLITE_ROW` result:
`UpdateHumanBusiness` changes the row but returns `false` because a completed SQLite
`UPDATE` returns `SQLITE_DONE`.
