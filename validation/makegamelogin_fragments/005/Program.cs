using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var control = new SpinEditStub { CurrentValue = 73 };
var settings = new SettingsStub();
var handler = new TFrmClientConfigDlg_seHumManuallyCustomHit2Change(control, settings);
var sender = new object();
handler.OnChange(sender);
Require(control.ReadCount == 1, "read the spin edit value once");
Require(settings.Writes.Count == 1, "perform exactly one global update");
Require(settings.Writes[0] == (1, 73), "write value to global array element 1");

// No clamping/normalization is performed by this handler. The DFM control applies its own UI range.
control.CurrentValue = -17;
handler.OnChange(null);
Require(settings.Writes.Count == 2 && settings.Writes[1] == (1, -17), "preserve direct assignment semantics");
Require(control.ReadCount == 2, "each event reads the control once");
Console.WriteLine("MGL fragment 005 behavior checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class SpinEditStub : ISpinEditValueSource
{
    public int CurrentValue { get; set; }
    public int ReadCount { get; private set; }
    public int Value { get { ReadCount++; return CurrentValue; } }
}

sealed class SettingsStub : IHumManuallyCustomHitSettings
{
    public List<(int Index, int Value)> Writes { get; } = [];
    public void SetValue(int index, int value) => Writes.Add((index, value));
}
