# Wave 31 / 014 — Nations parity audit

Compared `GameOfGeeM2/M2Engine/Nations.pas` with `staged/M2Engine/Nations.cs`, focusing on name lookup, nation-index bounds, file/config ordering, and member updates during rename.

The Pascal source uses `CompareText` for nation lookup and duplicate-name rejection. The C# port delegates to `Wave9_083_GroupItemNameComparisonPolicy`, which performs ordinal ASCII-only case folding, independent of current culture. This matches the source behavior. The slot scans preserve one-based order, and config loading/save and rename sequencing retain the source's observable order. No production change was indicated.

Existing Release validations reused:

```powershell
dotnet run --project validation/port_064/Port064.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_059/Manifest059.Check.csproj --configuration Release -p:NuGetAudit=false
```

The `port_064` check covers one-based bounds, load order and repeat-load count, case-insensitive lookup, member registration and deletion, rename effects, message dispatch, and saved config. `manifest_059` additionally checks ASCII-only locale-independent name matching against Pascal source anchors and numeric narrowing. Both checks passed in Release.

Source: `GameOfGeeM2/M2Engine/Nations.pas`

Target: `GameOfGeeM2/CSharpPort/staged/M2Engine/Nations.cs`
