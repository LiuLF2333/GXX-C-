# Wave 31 / 018 — SafeAreaManager parity audit

Compared `GameOfGeeM2/M2Engine/SafeAreaManager.pas` with `staged/M2Engine/SafeAreaManager.cs`.

No source-backed behavior mismatch was found. The inclusive range and irregular-area bounds, sorted insertion and duplicate replacement, median-row center calculation, unchecked 32-bit arithmetic, empty `Recall` behavior, insertion-order manager searches, and invalid-index null result all match the Delphi unit. Delphi's `SameText` is ordinal and locale-independent, which matches C# `StringComparison.OrdinalIgnoreCase` ([Embarcadero API reference](https://docwiki.embarcadero.com/Libraries/Sydney/en/System.SysUtils.SameText)). The C# object cleanup uses managed collection clearing and optional `IDisposable`, while the Delphi classes free owned row/point objects explicitly.

Reused the isolated Release check at `validation/port_043/SafeAreaManager.Check.csproj`:

```powershell
dotnet run --project validation/port_043/SafeAreaManager.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `Safe area manager compatibility checks passed.` It exercises inclusive range edges, Delphi integer wraparound, sorted allotype rows and points, duplicate updates, median/logical-shift center behavior, manager lookup case-insensitivity, invalid indexes, and clearing. No production code change was needed.
