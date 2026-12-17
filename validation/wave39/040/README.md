# Wave 39 / 040 - Build and validation-matrix integrity

This read-only integrity task audits the product solution and the Wave 39
validation runner. It does not change production code or any build matrix.

The focused validator reads `GameOfGeeM2.CSharpApps.sln`, every listed project
file, `Foundation.csproj`, the Wave 38 validator layout, and
`Validate-Wave39.ps1`. It verifies:

- the product solution contains exactly 24 C# projects: 14 libraries and the
  ten WinExe applications;
- every project path and GUID is unique, exists, targets `net10.0-windows`, and
  has active and build mappings for all six Debug/Release configurations;
- all ten applications enable Windows Forms and treat warnings as errors;
- the BASS-bearing, quarantined, staged-audit, and validation projects stay
  outside the safe product solution;
- `Foundation.csproj` keeps explicit compile items so stale generated sources
  cannot be globbed into the build;
- the 14 numbered Wave 38 validators remain isolated from the product solution;
- Wave 39 contains exactly the numbered directories `001` through `050`, each
  with one focused project; and
- `Validate-Wave39.ps1` runs Release with `TreatWarningsAsErrors=true` and
  `NuGetAudit=false`.

The SDK in this workspace is .NET 11.0.101. The audit-disabled switch is
required for deterministic offline runs because SDK 11's NuGet audit can
otherwise turn an unavailable advisory source into a restore warning under
strict builds.

Run the check with:

```powershell
dotnet run --project validation/wave39/040/BuildIntegrity.Check.csproj `
  -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39 / 040 build-integrity checks passed (... assertions; 24 solution projects, 50 isolated validators).
```

Passing this check confirms the static build matrix and runner wiring only. It
does not replace the strict product-solution build or the individual runtime
validators and does not establish a complete playable client-to-M2 stack.
