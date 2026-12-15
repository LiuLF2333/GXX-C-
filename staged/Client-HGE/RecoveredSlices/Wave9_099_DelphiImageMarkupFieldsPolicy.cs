namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Reproduces repeated Delphi GetValidStr3_Ex(..., ':') extraction used by
/// DxImageButtonEx image markup. Leading runs of delimiters are discarded by
/// each extraction, unlike String.Split which preserves empty fields.
/// </summary>
public static class Wave9_099_DelphiImageMarkupFieldsPolicy
{
    public static string[] ReadFields(string value, int fieldCount, char delimiter = ':')
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(fieldCount);

        var fields = new string[fieldCount];
        string remainder = value;
        for (int i = 0; i < fields.Length; i++)
        {
            (fields[i], remainder) = GetValidStr3Ex(remainder, delimiter);
        }

        return fields;
    }

    private static (string Token, string Remainder) GetValidStr3Ex(string value, char delimiter)
    {
        int start = 0;
        while (start < value.Length && value[start] == delimiter)
            start++;

        if (start == value.Length)
            return (string.Empty, string.Empty);

        int split = value.IndexOf(delimiter, start);
        return split < 0
            ? (value[start..], string.Empty)
            : (value[start..split], value[(split + 1)..]);
    }
}
