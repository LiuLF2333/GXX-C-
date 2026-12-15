using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { Value = 23 };
TFrmClientConfigDlg_seHumManuallyCustomHit3Change.Handle(host, new object());
Check(host.Writes.SequenceEqual([(2, 23)]), "The handler assigns Value to global array element two and ignores Sender.");

host.Writes.Clear();
host.Value = -321;
TFrmClientConfigDlg_seHumManuallyCustomHit3Change.Handle(host);
Check(host.Writes.SequenceEqual([(2, -321)]), "Signed Int32 values pass through unchanged.");

host.Writes.Clear();
host.Value = int.MaxValue;
TFrmClientConfigDlg_seHumManuallyCustomHit3Change.Handle(host);
Check(host.Writes.SequenceEqual([(2, int.MaxValue)]), "The handler does not clamp or narrow the spin value.");

bool nullHostRejected = false;
try { TFrmClientConfigDlg_seHumManuallyCustomHit3Change.Handle(null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "A missing host adapter fails explicitly.");

Console.WriteLine("OK: slot two assignment, sender ignored, and Int32 pass-through verified.");

sealed class FakeHost : IHumManuallyCustomHit3Host
{
    public int Value { get; set; }
    public List<(int Index, int Value)> Writes { get; } = [];
    public int SeHumManuallyCustomHit3Value => Value;
    public void SetHumManuallyCustomHit(int index, int value) => Writes.Add((index, value));
}
