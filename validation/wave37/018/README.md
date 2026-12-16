# Wave 37 / 018 — SafeAreaManager cross-review

Rechecked `staged/M2Engine/SafeAreaManager.cs` against `M2Engine/SafeAreaManager.pas`, building on the original geometry and ordering review in Wave 31/018 and the `SameText` correction in Wave 35/033.

The Delphi unit uses `SameText` for all three name queries. The current C# helper folds only ASCII `a` through `z`, preserving the behavior confirmed by the earlier Delphi 37.0 Win32 probe and RTL source review. This follow-up adds focused pairs for accented Latin, Greek sigma, dotted and dotless I, Kelvin sign, the `ff` ligature, macron vowels, and a supplementary-plane Deseret pair. It also checks first-match ordering for duplicate ASCII-insensitive map names, independent point membership across duplicate map entries, extreme sorted-row coordinates, and anchors the inclusive bounds and unchecked arithmetic configuration to source.

No additional production difference was established, so this task makes no production-code changes. The existing comprehensive geometry validator and this cross-review validator both run in Release:

```powershell
dotnet run --project validation/port_043/SafeAreaManager.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave37/018/SafeAreaManagerCrossReview.Check.csproj -c Release -p:NuGetAudit=false
```

The checks exercise the standalone safe-area model only. They do not provide map loading, teleport behavior, synchronization, or game-host integration.
