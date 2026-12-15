# Wave 14: FuncForComm project coverage

Compared `FuncForComm.Port.csproj` with `LoginGate/FuncForComm.pas` and the staged LoginGate candidates. The project already compiled the direct monitor implementation (`staged/LoginGate/FuncForComm.cs`) and its concrete collaborators (`ClientSession.cs`, `ClientThread.cs`, and `AcceptExWorkedThread.cs`). The direct recovered monitor-clock policy `staged/LoginGate/RecoveredSlices/Wave8_097_ProcMsgClockPolicy.cs` was missing; its documentation and implementation specifically model the Delphi `TProcMsgThread.Run` branch clock reads. Added that explicit compile item. No duplicate includes or missing paths were found.

The remaining staged LoginGate sources not in this project are separate application, protocol, configuration/helper, or recovered handler/policy slices. The compile audit did not establish them as direct dependencies of the FuncForComm monitor, and this project remains a scoped buildable subset rather than the full LoginGate app. Delphi source and staged implementation files were not changed.

Validation from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build FuncForComm.Port.csproj -c Release -warnaserror
dotnet run --project validation/wave8/097/Wave8_097.Check.csproj -c Release -warnaserror
```

Both passed. The Release project build reported 0 warnings and 0 errors. The focused monitor-policy check passed its tick sampling, callback order, strict timeout boundary, and early-exit cases.
