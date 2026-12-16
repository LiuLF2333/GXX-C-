# Wave 37 / 002 — Nations

Read-only review of `staged/M2Engine/Nations.cs` against `M2Engine/Nations.pas` and the directly related declarations in `Common/Grobal2.pas`, `M2Engine/M2Definition.pas`, `M2Engine/ObjBase.pas`, and `M2Engine/ObjPlayer.pas`.

No production change was indicated. The managed implementation preserves the source's 1-based 1,000-entry range, record field widths, nation-name trimming and lookup, object-identity membership, repeat-load count behavior, configured file operations, rename flow, and nation-message condition. That message path intentionally sends when `m_boBanNationChat` is true, matching the Delphi condition. Member fields and the global maximum also match their source declarations.

The focused check uses only an in-memory host and temporary-path strings. It reads source files as evidence and does not access the game environment or external services.

Run from `CSharpPort` in Release mode:

```powershell
dotnet run --project validation/wave37/002/Wave37_002.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_064/Port064.Check.csproj -c Release -p:NuGetAudit=false
```
