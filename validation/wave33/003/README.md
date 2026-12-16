# Wave 33 / 003 — ObjRobot autorun slice audit

Compared `M2Engine/ObjRobot.pas` with `staged/M2Engine/ObjRobot.cs` and its `RobotAutoRun` helper.

The reviewed slice preserves the source's seven-field `#AUTORUN NPC` parsing, case-insensitive command matching, first-character semicolon comments, `StrToIntDef` fallback for the interval value, unsigned tick subtraction, strict `elapsed > interval` boundary, and `RUNONDAY` / `RUNONWEEK` latch reset behavior. `RUNONHOUR`, `RUNONMIN`, and `RUNONSEC` remain no-ops, as in the Delphi methods. The existing isolated tests cover hexadecimal and malformed integer parameters, tick rollover, schedule boundaries, weekday numbering, host gating, and script-goto reset behavior.

No source-backed behavioral correction was justified in this slice. The C# code remains a parser and scheduling policy. It does not replace Delphi's `TRobotObject` lifecycle, robot manager, script-file I/O, or production host integration. `RunIfDue` also takes one tick sample per call, while Delphi reads the tick at multiple points in the decision path. This only changes behavior if the clock crosses a scheduling threshold during that short method execution and remains an integration-boundary timing detail.

Release checks passed:

```powershell
dotnet run --project validation/port_058/Port058.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave9/075/Wave9_075.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_063/Manifest063.Check.csproj --configuration Release -p:NuGetAudit=false
```
