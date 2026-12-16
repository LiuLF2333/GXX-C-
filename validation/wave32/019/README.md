# Wave 32 / 019 — ObjGuard patrol arithmetic parity

Compared `GameOfGeeM2/M2Engine/ObjGuard.pas` with `staged/M2Engine/ObjGuard.cs`, focusing on the migrated patrol-distance helper and existing target/attack rules.

`TMoveSuperGuard.Run` computes the maximum absolute coordinate difference, adds `Round(distance * 0.5)` to that integer, and uses the default Delphi overflow mode (`{$Q-}`). For full-range `Integer` inputs, subtraction, `Abs(Int32.MinValue)`, and the final addition therefore wrap unchecked. The C# helper previously used `Math.Abs`, which throws for `Int32.MinValue`, and a checked final addition. It now explicitly preserves the Delphi arithmetic behavior.

The focused validator checks ordinary distances, banker's rounding, `Int32.MinValue` absolute value, overflowing subtraction, and final-addition wrap. It also anchors the check to the two Delphi source expressions.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave32/019/ObjGuardPatrolBounds.Check.csproj --configuration Release -p:NuGetAudit=false
```
