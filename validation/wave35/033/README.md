# Wave 35 / 033 — SafeAreaManager string lookup parity

Compared `M2Engine/SafeAreaManager.pas` with `staged/M2Engine/SafeAreaManager.cs`, building on the geometry, ordering, integer-overflow, and lifecycle review documented in `validation/wave31/018/README.md`.

The Delphi manager uses `SameText` for all three map-name lookups. The C# candidate used `StringComparison.OrdinalIgnoreCase`. Those comparisons agree for ASCII case, but diverge for non-ASCII characters. A temporary Delphi 37.0 Win32 probe showed `SameText('É', 'é') = False` and confirmed the RTL source's `CompareText` implementation only folds `a` through `z`. .NET `OrdinalIgnoreCase` considers the same pair equal. The manager lookups now use a small ordinal ASCII-only case-fold helper.

The existing isolated Release check in `validation/port_043/SafeAreaManager.Check.csproj` was extended with non-ASCII lookup assertions. Run it from `CSharpPort`:

```powershell
dotnet run --project validation/port_043/SafeAreaManager.Check.csproj -c Release -p:NuGetAudit=false
```

This audit is limited to the safe-area model and lookups. It does not add a C# map runtime, teleport behavior, synchronization, or game-host integration.
