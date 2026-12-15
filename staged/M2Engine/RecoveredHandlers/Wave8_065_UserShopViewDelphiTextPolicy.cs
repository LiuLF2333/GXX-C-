using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Delphi SysUtils text formatting/comparison rules used by uFrmUserShopView.</summary>
public static class Wave8_065_UserShopViewDelphiTextPolicy
{
    /// <summary>Delphi Trim removes edge UTF-16 code units through U+0020, not Unicode whitespace.</summary>
    public static string Trim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    /// <summary>SysUtils.SameText is locale-aware and case-insensitive.</summary>
    public static bool SameText(string left, string right, CultureInfo culture) =>
        culture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase) == 0;

    /// <summary>FormatDateTime('yyyy/mm/dd', value) substitutes the active DateSeparator.</summary>
    public static string FormatCreationDate(DateTime value, CultureInfo culture) =>
        value.ToString("yyyy/MM/dd", culture);
}
