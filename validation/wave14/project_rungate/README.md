# Wave 14: RunGate process blacklist project integration

Compared `RunGateProcessBlacklist.Port.csproj` with the RunGate `uses` list and the staged C# candidates for `uFrmProcessBlacklist` and its add dialog. `RunGate.dpr` includes both `uFrmProcessBlacklist` and `uFrmAddProcessBlack`; the project already compiled the staged process blacklist form and its `Wave9_016_ProcessBlacklistPopupPolicy` dependency. Added the direct staged counterpart `uFrmAddProcessBlack.cs` to the explicit compile list. No Pascal or staged source files were changed.

The staged process blacklist form currently has its own nested add-dialog implementation and host interface; this project inclusion compiles the separately staged add-form candidate but does not connect that candidate to the process form. RunGate Main mapping gaps are outside this focused audit and remain unchanged.

Validation from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build RunGateProcessBlacklist.Port.csproj -c Release -warnaserror
```

Result: succeeded with 0 warnings and 0 errors.
