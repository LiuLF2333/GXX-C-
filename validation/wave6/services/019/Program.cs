using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

static void Check(int expected, double value)
{
    int actual = CodeMessageSizePolicy.GetCodeMsgSize(value);
    if (actual != expected)
        throw new InvalidOperationException($"GetCodeMsgSize({value:R}): expected {expected}, got {actual}");
}

Check(0, 0d);
Check(2, 1.2d);
Check(1, 1d);
Check(1, 0.2d);
Check(1, -0.2d); // Source increments Trunc(-0.2) because Int(-0.2) is -1.
Check(0, -1.2d); // Int(-1.2) < -1.2, so Trunc(-1.2) + 1 = 0.
Check(0, -1.8d);
Check(int.MaxValue, int.MaxValue);
Check(int.MinValue, int.MinValue);
Console.WriteLine("CodeMessageSizePolicy checks passed.");
