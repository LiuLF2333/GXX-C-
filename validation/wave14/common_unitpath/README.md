# Wave 14: Common/UnitPath declaration audit

`Common/UnitPath.pas` declares terrain categories, path/map data records, and a
cost callback. It does not define Windows filesystem path or filename helpers,
so UNC parsing, relative/full path conversion, trailing separators, and file
extension casing are outside this unit's behavior. The staged C# declarations
match the Pascal enum, short-string record, path/map element layouts, dynamic
array use, and callback contract covered by this validator; no production source
change was supported by this audit.

The existing `validation/wave2_016` checks were run first. Its Debug executable
passes. Its Release build currently fails with duplicate generated assembly
attributes, so this validator uses explicit compile items and warnings-as-errors
to provide an isolated Release check.

Run from the workspace root:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave14\common_unitpath\UnitPath.Check.csproj -c Release -warnaserror
```
