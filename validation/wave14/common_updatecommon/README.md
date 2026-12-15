# Wave14 `Common/UpdateCommon.pas` audit

`Program.cs` is the strict WAE validator for the staged `Common/UpdateCommon.cs` port. It checks the Pascal source evidence, all active protocol constants and enum ordinals, the Win32-compatible record layouts, and the `TStreamSaveToFile` callback type.

The source unit contains declarations only. File copying, default paths, version/resource naming, and failure handling do not occur in this unit and therefore have no behavior to port here. The callback has been narrowed to `MemoryStream` to match Pascal's `TMemoryStream` parameter.

Run from the repository root:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave14/common_updatecommon/UpdateCommon.Check.csproj -c Release
```
