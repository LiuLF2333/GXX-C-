# Wave 32 / 022 — ObjSmartMon inherited-percentage rounding

Reviewed `GameOfGeeM2/M2Engine/ObjSmartMon.pas` against `CSharpPort/staged/M2Engine/ObjSmartMon.cs`, focusing on the existing `TCopyMonAbilityRules.ApplyInheritedPercent` slice and the active `TCopyMon.RecalcAbilitys_Add` expressions.

The Delphi project targets Win32, where the expression is evaluated as `Extended` before `Round`. The C# implementation previously used binary64, which moved `7 / 100 * 150` above its halfway result. A purely exact-rational calculation also misses an x87 intermediate-rounding case: `810 / 100 * 945` becomes slightly greater than 7654.5 in 80-bit arithmetic and rounds to 7655. The C# helper now rounds each division/multiplication result to a 64-bit-significand binary80 representation, then performs nearest-even conversion. The subsequent unchecked narrowing to the modeled `Int32` and `UInt32` fields remains unchanged.

The focused Release validator covers `7×150%`, `577×550%`, the `810×945%` intermediate-rounding boundary, signed and unsigned stat fields, unchecked narrowing, and verifies the corresponding active Delphi source expression.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave32/022/ObjSmartMonInheritedPercent.Check.csproj --configuration Release -p:NuGetAudit=false
```

The helper models the separate Win32 Extended divide and multiply operations used by the active inherited-percentage expressions.
