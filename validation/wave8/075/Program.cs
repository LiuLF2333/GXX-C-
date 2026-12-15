using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string label)
{
    if (!condition)
        throw new InvalidOperationException(label);
}

long[] nonzero = [0, 0, 7, 0, 0];
long[] zero = [0, 0, 0, 0, 0];

Check(UserShopFinalGroupPolicy.ShouldAppendFinalGroup(nonzero), "final nonzero row is emitted");
Check(UserShopFinalGroupPolicy.ShouldAppendFinalGroup(nonzero.AsSpan()), "final empty-name row is not name-gated");
Check(!UserShopFinalGroupPolicy.ShouldAppendFinalGroup(zero), "final all-zero row is omitted");
Check(!UserShopFinalGroupPolicy.ShouldAppendIntermediateGroup(string.Empty, nonzero), "intermediate empty-name row is omitted");
Check(!UserShopFinalGroupPolicy.ShouldAppendIntermediateGroup(null, nonzero), "intermediate null name is omitted");
Check(UserShopFinalGroupPolicy.ShouldAppendIntermediateGroup("Alice", nonzero), "intermediate named nonzero row is emitted");
Check(!UserShopFinalGroupPolicy.ShouldAppendIntermediateGroup("Alice", zero), "intermediate all-zero row is omitted");

Console.WriteLine("Wave8/075 final-group policy checks passed.");
