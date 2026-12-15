using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

const uint tick = 0xFFFF_FFF0;
Check(!RobotAutoRun.TryParseLine("; comment", tick, out _), "semicolon comment");
Check(!RobotAutoRun.TryParseLine("#OTHER NPC DAY 1 label", tick, out _), "unrelated action");
Check(!RobotAutoRun.TryParseLine("#AUTORUN OTHER DAY 1 label", tick, out _), "unrelated command");
Check(RobotAutoRun.TryParseLine("  #autorun/Npc\tmin/5/label/extra", tick, out RobotAutoRunInfo? parsed), "case/delimiter parse");
Check(parsed is not null && parsed.Method == RobotAutoRunCommands.MinuteId && parsed.NumericParam1 == 5 &&
      parsed.Param2 == "label" && parsed.RunTick == tick && parsed.RunTimeLength == 0, "parsed field mapping");
Check(RobotAutoRun.TryParseLine("#AUTORUN NPC no-such-method broken label", 12, out RobotAutoRunInfo? unknown) &&
      unknown is not null && unknown.Method == 0 && unknown.NumericParam1 == 1, "unknown method defaults");

var script = RobotAutoRun.ParseScript(new[]
{
    ";x", "#AUTORUN NPC SEC 1 tick", " #AUTORUN NPC HOUR 2 hour", "#AUTORUN x SEC 1 nope"
}, 100);
Check(script.Count == 2 && script[0].Method == RobotAutoRunCommands.SecondId, "script valid-line filter");

RobotAutoRunInfo interval = parsed! with { Method = RobotAutoRunCommands.MinuteId, NumericParam1 = 1 };
interval = RobotAutoRun.Evaluate(interval, unchecked(tick + 60_001), DateTime.UnixEpoch, 1, true, true, out bool jump);
Check(jump && interval.RunTick == unchecked(tick + 60_001), "minute interval fires after threshold, including tick wrap");
RobotAutoRunInfo gated = interval with { RunTick = 42 };
gated = RobotAutoRun.Evaluate(gated, 99_999, DateTime.UnixEpoch, 1, false, true, out jump);
Check(!jump && gated.RunTick == 42, "missing robot NPC gates autorun");
gated = RobotAutoRun.Evaluate(gated, 99_999, DateTime.UnixEpoch, 1, true, false, out jump);
Check(!jump && gated.RunTick == 42, "missing environment gates autorun");
gated = RobotAutoRun.Evaluate(gated with { RunCommand = 1 }, 99_999, DateTime.UnixEpoch, 1, true, true, out jump);
Check(!jump && gated.RunTick == 42, "unsupported command is ignored");

var daily = new RobotAutoRunInfo { RunCommand = RobotAutoRunCommands.NpcLabelJumpId, Method = RobotAutoRunCommands.RunOnDayId, Param1 = "09:30", Param2 = "daily" };
daily = RobotAutoRun.Evaluate(daily, 1, new DateTime(2026, 12, 12, 9, 30, 0), 6, true, true, out jump);
Check(jump && daily.Status, "daily schedule jumps once");
daily = RobotAutoRun.Evaluate(daily, 2, new DateTime(2026, 12, 12, 9, 30, 1), 6, true, true, out jump);
Check(!jump && daily.Status, "daily schedule remains latched in same minute");
daily = RobotAutoRun.Evaluate(daily, 3, new DateTime(2026, 12, 12, 9, 31, 0), 6, true, true, out jump);
Check(!jump && !daily.Status, "daily schedule resets after minute changes");
var hexDaily = new RobotAutoRunInfo
{
    RunCommand = RobotAutoRunCommands.NpcLabelJumpId,
    Method = RobotAutoRunCommands.RunOnDayId,
    Param1 = "$9:30",
    Param2 = "hex-daily"
};
hexDaily = RobotAutoRun.Evaluate(hexDaily, 1, new DateTime(2026, 12, 12, 9, 30, 0), 6, true, true, out jump);
Check(jump && hexDaily.Status, "daily schedule parses Delphi hexadecimal hour");

var weekly = new RobotAutoRunInfo { RunCommand = RobotAutoRunCommands.NpcLabelJumpId, Method = RobotAutoRunCommands.RunOnWeekId, Param1 = "6:10:05", Param2 = "weekly" };
weekly = RobotAutoRun.Evaluate(weekly, 1, new DateTime(2026, 12, 12, 10, 5, 0), 6, true, true, out jump);
Check(jump && weekly.Status, "weekly schedule uses Delphi day-of-week and time");
weekly = RobotAutoRun.Evaluate(weekly, 2, new DateTime(2026, 12, 12, 10, 5, 0), 5, true, true, out jump);
Check(!jump && weekly.Status, "weekly schedule does not run on another weekday");
var hexWeekly = new RobotAutoRunInfo
{
    RunCommand = RobotAutoRunCommands.NpcLabelJumpId,
    Method = RobotAutoRunCommands.RunOnWeekId,
    Param1 = "6:$A:05",
    Param2 = "hex-weekly"
};
hexWeekly = RobotAutoRun.Evaluate(hexWeekly, 1, new DateTime(2026, 12, 12, 10, 5, 0), 6, true, true, out jump);
Check(jump && hexWeekly.Status, "weekly schedule parses Delphi hexadecimal hour");

var intentionallyEmpty = new RobotAutoRunInfo { RunCommand = RobotAutoRunCommands.NpcLabelJumpId, Method = RobotAutoRunCommands.RunOnHourId };
_ = RobotAutoRun.Evaluate(intentionallyEmpty, 100, DateTime.Now, 1, true, true, out jump);
Check(!jump, "Delphi RUNONHOUR method is a no-op");

var host = new TestRobotHost
{
    TickCount = 70_001,
    LocalNow = DateTime.UnixEpoch,
    DelphiDayOfWeek = 1,
    HasRobotNpc = true,
    HasEnvironment = true
};
var executed = RobotAutoRun.RunIfDue(interval with { RunTick = 0, Param2 = "target" }, host);
Check(executed.RunTick == host.TickCount && host.ResetCount == 1 && host.Label == "target" && !host.Force,
    "host resets script goto counter and performs non-forced label jump");

Console.WriteLine("ObjRobot autorun compatibility checks passed.");

sealed class TestRobotHost : IRobotAutoRunHost
{
    public uint TickCount { get; init; }
    public DateTime LocalNow { get; init; }
    public int DelphiDayOfWeek { get; init; }
    public bool HasRobotNpc { get; init; }
    public bool HasEnvironment { get; init; }
    public int ResetCount { get; private set; }
    public string? Label { get; private set; }
    public bool Force { get; private set; }
    public void ResetScriptGotoCount() => ResetCount++;
    public void GotoLabel(string label, bool force) { Label = label; Force = force; }
}
