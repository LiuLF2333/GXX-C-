using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

Application.EnableVisualStyles();
var host = new FakeHost();
var editor = new SpeedIntervalEditor(IntervalActionMode.WalkToHit, host);
Assert(editor.Info.Caption == "走路到攻击间隔设置", "transition caption");
Assert(editor.Info.ShowClientSync, "transition mode shows client sync");
Assert(editor.SendToClient, "reads sync flag");
var rows = editor.CreateRows();
Assert(rows.Count == 401 && rows[0].Speed == -200 && rows[200].Speed == 0 && rows[400].Speed == 200, "speed range");
Assert(rows[0].SpeedLabel == "-200" && rows[200].SpeedLabel == "+0" && rows[400].SpeedLabel == "+200", "speed labels");
Assert(rows[200].Interval == 700, "intervals loaded");

Assert(!SpeedIntervalEditor.TryCreateBatch(0, 2, out _), "zero base interval rejected");
Assert(SpeedIntervalEditor.TryCreateBatch(100, 3, out var batch), "batch accepted");
Assert(batch[0] == 700 && batch[200] == 100 && batch[400] == 5, "batch formula and floor");
Assert(SpeedIntervalEditor.TryCreateBatch(1000, -3, out var negativeBatch), "negative batch decrement accepted");
Assert(negativeBatch[0] == 400 && negativeBatch[200] == 1000 && negativeBatch[400] == 1600,
    "negative batch decrement follows the Delphi formula");
Assert(SpeedIntervalEditor.TryCreateBatch(int.MaxValue, int.MaxValue, out var hugeBatch), "large batch accepted");
int expectedWrappedStart = Math.Max(5, unchecked(int.MaxValue - int.MaxValue * -200));
int expectedWrappedEnd = Math.Max(5, unchecked(int.MaxValue - int.MaxValue * 200));
Assert(hugeBatch[0] == expectedWrappedStart && hugeBatch[400] == expectedWrappedEnd, "batch arithmetic keeps Delphi unchecked overflow semantics");

var values = Enumerable.Repeat<string?>("250", 401).ToArray();
values[0] = "70000"; // Delphi Word assignment narrows when range checking is disabled.
Assert(editor.TryApply(values, out int invalid) && invalid == -1, "valid settings apply");
Assert(host.Intervals[(int)IntervalActionMode.WalkToHit][0] == unchecked((ushort)70000), "Word narrowing");
Assert(host.SavedFile == "WalkToHitIntervals.ini" && host.SavedIntervals.Count == 401, "interval INI file written");
Assert(host.SavedIntervals[0] == (-200, unchecked((ushort)70000)) && host.SavedIntervals[200] == (0, 250), "speed keys preserve signed range");
Assert(host.SendToClient[(int)IntervalActionMode.WalkToHit] && host.SavedSection == "WalkToHit", "client sync flag and section saved");
Assert(host.RebuildCount == 1, "client interval payload rebuilt");

var invalidValues = Enumerable.Repeat<string?>("30", 401).ToArray();
invalidValues[4] = "bad";
Assert(!editor.TryApply(invalidValues, out invalid) && invalid == 4, "bad row reports index");
Assert(host.Intervals[(int)IntervalActionMode.WalkToHit][3] == 30, "valid values before bad row retain Delphi partial mutation");
Assert(host.ErrorMessages.Last() == SpeedIntervalEditor.InvalidIntervalMessage, "validation message");
Assert(host.RebuildCount == 1, "failed validation skips persistence and rebuild");

var basicMode = new SpeedIntervalEditor(IntervalActionMode.Hit, host);
Assert(!basicMode.Info.ShowClientSync, "basic action hides sync checkbox");
var basicValues = Enumerable.Repeat<string?>("40", 401).ToArray();
Assert(basicMode.TryApply(basicValues, out _), "basic mode applies");
Assert(host.SavedFile == "HitIntervals.ini" && host.RebuildCount == 2, "basic mode file and rebuild");
Assert(host.SavedSection == "WalkToHit", "basic mode does not persist sync flag");
Assert(!SpeedIntervalEditor.TryGetModeInfo(IntervalActionMode.Turn, out _), "non-interval action rejected");

using (var form = new TFrmInterval(IntervalActionMode.Hit, host))
{
    Assert(form.AcceptButton is null, "Delphi DFM does not assign a default Enter button");
    Control[] controls = FindControls(form).ToArray();
    var numericInputs = controls.OfType<NumericUpDown>().ToArray();
    NumericUpDown decrement = numericInputs.Single(control => control.Minimum == int.MinValue);
    Assert(decrement.Maximum == int.MaxValue, "batch decrement keeps Delphi's signed Integer range");
    decrement.Value = -3;
    Assert(decrement.Value == -3, "batch decrement input accepts a negative step");

    NumericUpDown speedAtZero = numericInputs.Single(control => control.Minimum == 0 && control.Maximum == int.MaxValue);
    speedAtZero.Value = 1000;
    DataGridView grid = controls.OfType<DataGridView>().Single();
    typeof(TFrmInterval).GetMethod("ApplyBatch", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, null);
    Assert(Convert.ToString(grid.Rows[1].Cells[1].Value) == "400" &&
           Convert.ToString(grid.Rows[401].Cells[1].Value) == "1600",
        "form batch action applies a negative decrement across the full speed range");
}

Console.WriteLine("Port021 interval settings smoke checks passed.");

static IEnumerable<Control> FindControls(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        yield return child;
        foreach (Control descendant in FindControls(child)) yield return descendant;
    }
}

static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Assertion failed: {label}");
}

sealed class FakeHost : IIntervalSettingsHost
{
    public ushort[][] Intervals { get; } = Enumerable.Range(0, 27).Select(_ => Enumerable.Repeat((ushort)700, 401).ToArray()).ToArray();
    public bool[] SendToClient { get; } = Enumerable.Range(0, 27).Select(_ => true).ToArray();
    public string? SavedFile { get; private set; }
    public string? SavedSection { get; private set; }
    public IReadOnlyList<(int Speed, ushort Interval)> SavedIntervals { get; private set; } = Array.Empty<(int, ushort)>();
    public int RebuildCount { get; private set; }
    public List<string> ErrorMessages { get; } = new();
    public ushort[] ReadIntervals(IntervalActionMode mode) => (ushort[])Intervals[(int)mode].Clone();
    public void SetInterval(IntervalActionMode mode, int index, ushort value) => Intervals[(int)mode][index] = value;
    public bool ReadSendToClient(IntervalActionMode mode) => SendToClient[(int)mode];
    public void SetSendToClient(IntervalActionMode mode, bool enabled) => SendToClient[(int)mode] = enabled;
    public void SaveIntervalFile(string fileName, IReadOnlyList<(int Speed, ushort Interval)> values)
    {
        SavedFile = fileName;
        SavedIntervals = values.ToArray();
    }
    public void SaveSendToClientSetting(string section, bool enabled) => SavedSection = section;
    public void RebuildSendToClientSpeedIntervalsText() => RebuildCount++;
    public void ShowError(string message) => ErrorMessages.Add(message);
}
