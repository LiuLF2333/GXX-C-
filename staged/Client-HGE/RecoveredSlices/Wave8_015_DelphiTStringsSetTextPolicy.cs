namespace GameOfGeeM2.CSharp.Client;

/// <summary>
/// Reproduces the line splitting performed by Delphi's TStrings.SetTextStr.
/// Delphi scans a null-terminated PChar and creates one item for each line
/// that begins before the terminator; an empty input therefore creates no
/// items, while a final line ending does not create an extra item.
/// </summary>
public static class Wave8_015_DelphiTStringsSetTextPolicy
{
    public static List<string> Parse(string? value)
    {
        value ??= string.Empty;
        int length = value.IndexOf('\0');
        if (length < 0)
            length = value.Length;

        var lines = new List<string>();
        int position = 0;
        while (position < length)
        {
            int start = position;
            while (position < length && value[position] is not ('\r' or '\n'))
                position++;

            lines.Add(value.Substring(start, position - start));

            if (position < length && value[position] == '\r')
                position++;
            if (position < length && value[position] == '\n')
                position++;
        }

        return lines;
    }
}
