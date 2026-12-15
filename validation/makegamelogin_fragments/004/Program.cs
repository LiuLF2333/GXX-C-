using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { Value = 17 };
var ignoredSender = new object();
TFrmClientConfigDlg_seHumManuallyCustomHit1Change.Handle(host, ignoredSender);
Check(host.Writes.SequenceEqual([(0, 17)]), "The handler must assign Value to global array element zero and ignore Sender.");

host.Writes.Clear();
host.Value = -123;
TFrmClientConfigDlg_seHumManuallyCustomHit1Change.Handle(host);
Check(host.Writes.SequenceEqual([(0, -123)]), "The handler must pass signed Int32 values through unchanged.");

host.Writes.Clear();
host.Value = int.MaxValue;
TFrmClientConfigDlg_seHumManuallyCustomHit1Change.Handle(host);
Check(host.Writes.SequenceEqual([(0, int.MaxValue)]), "The handler must not clamp or narrow the spin value.");

bool nullHostRejected = false;
try { TFrmClientConfigDlg_seHumManuallyCustomHit1Change.Handle(null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "A missing host adapter should fail explicitly.");

Console.WriteLine("OK: slot zero assignment, sender ignored, and unmodified Int32 values verified.");

sealed class FakeHost : IHumManuallyCustomHit1Host
{
    public int Value { get; set; }
    public List<(int Index, int Value)> Writes { get; } = [];
    public int SeHumManuallyCustomHit1Value => Value;
    public void SetHumManuallyCustomHit(int index, int value) => Writes.Add((index, value));
}
