# Wave 33 / 025 — custom-magic defaults and INI boundaries

Compared the managed metadata/configuration slice in `staged/M2Engine/uCustomMagicUtils.cs` with `M2Engine/uCustomMagicUtils.pas`, plus the default effect record declarations in `Common/Grobal2.pas` and the `TIniFileEx` loading path in `Common/IniFilesEx.pas`. No Delphi or Common source was modified.

## Corrections

- Delphi leaves `TargetStatus1_PlayTime` and `TargetStatus2_PlayTime` assignments commented out in the constructor. Their record fields are commented out as well, so the C# defaults no longer invent these INI keys with a 100 ms value.
- Delphi's `TMagicClientConfig` record has no `TargetStatus1_LightRange` or `TargetStatus2_LightRange` field, and `uCustomMagicUtils.pas` has no corresponding INI read/write. The C# defaults no longer serialize these unsupported keys, while retaining the light-range defaults for supported effects such as `Self` and `Target`.
- Delphi's `TIniFileEx` delegates to `TStringList.LoadFromFile` and `SaveToFile`, which use the Windows system ANSI code page by default. Modern .NET `Encoding.Default` is UTF-8, so default custom-magic INI reads and writes could corrupt legacy Chinese text. The C# slice now selects `GetACP()` on Windows, with a current-culture ANSI code-page fallback off Windows. Callers can still inject an explicit encoding.
- `TMemIniFileEx.ReadString` uses `TStringList.IndexOfName`, so duplicate keys resolve to the first entry. The C# INI loader now retains that value. Editing a duplicate key changes its first entry and leaves later entries alone. Delphi's INI parser treats semicolon as the comment marker, so hash-prefixed key lines are retained as entries.

## Focused validation

Run from the `CSharpPort` repository root:

```powershell
dotnet run --project validation/wave33/025/CustomMagicDefaults.Check.csproj --configuration Release -p:NuGetAudit=false
```

The validator checks source anchors, effect defaults and serialized keys, Windows ACP selection, Chinese text round trips with the default encoder, duplicate-key first-entry behavior, hash-prefixed keys, and editing without changing later duplicate entries. It does not build or load a native plugin.

The following existing Release checks were also run:

```powershell
dotnet run --project validation/wave28/041/CustomMagicBooleanIni.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_071/Port071.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/recheck_d/076-custommagic-export/076-custommagic-export.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_049/Manifest049.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_067/Manifest067.Check.csproj -c Release -p:NuGetAudit=false
```

All listed Release checks passed. A temporary direct `dcc32` probe was attempted but could not compile because the local Delphi installation has no `SysUtils.dcu`; the probe source was removed. The report therefore relies on the checked-in Delphi source anchors and the managed regression tests, and does not claim a native compiler comparison.

## Remaining serialization scope

`MagicIniDocument` intentionally preserves comments, ordering, and unknown keys when saving, while `TMemIniFileEx` reconstructs its section/key list. Those presentation and unknown-key retention differences are left as managed-editor behavior. This check focuses on default encoding and values read by known custom-magic fields.
