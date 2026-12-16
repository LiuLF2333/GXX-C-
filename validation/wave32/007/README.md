# Wave 32 / 007 — M2 PluginInterface ABI audit

Compared `GameOfGeeM2/M2Engine/PluginInterface.pas` with `staged/M2Engine/PluginInterface.cs` without loading or executing any native plug-in.

The source and C# projection contain 739 named function/procedure declarations with no Pascal-only or C#-only delegate names. The reviewed ABI rules match the Delphi source. All callbacks use `StdCall`, opaque Delphi object aliases are represented by `IntPtr`, ANSI text buffers use caller-owned pointers and `ref uint` lengths, and the interface is explicitly restricted to the Win32 pointer width published by the Delphi project. `TScriptCmdParam` preserves its pointer and `Integer` field order. The managed projection also keeps the native function-table slot counts and reserved areas needed for the 32-bit ABI.

The existing Release validator covers the complete managed projection without crossing a native boundary:

```powershell
dotnet run --project validation/port_048/PluginInterface.LayoutCheck.csproj --configuration Release -p:NuGetAudit=false
```

Result: `M2 PluginInterface managed projection passed (64-bit): native ABI is Win32 with TAppFuncDef=12012 bytes; all 20 function-table sizes, callback bridge, and opaque handle checks passed.` The validator intentionally rejects native resolution on the current 64-bit process and does not load any plug-in. No production C# change was required.
