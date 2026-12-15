namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Reproduces SysUtils.Trim for the mission page editor input.</summary>
public static class Wave8_066_DelphiMissionPageTrimPolicy
{
    /// <summary>Removes leading and trailing UTF-16 code units at or below U+0020.</summary>
    public static string Trim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020')
            first++;
        while (last >= first && value[last] <= '\u0020')
            last--;

        return value.Substring(first, last - first + 1);
    }
}
