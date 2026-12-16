# Wave 37 / 003 — Item-event owner ghost cleanup

Compared `staged/M2Engine/ItemEvent.cs` with `M2Engine/ItemEvent.pas` and the staged `TBaseObject` ghost-state projection. Delphi clears both the pickup-owner and dropper references when their `TBaseObject.m_boGhost` flag becomes true. The C# implementation previously checked only `IItemOwnerState`, which the first-party `TBaseObject` does not implement. It now also checks the existing first-party actor projection's `m_boGhost` field while preserving the explicit host interface path.

The focused check verifies both Delphi source reads, the actor field projection, independent cleanup of the two references, retained living-owner references, the host interface path, and timeout cleanup for other object references. It uses in-memory fixtures and makes no service or database connections.

The related historical item-event validators now include `staged/M2Engine/ObjBase.cs` and its legacy-state projection so they compile against the same first-party actor field. Their small compile fixture supplies only the host-bound `TSmartObject` and `TPlayObject` types. The focused check also includes the real actor source with an in-memory runtime.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/003/ItemEventOwnerGhost.Check.csproj -c Release -p:NuGetAudit=false
```
