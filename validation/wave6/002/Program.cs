using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var policy = new AsyncCallThreadLimitPolicy(12);
Check(policy.MaxThreads == 12, "initial value retained below fixed slot count");
Check(policy.TrySetMaxThreads(0) && policy.MaxThreads == 0, "zero enables synchronous mode");
Check(policy.TrySetMaxThreads(256) && policy.MaxThreads == 256, "array-length request is accepted");
Check(policy.TrySetMaxThreads(500) && policy.MaxThreads == 256, "larger request clamps to array length");
Check(!policy.TrySetMaxThreads(-1) && policy.MaxThreads == 256, "negative request leaves prior state unchanged");
var custom = new AsyncCallThreadLimitPolicy(99, 8);
Check(custom.MaxThreads == 8 && custom.TrySetMaxThreads(9) && custom.MaxThreads == 8,
    "custom allocated length controls clamping");
Check(!custom.TrySetMaxThreads(-4) && custom.MaxThreads == 8, "custom negative request is ignored");
Console.WriteLine("AsyncCallThreadLimitPolicy checks passed.");
