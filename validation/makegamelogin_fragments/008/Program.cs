using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new FakeHost { SeHumManuallyCustomHit5Value = 73 };
TFrmClientConfigDlg_seHumManuallyCustomHit5Change.Handle(host, sender: new object());
Check(host.LastIndex == 4 && host.LastValue == 73, "handler writes fifth spin value to array slot four");
Check(host.WriteCount == 1, "one direct write");

host.SeHumManuallyCustomHit5Value = int.MinValue;
TFrmClientConfigDlg_seHumManuallyCustomHit5Change.Handle(host);
Check(host.LastIndex == 4 && host.LastValue == int.MinValue && host.WriteCount == 2,
    "handler preserves source value without extra validation or clamping");

try
{
    TFrmClientConfigDlg_seHumManuallyCustomHit5Change.Handle(null!);
    throw new InvalidOperationException("Null host should be rejected at the adapter boundary.");
}
catch (ArgumentNullException) { }

Console.WriteLine("Fragment 008 behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IHumManuallyCustomHit5Host
{
    public int SeHumManuallyCustomHit5Value { get; set; }
    public int LastIndex { get; private set; } = -1;
    public int LastValue { get; private set; }
    public int WriteCount { get; private set; }

    public void SetHumManuallyCustomHit(int index, int value)
    {
        LastIndex = index;
        LastValue = value;
        WriteCount++;
    }
}
