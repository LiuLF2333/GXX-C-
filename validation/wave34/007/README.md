# Wave 34 / 007 — UsrEngn range arithmetic

Compared `UserEngine.GetMapOfRangeHumanCount` in `staged/M2Engine/UsrEngn.cs` with `TUserEngine.GetMapOfRangeHumanCount` in `M2Engine/UsrEngn.pas`.

The Delphi routine subtracts `Integer` coordinates, applies `Abs`, and compares both axes with a strict `< nRange` condition. The M2 server project disables integer overflow checking with `-$Q-`. Under that mode, subtraction can wrap to `Int32.MinValue`, and `Abs(Int32.MinValue)` retains the same negative bit pattern. The C# implementation previously called `Math.Abs(int)`, which throws for that input. The migrated helper now explicitly preserves unchecked subtraction and the Delphi minimum-value `Abs` result.

The isolated checked Release project anchors the assertions to the Pascal expression and project setting. It exercises minimum-value coordinates, subtraction wrapping, zero and negative ranges, and the map filter without loading game services or data.

```powershell
dotnet run --project validation/wave34/007/UsrEngnRangeArithmetic.Check.csproj -c Release -p:NuGetAudit=false
```

This review covers one arithmetic edge in the `UsrEngn` C# slice. The staged file remains a small policy/index slice of the much larger Delphi user-engine coordinator, and this check does not claim module-level migration completeness.
