# Wave 39 / 001 - TStorageDB.GetAllHumans structured StorageID projection

Compared `staged/M2Engine/M2DataCommon.cs` with
`M2Engine/M2DataCommon.pas`, `M2Engine/MySqlStorageDB.pas`,
`M2Engine/SqliteStorageDB.pas`, and `M2Engine/Forms/uFrmStorageItemsView.pas`.
Also checked the staged direct provider slices and recovered row policy:
`MySqlStorageDB.cs`, `SqliteStorageDB.cs`, `MySqlStorageDatabase.cs`, and
`RecoveredSlices/StorageHumanEnumerationPolicy.cs`.

## Source contract

Delphi declares `procedure DoGetAllHumans(var SL: TStringList)` and
`procedure GetAllHumans(var SL: TStringList)`. Both concrete providers clear the
list, read `StorageID` from column 0 and `HumanName` from column 1, and store the
pair with:

```pascal
SL.AddObject(HumanName, TObject(StorageID));
```

The wrapper owns the lock and reports failures as
`[Exception] TStorageDB:GetAllHumans;<message>` without rethrowing. The checked
Delphi view caller consumes only `SL[I]` names, so the name-only API must stay.

Wave 38/009 confirmed that the staged C# abstract adapter exposed only
`DoGetAllHumans(IList<string> names)` / `GetAllHumans(IList<string> names)`,
which dropped `TStringList.Objects` storage IDs.

## Production change

The storage wrapper keeps its compatibility overloads in
`staged/M2Engine/M2DataCommon.cs`. New
`staged/M2Engine/StorageDbProvider.cs` and
`staged/M2Engine/StorageDbProviderAdapter.cs` define and bridge provider
operations. The MySQL and SQLite storage slices now implement the shared
provider contract.

- Added `TStorageHuman(int StorageId, string HumanName)` with
  `UnknownStorageId = 0`. The ID-first order matches the SQL column order and
  the staged MySQL/SQLite provider records.
- Added `public void GetAllHumans(IList<TStorageHuman> humans)`. It executes
  under the same owner lock and `TStorageDB:GetAllHumans` exception context as
  the Delphi wrapper.
- Added `protected virtual void DoGetAllHumans(IList<TStorageHuman> humans)`.
  Providers that have IDs override this hook and populate the caller-owned list
  in query order, clearing it like the Delphi providers do.
- Kept `protected abstract void DoGetAllHumans(IList<string> names)` and
  `public void GetAllHumans(IList<string> names)` unchanged for existing
  subclasses and callers.
- The default structured hook adapts the destination directly to
  `IList<string>` and delegates to the existing legacy hook. Legacy-only
  providers therefore keep working, preserving provider clearing, row order,
  partial writes before exceptions, and `StorageId == 0` when no ID channel
  exists.
- A null structured list is rejected inside `Owner.Execute`, so it produces the
  same wrapper diagnostic and lock release behavior as other adapter failures
  rather than escaping to the caller.
- Added `IStorageDbProvider` with matching operation signatures for the MySQL
  and SQLite implementations and `TStorageDbProviderAdapter` as a concrete
  `TStorageDB` bridge for `TM2DataDB` composition.
- Added structured-ID projections for `MySqlStorageDB`, `SqliteStorageDB`, and
  the application-oriented `MySqlStorageDatabase` provider. The adapter keeps
  the old name-only overload and forwards lifecycle and storage calls.

A concrete `TM2DataDB` host can select a provider from its `CreateStorageDB`
override:

```csharp
protected override TStorageDB CreateStorageDB() =>
    new TStorageDbProviderAdapter(this, sqliteStorageProvider);
```

`sqliteStorageProvider` must be constructed with the host's connection factory,
packed-item adapter, and diagnostics implementation before this override is
called.

## Validation coverage

`M2DataCommon.GetAllHumans.Check.csproj` compiles the real `M2DataCommon.cs`,
the production adapter, the three direct provider slices, and
`StorageHumanEnumerationPolicy.cs` with `TreatWarningsAsErrors=true`.
`Program.cs` verifies:

- Delphi/C# source anchors and preserved legacy declarations.
- Name order and exact StorageID retention, including non-monotonic IDs.
- A legacy-only provider (only overrides `DoGetAllHumans(IList<string>)`)
  through both the old string overload and the new structured fallback.
- A structured provider override through the new overload and the legacy
  string overload.
- Null, empty-collection, and mid-enumeration exception boundaries, including
  owner lock release, partial writes, and `TStorageDB:GetAllHumans` diagnostics.
- Provider interaction through `StorageHumanEnumerationPolicy.ReadAll` with a
  fake prepared statement, including empty scans, reset ordering, and failures.
- Compile/runtime adaptation from `MySqlStorageHuman`, `SqliteStorageHuman`,
  and `StorageHuman` into `TStorageHuman` without losing order or IDs.
- The production `TStorageDbProviderAdapter` through structured and legacy
  enumeration, initialization/finalization, and forwarding of every storage
  operation to an in-memory fake provider.

Run from the `CSharpPort` root:

```powershell
dotnet run -c Release -p:NuGetAudit=false --project validation/wave39/001/M2DataCommon.GetAllHumans.Check.csproj
```

Expected output:

```text
Wave 39/001 TStorageDB.GetAllHumans structured projection checks passed.
```

## Remaining boundaries

- The provider implementations can now be wrapped with
  `TStorageDbProviderAdapter` by a `TM2DataDB.CreateStorageDB` override. The
  full application composition still must select and construct the provider
  with its real connection factory, item adapter, and diagnostics host.
- The wrapper adapter is validated against a fake provider. The individual
  provider-specific validators separately cover fake ADO.NET / SQLite queries.
  No test connects the composed `TM2DataDB` adapter to a live database service.
- The standalone direct provider records are not constructor-order uniform:
  `MySqlStorageHuman` and `SqliteStorageHuman` are `(StorageId, HumanName)`,
  while `MySqlStorageDatabase.StorageHuman` is `(HumanName, StorageId)`.
  Adapters should map by named properties.
- This validator does not open a live MySQL/SQLite database. Provider behavior
  is exercised through the recovered statement policy and compiled direct
  provider record shapes.
- The legacy name-only overload remains the correct API for callers such as
  `uFrmStorageItemsView.pas`; only callers that need `StorageID` should use the
  structured overload.
- An untyped `null` argument is overload-ambiguous at compile time between the
  two `IList<T>` overloads. Typed nulls are handled by the wrapper as tested;
  valid callers should pass a concrete collection.
