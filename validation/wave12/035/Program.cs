using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateShare.pas"));
Match initial = Regex.Match(pas,
    @"InitActionIntervals\s*:\s*array\s*\[\s*TAntiPlugActionMode\s*\]\s+of\s+Word\s*=\s*\((?<values>.*?)\);",
    RegexOptions.Singleline | RegexOptions.CultureInvariant);
Check(initial.Success, "Delphi source declares InitActionIntervals indexed by TAntiPlugActionMode");
uint[] expected = Regex.Matches(initial.Groups["values"].Value, @"\b\d+\b")
    .Select(match => uint.Parse(match.Value))
    .ToArray();

Check(expected.Length == Enum.GetValues<GateShare.AntiPlugActionMode>().Length,
    "Delphi initializer supplies one value per action mode");
Check(Regex.IsMatch(pas,
        @"for\s+ActionMode\s*:=\s*Low\(TAntiPlugActionMode\)\s+to\s+High\(TAntiPlugActionMode\)\s+do\s+begin(?:(?!end;).)*?for\s+I\s*:=\s*0\s+to\s+SPEED_INTERVALS_COUNT\s*-\s*1\s+do\s+g_wActionSpeedIntervals\[ActionMode\]\[I\]\s*:=\s*InitActionIntervals\[ActionMode\]",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
    "Delphi initializes every interval slot for every action mode");

GateShare.InitIntervals();
Check(GateShare.ActionSpeedIntervals.Length == expected.Length, "managed table has one row per Delphi action mode");
for (int mode = 0; mode < expected.Length; mode++)
{
    ushort[] row = GateShare.ActionSpeedIntervals[mode];
    Check(row.Length == GateShare.SPEED_INTERVALS_COUNT, $"mode {mode} has the full interval count");
    Check(row.All(value => value == expected[mode]), $"mode {mode} fills all slots with the Delphi default");
}

GateShare.ActionSpeedIntervals[0][17] = 99;
GateShare.InitIntervals();
Check(GateShare.ActionSpeedIntervals[0][17] == expected[0], "reinitialization restores mutated slots");

Console.WriteLine("Wave12/035 GateShare interval state/source-contract checks passed.");
