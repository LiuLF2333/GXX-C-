using System.Collections;
using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Source-backed port of the TSortStringList sorting surface in Client-HGE/SDK.pas.
/// Rows preserve the associated TObject value when the inherited TStringList sort moves them.
/// </summary>
public sealed class ClientSdkSortStringList : IReadOnlyList<string>
{
    private sealed record Row(string Text, object? Value);
    private readonly List<Row> _rows = new();

    public int Count => _rows.Count;
    public string this[int index] => _rows[index].Text;
    public object? ObjectAt(int index) => _rows[index].Value;

    /// <summary>Equivalent to TStringList.Add for the text-only call sites.</summary>
    public int Add(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _rows.Add(new Row(text, null));
        return _rows.Count - 1;
    }

    /// <summary>Equivalent to TStringList.AddObject used by the auto-potion caller.</summary>
    public int AddObject(string text, object? value)
    {
        ArgumentNullException.ThrowIfNull(text);
        _rows.Add(new Row(text, value));
        return _rows.Count - 1;
    }

    /// <summary>
    /// Flag=true sorts descending, false ascending. Delphi's comparer catches parse
    /// failures and returns equality, so malformed values never escape the comparator.
    /// </summary>
    public void NumberSort(bool descending) => _rows.Sort((left, right) =>
        CompareDelphiIntegers(left.Text, right.Text, descending));

    /// <summary>Uses the current culture like SysUtils.StrToDateTime on the Delphi caller thread.</summary>
    public void DateTimeSort(bool descending) => _rows.Sort((left, right) =>
        CompareDelphiDateTimes(left.Text, right.Text, descending, CultureInfo.CurrentCulture));

    /// <summary>Uses Delphi CompareStr: ordinal and case-sensitive on the Unicode Delphi target.</summary>
    public void StringSort(bool descending) => _rows.Sort((left, right) =>
        CompareDelphiStrings(left.Text, right.Text, descending));

    public IEnumerator<string> GetEnumerator() => _rows.Select(row => row.Text).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public static int CompareDelphiStrings(string left, string right, bool descending)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        int result = string.Compare(left, right, StringComparison.Ordinal);
        return descending ? -result : result;
    }

    public static int CompareDelphiIntegers(string left, string right, bool descending)
    {
        try
        {
            int leftValue = ParseDelphiInteger(left);
            int rightValue = ParseDelphiInteger(right);
            int result = leftValue.CompareTo(rightValue);
            return descending ? -result : result;
        }
        catch
        {
            // SDK.pas NumberSort_1/_2 initialize Result to zero and swallow conversion errors.
            return 0;
        }
    }

    public static int CompareDelphiDateTimes(
        string left, string right, bool descending, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(culture);
        try
        {
            DateTime leftValue = DateTime.Parse(left, culture, DateTimeStyles.None);
            DateTime rightValue = DateTime.Parse(right, culture, DateTimeStyles.None);
            int result = leftValue.CompareTo(rightValue);
            return descending ? -result : result;
        }
        catch
        {
            // SDK.pas DateTimeSort_1/_2 have the same zero-result exception boundary.
            return 0;
        }
    }

    private static int ParseDelphiInteger(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0) throw new FormatException();

        int sign = 1;
        int start = 0;
        if (text[0] is '+' or '-')
        {
            if (text[0] == '-') sign = -1;
            start = 1;
        }

        if (start >= text.Length) throw new FormatException();
        if (text[start] == '$')
        {
            string digits = text[(start + 1)..];
            if (digits.Length == 0 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                throw new FormatException();

            long signed = (long)raw * sign;
            return checked((int)signed);
        }

        // SysUtils.StrToInt does not accept the .NET-only 0x prefix.
        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
            throw new FormatException();
        return value;
    }
}
