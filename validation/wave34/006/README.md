# Wave 34 / 006 — UserCmds save-directory boundary

Compared `TUserCmds.SaveToFile` in `M2Engine/UserCmds.pas` with the managed adapter in `staged/M2Engine/UserCmds.cs`.

Delphi writes the configured `UserCmd.txt` path through `TStringList.SaveToFile` and does not create the environment directory. The C# adapter previously called `Directory.CreateDirectory` before opening the writer, changing the observable failure behavior when the configured directory is missing. The adapter now lets the file operation report that error, while preserving tab-delimited rows and CRLF line endings.

The focused Release check uses a temporary path. It verifies that a missing environment directory remains absent after the failed save, and that saving succeeds once the directory exists. It also anchors the case to the Delphi method and the managed candidate. No game environment files or user data were opened.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave34/006/UserCmdSaveDirectory.Check.csproj -c Release -p:NuGetAudit=false
```
