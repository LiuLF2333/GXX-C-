using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave9_075_RobotStrToIntDefPolicy.Parse("$10", 1) == 16, "Delphi '$' hexadecimal integer");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("  $2A", 1) == 42, "leading whitespace and hexadecimal integer");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("-12", 1) == -12, "signed decimal integer");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("++12", 1) == 1
    && Wave9_075_RobotStrToIntDefPolicy.Parse("+-12", 1) == 1,
    "Delphi rejects doubled signs and returns the StrToIntDef fallback");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("0$2A", 1) == 1
    && Wave9_075_RobotStrToIntDefPolicy.Parse("0x2A", 1) == 42
    && Wave9_075_RobotStrToIntDefPolicy.Parse("x2A", 1) == 42,
    "Delphi hexadecimal prefixes and invalid zero-dollar form");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("-$10", 1) == -16, "signed hexadecimal integer");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("$", 1) == 1, "empty hexadecimal uses default");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("999999999999", 1) == 1, "overflowing decimal uses default");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse(" 10", 1) == 10
    && Wave9_075_RobotStrToIntDefPolicy.Parse("10 ", 1) == 1
    && Wave9_075_RobotStrToIntDefPolicy.Parse("\t10", 1) == 1,
    "Delphi leading-space allowance and trailing-space/tab rejection");
Check(Wave9_075_RobotStrToIntDefPolicy.Parse("$7FFFFFFF", 1) == int.MaxValue
    && Wave9_075_RobotStrToIntDefPolicy.Parse("$80000000", 1) == int.MinValue
    && Wave9_075_RobotStrToIntDefPolicy.Parse("$FFFFFFFF", 1) == -1
    && Wave9_075_RobotStrToIntDefPolicy.Parse("$100000000", 1) == 1,
    "signed 32-bit hex boundary and overflow behavior");

Check(RobotAutoRun.TryParseLine("#AUTORUN NPC SEC $10 label", 100, out RobotAutoRunInfo? currentPort),
    "source robot definition parses");
Check(currentPort!.NumericParam1 == 16,
    "production robot parser applies Delphi hexadecimal conversion");
RobotAutoRunInfo hexInterval = RobotAutoRun.Evaluate(currentPort with { Param2 = "hex-target" },
    16_101, DateTime.UnixEpoch, 1, true, true, out bool hexDue);
Check(hexDue && hexInterval.RunTick == 16_101,
    "production robot handler schedules the hexadecimal interval as sixteen seconds");
Check(RobotAutoRun.TryParseLine("#AUTORUN NPC SEC 15 label", 100, out RobotAutoRunInfo? decimalInterval)
    && decimalInterval!.NumericParam1 == 15,
    "production robot parser preserves decimal intervals");
Check(RobotAutoRun.TryParseLine("#AUTORUN NPC SEC nope label", 100, out RobotAutoRunInfo? invalidInterval)
    && invalidInterval!.NumericParam1 == 1,
    "production robot parser applies StrToIntDef default to invalid input");
Check(RobotAutoRun.TryParseLine("#AUTORUN NPC SEC ++12 label", 100, out RobotAutoRunInfo? doubledSignInterval)
    && doubledSignInterval!.NumericParam1 == 1,
    "production robot parser rejects a doubled-sign interval and applies its fallback");

string delphiSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjRobot.pas"));
Check(delphiSource.Contains("AutoRunInfo.nParam1 := StrToIntDef(sParam1, 1)", StringComparison.Ordinal),
    "Delphi source applies StrToIntDef to the robot interval parameter");
Console.WriteLine("Wave9/075 robot StrToIntDef checks passed.");
