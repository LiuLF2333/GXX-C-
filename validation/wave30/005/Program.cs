using GameOfGeeM2.CSharp.ClientHge;

Check(ClFunc.GetNextDirection(10, 10, 11, 10) == ClFunc.DR_RIGHT,
    "ordinary horizontal direction");
Check(ClFunc.GetNextDirection(10, 10, 9, 9) == ClFunc.DR_UPLEFT,
    "ordinary diagonal direction");

// These coordinates exercise the full Int32 range. Direct coordinate
// comparisons preserve Delphi's result, while dx - sx would overflow.
Check(ClFunc.GetNextDirection(int.MaxValue, 0, int.MinValue, 0) == ClFunc.DR_LEFT,
    "left direction survives Int32 subtraction overflow");
Check(ClFunc.GetNextDirection(int.MinValue, 0, int.MaxValue, 0) == ClFunc.DR_RIGHT,
    "right direction survives Int32 subtraction overflow");
Check(ClFunc.GetNextDirection(0, int.MaxValue, 0, int.MinValue) == ClFunc.DR_UP,
    "up direction survives Int32 subtraction overflow");
Check(ClFunc.GetNextDirection(0, int.MinValue, 0, int.MaxValue) == ClFunc.DR_DOWN,
    "down direction survives Int32 subtraction overflow");
Check(ClFunc.GetNextDirection(0, 0, int.MinValue, 0) == ClFunc.DR_LEFT,
    "Abs(Int32.MinValue) follows Delphi's unchecked result");
Check(ClFunc.GetNextDirection(int.MinValue, 0, 0, 0) == ClFunc.DR_RIGHT,
    "reverse Int32.MinValue difference follows Delphi's unchecked result");
Check(ClFunc.GetNextDirection(0, 0, int.MinValue, -1) == ClFunc.DR_UPLEFT,
    "unchecked absolute difference preserves the source's adjacent-target rule");

Console.WriteLine("ClFunc.GetNextDirection Delphi parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
