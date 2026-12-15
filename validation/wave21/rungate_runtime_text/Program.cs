using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(RunGateRuntimeTextPolicy.FormatRuntime(0) == "0秒", "zero runtime format");
Check(RunGateRuntimeTextPolicy.FormatRuntime(61_001) == "1分1秒", "minute runtime format");
Check(RunGateRuntimeTextPolicy.FormatRuntime(3_661_001) == "1时1分1秒", "hour runtime format");
Check(RunGateRuntimeTextPolicy.FormatRuntime(86_400_000 + 3_600_000 + 60_000 + 1_000) == "1天1时1分1秒", "day runtime format");
Check(RunGateRuntimeTextPolicy.FormatByteCounter(1234, _ => "1.21K") == "1.21K     (1234 Bytes)", "byte counter padding");
Console.WriteLine("RunGate runtime text checks passed.");
