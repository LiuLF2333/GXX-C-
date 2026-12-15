using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Assert(bool value, string name)
{
    if (!value) throw new Exception("Failed: " + name);
}

var thread = Environment.CurrentManagedThreadId;
var value = 0;
var call = AsyncCalls.AsyncCall(() =>
{
    Interlocked.Exchange(ref value, 41);
    return 42;
});
Assert(call.Sync() == 42, "Sync returns delegate result");
Assert(call.Finished(), "Finished after Sync");
Assert(call.ReturnValue() == 42, "ReturnValue after completion");
Assert(value == 41, "side effect ran");

var failed = AsyncCalls.AsyncCall<int>(_ => throw new InvalidOperationException("captured"), 1);
try
{
    failed.Sync();
    throw new Exception("exception did not propagate");
}
catch (InvalidOperationException ex) when (ex.Message == "captured") { }
Assert(failed.Sync() == 0 && failed.ReturnValue() == 0, "captured exception is consumed by the first Sync");

var uiThreadId = Environment.CurrentManagedThreadId;
AsyncCalls.CaptureMainThreadContext(new SynchronizationContext());
var invokedOnUiThread = 0;
var uiInvoke = AsyncCalls.VclInvoke(() => invokedOnUiThread = Environment.CurrentManagedThreadId);
Assert(invokedOnUiThread == uiThreadId, "VclInvoke runs immediately when called on the captured UI thread");
Assert(uiInvoke.Finished() && uiInvoke.Sync() == 0, "UI-thread VclInvoke returns an already-completed call");

var failedReturnValue = AsyncCalls.AsyncCall(() => throw new InvalidOperationException("return-value once"));
failedReturnValue.ForceDifferentThread();
Assert(SpinWait.SpinUntil(() => failedReturnValue.Finished(), TimeSpan.FromSeconds(5)), "failed call completes");
try
{
    _ = failedReturnValue.ReturnValue();
    throw new Exception("ReturnValue should propagate the captured exception once");
}
catch (InvalidOperationException ex) when (ex.Message == "return-value once") { }
Assert(failedReturnValue.Sync() == 0 && failedReturnValue.ReturnValue() == 0,
    "captured exception is consumed by the first ReturnValue");

AsyncCalls.SetMaxAsyncCallThreads(1);
var started = new ManualResetEventSlim();
var unblock = new ManualResetEventSlim();
var backgroundThreadId = 0;
var asyncCall = AsyncCalls.AsyncCall(() =>
{
    backgroundThreadId = Environment.CurrentManagedThreadId;
    started.Set();
    unblock.Wait();
    return 9;
});
Assert(started.Wait(TimeSpan.FromSeconds(5)), "worker started");
Assert(backgroundThreadId != Environment.CurrentManagedThreadId, "worker is different thread");
unblock.Set();
Assert(asyncCall.Sync() == 9, "worker result");

var blockerStarted = new ManualResetEventSlim();
var blockerRelease = new ManualResetEventSlim();
var blocker = AsyncCalls.AsyncCall(() => { blockerStarted.Set(); blockerRelease.Wait(); return 0; });
Assert(blockerStarted.Wait(TimeSpan.FromSeconds(5)), "cancellation blocker started");
var canceled = AsyncCalls.AsyncCall(() => 7);
canceled.CancelInvocation();
blockerRelease.Set();
_ = blocker.Sync();
Assert(canceled.Sync() == 0, "cancel returns zero");
Assert(canceled.Canceled(), "Canceled state");

var forgotten = AsyncCalls.AsyncCall(() => 1);
forgotten.Forget();
try
{
    _ = forgotten.Finished();
    throw new Exception("Forget should disconnect methods");
}
catch (AsyncCallError) { }

var record = new AsyncValue<int>(2);
var update = AsyncCalls.AsyncCallEx<int>((ref int v) => { v += 5; return v; }, record);
Assert(update.Sync() == 7 && record.Value == 7, "mutable record argument");

Console.WriteLine("AsyncCalls smoke tests passed on thread " + thread + ".");
