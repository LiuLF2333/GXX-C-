# Wave 37 / 006 — ObjRobot tick-sampling audit

Compared `M2Engine/ObjRobot.pas`, its `HUtil32.GetValidStr3` declarations, and `staged/M2Engine/ObjRobot.cs` with the focused scheduler checks in this directory.

The scheduler previously sampled `TickCount` once in `RunIfDue` and reused that value for the outer autorun gate, the interval threshold, and the new `RunTick`. Delphi `TRobotObject.AutoRun` reads `MyGetTickCount` separately at each of those points. If the interval expires between the outer gate and the interval-specific test, Delphi can run the label jump while the C# implementation would defer it. The C# runtime path now preserves those three conditional samples. The pure `Evaluate` API remains deterministic and reuses its supplied tick value.

`RUNONHOUR`, `RUNONMIN`, and `RUNONSEC` remain no-ops because the corresponding Delphi methods are empty. Existing date parsing, latches, strict interval comparisons, and unsigned wraparound behavior are unchanged.

Validation is isolated to `RobotAutoRun` plus its integer-conversion policy. The sequence clock in `Program.cs` is a test input for scheduler timing, not an implementation of `TRobotObject`, script execution, or the global robot manager. This check does not load the full M2 engine or native dependencies.

Release check passed:

```powershell
dotnet run --project validation/wave37/006/Wave37_006.Check.csproj --configuration Release -p:NuGetAudit=false
```
