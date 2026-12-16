# Wave 33 / 019 — MySqlM2DataDB ShortString capacity

Compared `staged/M2Engine/MySqlM2DataDB.cs` with `M2Engine/MySqlM2DataDB.pas` and the `TUserItem` record in `Common/Grobal2.pas`.

## Finding

The C# adapter previously passed user-facing strings to database writes and returned them from reads without applying the fixed Delphi `ShortString` capacities. The Pascal record declares `TUserItem.Name` as `string[ITEM_NAME_LEN]` (60), `CustomProperty.sText` as `string[128]`, item provenance strings as `string[30]`, `string[40]`, and `string[14]`, progress names as `string[31]`, and indexed add-data text as `string[20]`. Assigning longer strings to these record fields constrains the stored value before persistence.

The adapter now applies those byte capacities on both database writes and reads. The encoding is injectable through `MySqlM2DataHost.LegacyShortStringEncoding` for deterministic tests and special hosts. Its default resolves the Windows active ANSI code page, matching Delphi's default AnsiString code page. Truncation measures encoded bytes and decodes the retained prefix using the encoding's replacement fallback, so the bound is not incorrectly counted as UTF-16 code units.

## Validation

The isolated Release check uses an in-memory SQLite database and CP932 test encoding. It covers every bounded string field on save, oversized legacy rows on load, a multibyte item name where 31 Japanese characters exceed the 60-byte record capacity, and a separate C# decoding-fallback case where the byte limit lands inside a CP932 character. It also anchors the check to the Pascal record declarations. The in-character truncation test pins the C# ACP encoder/decoder boundary behavior. Delphi's raw ShortString byte storage is clear from its field layout, while the downstream database driver's conversion of an isolated lead byte is not independently verified here.

```powershell
dotnet run --project validation/wave33/019/MySqlM2ShortStrings.Check.csproj --configuration Release -p:NuGetAudit=false
```

The following existing Release checks also passed:

```powershell
dotnet run --project validation/port_040/Port040.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave23/m2_data_composition/M2Data.Composition.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_059/Manifest059.Check.csproj --configuration Release -p:NuGetAudit=false
```

No real MySQL connection was opened. Database schema creation and provider-specific connection configuration remain host responsibilities.
