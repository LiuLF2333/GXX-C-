# Wave 33 / 027 — custom monster packed-field narrowing

Compared the `TCustomMonsterConfig.LoadFromIniFile` assignments and `TClientCustomMonsterConfig` field widths with `staged/M2Engine/uCustomMonsterUtils.cs`. `M2Server.cfg` sets Delphi range checking to `-$R-`. The Pascal loader assigns INI `Integer` values directly to packed `SmallInt`, `Word`, and `Byte` fields, so unchecked narrowing retains the low bits. The C# client-config codec previously used checked casts, which threw for the same values. Its explicit conversions now preserve the Delphi behavior.

The focused test anchors the loader statements, packed field declarations, and compiler setting, then serializes overflow values through the production codec under a checked Release build. It verifies `-32769` to `SmallInt` becomes `32767`, `65536` to `Word` becomes `0`, and `256` to `Byte` becomes `0`.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave33/027/CustomMonsterNarrowing.Check.csproj --configuration Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
```
