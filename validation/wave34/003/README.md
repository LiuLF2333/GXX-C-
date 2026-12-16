# Wave 34 / 003 — SndaShop file and save boundaries

Compared the implemented `TSndaShopList` slice in `M2Engine/SndaShop.pas` with `staged/M2Engine/SndaShop.cs`, and inspected the Delphi `TFrmViewList2.ButtonShopSaveItemClick` handler.

The C# writer previously created the configured environment directory, while the Delphi routine writes directly to `g_Config.sEnvirDir + 'ShopItemList.txt'`. It also caught only `IOException` and `UnauthorizedAccessException`, whereas Delphi has a bare `except` around `TStringList.SaveToFile`. The C# writer now does not create directories and suppresses exceptions from the actual file write, preserving the in-memory list when a save fails.

The Delphi loader materializes the whole file through `TStringList.LoadFromFile` before it parses any rows, and read errors propagate through its `try/finally`. The C# loader used lazy `File.ReadLines`, which could append earlier rows before a later decode or read error. It now uses `File.ReadAllLines` and allows the failure to propagate before parsing starts.

The focused Release check uses temporary files only. It verifies the save failure side effects, a non-I/O `ArgumentException` from an invalid file path, the late decoding failure boundary, and source ordering in the Delphi shop-save button handler. The currently staged `ViewList2.cs` slice covers only the custom-currency list, so this check does not claim a C# SNDA shop save button or dirty-state integration. The Delphi handler's unconditional button disable remains source-anchored.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave34/003/SndaShopSaveParity.Check.csproj -c Release -p:NuGetAudit=false
```
