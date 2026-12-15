# Wave 14: SelGate project coverage

Compared `SelGate.Port.csproj` with the `uses` list in `SelGate.dpr`, the unit references in `SelGate.dproj`, and every C# file under `staged/SelGate`. The project now has explicit `Compile` entries for all 28 staged SelGate C# sources: 17 root app-slice files and 11 recovered handler/policy slices. The entries added in this audit are compile-only integration; they do not change behavior.

This is a buildable C# subset, not a complete port of the Delphi project. Several Delphi dependencies have only narrow recovered slices here (`GeneralConfig`, `LogManager`, `FuncForComm`, `SendQueue`, and `ClientSession`); shared `Grobal2`, `HUtil32`, and `SDK` are also listed by the Delphi program but are not SelGate staged C# files. The Delphi project and Pascal sources remain unchanged.

Validation from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build SelGate.Port.csproj -c Release -warnaserror
```

Result: succeeded with 0 warnings and 0 errors.
