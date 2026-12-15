namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Mirrors NPCFormDeBug.GetFontStr's early exit and formatting order. The
/// original helper emits no font suffix when the control caption is empty.
/// </summary>
public static class Wave9_084_NpcFontStringPolicy
{
    public static string Build(
        bool captionIsEmpty,
        bool isNpcLabel,
        IReadOnlyList<int> autoColorIndexes,
        int downColor,
        int whiteColor,
        int upColorIndex,
        bool bold,
        int size,
        string fontName)
    {
        ArgumentNullException.ThrowIfNull(autoColorIndexes);
        ArgumentNullException.ThrowIfNull(fontName);

        if (captionIsEmpty)
            return string.Empty;

        var result = new System.Text.StringBuilder();
        if (isNpcLabel && autoColorIndexes.Count > 0)
        {
            result.Append("AUTOCOLOR=");
            foreach (int color in autoColorIndexes)
                result.Append(color).Append(',');
            result.Append(':');
        }
        else if (downColor != whiteColor)
        {
            result.Append("FCOLOR=").Append(upColorIndex).Append(':');
        }

        if (bold)
            result.Append("FBOLD:");
        if (size != 9)
            result.Append("FSIZE=").Append(size).Append(':');
        if (!string.Equals(fontName, "宋体", StringComparison.Ordinal))
            result.Append("FNAME=").Append(fontName).Append(':');

        return result.ToString();
    }
}
