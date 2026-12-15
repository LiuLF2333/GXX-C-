using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new FakeHost();
host.Values[3] = -314;
TFrmClientConfigDlg_seHumManuallyCustomHit4Change.Handle(host, new object());
Check(host.Writes.SequenceEqual([(3, -314)]), "handler copies the fourth spin's current integer value directly to slot 3");

host.Value = int.MinValue;
TFrmClientConfigDlg_seHumManuallyCustomHit4Change.Handle(host);
Check(host.Values[3] == int.MinValue, "signed integer value is forwarded without clamping or conversion");
Check(host.Writes.Count == 2 && host.Writes[^1] == (3, int.MinValue), "each event writes even when no other UI state changed");

var nullRejected = false;
try { TFrmClientConfigDlg_seHumManuallyCustomHit4Change.Handle(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "C# adapter rejects a missing host");

Console.WriteLine("MakeGameLogin fragment 007 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeHost : IHumManuallyCustomHit4Host
{
    public int[] Values { get; } = new int[5];
    public List<(int Index, int Value)> Writes { get; } = [];
    public int Value { get => Values[3]; set => Values[3] = value; }
    public int SeHumManuallyCustomHit4Value => Value;
    public void SetHumManuallyCustomHit(int index, int value)
    {
        Writes.Add((index, value));
        Values[index] = value;
    }
}
