# Wave 34 / 001 — ItmUnit arithmetic boundary

Reviewed the implemented item-affix generation and standard-item projection slice in `staged/M2Engine/ItmUnit.cs` against `M2Engine/ItmUnit.pas`, `M2Share.pas`, `Common/Grobal2.pas`, and the M2Server compiler flags.

The review found two Int32 edge differences in `GetItemAddValue`. Delphi promotes the MAC2 adjustment through `LongWord` before capping it at `High(Integer)`. The C# zero-baseline branch previously performed signed `int` addition, and the negative branch used `Math.Abs`, which throws for `Int32.MinValue`. The C# code now uses the same unsigned capped-add path and explicit unchecked subtraction/promotion. New-affix assignment now makes Delphi's unchecked narrowing to the packed `Word` field explicit.

The focused Release test enables C# overflow checks. It covers a zero MAC2 baseline with a large positive affix, the `Int32.MinValue` absolute-value edge, ordinary negative MAC2 correction, and new-affix narrowing beyond `UInt16.MaxValue`. Source anchors verify the Delphi expression, packed field width, and `$Q-`/`$R-` build settings.

A temporary Delphi Win32 expression probe compiled with the installed dcc32 37.0 independently returned `2147483658` for `LongWord(10) + Abs(Int32.MinValue)` and `2147483657` for `LongWord(10) + High(Integer)`. The temporary probe did not require or modify project units.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave34/001/ItmUnitUncheckedArithmetic.Check.csproj -c Release -p:NuGetAudit=false
```

The C# type is a managed projection, not the packed `TUserItem` or `TStdItem` record. This review covers the exposed random-upgrade and item-add-value methods only. It does not claim that the remaining helpers and runtime host dependencies in the 1,342-line Delphi unit have been migrated or integrated.
