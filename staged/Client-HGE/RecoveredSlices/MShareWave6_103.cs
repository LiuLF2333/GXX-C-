namespace GameOfGeeM2.CSharp.ClientHGE.RecoveredSlices;

/// <summary>Exact label formatter for MShare.GetNewMagicLevelString.</summary>
public static class MagicEnhancementLevelText
{
    private static readonly string[] Numerals = ["一", "二", "三", "四", "五", "六", "七", "八", "九", "十", "百"];

    /// <summary>
    /// Returns the legacy Chinese enhancement label. Values at or above 100 deliberately
    /// collapse to the same "一百" label because that is what the Delphi byte-based method does.
    /// </summary>
    public static string Format(byte newLevel)
    {
        if (newLevel == 0) return string.Empty;

        string result = "强化";
        if (newLevel >= 100)
        {
            result += Numerals[0] + Numerals[10];
        }
        else if (newLevel < 10)
        {
            result += Numerals[newLevel - 1];
        }
        else
        {
            int tens = newLevel / 10;
            result += tens == 1 ? Numerals[9] : Numerals[tens - 1] + Numerals[9];
            int ones = newLevel % 10;
            if (ones > 0) result += Numerals[ones - 1];
        }

        return result + "重";
    }
}
