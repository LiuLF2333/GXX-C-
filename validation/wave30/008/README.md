# Wave 30 check 008

This check verifies that `ClMain.AppMessage` handles `WM_SYSCOMMAND` restore only when `wParam` exactly equals Delphi's `SC_RESTORE` value. It also checks callback order and rejects adjacent system-command values and other Windows message types.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave30/008/ScRestoreCommand.Check.csproj --configuration Release -p:NuGetAudit=false
```
