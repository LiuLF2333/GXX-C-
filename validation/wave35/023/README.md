# Wave 35 / 023 — StruckDamageAbsorb Win32 rounding

Compared `TStruckDamageAbsorbMgr.GetStruckDamage` in `M2Engine/StruckDamageAbsorbUtils.pas` with the staged managed implementation.

The Delphi project targets Win32, uses the x87 `Extended` intermediate for `nDamage / 100 * AbsorbDamageValue`, and builds with integer overflow checks disabled. Delphi's final `Round` uses nearest-even rounding. The former C# implementation evaluated the expression in `double`. A temporary Delphi 37.0 Win32 probe returned `536870910` for `Round(2147483642 / 100 * 25)` and `536870906` for `Round(2147483626 / 100 * 25)`. Binary64 evaluates the first input as `536870910.50000006`, which rounds upward and changes the remaining damage by one.

An exact rational calculation alone is insufficient for all inputs because Delphi rounds its intermediate division and multiplication separately at Win32 `Extended` precision. The C# policy now simulates each 64-bit-significand rounding step and applies Delphi's final nearest-even `Round` before the existing unchecked subtraction and zero clamp. Temporary Delphi probes reproduced selected midpoint cases and a deterministic checksum over 100,000 signed damage/percentage inputs, which the focused checked Release validator matches. The validator also anchors the source expression and M2Server `$Q-` setting. It does not load a game host or contact services.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/023/StruckDamageAbsorbExtendedRound.Check.csproj -c Release -p:NuGetAudit=false
```

This fixes the damage-rounding arithmetic within the existing slice. The random-number source and ANSI name-comparison behavior remain injectable host boundaries documented on the staged manager.
