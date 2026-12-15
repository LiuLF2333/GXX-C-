# Wave 30 / 001 — Client-HGE AsyncCalls wait-all check

`AsyncCalls.pas` delegates wait-all handle combinations to `WaitForMultipleObjects`.
The C# poll previously consumed an already-signaled auto-reset handle with
`WaitOne(0)` while a later handle was still unsignaled. This check verifies that
a timed-out wait-all leaves that early signal available.

Run from the `CSharpPort` directory with

```powershell
dotnet run --project validation/wave30/001/AsyncCallsWaitAll.csproj --configuration Release -p:RestoreIgnoreFailedSources=true
```

The check links only `staged/Client-HGE/AsyncCalls.cs`.
