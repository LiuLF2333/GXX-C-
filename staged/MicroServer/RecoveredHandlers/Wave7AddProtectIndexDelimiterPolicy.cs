namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>
/// Reproduces the token boundary rules used by the Delphi handler's
/// ExtractStrings([',',';','|'], [' '], PChar(Text), List) call.
/// The RTL adds NUL/CR/LF and both quote characters to its separator set;
/// quotes therefore split and disappear rather than protecting embedded separators.
/// </summary>
public static class Wave7AddProtectIndexDelimiterPolicy
{
    public static IReadOnlyList<string> Extract(string? content)
    {
        content ??= string.Empty;
        int nul = content.IndexOf('\0');
        if (nul >= 0) content = content[..nul]; // PChar/StrLen stops at the first NUL.

        var tokens = new List<string>();
        int cursor = 0;
        while (cursor < content.Length)
        {
            while (cursor < content.Length && IsDelimiter(content[cursor])) cursor++;
            if (cursor == content.Length) break;

            int start = cursor;
            while (cursor < content.Length && !IsDelimiter(content[cursor])) cursor++;
            tokens.Add(content[start..cursor]);
        }
        return tokens;
    }

    private static bool IsDelimiter(char value) => value is
        ',' or ';' or '|' or ' ' or '\r' or '\n' or '\'' or '"';
}
