using GameOfGeeM2.CSharp.M2Engine;

Check(MoveGuardPatrolRules.MaxKeepCount(10, 10, 14, 12) == 6,
    "ordinary Chebyshev distance and rounded allowance");
Check(MoveGuardPatrolRules.MaxKeepCount(0, 0, 1, 0) == 1,
    "Delphi banker's rounding for half-unit allowance");

// Delphi's default {$Q-} makes Integer subtraction, Abs, and the final Integer
// addition wrap unchecked. Math.Abs(Int32.MinValue) throws instead of wrapping.
Check(MoveGuardPatrolRules.MaxKeepCount(int.MinValue, 0, 0, 0) == 0,
    "Abs(Int32.MinValue) keeps Delphi's wrapped negative value");
Check(MoveGuardPatrolRules.MaxKeepCount(int.MinValue, int.MinValue, 0, 0) == 1_073_741_824,
    "negative wrapped distances and allowance add with Delphi's unchecked result");
Check(MoveGuardPatrolRules.MaxKeepCount(int.MinValue, 0, 1, 0) == -1_073_741_825,
    "overflowing coordinate subtraction and final addition wrap as Delphi does");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjGuard.pas"));
Check(delphi.Contains("MAX(abs(m_nCurrX - m_nTargetX), abs(m_nCurrY - m_nTargetY))",
        StringComparison.Ordinal) &&
      delphi.Contains("nKeepMaxCount + Round(nKeepMaxCount * 0.5)", StringComparison.Ordinal),
    "validator remains anchored to Delphi's source expressions");

Console.WriteLine("ObjGuard patrol arithmetic Delphi parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}
