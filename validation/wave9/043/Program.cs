using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmInterval.pas"), Encoding.UTF8);
Check(source.Contains("Value := StrToIntDef(grdInterval.Cells[1, I + 1], 0);", StringComparison.Ordinal),
    "the Delphi interval handler uses StrToIntDef with a zero fallback");
Check(source.Contains("if Value <= 0 then", StringComparison.Ordinal),
    "the interval handler rejects parsed values less than or equal to zero");

Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("250") == 250,
    "decimal interval parses unchanged");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("$10") == 16,
    "Delphi dollar-prefixed hexadecimal interval is accepted");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("  +$2A") == 42,
    "Delphi leading spaces and positive sign are accepted for hexadecimal input");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("-$10") == -16,
    "signed hexadecimal conversion is retained before the positive-value check");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("$FFFFFFFF") == -1
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("$80000000") == int.MinValue
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("-$FFFFFFFF") == 1,
    "Delphi hexadecimal input uses the full 32-bit signed bit pattern before applying sign");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("x10") == 16
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("0x10") == 16,
    "Delphi accepts x and 0x hexadecimal prefixes");
Check(!Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("0")
    && !Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("-$1")
    && !Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("$FFFFFFFF"),
    "zero and negative parsed values are rejected by the handler");
Check(!Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("bad")
    && !Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("$100000000"),
    "malformed and overflowing values use StrToIntDef's zero fallback and are rejected");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("++12") == 0
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("+-12") == 0
    && !Wave9_043_IntervalCellParsingPolicy.IsAcceptedRow("++12"),
    "Delphi rejects doubled signs instead of accepting a second sign as the digits");
Check(Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("10 ") == 0
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero("\t10") == 0
    && Wave9_043_IntervalCellParsingPolicy.ParseStrToIntDefZero(" 10") == 10,
    "Delphi accepts leading ASCII space but rejects trailing space and leading tab");

var host = new FakeIntervalHost();
var editor = new SpeedIntervalEditor(IntervalActionMode.Hit, host);
string?[] rows = Enumerable.Repeat<string?>("1", SpeedIntervalEditor.IntervalCount).ToArray();
rows[0] = "$10";
Check(editor.TryApply(rows, out int invalidRow) && invalidRow == -1,
    "production SpeedIntervalEditor accepts Delphi hexadecimal row input");
Check(host.Values[0] == 16, "production interval editor stores parsed hexadecimal value");

Console.WriteLine("Wave9/043 interval StrToIntDef compatibility checks passed.");

sealed class FakeIntervalHost : IIntervalSettingsHost
{
    public ushort[] Values { get; } = new ushort[SpeedIntervalEditor.IntervalCount];
    public ushort[] ReadIntervals(IntervalActionMode mode) => Values.ToArray();
    public void SetInterval(IntervalActionMode mode, int index, ushort value) => Values[index] = value;
    public bool ReadSendToClient(IntervalActionMode mode) => false;
    public void SetSendToClient(IntervalActionMode mode, bool enabled) { }
    public void SaveIntervalFile(string fileName, IReadOnlyList<(int Speed, ushort Interval)> values) { }
    public void SaveSendToClientSetting(string section, bool enabled) { }
    public void RebuildSendToClientSpeedIntervalsText() { }
    public void ShowError(string message) => throw new InvalidOperationException(message);
}
