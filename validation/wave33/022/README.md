# Wave 33 / 022 — legacy MySqlStorageDatabase test bridge

`staged/M2Engine/MySqlStorageDatabase.cs` has no Delphi unit with the same name and is not included in an application project. Repository references show it is compiled by `validation/port_039/Port039.Check.csproj`; its summary describes an ADO.NET bridge for the storage portion of `TMySqlStorageDB`.

The corresponding Delphi behavior belongs to `M2Engine/MySqlStorageDB.pas`. The separately staged `MySqlStorageDB.cs` is the provider-neutral migration of that unit and has its own source-anchored `manifest_059` checks. This review avoids duplicating that production-unit audit or changing the legacy bridge without a distinct consumer.

The existing isolated Release validator was rerun. It creates an in-memory SQLite fixture, wraps the connection for the ADO.NET abstraction, and checks storage item loading, ordering, creation, add/delete/clear behavior, transactional rollback, item-host failure handling, human rename collisions, and empty-storage filtering.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/port_039/Port039.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `MySqlStorageDatabase compatibility checks passed.` No production source or test code was changed in this task. The legacy bridge and `MySqlStorageDB.cs` remain two implementations of overlapping storage semantics, so future changes should establish which integration surface is supported before maintaining both.
