using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var sender = new DisposableProbe();
TFrmJSYDesign_FormDestroy.Execute(sender);
Check(sender.DisposeCount == 0, "the Delphi nullsub must not dispose Sender");
Check(sender.TouchCount == 0, "the Delphi nullsub must not inspect or mutate Sender");

TFrmJSYDesign_FormDestroy.Execute(null);
TFrmJSYDesign_FormDestroy.Execute(new object());

Console.WriteLine("MakeGameLogin fragment 115 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class DisposableProbe : IDisposable
{
    public int DisposeCount { get; private set; }
    public int TouchCount { get; private set; }
    public void Dispose() => DisposeCount++;
    public void Touch() => TouchCount++;
}
