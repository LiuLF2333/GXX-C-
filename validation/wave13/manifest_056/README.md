# Wave 13 manifest 056

This strict Release validator compiles the four staged candidates assigned to
task `056` by `validation/wave11/audit-assignments.json`: `JClasses.cs`,
`LocalDB.cs`, `LuaActor.cs`, and `LuaEvent.cs`. The additional assigned source
`LocalDB 整理但有问题.pas` has no staged candidate and is intentionally not
ported or compiled.

Wave 12 has no task `056` validator. Existing wave 13 validators do not compile
or exercise these candidates; this project adds that coverage. It checks
source-level anchors for the Delphi behaviors exercised, then tests list
notifications and operations, LocalDB field parsing and metadata fallback, the
Lua actor registration/property/method bridge, and Lua event binding/invocation.
Invalid Lua indexes and invalid actor casts are deliberately outside these
checks because the Delphi code does not define safe handling for them.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave13/manifest_056/Manifest056.Check.csproj -c Release
```
