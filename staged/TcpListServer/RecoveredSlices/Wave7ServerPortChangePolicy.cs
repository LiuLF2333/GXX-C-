using System.Globalization;

namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

/// <summary>Exact projection of TfrmMain.edtServerPortChange from the recovered Delphi event.</summary>
public static class Wave7ServerPortChangePolicy
{
    /// <summary>
    /// Reads the edit text once, applies Delphi SysUtils.Trim/StrToIntDef semantics,
    /// then narrows the resulting signed Integer into the Delphi Word field.
    /// </summary>
    public static ushort Apply(Func<string?> readText) =>
        Apply(readText, value => { });

    public static ushort Apply(Func<string?> readText, Action<ushort> writePort)
    {
        ArgumentNullException.ThrowIfNull(readText);
        ArgumentNullException.ThrowIfNull(writePort);

        string text = DelphiTrim(readText() ?? string.Empty);
        int value = StrToIntDef(text, 1923);
        ushort port = unchecked((ushort)value);
        writePort(port);
        return port;
    }

    public static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int first = 0;
        int last = value.Length;
        while (first < last && value[first] <= '\x20') first++;
        while (last > first && value[last - 1] <= '\x20') last--;
        return value.Substring(first, last - first);
    }

    public static int StrToIntDef(string value, int defaultValue)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int decimalValue))
            return decimalValue;

        if (value.Length == 0) return defaultValue;
        bool negative = value[0] == '-';
        bool positive = value[0] == '+';
        int start = negative || positive ? 1 : 0;
        if (start >= value.Length || value[start] != '$') return defaultValue;

        ReadOnlySpan<char> digits = value.AsSpan(start + 1);
        if (digits.IsEmpty || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint magnitude))
            return defaultValue;

        long signed = negative ? -(long)magnitude : magnitude;
        return signed is >= int.MinValue and <= int.MaxValue ? (int)signed : defaultValue;
    }
}
