# Wave 35 / 029 — StruckDamageAbsorb independent arithmetic review

Independently reviewed `M2Engine/StruckDamageAbsorbUtils.pas` against `staged/M2Engine/StruckDamageAbsorbUtils.cs`, focusing on the damage-reduction calculation. The existing ordering, wildcard fallback, probability threshold, clamping, and unchecked 32-bit result subtraction follow the corresponding source expressions in the reviewed paths.

The M2Server build configuration disables integer overflow checks (`M2Server.cfg` contains `-$Q-`). Its Win32 floating-point defaults are left unchanged by the M2Engine sources inspected for this task. A temporary Delphi 37.0 Win32 probe found a reproducible rounding boundary for large positive `Integer` damage values. For example, Delphi evaluates `Round(2147483642 / 100 * 25)` as `536870910`, using nearest-even at the exact `536870910.5` intermediate. The staged C# expression `Math.Round(2147483642 / 100.0 * 25, MidpointRounding.ToEven)` sees `536870910.50000006` and returns `536870911` because its binary64 division/multiplication differs from Win32 Delphi's x87 `Extended` intermediates.

I informed the Wave 35/023 owner, who owns this production unit, about the discrepancy and requested a focused regression. This task made no production-code changes to avoid concurrent edits. The existing Release checks passed:

```powershell
dotnet run --project validation/struck_damage_absorb/StruckDamageAbsorb.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/082/StruckDamageExpiryPolicy.Check.csproj -c Release -p:NuGetAudit=false
```

Follow-up status: Wave 35/023 implemented the Win32 `Extended` intermediate rounding behavior and added a checked Release validator using 100,000 Delphi-probed signed input combinations. That focused validator and the related arithmetic regression checks pass. The original review finding is resolved within this helper slice. This does not establish full M2Server runtime integration or protocol-level gameplay equivalence.
