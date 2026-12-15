namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Tip-line filtering used by Progress.pas before choosing a random tip.</summary>
public static class DelphiProgressTipsPolicy
{
    /// <summary>
    /// Keeps the original lines whose Delphi SysUtils.Trim result is nonempty.
    /// Delphi Trim removes UTF-16 code units at or below U+0020 only; it does
    /// not classify Unicode whitespace such as NBSP as blank.
    /// </summary>
    public static string[] KeepNonBlankLines(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        return lines
            .Where(static line => line is not null && HasNonDelphiWhitespace(line))
            .ToArray();
    }

    private static bool HasNonDelphiWhitespace(string line)
    {
        foreach (char character in line)
        {
            if (character > '\u0020')
                return true;
        }

        return false;
    }
}
