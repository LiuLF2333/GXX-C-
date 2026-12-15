namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Pure utility behavior recovered from Client-HGE/MShare.pas. The Delphi unit has
/// already been ported as a larger staged slice; this helper isolates its filename
/// substitution rule so callers can use and test it without the client globals.
/// </summary>
public static class ClientUtilityPolicy
{
    /// <summary>
    /// Mirrors ProcessFileNameSpecialChar: replace each UTF-16 code unit among
    /// <c>/ \ : * ? " &lt; &gt; |</c> with its exact one-character substitute:
    /// <c>{ } ; @ ! ~ ( ) -</c>. Every other code unit is preserved verbatim.
    /// The Delphi implementation first copies to WideString, so iteration is over
    /// UTF-16 code units rather than encoded ANSI bytes or Unicode scalar values.
    /// </summary>
    public static string ProcessFileNameSpecialChar(string? value)
    {
        // A nil Delphi AnsiString converts to an empty WideString before the loop.
        value ??= string.Empty;
        if (value.Length == 0) return value;

        char[]? buffer = null;
        for (int index = 0; index < value.Length; index++)
        {
            char replacement = value[index] switch
            {
                '/' => '{',
                '\\' => '}',
                ':' => ';',
                '*' => '@',
                '?' => '!',
                '"' => '~',
                '<' => '(',
                '>' => ')',
                '|' => '-',
                _ => value[index]
            };

            if (replacement == value[index]) continue;
            buffer ??= value.ToCharArray();
            buffer[index] = replacement;
        }

        return buffer is null ? value : new string(buffer);
    }
}
