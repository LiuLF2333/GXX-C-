# Wave 33 / 015 — MySqlUserShopDB execution and failure semantics

Compared `M2Engine/MySqlUserShopDB.pas` and its database wrapper calls with `staged/M2Engine/MySqlUserShopDB.cs`. Validation uses a local in-memory SQLite fixture only. It does not connect to MySQL.

The Delphi wrapper `TMySqlStatement.Step` returns `True` after successful statement execution. Its affected-row count is a separate `GetAffectedRows` API. C# had treated `ExecuteNonQuery() == 0` as failure for shop insert/update paths. Those methods now return success when execution completes, even when no rows matched an update, and still propagate or report actual command exceptions according to the method's Delphi behavior.

The Delphi no-keyword shop-list path selects one of six statements and exits for an unknown sort value. With a keyword, its dynamic query appends an order clause only for sort values 0 or 1. The C# path now follows these branches. Both paging paths also preserve the signed `StartIndex` in the generated SQL, matching Delphi's `IntToStr(StartIndex)` parameter. The wave12 fake had encoded a `-4` to `0` clamp as its expected query. Its fixture returns canned rows regardless of SQL, so it did not model the configured database. The assertion now checks pass-through of `-4`. A real MySQL server rejects negative LIMIT/OFFSET operands under its documented nonnegative rule, and the Delphi methods catch that statement error and return their initialized empty/zero result. The local SQLite fixture was separately run and returned rows for `OFFSET -4`, confirming that provider-specific divergence; this does not justify rewriting the MySQL SQL value. See [MySQL SELECT and LIMIT documentation](https://dev.mysql.com/doc/refman/8.4/en/select.html).

Read methods whose Delphi implementations catch database exceptions now report the error through the host and return the initialized empty/zero/false result. The audit did not change transaction ordering, schemas, or the MySQL protocol.

Run the focused Release check with:

```powershell
dotnet run --project validation/wave33/015/MySqlUserShopDB.Compatibility.Check.csproj --configuration Release -p:NuGetAudit=false
```

It checks zero-row update success, insert/duplicate handling, rollback when host item-payload persistence fails, sort dispatch, read-failure fallback, and Pascal source anchors. Existing transaction and parameter regressions were reused with:

```powershell
dotnet run --project validation/wave12/010/MySqlUserShopDB.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_059/Manifest059.Check.csproj --configuration Release -p:NuGetAudit=false
```

All three Release checks passed on the current host. The existing Manifest059 validator has a pre-existing CS0108 fixture warning unless that warning is suppressed; its successful strict invocation is documented by the parent wave's validation notes.
