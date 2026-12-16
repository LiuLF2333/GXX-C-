# Wave 37 / 012 — GroupItems fixed inventory extents

Compared `staged/M2Engine/GroupItems.cs` with first-party `M2Engine/GroupItems.pas`, `Common/Grobal2.pas`, and the active `GetValidStr3` and `TrimStringList` helpers. Delphi passes fixed arrays of 30 worn items, 6 jewelry-box items, and 12 blessing items to `TGroupItems.Get`. The staged API uses list seams, so its scans now cap those lists at the corresponding source extents. This prevents extra entries from changing set activation beyond the first-party array bounds. The FengHao path already preserves Delphi’s `I >= High(THumanFengHaoItems)` exit before slot 59.

The Delphi loader trims the entire flags field before splitting it, then compares each token to exactly `"1"`. The C# loader had also trimmed individual tokens, which incorrectly accepted values such as `" 1"` and `"1 "`. Flag parsing now follows the source’s whole-field trim and exact token comparison. Item-name token trimming remains aligned with the source’s separate `TrimStringList` call.

The focused validator checks the first-party declarations, each fixed-array boundary including FengHao slot 59, source flag-trimming calls, flag-token whitespace behavior, missing standard-item behavior, and standard-name matching. It compiles only the GroupItems candidate and its existing name-comparison policy, reads Pascal source anchors, uses synthetic in-memory host data and a temporary text file, and loads no services, plugins, BASS, or ProjectAudit artifacts.

The source call site is `M2Engine/ObjBase.pas`; no staged C# call site for this `Get` method was found. Standard-item lookup, rename support, jewelry-box configuration, and skill-power INI handling remain supplied through `IGroupItemsHost`. The validator uses synthetic host values, so those runtime settings have not been confirmed against a live game instance.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave37/012/GroupItems.Check.csproj -c Release -p:NuGetAudit=false
```
