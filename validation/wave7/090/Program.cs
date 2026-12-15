using GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

var target = new ReloadTarget();
var sender = new object();
TcpServerListReadListClick.Invoke(sender, target);
Check(target.Calls == 1, "click forwards exactly one call to the list data object's reload entry");
Check(target.LastThread == Environment.CurrentManagedThreadId, "reload is synchronous on the click thread");

// The Delphi event ignores Sender and does not check F0454 for nil before dereferencing it.
TcpServerListReadListClick.Invoke(null, target);
Check(target.Calls == 2, "null sender is ignored");

var expected = new InvalidOperationException("reload failed");
var throwing = new ReloadTarget { Failure = expected };
try
{
    TcpServerListReadListClick.Invoke(new object(), throwing);
    throw new InvalidOperationException("reload exception was swallowed");
}
catch (InvalidOperationException actual) when (ReferenceEquals(actual, expected))
{
}
Check(throwing.Calls == 1, "target exception propagates after the single call");

try
{
    TcpServerListReadListClick.Invoke(null, null!);
    throw new InvalidOperationException("nil Delphi target was silently accepted");
}
catch (NullReferenceException)
{
}

Console.WriteLine("Wave7 TcpListServer btnReadListClick checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ReloadTarget : ITcpServerListReloadTarget
{
    public int Calls { get; private set; }
    public int LastThread { get; private set; }
    public Exception? Failure { get; init; }
    public void Method6BE5F8()
    {
        Calls++;
        LastThread = Environment.CurrentManagedThreadId;
        if (Failure is not null) throw Failure;
    }
}
