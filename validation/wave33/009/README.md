# Wave 33 / 009 — FireDragonGuard exception dispatch

Compared `TFireDragonGuard.Run` in `GameOfGeeM2/M2Engine/FireDragon.pas` with `staged/M2Engine/FireDragon.cs`. Delphi calls `inherited` inside the `try` block. If earlier run work or the inherited call raises an exception, the handler only logs it. The C# handler previously invoked `RunBase` again, causing a second call when the first base call itself failed and an extra base call after failures earlier in the method.

Removed the extra base call from the exception handler. The focused check uses deterministic tick and base-call failures, asserts Delphi source ordering, and verifies that normal execution still invokes the base once.

Run from the CSharpPort root with:

```powershell
dotnet run --project validation/wave33/009/FireDragonGuardRun.Check.csproj --configuration Release -p:NuGetAudit=false
```
