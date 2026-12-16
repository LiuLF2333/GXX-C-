# Wave 32/023 — ObjAxeMon direction boundaries

Compared `M2Engine/ObjAxeMon.pas` and `staged/M2Engine/ObjAxeMon.cs`, focusing on `M2Share.GetNextDirection` as called by `TDualAxeMonster.FlyAxeAttack`.

The `M2Engine/M2Server.cfg` compiler settings explicitly disable overflow and range checks (`-$Q-`, `-$R-`). Delphi `Integer` subtraction and `target +/- 1` bounds therefore wrap at 32 bits, and `Abs(Int32.MinValue)` remains negative with overflow checks disabled. The C# port previously used `Math.Sign` on a potentially overflowing subtraction and `Math.Abs(int)`, which can choose the wrong direction or throw for extreme inputs.

The helper now uses ordered comparisons for signs and explicit unchecked 32-bit arithmetic for the Delphi bounds and absolute-value edge. The release validator checks all eight ordinary directions, nine explicit extreme-value cases, and a 28,561-case grid against a literal model of the Delphi routine.

Run from `CSharpPort` with:

```powershell
dotnet run --configuration Release --project validation/wave32/023/AxeDirectionBoundary.Check.csproj
```
