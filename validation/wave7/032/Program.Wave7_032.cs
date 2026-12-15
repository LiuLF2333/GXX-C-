using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var invoker = new ModalInvoker { Result = false };
Wave7_032_SafeFilterMenuClick.OnClick(null, invoker);
Check(invoker.Calls == 1, "invokes SafeFilter exactly once and ignores its result");

invoker.Throw = true;
try { Wave7_032_SafeFilterMenuClick.OnClick(new object(), invoker); throw new Exception("expected modal failure"); }
catch (InvalidOperationException ex) when (ex.Message == "modal") { }
Check(invoker.Calls == 2, "modal failure propagates after one invocation");
Console.WriteLine("Wave7/032 menu checks passed.");

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

sealed class ModalInvoker : ISafeFilterModalInvoker
{
    public int Calls { get; private set; }
    public bool Result { get; set; }
    public bool Throw { get; set; }
    public bool InvokeSafeFilterModal()
    {
        Calls++;
        if (Throw) throw new InvalidOperationException("modal");
        return Result;
    }
}
