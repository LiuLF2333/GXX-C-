namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;

/// <summary>
/// Models the two SysUtils.StringReplace calls used by MirNewUI205's item-bag
/// labels. Delphi passes rfIgnoreCase without rfReplaceAll, so each call replaces
/// only its first match, and the value pass sees the result of the name pass.
/// </summary>
public static class Wave9_092_MirNewUi205TokenReplacementPolicy
{
    public static string ReplaceTokens(string? template, string? name, string? value)
    {
        string result = ReplaceFirstIgnoreCase(template ?? string.Empty, "<$name>", name ?? string.Empty);
        return ReplaceFirstIgnoreCase(result, "<$value>", value ?? string.Empty);
    }

    private static string ReplaceFirstIgnoreCase(string source, string token, string replacement)
    {
        int index = source.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        return index < 0
            ? source
            : string.Concat(source.AsSpan(0, index), replacement, source.AsSpan(index + token.Length));
    }
}
