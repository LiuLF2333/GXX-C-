namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>The observable result of the process-list search handlers in uFrmMain.</summary>
public readonly record struct RunGateMainSearchResult(int? MatchIndex, int NextSearchIndex);

/// <summary>
/// Pure search/index behavior from TFrmMain.btnSearchClick and btnNextSearchClick.
/// The WinForms side effects (selection, scrolling, focus) remain with the form.
/// </summary>
public static class RunGateMainSearchPolicy
{
    public static RunGateMainSearchResult FindFirst(
        IReadOnlyList<string> captions, string? rawQuery, int currentSearchIndex)
    {
        ArgumentNullException.ThrowIfNull(captions);
        string query = GameOfGeeM2.CSharp.RunGateNewIocp2.Wave8_077_DelphiSysUtilsTrimPolicy.Trim(rawQuery);
        if (query.Length == 0)
            return new RunGateMainSearchResult(null, currentSearchIndex);

        int match = Find(captions, query, 0);
        return match >= 0
            ? new RunGateMainSearchResult(match, match + 1)
            : new RunGateMainSearchResult(null, currentSearchIndex);
    }

    public static RunGateMainSearchResult FindNext(
        IReadOnlyList<string> captions, string? rawQuery, int currentSearchIndex)
    {
        ArgumentNullException.ThrowIfNull(captions);
        string query = GameOfGeeM2.CSharp.RunGateNewIocp2.Wave8_077_DelphiSysUtilsTrimPolicy.Trim(rawQuery);
        if (query.Length == 0)
            return new RunGateMainSearchResult(null, currentSearchIndex);

        // Delphi checks >= Items.Count - 1 before scanning and resets the
        // cursor to zero; duplicate matches can therefore revisit an earlier row.
        int startIndex = currentSearchIndex;
        if (startIndex >= captions.Count - 1)
            startIndex = 0;

        int match = Find(captions, query, startIndex);
        return match >= 0
            ? new RunGateMainSearchResult(match, match + 1)
            : new RunGateMainSearchResult(null, startIndex);
    }

    private static int Find(IReadOnlyList<string> captions, string query, int startIndex)
    {
        string normalizedQuery = query.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        for (int i = startIndex; i < captions.Count; i++)
        {
            string caption = captions[i] ?? string.Empty;
            if (caption.ToUpper(System.Globalization.CultureInfo.CurrentCulture)
                .IndexOf(normalizedQuery, StringComparison.Ordinal) >= 0)
                return i;
        }

        return -1;
    }
}
