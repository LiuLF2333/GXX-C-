namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Values consumed by TCastleManager.GetCastleGoldInfo.</summary>
public sealed record CastleGoldInfoEntry(string Name, int TotalGold, int TodayIncome);

/// <summary>
/// Ports the presentation loop in Castle.pas. The Delphi resourcestring formatter
/// remains a required host dependency, and output is appended incrementally.
/// </summary>
public static class CastleGoldInfoProjection
{
    public static void Append(
        IList<CastleGoldInfoEntry?> castles,
        IList<string> output,
        string formatTemplate,
        Func<string, string, int, int, string> format)
    {
        ArgumentNullException.ThrowIfNull(castles);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(format);

        // Delphi evaluates Count - 1 once when entering its for-loop.
        int lastIndex = castles.Count - 1;
        for (int i = 0; i <= lastIndex; i++)
        {
            CastleGoldInfoEntry castle = castles[i]
                ?? throw new NullReferenceException("Castle list contains a nil entry.");
            output.Add(format(formatTemplate, castle.Name, castle.TotalGold, castle.TodayIncome));
        }
    }
}
