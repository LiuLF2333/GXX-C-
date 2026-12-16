# Wave 33 / 028 — MagicAC arithmetic boundaries

Reviewed `uMagicACUtils.pas` and the `MagicACArithmetic` portion of `staged/M2Engine/uMagicACUtils.cs`. The existing Wave 6 and Wave 13 checks cover `TMagicACList` defaults, duplicate IDs, sorting, lookup, nil-string normalization, and the sticky sorted flag. The additional check focuses on the arithmetic consumed by `ObjBase.GetHitStruckDamage`.

The Delphi expression is `n14 := n14 - Round(n14 * MagicACInfo.btHum / 100)`. Under the M2Server unchecked integer mode, the integer multiplication wraps before `/ 100` promotes the value to a real number. Delphi `Round` uses nearest-even, and the final Integer subtraction wraps. `MagicACArithmetic.ApplyArmorBreak` explicitly preserves these operations. No production change was required.

The focused Release check anchors the formula to `ObjBase.pas`, tests signed tie cases and Int32 boundaries, exhaustively checks every signed 32-bit integer product whose division by 100 lands exactly on a half, and compares 100,000 seeded armor/rate pairs against an exact integer-rational reference. It is built with C# overflow checking enabled.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave33/028/MagicACArithmetic.Check.csproj --configuration Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
```

The arithmetic check passed. The existing `validation/wave13/manifest_068/Manifest068.Check.csproj`, `validation/wave9/013/Wave9_013.Check.csproj`, and Wave 6 MagicAC differential check also passed.
