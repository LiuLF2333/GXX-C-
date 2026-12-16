# Wave 35 / 007 — LuaEvent binding and dispatch

Compared `M2Engine/LuaScript/LuaEvent.pas` with `staged/M2Engine/LuaScript/LuaEvent.cs` and ran the existing focused validators. The reviewed slice preserves the 60-slot event table, the `TEvent.bind` registration name, stack positions 1/2/3, the fixed Lua call arguments `[1, 2]`, the ignored `BaseObject` argument, and Delphi's unchanged `False` result. No production change was justified by this source comparison.

Release checks passed:

```powershell
dotnet run --project validation/wave3_004/LuaEvent.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_056/Manifest056.Check.csproj -c Release -p:NuGetAudit=false
```

The checks use fake registration, stack, and function-runtime adapters. They do not load or invoke the native Lua/LuaWrapper runtime. The adapter contract still requires host-level verification for actual Lua string conversion, object lifetime, and callback registration. Invalid event indexes remain outside the source-defined safe behavior. This review covers the implemented event bridge slice and makes no claim that the broader Lua script/runtime integration is complete.
